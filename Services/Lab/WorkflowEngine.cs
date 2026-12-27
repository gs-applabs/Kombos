using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Kombos.Services.Lab
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum InputType { Text, ProjectFile, Number }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum StepKind { Search, Read, Inventory, Filter, Unique, Sort, Compare, Sum, Checklist, Calendar, Compose, Ask, Write, Backup }

    public enum WorkflowOutputType { Text, Citations, FileList, Csv, Lines, Report, Calendar, OutputPath, BackupReceipt, DynamicInventory }

    public sealed record WorkflowInput(string Key, string Label, InputType Type, string Example);

    public sealed record WorkflowStep(string Id, StepKind Kind, string[] After, Dictionary<string, string> Args);

    public sealed record WorkflowTemplate(string Id, int Version, string Title, string Description, string Task,
        IReadOnlyList<WorkflowInput> Inputs, IReadOnlyList<WorkflowStep> Steps);

    public sealed class StepRecord
    {
        public string Signature { get; set; } = "";
        public string Output { get; set; } = "";
    }

    public sealed class WorkflowRun
    {
        public string RunId { get; set; } = Guid.NewGuid().ToString("N");
        public string TemplateId { get; set; } = "";
        public int Version { get; set; }
        public Dictionary<string, string> Inputs { get; set; } = new();
        public Dictionary<string, StepRecord> Done { get; set; } = new();
        public int ProviderCalls { get; set; }
    }

    public sealed record StepReport(string Id, StepKind Kind, string Status, string Output);

    /// <summary>A saved Windows execution is tied to its exact template,
    /// inputs, project and selected provider/model. Never silently replace a
    /// checkpoint when its scope changes.</summary>
    internal static class WorkflowResume
    {
        internal static Dictionary<string,string> Scope(WorkflowTemplate template,
            IReadOnlyDictionary<string,string> inputs,string root,string? provider,string? model)
        {
            var scope=inputs.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
            scope.Add("$project",Path.GetFullPath(root));
            scope.Add("$definition",Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(WorkflowStore.ToJson(template)))));
            scope.Add("$provider",provider??"");
            scope.Add("$model",model??"");
            return scope;
        }
        internal static WorkflowRun Admit(WorkflowRun? saved,WorkflowTemplate template,Dictionary<string,string> scope)
        {
            if(saved is null)return new WorkflowRun{Inputs=scope};
            if(saved.TemplateId!=template.Id||saved.Version!=template.Version||saved.ProviderCalls<0||
                saved.Inputs is null||saved.Done is null||saved.Inputs.Count!=scope.Count||
                !scope.All(p=>saved.Inputs.TryGetValue(p.Key,out var value)&&value==p.Value)||
                saved.Done.Any(p=>p.Value is null||p.Value.Signature is null||p.Value.Output is null||
                    !template.Steps.Any(step=>step.Id==p.Key)))
                throw new InvalidDataException("Saved workflow scope differs or is invalid. Explicitly start over.");
            return saved;
        }
    }

    public sealed class WorkflowCheckpointException : IOException
    {
        public WorkflowCheckpointException(Exception cause):base("Workflow checkpoint could not be saved. Further execution stopped.",cause){}
    }

    public sealed class WorkflowContext
    {
        public string ProjectRoot { get; init; } = "";
        public IReadOnlyList<string> ProjectFiles { get; init; } = Array.Empty<string>();
        /// <summary>Πραγματική κλήση παρόχου (task, prompt). Null = δεν υπάρχει πάροχος.</summary>
        public Func<string, string, CancellationToken, Task<string>>? Ask { get; init; }
        /// <summary>Ρητή έγκριση πριν από κάθε εγγραφή· παίρνει περιγραφή του τι θα γραφτεί.</summary>
        public Func<string, bool> ApproveWrite { get; init; } = _ => false;
        public int MaxProviderCalls { get; init; } = 3;
        public Action<WorkflowRun>? Checkpoint { get; init; }
        public IProgress<StepReport>? Progress { get; init; }
    }

    /// <summary>KOM-01: μικρή μηχανή βημάτων (DAG) με τυποποιημένες εισόδους, dry-run, checkpoint/συνέχιση,
    /// ρητή έγκριση εγγραφών και όριο κλήσεων παρόχου. Κανένα βήμα δεν εκτελεί εντολές ή κώδικα.</summary>
    internal static class WorkflowEngine
    {
        private static readonly Regex Placeholder = new(@"\{\{(input|step)\.([A-Za-z0-9_-]+)\}\}", RegexOptions.Compiled);
        public const int MaxOutputChars = 200_000, MaxPromptChars = 20_000;

        // Derived from the canonical node kind and its arguments, not a second
        // editable type declaration that could disagree with the engine.
        public static WorkflowOutputType OutputType(WorkflowStep step)=>step.Kind switch
        {
            StepKind.Search=>WorkflowOutputType.Citations,
            StepKind.Inventory=>step.Args.GetValueOrDefault("details") switch
            {
                "yes"=>WorkflowOutputType.Csv,
                string details when Placeholder.IsMatch(details)=>WorkflowOutputType.DynamicInventory,
                _=>WorkflowOutputType.FileList
            },
            StepKind.Filter or StepKind.Unique or StepKind.Sort=>WorkflowOutputType.Lines,
            StepKind.Compare or StepKind.Sum=>WorkflowOutputType.Report,
            StepKind.Calendar=>WorkflowOutputType.Calendar,
            StepKind.Write=>WorkflowOutputType.OutputPath,
            StepKind.Backup=>WorkflowOutputType.BackupReceipt,
            _=>WorkflowOutputType.Text
        };

        // Plain text/lines can intentionally contain a manually composed file
        // list and are still admitted against the project index at runtime.
        // Known structured non-list output may not become backup file names.
        private static bool CanSupplyBackupList(WorkflowOutputType type)=>type is
            WorkflowOutputType.FileList or WorkflowOutputType.Lines or WorkflowOutputType.Text or WorkflowOutputType.DynamicInventory;

        internal static void ValidateOutputSize(string output)
        {
            if(output.Length>MaxOutputChars)
                throw new InvalidDataException("Step output exceeds the supported size; no partial output was passed to dependent steps.");
        }

        /// <summary>Σειρά εκτέλεσης· απορρίπτει διπλά ids, άγνωστες εξαρτήσεις, κύκλους και αναφορές εκτός εξαρτήσεων.</summary>
        public static List<WorkflowStep> Order(WorkflowTemplate template)
        {
            var byId = new Dictionary<string, WorkflowStep>();
            foreach (var step in template.Steps)
                if (!byId.TryAdd(step.Id, step)) throw new InvalidDataException("Duplicate step id: " + step.Id);
            var ordered = new List<WorkflowStep>();
            var state = new Dictionary<string, bool>();   // false = σε επίσκεψη, true = ολοκληρώθηκε
            void Visit(WorkflowStep step)
            {
                if (state.TryGetValue(step.Id, out var finished))
                {
                    if (!finished) throw new InvalidDataException("Cycle at step: " + step.Id);
                    return;
                }
                state[step.Id] = false;
                foreach (var dependency in step.After)
                {
                    if (!byId.TryGetValue(dependency, out var next)) throw new InvalidDataException("Unknown dependency: " + dependency);
                    Visit(next);
                }
                foreach (Match match in step.Args.Values.SelectMany(v => Placeholder.Matches(v)))
                {
                    var name = match.Groups[2].Value;
                    if (match.Groups[1].Value == "input" ? template.Inputs.All(i => i.Key != name) : !step.After.Contains(name))
                        throw new InvalidDataException($"Step {step.Id}: unresolved reference {match.Value}");
                }
                if(step.Kind==StepKind.Backup&&step.Args.TryGetValue("files",out var files))
                {
                    foreach(Match match in Placeholder.Matches(files))
                    {
                        if(match.Groups[1].Value=="step"&&byId.TryGetValue(match.Groups[2].Value,out var source)&&
                            !CanSupplyBackupList(OutputType(source)))
                            throw new InvalidDataException($"Step {step.Id}: {source.Id} returns {OutputType(source)}, not a file list.");
                        if(match.Groups[1].Value=="input"&&template.Inputs.Any(input=>input.Key==match.Groups[2].Value&&input.Type==InputType.Number))
                            throw new InvalidDataException($"Step {step.Id}: a numeric input is not a file list.");
                    }
                }
                state[step.Id] = true;
                ordered.Add(step);
            }
            foreach (var step in template.Steps) Visit(step);
            return ordered;
        }

        public static void CheckInputs(WorkflowTemplate template, IReadOnlyDictionary<string, string> inputs)
        {
            foreach (var input in template.Inputs)
            {
                if (!inputs.TryGetValue(input.Key, out var value) || string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("Missing input: " + input.Label);
                if (value.Length > 4000) throw new ArgumentException("Input too long: " + input.Label);
                if (input.Type == InputType.Number && !decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
                    throw new ArgumentException("Not a number: " + input.Label);
            }
        }

        // ProjectFile is an actual admission contract, not just a label.
        // Match the exact indexed relative file after normalizing separators.
        internal static string ResolveIndexedFile(WorkflowContext context,string relative)
        {
            var path=ProjectPaths.Resolve(context.ProjectRoot,relative);
            var key=Path.GetRelativePath(context.ProjectRoot,path).Replace('\\','/');
            var first=key.Split('/')[0];
            if(string.Equals(first,ProjectPaths.OutputFolder,StringComparison.OrdinalIgnoreCase)||
                !context.ProjectFiles.Any(file=>string.Equals(file.Replace('\\','/'),key,StringComparison.OrdinalIgnoreCase)))
                throw new UnauthorizedAccessException("File is outside the selected project index.");
            var attributes=File.GetAttributes(path);
            if((attributes&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
                throw new UnauthorizedAccessException("Expected an indexed regular file.");
            return path;
        }

        internal static void CheckProjectInputs(WorkflowTemplate template,IReadOnlyDictionary<string,string> inputs,WorkflowContext context)
        {
            CheckInputs(template,inputs);
            foreach(var input in template.Inputs.Where(i=>i.Type==InputType.ProjectFile))
            {
                var path=ResolveIndexedFile(context,inputs[input.Key]);
                if(new FileInfo(path).Length>Retrieval.MaxFileBytes)
                    throw new InvalidOperationException("Input file exceeds the supported read limit: "+input.Label);
            }
        }

        public static async Task<List<StepReport>> RunAsync(WorkflowTemplate template, WorkflowRun run, WorkflowContext context,
            bool dryRun, CancellationToken ct = default)
        {
            var ordered = Order(template);
            CheckProjectInputs(template, run.Inputs,context);
            if (run.TemplateId.Length > 0 && (run.TemplateId != template.Id || run.Version != template.Version))
                throw new InvalidOperationException("The saved run belongs to another template version.");
            if (!dryRun)
            {
                run.TemplateId = template.Id;
                run.Version = template.Version;
            }

            var outputs = new Dictionary<string, string>();
            var outputTypes = new Dictionary<string,WorkflowOutputType>();
            var blocked = new HashSet<string>();
            var reports = new List<StepReport>();
            var plannedCalls = dryRun ? 0 : run.ProviderCalls;
            void Persist()
            {
                try { context.Checkpoint?.Invoke(run); }
                catch(OperationCanceledException){throw;}
                catch(Exception ex){throw new WorkflowCheckpointException(ex);}
            }

            foreach (var step in ordered)
            {
                ct.ThrowIfCancellationRequested();
                StepReport Report(string status, string output)
                {
                    var r = new StepReport(step.Id, step.Kind, status, output);
                    reports.Add(r);
                    context.Progress?.Report(r);
                    return r;
                }

                if (step.After.Any(blocked.Contains)) { blocked.Add(step.Id); Report("blocked", ""); continue; }

                var args = step.Args.ToDictionary(a => a.Key, a => Placeholder.Replace(a.Value, m =>
                    m.Groups[1].Value == "input" ? run.Inputs[m.Groups[2].Value] : outputs.GetValueOrDefault(m.Groups[2].Value, "")));
                var signature = Signature(step, args);

                // Συνέχιση μόνο για ό,τι κοστίζει ή γράφει. Οι τοπικές αναγνώσεις ξανατρέχουν, ώστε ένα αλλαγμένο
                // αρχείο να αλλάζει και την υπογραφή των επόμενων βημάτων αντί να δοθεί παλιό αποτέλεσμα.
                if (!dryRun && (step.Kind is StepKind.Ask or StepKind.Write or StepKind.Backup) &&
                    run.Done.TryGetValue(step.Id, out var saved) && saved.Signature == signature)
                {
                    if(step.Kind==StepKind.Write&&!WrittenOutputMatches(context,args,saved.Output))
                    {
                        blocked.Add(step.Id);
                        Report("failed","Saved output is missing or changed. Review it before explicitly starting over.");
                        continue;
                    }
                    if(step.Kind==StepKind.Backup&&!BackupOutputMatches(context,args,saved.Output,ct))
                    {
                        blocked.Add(step.Id);
                        Report("failed","Saved backup, source or manifest is missing or changed. Review before explicitly starting over.");
                        continue;
                    }
                    if(saved.Output.Length>MaxOutputChars)
                    {
                        blocked.Add(step.Id);Report("failed","Saved output exceeds the supported size. Review before starting over.");continue;
                    }
                    outputs[step.Id] = saved.Output;
                    outputTypes[step.Id]=OutputType(step with{Args=args});
                    Report("checkpoint", saved.Output);
                    continue;
                }

                try
                {
                    string output;
                    if (step.Kind == StepKind.Ask)
                    {
                        var prompt = Redactor.Clean(args["prompt"]);
                        if (prompt.Length > MaxPromptChars)
                            throw new InvalidDataException("Provider prompt exceeds the supported size; no partial prompt was sent.");
                        if (++plannedCalls > context.MaxProviderCalls) throw new InvalidOperationException("Provider call limit reached.");
                        if (dryRun) output = $"[dry-run] provider call, {prompt.Length} characters";
                        else
                        {
                            if (context.Ask == null) throw new InvalidOperationException("No provider is configured.");
                            run.ProviderCalls++;          // μετρά και η αποτυχημένη προσπάθεια
                            Persist();
                            ct.ThrowIfCancellationRequested();
                            output = await context.Ask(template.Task, prompt, ct);
                            ct.ThrowIfCancellationRequested();
                            if (string.IsNullOrWhiteSpace(output)) throw new InvalidDataException("Empty provider reply.");
                        }
                    }
                    else if (step.Kind is StepKind.Write or StepKind.Backup)
                    {
                        if(step.Kind==StepKind.Backup)
                        {
                            foreach(Match match in Placeholder.Matches(step.Args["files"]))
                                if(match.Groups[1].Value=="step"&&outputTypes.TryGetValue(match.Groups[2].Value,out var type)&&!CanSupplyBackupList(type))
                                    throw new InvalidDataException("Backup requires file names, not "+type+".");
                            // Validate every source before any approval or copy.
                            // This also catches a text/line-list containing an excluded path.
                            BackupFiles(context,args["files"],ct);
                        }
                        var plan = step.Kind == StepKind.Write
                            ? $"{ProjectPaths.OutputFolder}/{SafeFileName(args["file"])} ({args["content"].Length} characters)"
                            : $"{ProjectPaths.OutputFolder}/backup-* ({Lines(args["files"]).Count} files)";
                        if (dryRun) output = "[dry-run] would write " + plan;
                        else
                        {
                            if (!context.ApproveWrite(plan)) { blocked.Add(step.Id); Report("not approved", plan); continue; }
                            ct.ThrowIfCancellationRequested();
                            output = step.Kind == StepKind.Write ? Write(context, args) : Backup(context, args, ct);
                        }
                    }
                    else output = Local(context, step.Kind, args, ct);

                    ValidateOutputSize(output);
                    outputs[step.Id] = output;
                    outputTypes[step.Id]=OutputType(step with{Args=args});
                    if (!dryRun)
                    {
                        run.Done[step.Id] = new StepRecord { Signature = signature, Output = output };
                        Persist();
                    }
                    Report(dryRun && step.Kind is StepKind.Ask or StepKind.Write or StepKind.Backup ? "planned" : "ok", output);
                }
                catch (OperationCanceledException) { throw; }
                catch (WorkflowCheckpointException) { throw; }
                catch (Exception ex)
                {
                    blocked.Add(step.Id);
                    // Τα σφάλματα παρόχου μπορεί να κουβαλούν στοιχεία του αιτήματος: δεν προβάλλονται.
                    Report("failed", step.Kind == StepKind.Ask && ex is System.Net.Http.HttpRequestException ? "Provider request failed." : ex.Message);
                }
            }
            return reports;
        }

        private static string Signature(WorkflowStep step, Dictionary<string, string> args) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(step.Kind + "\n" +
                string.Join("\n", args.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => a.Key + "=" + a.Value.Length + ":" + a.Value)))));

        private static List<string> Lines(string text) =>
            text.Replace("\r", "").Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();

        private static string SafeFileName(string name)
        {
            var file = Path.GetFileName(name.Trim());
            if (file.Length is 0 or > 100 || file != name.Trim() || file.Trim('.').Length == 0 || file.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("Invalid output file name.");
            var extension = Path.GetExtension(file).ToLowerInvariant();
            if (extension is not (".md" or ".txt" or ".csv" or ".ics" or ".json")) throw new ArgumentException("Only .md, .txt, .csv, .ics and .json outputs are allowed.");
            return file;
        }

        // A checkpoint is not proof that its side effect still exists. Do
        // not replay a missing/changed write or feed its path to later steps.
        private static bool WrittenOutputMatches(WorkflowContext context,Dictionary<string,string> args,string relative)
        {
            try
            {
                if(Path.GetDirectoryName(relative)!=ProjectPaths.OutputFolder)return false;
                var file=SafeFileName(args["file"]);
                var name=Path.GetFileName(relative);
                if(name!=file)
                {
                    if(Path.GetExtension(name)!=Path.GetExtension(file))return false;
                    var prefix=Path.GetFileNameWithoutExtension(file)+"-";
                    var stem=Path.GetFileNameWithoutExtension(name);
                    if(!stem.StartsWith(prefix,StringComparison.Ordinal)||
                        !int.TryParse(stem[prefix.Length..],NumberStyles.None,CultureInfo.InvariantCulture,out var suffix)||suffix<2)
                        return false;
                }
                var path=ProjectPaths.Resolve(context.ProjectRoot,relative);
                if((File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)return false;
                var expected=new UTF8Encoding(false).GetBytes(args["content"]);
                using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(stream.Length!=expected.Length)return false;
                var actual=new byte[expected.Length];stream.ReadExactly(actual);
                return stream.ReadByte()==-1&&actual.AsSpan().SequenceEqual(expected);
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException)
            {return false;}
        }

        /// <summary>Ποτέ αντικατάσταση υπάρχοντος αρχείου.</summary>
        private static string Write(WorkflowContext context, Dictionary<string, string> args)
        {
            var file = SafeFileName(args["file"]);
            var folder = ProjectPaths.Resolve(context.ProjectRoot, ProjectPaths.OutputFolder);
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, file);
            for (int n = 2; File.Exists(path); n++)
                path = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(file)}-{n}{Path.GetExtension(file)}");
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            var bytes = new UTF8Encoding(false).GetBytes(args["content"]);
            stream.Write(bytes, 0, bytes.Length);
            return Path.GetRelativePath(context.ProjectRoot, path);
        }

        private static List<string> BackupFiles(WorkflowContext context,string value,CancellationToken ct)
        {
            var files=Lines(value);
            if(files.Count==0)throw new InvalidOperationException("Nothing to back up.");
            var distinct=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var file in files)
            {
                ct.ThrowIfCancellationRequested();
                var path=ResolveIndexedFile(context,file);
                if(!distinct.Add(path))throw new InvalidDataException("Duplicate backup source.");
                if(string.Equals(Path.GetRelativePath(context.ProjectRoot,path),"SHA256SUMS.txt",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Backup source conflicts with the generated manifest.");
            }
            return files;
        }

        private static string BackupHash(string path,CancellationToken ct)
        {
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer=new byte[65536];
            int read;
            while((read=stream.Read(buffer,0,buffer.Length))>0)
            {
                ct.ThrowIfCancellationRequested();
                hash.AppendData(buffer,0,read);
            }
            ct.ThrowIfCancellationRequested();
            return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        }

        // A saved receipt is not evidence that the copied files still match
        // their sources. Never replay a changed/missing backup or redo it silently.
        private static bool BackupOutputMatches(WorkflowContext context,Dictionary<string,string> args,string receipt,CancellationToken ct)
        {
            try
            {
                var files=BackupFiles(context,args["files"],ct);
                var prefix=$"{files.Count} files -> ";
                if(!receipt.StartsWith(prefix,StringComparison.Ordinal))return false;
                var relative=receipt[prefix.Length..];
                if(Path.GetDirectoryName(relative)!=ProjectPaths.OutputFolder||
                    !Regex.IsMatch(Path.GetFileName(relative),@"\Abackup-\d{8}-\d{6}-\d{3}(?:-[a-f0-9]{32})?\z"))return false;
                var target=ProjectPaths.Resolve(context.ProjectRoot,relative);
                if(!Directory.Exists(target))return false;
                var expected=new StringBuilder();
                foreach(var file in files)
                {
                    ct.ThrowIfCancellationRequested();
                    var source=ResolveIndexedFile(context,file);
                    var destination=ProjectPaths.Resolve(target,file);
                    if((File.GetAttributes(destination)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)return false;
                    var hash=BackupHash(source,ct);
                    if(hash!=BackupHash(destination,ct))return false;
                    expected.Append(hash).Append("  ").Append(file).Append('\n');
                }
                var manifest=ProjectPaths.Resolve(target,"SHA256SUMS.txt");
                var bytes=Encoding.UTF8.GetBytes(expected.ToString());
                using var stream=new FileStream(manifest,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(stream.Length!=bytes.Length)return false;
                var actual=new byte[bytes.Length];stream.ReadExactly(actual);
                return stream.ReadByte()==-1&&actual.AsSpan().SequenceEqual(bytes);
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException)
            {return false;}
        }

        private static string Backup(WorkflowContext context, Dictionary<string, string> args, CancellationToken ct)
        {
            var files=BackupFiles(context,args["files"],ct);
            var suffix=Guid.NewGuid().ToString("N");
            var target=ProjectPaths.Resolve(context.ProjectRoot,Path.Combine(ProjectPaths.OutputFolder,$"backup-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{suffix}"));
            // An interrupted copy is never presented as a completed backup.
            // Retain a distinctly named staging directory on interruption for
            // inspection; do not recursively delete user-accessible paths.
            var stage=ProjectPaths.Resolve(context.ProjectRoot,Path.Combine(ProjectPaths.OutputFolder,$".backup-incomplete-{suffix}"));
            Directory.CreateDirectory(stage);
            var manifest=new StringBuilder();
            foreach(var relative in files)
            {
                ct.ThrowIfCancellationRequested();
                var source=ResolveIndexedFile(context,relative);
                var destination=ProjectPaths.Resolve(stage,relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                {
                    var buffer=new byte[65536];
                    int read;
                    while((read=input.Read(buffer,0,buffer.Length))>0)
                    {
                        ct.ThrowIfCancellationRequested();
                        output.Write(buffer,0,read);
                        hash.AppendData(buffer,0,read);
                    }
                    output.Flush(flushToDisk:true);
                    manifest.Append(Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()).Append("  ").Append(relative).Append('\n');
                }
            }
            ct.ThrowIfCancellationRequested();
            using(var output=new FileStream(ProjectPaths.Resolve(stage,"SHA256SUMS.txt"),FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                var bytes=new UTF8Encoding(false).GetBytes(manifest.ToString());
                output.Write(bytes,0,bytes.Length);
                output.Flush(flushToDisk:true);
            }
            ct.ThrowIfCancellationRequested();
            Directory.Move(stage,target);
            return $"{files.Count} files -> {Path.GetRelativePath(context.ProjectRoot,target)}";
        }

        private static string ReadProject(WorkflowContext context, string relative)
        {
            var path = ResolveIndexedFile(context, relative);
            if (new FileInfo(path).Length > Retrieval.MaxFileBytes) throw new InvalidOperationException("File too large: " + relative);
            return File.ReadAllText(path);
        }

        private static IEnumerable<string> Matching(WorkflowContext context, string extensions)
        {
            var wanted = extensions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(e => "." + e.TrimStart('.', '*')).ToList();
            return context.ProjectFiles
                .Where(f => !f.StartsWith(ProjectPaths.OutputFolder, StringComparison.OrdinalIgnoreCase))
                .Where(f => extensions.Trim() == "*" || wanted.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
        }

        private static string Local(WorkflowContext context, StepKind kind, Dictionary<string, string> args, CancellationToken ct)
        {
            switch (kind)
            {
                case StepKind.Search:
                    var hits = Retrieval.Search(context.ProjectRoot, Matching(context, "*"), args["query"], 8, ct);
                    if (hits.Count == 0) throw new InvalidOperationException("No matching passages.");
                    return string.Join("\n\n", hits.Select(h => $"[{h.Citation.Label}]\n{h.Citation.Quote}"));
                case StepKind.Read:
                    return ReadProject(context, args["file"]);
                case StepKind.Inventory:
                    var list = Matching(context, args["extensions"]).ToList();
                    if (list.Count == 0) throw new InvalidOperationException("No matching files.");
                    if (args.GetValueOrDefault("details") != "yes") return string.Join("\n", list);
                    return "path,bytes,modified_utc\n" + string.Join("\n", list.Select(f =>
                    {
                        var info = new FileInfo(ProjectPaths.Resolve(context.ProjectRoot, f));
                        return $"{Csv(f)},{(info.Exists ? info.Length : 0)},{(info.Exists ? info.LastWriteTimeUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "missing")}";
                    }));
                case StepKind.Filter:
                    var term = string.Join(" ", Retrieval.Terms(args["contains"]));
                    var matched = Lines(args["source"]).Where(l => string.Join(" ", Retrieval.Terms(l)).Contains(term, StringComparison.Ordinal)).ToList();
                    if (matched.Count == 0) throw new InvalidOperationException("No matching lines.");
                    return string.Join("\n", matched);
                case StepKind.Unique:
                    return string.Join("\n", Lines(args["source"]).Distinct(StringComparer.Ordinal));
                case StepKind.Sort:
                    return string.Join("\n", Lines(args["source"]).OrderBy(l => l, StringComparer.CurrentCultureIgnoreCase));
                case StepKind.Compare:
                    var left = Lines(args["left"]);
                    var right = Lines(args["right"]);
                    var onlyLeft = left.Except(right).ToList();
                    var onlyRight = right.Except(left).ToList();
                    return $"Only in first ({onlyLeft.Count}):\n{string.Join("\n", onlyLeft)}\nOnly in second ({onlyRight.Count}):\n{string.Join("\n", onlyRight)}";
                case StepKind.Sum:
                    return Sum(args["source"], args["column"]);
                case StepKind.Checklist:
                    return string.Join("\n", Lines(args["source"]).Select(l => "- [ ] " + l.TrimStart('-', '*', ' ', '\t')));
                case StepKind.Calendar:
                    return Calendar(args["source"]);
                case StepKind.Compose:
                    return args["text"];
                default:
                    throw new InvalidOperationException("Unsupported step.");
            }
        }

        private static string Csv(string value) => value.IndexOfAny(new[] { ',', '"', '\n' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";

        private static List<string> CsvCells(string line, char separator)
        {
            var cells = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted && c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = !quoted;
                else if (c == separator && !quoted) { cells.Add(cell.ToString().Trim()); cell.Clear(); }
                else cell.Append(c);
            }
            cells.Add(cell.ToString().Trim());
            return cells;
        }

        /// <summary>Άθροισμα στήλης CSV. Με ";" (ελληνικό/ευρωπαϊκό Excel) το "," είναι υποδιαστολή.</summary>
        private static string Sum(string source, string column)
        {
            var lines = Lines(source);
            if (lines.Count < 2) throw new InvalidDataException("CSV needs a header and rows.");
            char separator = lines[0].Contains(';') ? ';' : ',';
            var index = CsvCells(lines[0], separator).FindIndex(h => string.Equals(h, column.Trim(), StringComparison.CurrentCultureIgnoreCase));
            if (index < 0) throw new InvalidDataException("Column not found: " + column);
            decimal total = 0;
            int rows = 0, skipped = 0;
            foreach (var line in lines.Skip(1))
            {
                var cells = CsvCells(line, separator);
                var text = index < cells.Count ? cells[index].Replace("€", "").Trim() : "";
                if (separator == ';') text = text.Replace(".", "").Replace(',', '.');
                if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)) { total += value; rows++; }
                else skipped++;
            }
            return $"column={column.Trim()}\nrows={rows}\nskipped={skipped}\ntotal={total.ToString(CultureInfo.InvariantCulture)}";
        }

        /// <summary>Γραμμές "ΕΕΕΕ-ΜΜ-ΗΗ κείμενο" σε αρχείο ημερολογίου ICS.</summary>
        private static string Calendar(string source)
        {
            var events = new List<(DateTime Date, string Text)>();
            foreach (var line in Lines(source))
            {
                var match = Regex.Match(line, @"(\d{4}-\d{2}-\d{2})\s*(.*)");
                if (match.Success && DateTime.TryParseExact(match.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    events.Add((date, match.Groups[2].Value.Trim(' ', '-', ':')));
            }
            if (events.Count == 0) throw new InvalidDataException("No lines with a yyyy-mm-dd date.");
            var sb = new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//GS App Labs//Kombos//EN\r\n");
            foreach (var (date, text) in events.OrderBy(e => e.Date))
            {
                var summary = text.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,");
                var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(date.ToString("yyyyMMdd") + summary)))[..24];
                sb.Append($"BEGIN:VEVENT\r\nUID:{id}@kombos\r\nDTSTAMP:{date:yyyyMMdd}T000000Z\r\nDTSTART;VALUE=DATE:{date:yyyyMMdd}\r\nSUMMARY:{summary}\r\nEND:VEVENT\r\n");
            }
            return sb.Append("END:VCALENDAR\r\n").ToString();
        }
    }
}
