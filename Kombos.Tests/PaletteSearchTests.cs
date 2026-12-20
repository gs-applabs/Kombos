using System;
using System.Linq;
using Xunit;

namespace Kombos.Tests
{
    public sealed class PaletteSearchTests
    {
        private static PaletteItem Item(string label, string category = "Action") =>
            new() { Label = label, Category = category, Execute = () => throw new InvalidOperationException("Search must not execute a command.") };

        [Theory]
        [InlineData("ρυθμισεις", "Ρυθμίσεις")]
        [InlineData("reglages", "Réglages")]
        [InlineData("UBER", "Über")]
        [InlineData("ρυθμίσεις", "ΡΥΘΜΙΣΕΙΣ")]
        public void SearchIgnoresCaseAndAccents(string query, string label)
            => Assert.Single(PaletteSearch.Find(new[] { Item(label) }, query));

        [Fact]
        public void AllTermsCanMatchAcrossLabelAndCategory()
        {
            var match = Item("Νέα συζήτηση", "Ενέργεια");
            var items = new[] { Item("Νέα εργαλεία", "Εργαλείο"), match };
            Assert.Same(match, Assert.Single(PaletteSearch.Find(items, "ενεργεια  νεα")));
            Assert.Empty(PaletteSearch.Find(items, "ενεργεια ανυπαρκτο"));
        }

        [Fact]
        public void ExactThenPrefixThenPhraseAndStableTieOrder()
        {
            var items = new[] { Item("Open chat"), Item("Chat settings"), Item("Chat"), Item("Chat history"), Item("Unrelated", "Chat") };
            var actual = PaletteSearch.Find(items, "chat").Select(x => x.Label);
            Assert.Equal(new[] { "Chat", "Chat settings", "Chat history", "Open chat", "Unrelated" }, actual);
        }

        [Fact]
        public void EmptyAndOversizedQueriesPreserveBoundedBehavior()
        {
            var items = new[] { Item("One"), Item("Two") };
            Assert.Equal(items, PaletteSearch.Find(items, "  "));
            Assert.Empty(PaletteSearch.Find(items, new string('x', 301)));
        }

        [Theory]
        [InlineData(false,false,false,false,false,true)]
        [InlineData(true,false,false,false,false,false)]
        [InlineData(false,true,false,false,false,false)]
        [InlineData(false,false,true,false,false,false)]
        [InlineData(false,false,false,true,false,false)]
        [InlineData(false,false,false,false,true,false)]
        public void DismissalRejectsReentrantCloseAndReactivation(bool closing,bool closed,bool executed,bool active,bool shuttingDown,bool expected)
            => Assert.Equal(expected,CommandPaletteWindow.CanDismiss(closing,closed,executed,active,shuttingDown));

        [Fact]
        public void AccessibleResultIdentifiesBothLabelAndCategory()
            => Assert.Equal("History · Action", Item("History").AccessibleName);
    }
}
