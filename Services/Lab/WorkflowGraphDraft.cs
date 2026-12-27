using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kombos.Services.Lab
{
    // One immutable draft transaction at a time; the existing parser and engine remain authoritative.
    internal static class WorkflowGraphDraft
    {
        private static WorkflowTemplate Validate(WorkflowTemplate candidate) =>
            WorkflowStore.Parse(WorkflowStore.ToJson(candidate));

        private static void CheckKey(string key)
        {
            if (!Regex.IsMatch(key, "^[A-Za-z0-9_-]{1,40}$"))
                throw new InvalidDataException("Identifier: A-Z, a-z, 0-9, _ or - (1-40).");
        }

        public static WorkflowTemplate SetStep(WorkflowTemplate template, WorkflowStep step)
        {
            CheckKey(step.Id);
            var steps = template.Steps.ToList();
            var index = steps.FindIndex(s => s.Id == step.Id);
            if (index < 0) steps.Add(step); else steps[index] = step;
            return Validate(template with { Steps = steps });
        }

        public static WorkflowTemplate AddStep(WorkflowTemplate template)
        {
            int number = 1;
            while (template.Steps.Any(s => s.Id == $"step-{number}")) number++;
            return SetStep(template, new WorkflowStep($"step-{number}", StepKind.Compose,
                Array.Empty<string>(), new Dictionary<string, string> { ["text"] = "" }));
        }

        public static WorkflowTemplate RemoveStep(WorkflowTemplate template, string id)
        {
            if (!template.Steps.Any(s => s.Id == id)) throw new InvalidDataException("Unknown step.");
            // The common validator rejects dangling dependencies or output references.
            return Validate(template with { Steps = template.Steps.Where(s => s.Id != id).ToArray() });
        }

        public static WorkflowTemplate SetInput(WorkflowTemplate template, WorkflowInput input)
        {
            CheckKey(input.Key);
            if (!Enum.IsDefined(input.Type) || string.IsNullOrWhiteSpace(input.Label))
                throw new InvalidDataException("A valid input type and label are required.");
            var list = template.Inputs.ToList();
            var index = list.FindIndex(i => i.Key == input.Key);
            if (index < 0) list.Add(input); else list[index] = input;
            return Validate(template with { Inputs = list });
        }

        public static WorkflowTemplate RemoveInput(WorkflowTemplate template, string key) =>
            Validate(template with { Inputs = template.Inputs.Where(i => i.Key != key).ToArray() });

        public static Dictionary<string, int> Layers(WorkflowTemplate template)
        {
            var layers = new Dictionary<string, int>();
            foreach (var step in WorkflowEngine.Order(template))
                layers[step.Id] = step.After.Length == 0 ? 0 : step.After.Max(id => layers[id]) + 1;
            return layers;
        }
    }
}
