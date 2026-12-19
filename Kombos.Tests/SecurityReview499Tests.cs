using System;
using Kombos.Services;
using Xunit;

namespace Kombos.Tests
{
    public class SecurityReview499Tests
    {
        [Theory]
        [InlineData("https://example.com/x", true)]
        [InlineData("http://localhost:8080/", true)]
        [InlineData("file:///C:/Windows/System32/calc.exe", false)]
        [InlineData("ms-msdt:/id PCWDiagnostic", false)]
        [InlineData("search-ms:query=x", false)]
        [InlineData("calc.exe", false)]
        [InlineData("javascript:alert(1)", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void OnlyHttpAndHttpsLinksAreOpened(string? url, bool expected) => Assert.Equal(expected, UrlSafety.IsSafeWebUrl(url));

        [Theory]
        [InlineData(false, false, "question", "answer", true)]
        [InlineData(true, false, "question", "answer", false)]
        [InlineData(false, true, "question", "answer", false)]
        [InlineData(false, false, "", "answer", false)]
        [InlineData(false, false, "question", " ", false)]
        public void AnywhereAppendRejectsBusyClosingOrEmptyTurns(bool sending, bool exiting, string prompt, string reply, bool expected) =>
            Assert.Equal(expected, MainWindow.CanAppendQuickAsk(sending, exiting, prompt, reply));

        [Theory]
        [InlineData(false,false,"question",true)]
        [InlineData(false,true,"question",false)]
        [InlineData(true,false,"question",false)]
        [InlineData(false,false,"   ",false)]
        [InlineData(false,false,null,false)]
        public void AnywhereSubmitRequiresLiveIdleNonemptyPrompt(bool closed,bool busy,string? prompt,bool expected) =>
            Assert.Equal(expected,AnywhereBarWindow.CanSubmitQuickAsk(closed,busy,prompt));

        [Fact]
        public void AnywherePromptBoundIncludesProgrammaticInput()
        {
            Assert.True(AnywhereBarWindow.CanSubmitQuickAsk(false,false,new string('a',16000)));
            Assert.False(AnywhereBarWindow.CanSubmitQuickAsk(false,false,new string('a',16001)));
        }
        [Theory]
        [InlineData(false,false,true,false,true)]
        [InlineData(true,false,true,false,false)]
        [InlineData(false,true,true,false,false)]
        [InlineData(false,false,false,false,false)]
        [InlineData(false,false,true,true,false)]
        public void PaletteExecutesOnlyOneLiveSelection(bool closed,bool executed,bool selected,bool repeat,bool expected) =>
            Assert.Equal(expected,CommandPaletteWindow.CanExecuteSelection(closed,executed,selected,repeat));

        [Theory]
        [InlineData(false,false,true,true)]
        [InlineData(true,false,true,false)]
        [InlineData(false,true,true,false)]
        [InlineData(false,false,false,false)]
        public void SuiteDownloadCallbacksRequireLiveCurrentRequest(bool exiting,bool cancelled,bool current,bool expected) =>
            Assert.Equal(expected,MainWindow.SuiteRequestActive(exiting,cancelled,current));

        [Fact]
        public void ZipBombLimitsAreEnforced()
        {
            PluginMarketplace.CheckZipLimits(10, 1024);
            Assert.Throws<InvalidOperationException>(() => PluginMarketplace.CheckZipLimits(10, PluginMarketplace.MaxUncompressedBytes + 1));
            Assert.Throws<InvalidOperationException>(() => PluginMarketplace.CheckZipLimits(PluginMarketplace.MaxEntries + 1, 1));
        }
    }
}
