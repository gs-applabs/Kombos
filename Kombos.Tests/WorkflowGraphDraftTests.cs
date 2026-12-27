using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kombos.Services.Lab;
using Xunit;

namespace Kombos.Tests
{
    public class WorkflowGraphDraftTests
    {
        private static WorkflowTemplate Example() => WorkflowTemplates.All.Single(t => t.Id == "compare-lists");

        [Fact]
        public void GraphLayersKeepIndependentInputsAndTrueDependencies()
        {
            var graph = WorkflowGraphDraft.Layers(Example());
            Assert.Equal(0, graph["a"]); Assert.Equal(0, graph["b"]);
            Assert.Equal(1, graph["diff"]); Assert.Equal(2, graph["save"]);
        }

        [Fact]
        public void EditRoundTripsThroughExistingValidatorWithoutMutatingOriginal()
        {
            var original = Example();
            var next = WorkflowGraphDraft.AddStep(original);
            var added = next.Steps.Last();
            next = WorkflowGraphDraft.SetStep(next, added with
            { After = new[] { "diff" }, Args = new() { ["text"] = "{{step.diff}}" } });
            Assert.Equal(4, original.Steps.Count);
            Assert.Equal(5, next.Steps.Count);
            Assert.Equal(2, WorkflowGraphDraft.Layers(next)[added.Id]);
            Assert.Equal(WorkflowStore.ToJson(next), WorkflowStore.ToJson(WorkflowStore.Parse(WorkflowStore.ToJson(next))));
        }

        [Fact]
        public void CycleAndDanglingLinksAreRejected()
        {
            var original = Example();
            var a = original.Steps.Single(s => s.Id == "a");
            Assert.Throws<InvalidDataException>(() => WorkflowGraphDraft.SetStep(original, a with { After = new[] { "diff" } }));
            Assert.Throws<InvalidDataException>(() => WorkflowGraphDraft.RemoveStep(original, "a"));
            Assert.Throws<InvalidDataException>(() => WorkflowGraphDraft.RemoveInput(original, "first"));
            Assert.Equal(4, original.Steps.Count);
        }

        [Fact]
        public void TypedInputCanBeAddedEditedAndRemoved()
        {
            var template = Example();
            var changed = WorkflowGraphDraft.SetInput(template, new WorkflowInput("limit", "Limit", InputType.Number, "3"));
            Assert.Equal(InputType.Number, changed.Inputs.Single(i => i.Key == "limit").Type);
            changed = WorkflowGraphDraft.SetInput(changed, new WorkflowInput("limit", "Limit", InputType.Number, "5"));
            Assert.Equal("5", changed.Inputs.Single(i => i.Key == "limit").Example);
            Assert.Equal(template.Inputs.Count, WorkflowGraphDraft.RemoveInput(changed, "limit").Inputs.Count);
        }
    }
}
