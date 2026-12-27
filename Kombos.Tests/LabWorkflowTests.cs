using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using Kombos.Services.Lab;

using Xunit;

namespace Kombos.Tests
{
    public class LabWorkflowTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "kombos-lab-" + Guid.NewGuid().ToString("N"));
        private readonly List<string> _files;

        public LabWorkflowTests()
        {
            Directory.CreateDirectory(_root);
            var fixtures = new Dictionary<string, string>
            {
                ["notes.md"] = "TODO renew license terms\nDone already\nTODO send invoice",
                ["a.csv"] = "x\ny", ["b.csv"] = "y\nz",
                ["a.txt"] = "beta\nalpha", ["b.txt"] = "alpha\ngamma",
                ["invoices.csv"] = "id;amount\n1;1.200,50\n2;10,00\n3;n/a",
                ["sales.csv"] = "id,amount\n1,5.5\n2,4.5",
                ["plan.md"] = "2027-02-01 Submit report\n2027-01-15 Call, confirm; bring file",
                ["app.txt"] = "error disk\nok\nerror disk",
                ["letter.txt"] = "Καλημέρα", ["program.cs"] = "class P {}", ["minutes.md"] = "Anna sends the file",
            };
            foreach (var (name, text) in fixtures) File.WriteAllText(Path.Combine(_root, name), text);
            _files = fixtures.Keys.ToList();
        }

        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        private WorkflowContext Context(bool approve = true, int maxCalls = 3, Func<string, string>? reply = null, List<string>? prompts = null, List<string>? writes = null) => new()
        {
            ProjectRoot = _root, ProjectFiles = _files, MaxProviderCalls = maxCalls,
            ApproveWrite = plan => { writes?.Add(plan); return approve; },
            Ask = (task, prompt, _) => { prompts?.Add(prompt); return Task.FromResult(reply?.Invoke(prompt) ?? "- reply line"); },
        };

        private static WorkflowTemplate Template(string id) => WorkflowTemplates.All.Single(t => t.Id == id);

        private static WorkflowRun Example(WorkflowTemplate template) => new() { Inputs = template.Inputs.ToDictionary(i => i.Key, i => i.Example) };

        [Fact]
        public void FifteenDistinctTemplatesAreValidGraphs()
        {
            Assert.Equal(15, WorkflowTemplates.All.Count);
            Assert.Equal(15, WorkflowTemplates.All.Select(t => t.Id).Distinct().Count());
            foreach (var template in WorkflowTemplates.All) Assert.Equal(template.Steps.Count, WorkflowEngine.Order(template).Count);
        }

        [Fact]
        public async Task EveryTemplateRunsItsExampleAndDryRunNeitherCallsNorWrites()
        {
            foreach (var template in WorkflowTemplates.All)
            {
                var prompts = new List<string>();
                var writes = new List<string>();
                var dry = await WorkflowEngine.RunAsync(template, Example(template), Context(prompts: prompts, writes: writes), dryRun: true);
                Assert.True(dry.All(r => r.Status is "ok" or "planned"), template.Id + ": " + string.Join(" | ", dry.Select(r => r.Id + "=" + r.Status + " " + r.Output)));
                Assert.Empty(prompts);
                Assert.Empty(writes);
            }
            Assert.False(Directory.Exists(Path.Combine(_root, ProjectPaths.OutputFolder)));

            foreach (var template in WorkflowTemplates.All)
            {
                var real = await WorkflowEngine.RunAsync(template, Example(template), Context(), dryRun: false);
                Assert.True(real.All(r => r.Status == "ok"), template.Id + ": " + string.Join(" | ", real.Select(r => r.Id + "=" + r.Status + " " + r.Output)));
            }
            string Output(string name) => File.ReadAllText(Path.Combine(_root, ProjectPaths.OutputFolder, name));
            Assert.Contains("total=1210.50", Output("total.txt"));
            Assert.Contains("skipped=1", Output("total.txt"));
            Assert.Equal("alpha\nbeta\ngamma", Output("merged.txt"));
            Assert.Equal("error disk", Output("errors.txt"));
            var calendar = Output("calendar.ics");
            Assert.True(calendar.IndexOf("20270115", StringComparison.Ordinal) < calendar.IndexOf("20270201", StringComparison.Ordinal));
            Assert.Contains(@"SUMMARY:Call\, confirm\; bring file", calendar);
            Assert.Contains("- [ ] TODO send invoice", Output("checklist.md"));
            Assert.Single(Directory.GetDirectories(Path.Combine(_root, ProjectPaths.OutputFolder), "backup-*"));
        }

        private sealed class InlineProgress : IProgress<StepReport>
        {
            public List<StepReport> Reports { get; } = new();
            public void Report(StepReport value) => Reports.Add(value);
        }

        [Fact]
        public async Task PreviewReportsEveryStepWithoutChangingSavedRun()
        {
            var template = Template("summarize-note");
            var run = Example(template);
            var progress = new InlineProgress();
            var context = new WorkflowContext { ProjectRoot = _root, ProjectFiles = _files,
                MaxProviderCalls = 3, Progress = progress,
                Ask = (_, _, _) => throw new InvalidOperationException("Preview must not call a provider"),
                ApproveWrite = _ => throw new InvalidOperationException("Preview must not request writes"),
                Checkpoint = _ => throw new InvalidOperationException("Preview must not persist") };
            var reports = await WorkflowEngine.RunAsync(template, run, context, dryRun: true);
            Assert.Equal(reports, progress.Reports);
            Assert.Equal(template.Steps.Count, reports.Count);
            Assert.Empty(run.Done);
            Assert.Empty(run.TemplateId);
            Assert.Equal(0, run.Version);
            Assert.Equal(0, run.ProviderCalls);
        }

        [Fact]
        public async Task CancellationDuringWriteApprovalNeverCreatesOutput()
        {
            var template = Template("merge-unique");
            using var cancel = new System.Threading.CancellationTokenSource();
            var context = new WorkflowContext { ProjectRoot = _root, ProjectFiles = _files,
                ApproveWrite = _ => { cancel.Cancel(); return true; } };
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                WorkflowEngine.RunAsync(template, Example(template), context, dryRun: false, cancel.Token));
            Assert.False(Directory.Exists(Path.Combine(_root, ProjectPaths.OutputFolder)));
        }

        [Fact]
        public async Task ProjectFileInputsFailBeforeAnyProviderApprovalOrCheckpoint()
        {
            var template=Template("summarize-note");
            File.WriteAllText(Path.Combine(_root,"not-indexed.txt"),"private fixture");
            var run=Example(template);run.Inputs["file"]="not-indexed.txt";
            int calls=0,writes=0,checkpoints=0;
            var context=new WorkflowContext{ProjectRoot=_root,ProjectFiles=_files,
                Ask=(_,_,_)=>{calls++;return Task.FromResult("unexpected");},
                ApproveWrite=_=>{writes++;return true;},Checkpoint=_=>checkpoints++};
            await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>WorkflowEngine.RunAsync(template,run,context,false));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>WorkflowEngine.RunAsync(template,run,context,true));
            Assert.Equal((0,0,0),(calls,writes,checkpoints));
            Assert.Empty(run.Done);Assert.Empty(run.TemplateId);
            run.Inputs["file"]="notes.md";
            Assert.All(await WorkflowEngine.RunAsync(template,run,context,true),r=>Assert.True(r.Status is "ok" or "planned"));
        }

        [Fact]
        public async Task DynamicReadCannotBypassProjectIndex()
        {
            File.WriteAllText(Path.Combine(_root,"private.txt"),"not admitted");
            var template=new WorkflowTemplate("scope",1,"Scope","Fixture","general",
                Array.Empty<WorkflowInput>(),new[]{
                    new WorkflowStep("read",StepKind.Read,Array.Empty<string>(),new(){{"file","private.txt"}}),
                    new WorkflowStep("ask",StepKind.Ask,new[]{"read"},new(){{"prompt","{{step.read}}"}})});
            var prompts=new List<string>();
            var reports=await WorkflowEngine.RunAsync(template,new WorkflowRun(),Context(prompts:prompts),false);
            Assert.Equal(new[]{"failed","blocked"},reports.Select(r=>r.Status));
            Assert.Empty(prompts);
        }

        [Fact]
        public async Task OversizedOutputCannotBecomePartialFileOrProviderInput()
        {
            File.WriteAllText(Path.Combine(_root,"notes.md"),new string('x',WorkflowEngine.MaxOutputChars+1));
            var template=Template("summarize-note");
            var prompts=new List<string>();var writes=new List<string>();
            var run=Example(template);
            var reports=await WorkflowEngine.RunAsync(template,run,Context(prompts:prompts,writes:writes),false);
            Assert.Equal(new[]{"failed","blocked","blocked"},reports.Select(r=>r.Status));
            Assert.Empty(prompts);Assert.Empty(writes);Assert.Empty(run.Done);
            Assert.False(Directory.Exists(Path.Combine(_root,ProjectPaths.OutputFolder)));
        }

        [Fact]
        public async Task BackupValidatesWholeFileListBeforeApprovalOrCopy()
        {
            File.WriteAllText(Path.Combine(_root,"excluded.txt"),"private");
            var template=new WorkflowTemplate("scope",1,"Scope","Fixture","general",
                Array.Empty<WorkflowInput>(),new[]{
                    new WorkflowStep("backup",StepKind.Backup,Array.Empty<string>(),new(){{"files","notes.md\nexcluded.txt"}})});
            var writes=new List<string>();
            foreach(bool dry in new[]{true,false})
            {
                var report=Assert.Single(await WorkflowEngine.RunAsync(template,new WorkflowRun(),Context(writes:writes),dry));
                Assert.Equal("failed",report.Status);
            }
            Assert.Empty(writes);
            Assert.False(Directory.Exists(Path.Combine(_root,ProjectPaths.OutputFolder)));
        }

        [Fact]
        public async Task DynamicInventoryCsvCannotBeUsedAsBackupList()
        {
            var template=new WorkflowTemplate("scope",1,"Scope","Fixture","general",
                new[]{new WorkflowInput("mode","Mode",InputType.Text,"yes")},new[]{
                    new WorkflowStep("inventory",StepKind.Inventory,Array.Empty<string>(),new(){{"extensions","md"},{"details","{{input.mode}}"}}),
                    new WorkflowStep("backup",StepKind.Backup,new[]{"inventory"},new(){{"files","{{step.inventory}}"}})});
            var writes=new List<string>();
            var reports=await WorkflowEngine.RunAsync(template,Example(template),Context(writes:writes),false);
            Assert.Equal(new[]{"ok","failed"},reports.Select(r=>r.Status));
            Assert.Empty(writes);
        }

        [Fact]
        public async Task WritesNeedApprovalAndNeverOverwrite()
        {
            var template = Template("merge-unique");
            var denied = await WorkflowEngine.RunAsync(template, Example(template), Context(approve: false), dryRun: false);
            Assert.Equal("not approved", denied.Last().Status);
            Assert.False(Directory.Exists(Path.Combine(_root, ProjectPaths.OutputFolder)));

            await WorkflowEngine.RunAsync(template, Example(template), Context(), dryRun: false);
            var second = await WorkflowEngine.RunAsync(template, Example(template), Context(), dryRun: false);
            Assert.EndsWith("merged-2.txt", second.Last().Output);
        }

        [Theory]
        [InlineData(true,0)]
        [InlineData(false,1)]
        public async Task CheckpointFailureStopsIndependentProviderSteps(bool beforeCall,int expectedCalls)
        {
            var template=new WorkflowTemplate("fixture",1,"Fixture","Synthetic","general",
                Array.Empty<WorkflowInput>(),new[]{
                    new WorkflowStep("one",StepKind.Ask,Array.Empty<string>(),new(){{"prompt","first"}}),
                    new WorkflowStep("two",StepKind.Ask,Array.Empty<string>(),new(){{"prompt","second"}})});
            var run=new WorkflowRun();
            int calls=0;
            var context=new WorkflowContext{ProjectRoot=_root,ProjectFiles=_files,MaxProviderCalls=2,
                Ask=(_,_,_)=>{calls++;return Task.FromResult("reply");},
                Checkpoint=_=>{if(beforeCall||calls>0)throw new IOException("fixture storage failure");}};
            await Assert.ThrowsAsync<WorkflowCheckpointException>(()=>WorkflowEngine.RunAsync(template,run,context,false));
            Assert.Equal(expectedCalls,calls);
            Assert.Equal(1,run.ProviderCalls);
        }

        [Fact]
        public async Task CancelledProviderReplyCannotAdvanceWorkflow()
        {
            var template=Template("summarize-note");
            using var cancel=new System.Threading.CancellationTokenSource();
            var run=Example(template);
            var context=new WorkflowContext{ProjectRoot=_root,ProjectFiles=_files,
                Ask=(_,_,_)=>{cancel.Cancel();return Task.FromResult("late reply");}};
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>WorkflowEngine.RunAsync(template,run,context,false,cancel.Token));
            Assert.Equal(1,run.ProviderCalls);
            Assert.DoesNotContain(run.Done.Values,v=>v.Output=="late reply");
        }

        [Fact]
        public async Task ResumeReusesCheckpointsWithoutPayingAgain()
        {
            var template = Template("summarize-note");
            var run = Example(template);
            var prompts = new List<string>();
            await WorkflowEngine.RunAsync(template, run, Context(approve: false, prompts: prompts), dryRun: false);
            var resumed = await WorkflowEngine.RunAsync(template, run, Context(prompts: prompts), dryRun: false);

            Assert.Single(prompts);
            Assert.Equal(new[] { "ok", "checkpoint", "ok" }, resumed.Select(r => r.Status));
            Assert.Equal(1, run.ProviderCalls);

            // Αλλαγμένο αρχείο: το παλιό αποτέλεσμα δεν ξαναχρησιμοποιείται.
            File.WriteAllText(Path.Combine(_root, "notes.md"), "new content");
            var again = await WorkflowEngine.RunAsync(template, run, Context(prompts: prompts), dryRun: false);
            Assert.Equal(2, prompts.Count);
            Assert.Contains("new content", prompts[1]);
            Assert.Equal(new[] { "ok", "ok", "checkpoint" }, again.Select(r => r.Status));   // ίδια απάντηση: καμία δεύτερη εγγραφή
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task ResumeRejectsMissingOrChangedWriteWithoutRepeatingSideEffect(bool delete)
        {
            var template=Template("summarize-note");var run=Example(template);
            var first=await WorkflowEngine.RunAsync(template,run,Context(),false);
            Assert.All(first,r=>Assert.Equal("ok",r.Status));
            var path=Path.Combine(_root,Assert.Single(first,r=>r.Kind==StepKind.Write).Output);
            if(delete)File.Delete(path);else File.WriteAllText(path,"user change");
            var writes=new List<string>();
            var resumed=await WorkflowEngine.RunAsync(template,run,Context(writes:writes),false);
            Assert.Equal("failed",Assert.Single(resumed,r=>r.Kind==StepKind.Write).Status);
            Assert.Empty(writes);Assert.Equal(1,run.ProviderCalls);
            if(delete)Assert.False(File.Exists(path));else Assert.Equal("user change",File.ReadAllText(path));
        }

        [Theory]
        [InlineData("none")]
        [InlineData("copy")]
        [InlineData("source")]
        [InlineData("manifest")]
        [InlineData("missing")]
        public async Task BackupResumeReusesOnlyVerifiedCompleteBackup(string change)
        {
            var template=Template("safe-backup");
            var run=Example(template);
            var first=await WorkflowEngine.RunAsync(template,run,Context(),false);
            var receipt=first.Last().Output;
            Assert.Equal("ok",first.Last().Status);
            var target=Assert.Single(Directory.GetDirectories(Path.Combine(_root,ProjectPaths.OutputFolder),"backup-*"));
            Assert.Contains("notes.md",File.ReadAllText(Path.Combine(target,"SHA256SUMS.txt")));
            if(change=="copy")File.WriteAllText(Path.Combine(target,"notes.md"),"changed copy");
            if(change=="source")File.WriteAllText(Path.Combine(_root,"notes.md"),"changed source");
            if(change=="manifest")File.WriteAllText(Path.Combine(target,"SHA256SUMS.txt"),"changed manifest");
            if(change=="missing")File.Delete(Path.Combine(target,"notes.md"));
            var approvals=new List<string>();
            var resumed=await WorkflowEngine.RunAsync(template,run,Context(writes:approvals),false);
            Assert.Equal(change=="none"?"checkpoint":"failed",resumed.Last().Status);
            if(change=="none")Assert.Equal(receipt,resumed.Last().Output);
            Assert.Empty(approvals);
            Assert.Single(Directory.GetDirectories(Path.Combine(_root,ProjectPaths.OutputFolder),"backup-*"));
        }

        [Fact]
        public async Task LongProviderPromptIsNotSilentlyTruncatedOrCharged()
        {
            File.WriteAllText(Path.Combine(_root,"notes.md"),new string('x',WorkflowEngine.MaxPromptChars+1));
            var template=Template("summarize-note");
            var prompts=new List<string>();
            var run=Example(template);
            var reports=await WorkflowEngine.RunAsync(template,run,Context(prompts:prompts),false);
            Assert.Equal(new[]{"ok","failed","blocked"},reports.Select(r=>r.Status));
            Assert.Empty(prompts);Assert.Equal(0,run.ProviderCalls);
        }

        [Fact]
        public void ResumeRequiresExactDefinitionProjectInputsAndProviderScope()
        {
            var template=Template("summarize-note");
            var values=Example(template).Inputs;
            var scope=WorkflowResume.Scope(template,values,_root,"local","fixture-a");
            var saved=new WorkflowRun{TemplateId=template.Id,Version=template.Version,Inputs=scope,ProviderCalls=2};
            Assert.Same(saved,WorkflowResume.Admit(saved,template,WorkflowResume.Scope(template,values,_root,"local","fixture-a")));
            Assert.Throws<InvalidDataException>(()=>WorkflowResume.Admit(saved,template,WorkflowResume.Scope(template,values,_root,"local","fixture-b")));
            Assert.Throws<InvalidDataException>(()=>WorkflowResume.Admit(saved,template,WorkflowResume.Scope(template,values,_root,"remote",null)));
            Assert.Throws<InvalidDataException>(()=>WorkflowResume.Admit(saved,template,WorkflowResume.Scope(template,values,_root+"-other","local","fixture-a")));
            var edited=template with {Title="Changed"};
            Assert.Throws<InvalidDataException>(()=>WorkflowResume.Admit(saved,edited,WorkflowResume.Scope(edited,values,_root,"local","fixture-a")));
            var changed=values.ToDictionary(p=>p.Key,p=>p.Value+" changed");
            Assert.Throws<InvalidDataException>(()=>WorkflowResume.Admit(saved,template,WorkflowResume.Scope(template,changed,_root,"local","fixture-a")));
            Assert.Equal(2,saved.ProviderCalls);
        }

        [Fact]
        public void EditedTemplatesAreValidatedAndKeptAsVersions()
        {
            var store = new WorkflowStore(Path.Combine(_root, "templates"));
            var json = WorkflowStore.ToJson(Template("todo-checklist"));
            var first = store.Save(json);
            var second = store.Save(json.Replace("checklist.md", "open.md"));

            Assert.Equal(("todo-checklist-custom", 1), (first.Id, first.Version));
            Assert.Equal(2, second.Version);
            Assert.Equal(new[] { 2, 1 }, store.Load().Select(t => t.Version));
            Assert.Equal(new[] { "kombos-output/open.md" }, WorkflowStore.Permissions(second).Writes);
            Assert.Throws<InvalidDataException>(() => store.Save("{ not json"));
            Assert.Throws<InvalidDataException>(() => store.Save(json.Replace("\"Read\"", "\"Shell\"")));
            Assert.Throws<InvalidDataException>(() => store.Save("{\"Id\":\"x\",\"Title\":\"x\",\"Description\":\"\",\"Task\":\"general\",\"Inputs\":[],\"Steps\":[{\"Id\":\"a\",\"Kind\":\"Read\",\"After\":[],\"Args\":{}}]}"));
            Assert.Equal(2, store.Load().Count);
        }

        [Fact]
        public async Task CallCapStopsBeforeTheProviderAndBlocksDependents()
        {
            var template = Template("summarize-note");
            var prompts = new List<string>();
            var reports = await WorkflowEngine.RunAsync(template, Example(template), Context(maxCalls: 0, prompts: prompts), dryRun: false);

            Assert.Empty(prompts);
            Assert.Equal(new[] { "ok", "failed", "blocked" }, reports.Select(r => r.Status));
        }

        [Fact]
        public async Task InputsCannotEscapeTheProjectOrPlantPlaceholders()
        {
            var sibling = _root + "-secret";
            Directory.CreateDirectory(sibling);
            File.WriteAllText(Path.Combine(sibling, "s.txt"), "secret");
            try
            {
                var escape = "..\\" + Path.GetFileName(sibling) + "\\s.txt";
                Assert.Throws<UnauthorizedAccessException>(() => ProjectPaths.Resolve(_root, escape));
                var template = Template("summarize-note");
                var prompts = new List<string>();
                var run=new WorkflowRun { Inputs = new() { ["file"] = escape } };
                await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>WorkflowEngine.RunAsync(template,run,Context(prompts:prompts),dryRun:false));
                Assert.Empty(run.Done);
                Assert.Equal(0,run.ProviderCalls);
                Assert.Empty(prompts);
            }
            finally { Directory.Delete(sibling, true); }

            // Κείμενο αρχείου που μοιάζει με placeholder μένει απλό κείμενο.
            File.WriteAllText(Path.Combine(_root, "a.txt"), "{{input.first}}");
            var merge = Template("merge-unique");
            var merged = await WorkflowEngine.RunAsync(merge, Example(merge), Context(), dryRun: false);
            Assert.Contains("{{input.first}}", merged.Single(r => r.Id == "sorted").Output);
        }

        [Fact]
        public void CyclesAndUndeclaredReferencesAreRejected()
        {
            WorkflowStep Step(string id, string[] after, string text) => new(id, StepKind.Compose, after, new() { ["text"] = text });
            WorkflowTemplate Make(params WorkflowStep[] steps) => new("t", 1, "t", "t", "general", Array.Empty<WorkflowInput>(), steps);
            Assert.Throws<InvalidDataException>(() => WorkflowEngine.Order(Make(Step("a", new[] { "b" }, ""), Step("b", new[] { "a" }, ""))));
            Assert.Throws<InvalidDataException>(() => WorkflowEngine.Order(Make(Step("a", Array.Empty<string>(), "{{step.b}}"), Step("b", Array.Empty<string>(), ""))));
        }

        [Fact]
        public void SearchCitesPassagesIgnoresAccentsAndDetectsChanges()
        {
            var lines = Enumerable.Range(1, 60).Select(i => i == 42 ? "Η άδεια χρήσης λήγει στο τέλος του έτους" : "γραμμή " + i).ToList();
            var path = Path.Combine(_root, "contract.txt");
            File.WriteAllLines(path, lines);

            var hit = Retrieval.Search(_root, new[] { "contract.txt", "app.txt" }, "ΑΔΕΙΑ ΧΡΗΣΗΣ").Single();
            Assert.Equal("contract.txt", hit.Citation.File);
            Assert.InRange(42, hit.Citation.StartLine, hit.Citation.EndLine);
            Assert.Equal(CitationState.Verified, Retrieval.Verify(_root, hit.Citation));

            File.WriteAllLines(path, new[] { "νέα πρώτη γραμμή" }.Concat(lines));
            Assert.Equal(CitationState.Moved, Retrieval.Verify(_root, hit.Citation));
            lines[41] = "άλλαξε";
            File.WriteAllLines(path, lines);
            Assert.Equal(CitationState.Changed, Retrieval.Verify(_root, hit.Citation));
            File.Delete(path);
            Assert.Equal(CitationState.Missing, Retrieval.Verify(_root, hit.Citation));
        }

        [Fact]
        public void SharedIndexedAdmissionAndSearchExcludeGeneratedOutputWithoutRejectingSimilarNames()
        {
            var output=Path.Combine(_root,ProjectPaths.OutputFolder);
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output,"generated.md"),"license generated");
            File.WriteAllText(Path.Combine(_root,"unindexed.md"),"license unindexed");
            File.WriteAllText(Path.Combine(_root,"kombos-output-notes.md"),"license original");
            var files=new[]{"notes.md","kombos-output-notes.md",ProjectPaths.OutputFolder+"/generated.md"};
            Assert.Equal(Path.Combine(_root,"notes.md"),ProjectPaths.ResolveIndexedFile(_root,files,"notes.md"));
            Assert.Throws<UnauthorizedAccessException>(()=>ProjectPaths.ResolveIndexedFile(_root,files,"unindexed.md"));
            Assert.Throws<UnauthorizedAccessException>(()=>ProjectPaths.ResolveIndexedFile(_root,files,ProjectPaths.OutputFolder+"/generated.md"));
            Assert.Equal(Path.Combine(_root,"kombos-output-notes.md"),ProjectPaths.ResolveIndexedFile(_root,files,"kombos-output-notes.md"));
            var coverage=Retrieval.SearchWithCoverage(_root,files,"license");
            Assert.Equal(2,coverage.IndexedFiles);Assert.Equal(1,coverage.SkippedFiles);
            Assert.Contains(coverage.Hits,h=>h.Citation.File=="kombos-output-notes.md");
            Assert.DoesNotContain(coverage.Hits,h=>ProjectPaths.IsOutputPath(h.Citation.File));
        }

        [Fact]
        public void SearchCoverageReportsSkippedFilesAndDeduplicatesPaths()
        {
            var coverage = Retrieval.SearchWithCoverage(_root,
                new[] { "notes.md", "notes.md", "missing.txt", "../outside.txt" }, "license");
            Assert.Equal(3, coverage.ExaminedFiles);
            Assert.Equal(1, coverage.IndexedFiles);
            Assert.Equal(2, coverage.SkippedFiles);
            Assert.False(coverage.LimitReached);
            Assert.Single(coverage.Hits);
        }

        [Fact]
        public void SearchCoverageStopsBeforeAnOversizedCorpusAndKeepsRealCitations()
        {
            var files = new List<string>();
            // No single file exceeds the per-file limit, but the corpus exceeds its budget.
            for (int i = 0; i < 13; i++)
            {
                var name = $"large-{i}.txt";
                File.WriteAllText(Path.Combine(_root, name), "license\n" + new string('x', 1_000_000));
                files.Add(name);
            }
            var coverage = Retrieval.SearchWithCoverage(_root, files, "license");
            Assert.True(coverage.LimitReached);
            Assert.InRange(coverage.IndexedFiles, 1, files.Count - 1);
            Assert.NotEmpty(coverage.Hits);
            Assert.All(coverage.Hits, h => Assert.Equal(CitationState.Verified, Retrieval.Verify(_root, h.Citation)));
        }

        [Fact]
        public void SearchCancellationAndInvalidCitationBoundsAreHandled()
        {
            using var cancel = new System.Threading.CancellationTokenSource();
            cancel.Cancel();
            Assert.ThrowsAny<OperationCanceledException>(() => Retrieval.SearchWithCoverage(_root, _files, "license", ct: cancel.Token));
            var hit = Retrieval.Search(_root, new[] { "notes.md" }, "license").Single();
            Assert.Equal(CitationState.Changed, Retrieval.Verify(_root, hit.Citation with { EndLine = int.MaxValue }));
            Assert.Equal(CitationState.Changed, Retrieval.Verify(_root, hit.Citation with { StartLine = int.MinValue }));
        }

        [Fact]
        public void NotebookRemovesOnlySelectedEvidenceAndPreservesSourceFile()
        {
            var path = Path.Combine(_root, "notebook.json");
            var store = new EvidenceNotebook(path);
            var citation = Retrieval.Search(_root, new[] { "notes.md" }, "license").Single().Citation;
            var original = File.ReadAllBytes(Path.Combine(_root, "notes.md"));
            var first = store.Add(_root, "license", citation, "first");
            var second = store.Add(_root, "license", citation, "second");
            var snapshot=store.Load();
            store.Remove(first.Id);
            Assert.Contains("first",EvidenceNotebook.ExportMarkdown(snapshot));
            Assert.DoesNotContain("first",store.ExportMarkdown());
            var remaining = Assert.Single(new EvidenceNotebook(path).Load());
            Assert.Equal(second.Id, remaining.Id);
            Assert.Equal("second", remaining.Note);
            Assert.Equal(original, File.ReadAllBytes(Path.Combine(_root, "notes.md")));
            store.Remove("missing");
            Assert.Equal(second.Id, Assert.Single(store.Load()).Id);
        }

        [Fact]
        public void RelocationUpdatesOnlyUniqueExactRangeAndPreservesEvidence()
        {
            var source=Path.Combine(_root,"relocate.txt");
            var lines=new[]{"unique relocation needle","second line","third line"};
            File.WriteAllLines(source,lines);
            var store=new EvidenceNotebook(Path.Combine(_root,"relocate.json"));
            var citation=Retrieval.Search(_root,new[]{"relocate.txt"},"relocation").Single().Citation;
            var entry=store.Add(_root,"relocation",citation,"keep this note");
            Assert.Equal(CitationRelocationState.Unchanged,Retrieval.Locate(_root,citation).State);
            File.WriteAllLines(source,new[]{"new first line"}.Concat(lines));
            var original=File.ReadAllBytes(source);
            var match=Retrieval.Locate(_root,citation);
            Assert.Equal(CitationRelocationState.Unique,match.State);
            var target=Assert.IsType<Citation>(match.Target);
            Assert.Equal(2,target.StartLine);Assert.Equal(4,target.EndLine);
            Assert.False(store.TryRelocate(entry,target with{EndLine=5}));
            Assert.True(store.TryRelocate(entry,target));
            Assert.Equal(entry with{Citation=target},Assert.Single(store.Load()));
            Assert.Equal(CitationState.Verified,Retrieval.Verify(_root,target));
            Assert.Equal(original,File.ReadAllBytes(source));
            Assert.False(store.TryRelocate(entry,target));
        }

        [Fact]
        public void RelocationRefusesAmbiguousChangedMissingAndTamperedPassages()
        {
            var source=Path.Combine(_root,"ambiguous.txt");
            var lines=new[]{"needle unique","second line"};
            File.WriteAllLines(source,lines);
            var citation=Retrieval.Search(_root,new[]{"ambiguous.txt"},"needle").Single().Citation;
            File.WriteAllLines(source,new[]{"prefix"}.Concat(lines).Concat(new[]{"separator"}).Concat(lines));
            Assert.Equal(CitationRelocationState.Ambiguous,Retrieval.Locate(_root,citation).State);
            File.WriteAllLines(source,new[]{"prefix"}.Concat(lines));
            Assert.Equal(CitationRelocationState.Changed,Retrieval.Locate(_root,citation with{Quote="forged"}).State);
            var store=new EvidenceNotebook(Path.Combine(_root,"ambiguity.json"));
            var entry=store.Add(_root,"needle",citation,"note");
            var target=Retrieval.Locate(_root,citation).Target!;
            File.WriteAllText(source,"replaced");
            Assert.False(store.TryRelocate(entry,target));
            Assert.Equal(entry,Assert.Single(store.Load()));
            Assert.Equal(CitationRelocationState.Changed,Retrieval.Locate(_root,citation).State);
            File.Delete(source);
            Assert.Equal(CitationRelocationState.Missing,Retrieval.Locate(_root,citation).State);
            using var cancel=new System.Threading.CancellationTokenSource();cancel.Cancel();
            Assert.ThrowsAny<OperationCanceledException>(()=>Retrieval.Locate(_root,citation,cancel.Token));
        }

        [Fact]
        public void ProjectNotebookScopeExportsAndPurgesOnlySelectedProject()
        {
            var store=new EvidenceNotebook(Path.Combine(_root,"scope-notebook.json"));
            var citation=Retrieval.Search(_root,new[]{"notes.md"},"license").Single().Citation;
            var other=Path.Combine(_root,"other");Directory.CreateDirectory(other);
            File.Copy(Path.Combine(_root,"notes.md"),Path.Combine(other,"notes.md"));
            var first=store.Add(_root,"license",citation,"first scoped note");
            var second=store.Add(other,"license",citation,"other scoped note");
            var view=EvidenceNotebook.ForProject(store.Load(),_root);
            Assert.Equal(first,Assert.Single(view));
            var verified=EvidenceNotebook.VerifyEntries(view);
            Assert.Equal(CitationState.Verified,Assert.Single(verified).State);
            var export=EvidenceNotebook.ExportVerified(verified);
            Assert.Contains("first scoped note",export);Assert.DoesNotContain("other scoped note",export);
            Assert.Throws<InvalidOperationException>(()=>store.PurgeProject(_root,new[]{second.Id}));
            Assert.Equal(2,store.Load().Count);
            Assert.Equal(1,store.PurgeProject(_root,new[]{first.Id}));
            Assert.Equal(second,Assert.Single(store.Load()));
            Assert.True(File.Exists(Path.Combine(_root,"notes.md")));
        }

        [Fact]
        public void VerifyRejectsAlteredDisplayedQuoteEvenWithOriginalHash()
        {
            var citation=Retrieval.Search(_root,new[]{"notes.md"},"license").Single().Citation;
            Assert.Equal(CitationState.Changed,Retrieval.Verify(_root,citation with{Quote="forged"}));
        }

        [Fact]
        public void NotebookExportsAndPurges()
        {
            var store = new EvidenceNotebook(Path.Combine(_root, "notebook.json"));
            var hit = Retrieval.Search(_root, new[] { "notes.md" }, "license").Single();
            store.Add(_root, "license", hit.Citation, "check in January");

            var markdown = store.ExportMarkdown();
            Assert.Contains("notes.md:1-3 [Verified]", markdown);
            Assert.Contains("check in January", markdown);
            store.Purge();
            Assert.Empty(store.Load());
            Assert.False(File.Exists(Path.Combine(_root, "notebook.json")));
        }
    }
}
