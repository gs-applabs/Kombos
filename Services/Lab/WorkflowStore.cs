using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kombos.Services.Lab
{
    /// <summary>Πρότυπα του χρήστη ως κείμενο JSON. Κάθε αποθήκευση είναι νέα έκδοση· καμία δεν αντικαθίσταται.</summary>
    internal sealed class WorkflowStore
    {
        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        private static readonly Dictionary<StepKind, string[]> Required = new()
        {
            [StepKind.Search] = new[] { "query" }, [StepKind.Read] = new[] { "file" }, [StepKind.Inventory] = new[] { "extensions" },
            [StepKind.Filter] = new[] { "source", "contains" }, [StepKind.Unique] = new[] { "source" }, [StepKind.Sort] = new[] { "source" },
            [StepKind.Compare] = new[] { "left", "right" }, [StepKind.Sum] = new[] { "source", "column" }, [StepKind.Checklist] = new[] { "source" },
            [StepKind.Calendar] = new[] { "source" }, [StepKind.Compose] = new[] { "text" }, [StepKind.Ask] = new[] { "prompt" },
            [StepKind.Write] = new[] { "file", "content" }, [StepKind.Backup] = new[] { "files" },
        };

        // The graphical editor uses the same argument schema as JSON validation.
        internal static string[] ArgumentKeys(StepKind kind) =>
            kind == StepKind.Inventory ? Required[kind].Concat(new[] { "details" }).ToArray() : Required[kind].ToArray();

        private readonly string _folder;
        public WorkflowStore(string? folder = null) => _folder = folder ?? Path.Combine(AppPaths.Root, "workflows");

        public static string ToJson(WorkflowTemplate template) => JsonSerializer.Serialize(template, Options);

        /// <summary>Πλήρης έλεγχος κειμένου πριν γίνει πρότυπο· πετά InvalidDataException με τον λόγο.</summary>
        public static WorkflowTemplate Parse(string json)
        {
            WorkflowTemplate? t;
            try { t = JsonSerializer.Deserialize<WorkflowTemplate>(json, Options); }
            catch (JsonException ex) { throw new InvalidDataException("JSON: " + ex.Message); }
            void Need(bool ok, string what) { if (!ok) throw new InvalidDataException(what); }
            if (t is null || t.Id is null || !Regex.IsMatch(t.Id, @"\A[a-z0-9-]{1,40}\z")) throw new InvalidDataException("Id: a-z, 0-9, - (max 40)");
            static bool ValidKey(string? key) => key != null && Regex.IsMatch(key, @"\A[A-Za-z0-9_-]{1,80}\z");
            Need(!string.IsNullOrWhiteSpace(t!.Title) && t.Description != null, "Title/Description");
            Need(RoutingRules.Tasks.Contains(t.Task), "Task: " + string.Join(", ", RoutingRules.Tasks));
            if (t.Inputs is null || t.Inputs.Count > 10 || t.Inputs.Any(i => i is null || !ValidKey(i.Key) || !Enum.IsDefined(i.Type) || i.Label is null || i.Example is null)) throw new InvalidDataException("Inputs");
            Need(t.Inputs.Select(i => i.Key).Distinct().Count() == t.Inputs.Count, "Duplicate input key");
            Need(t.Steps != null && t.Steps.Count is > 0 and <= 30, "Steps: 1-30");
            foreach (var step in t.Steps!)
            {
                if (step is null || !ValidKey(step.Id) || step.After is null || step.After.Any(d => !ValidKey(d)) || step.Args is null || step.Args.Values.Any(v => v is null)) throw new InvalidDataException("Step");
                Need(Required.TryGetValue(step.Kind, out var keys) && keys.All(step.Args.ContainsKey), $"Step {step.Id}: missing argument");
            }
            WorkflowEngine.Order(t);
            return t;
        }

        /// <summary>Όλες οι αποθηκευμένες εκδόσεις, νεότερη πρώτα. Χαλασμένο αρχείο παραλείπεται, δεν σβήνεται.</summary>
        public List<WorkflowTemplate> Load()
        {
            var result = new List<WorkflowTemplate>();
            if (!Directory.Exists(_folder)) return result;
            foreach (var file in Directory.EnumerateFiles(_folder, "*.json"))
                try { result.Add(Parse(File.ReadAllText(file))); }
                catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) { }
            return result.OrderBy(t => t.Id, StringComparer.Ordinal).ThenByDescending(t => t.Version).ToList();
        }

        public WorkflowTemplate Save(string json)
        {
            var template = Parse(json);
            if (WorkflowTemplates.All.Any(b => b.Id == template.Id)) template = template with { Id = template.Id + "-custom" };
            var last = Load().Where(t => t.Id == template.Id).Select(t => t.Version).DefaultIfEmpty(0).Max();
            template = template with { Version = last + 1 };
            Directory.CreateDirectory(_folder);
            using var stream = new FileStream(Path.Combine(_folder, $"{template.Id}.v{template.Version}.json"), FileMode.CreateNew);
            using var writer = new StreamWriter(stream);
            writer.Write(ToJson(template));
            return template;
        }

        /// <summary>Το συμβόλαιο του προτύπου: τι διαβάζει, τι στέλνει και τι γράφει.</summary>
        public static (bool Reads, bool Sends, List<string> Writes) Permissions(WorkflowTemplate t) => (
            t.Steps.Any(s => s.Kind is StepKind.Read or StepKind.Search or StepKind.Inventory or StepKind.Backup),
            t.Steps.Any(s => s.Kind == StepKind.Ask),
            t.Steps.Where(s => s.Kind is StepKind.Write or StepKind.Backup)
                .Select(s => ProjectPaths.OutputFolder + "/" + (s.Kind == StepKind.Write ? s.Args["file"] : "backup-*")).ToList());
    }
}
