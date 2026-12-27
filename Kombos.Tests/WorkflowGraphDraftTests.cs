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
        public void InvalidWorkflowFieldsAreRejectedWithoutUnexpectedExceptions()
        {
            var template = Example();
            var step = template.Steps.First();
            Assert.Throws<InvalidDataException>(() => WorkflowStore.Parse(WorkflowStore.ToJson(template with { Id = "bad\n" })));
            Assert.Throws<InvalidDataException>(() => WorkflowStore.Parse(WorkflowStore.ToJson(template with { Steps = new[] { step with { After = new string[] { null! } } } })));
            Assert.Throws<InvalidDataException>(() => WorkflowStore.Parse(WorkflowStore.ToJson(template with { Inputs = new[] { template.Inputs.First() with { Type = (InputType)999 } } })));
            Assert.Throws<InvalidDataException>(() => WorkflowStore.Parse(WorkflowStore.ToJson(template with { Steps = new[] { step with { Id = "bad.id" } } })));
        }

        [Fact]
        public void TypedOutputsRejectCsvAsBackupListAndRetainAllBuiltInTemplates()
        {
            var template=WorkflowTemplates.All.Single(t=>t.Id=="safe-backup");
            var list=template.Steps.First();
            Assert.Equal(WorkflowOutputType.FileList,WorkflowEngine.OutputType(list));
            var csv=list with{Args=new(){{"extensions","*"},{"details","yes"}}};
            Assert.Equal(WorkflowOutputType.Csv,WorkflowEngine.OutputType(csv));
            Assert.Throws<InvalidDataException>(()=>WorkflowGraphDraft.SetStep(template,csv));
            foreach(var builtIn in WorkflowTemplates.All)
                Assert.Equal(builtIn.Steps.Count,WorkflowEngine.Order(WorkflowStore.Parse(WorkflowStore.ToJson(builtIn))).Count);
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
