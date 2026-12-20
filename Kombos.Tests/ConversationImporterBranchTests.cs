using Kombos.Services;
using Xunit;

namespace Kombos.Tests
{
    public class ConversationImporterBranchTests
    {
        private const string Branch = """
        {"title":"Edited conversation","current_node":"chosen","mapping":{
          "root":{"parent":null,"message":null},
          "question":{"parent":"root","message":{"author":{"role":"user"},"create_time":30,"content":{"parts":["question"]}}},
          "old":{"parent":"question","message":{"author":{"role":"assistant"},"create_time":20,"content":{"parts":["discarded reply"]}}},
          "chosen":{"parent":"question","message":{"author":{"role":"assistant"},"create_time":10,"content":{"parts":["selected reply"]}}}
        }}
        """;

        [Fact]
        public void SelectedBranchUsesParentOrderAndExcludesAlternatives()
        {
            var conversation = Assert.Single(ConversationImporter.ImportFromJson(Branch));
            Assert.Collection(conversation.History,
                t => { Assert.Equal("user", t.Role); Assert.Equal("question", t.Content); },
                t => { Assert.Equal("assistant", t.Role); Assert.Equal("selected reply", t.Content); });
        }

        [Theory]
        [InlineData("missing")]
        [InlineData("cycle")]
        public void InvalidSelectedBranchDoesNotImportAlternativeReplies(string defect)
        {
            var json = defect == "missing" ? Branch.Replace("\"current_node\":\"chosen\"", "\"current_node\":\"missing\"")
                : Branch.Replace("\"chosen\":{\"parent\":\"question\"", "\"chosen\":{\"parent\":\"chosen\"");
            Assert.Empty(ConversationImporter.ImportFromJson(json));
            Assert.Single(ConversationImporter.ImportFromJson("[" + json + "," + Branch + "]"));
        }

        [Fact]
        public void LegacyExportWithoutSelectionStillImportsChronologically()
        {
            var conversation = Assert.Single(ConversationImporter.ImportFromJson(
                Branch.Replace("\"current_node\":\"chosen\",", "")));
            Assert.Equal(new[] { "selected reply", "discarded reply", "question" },
                System.Linq.Enumerable.Select(conversation.History, t => t.Content));
        }

        [Fact]
        public void UnknownClaudeSenderDoesNotBecomeAssistant()
        {
            var json = """
            {"chat_messages":[{"sender":"human","text":"question"},{"sender":"tool","text":"tool result"},{"sender":"assistant","text":"answer"}]}
            """;
            var conversation = Assert.Single(ConversationImporter.ImportFromJson(json));
            Assert.Equal(2, conversation.History.Count);
            Assert.Equal("answer", conversation.History[1].Content);
        }
    }
}
