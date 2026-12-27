using System;
using System.Collections.Generic;
using System.IO;
using Kombos.Services;
using Xunit;

namespace Kombos.Tests
{
    /// <summary>SettingsStore διαβάζει/γράφει πάντα το ΙΔΙΟ σταθερό μονοπάτι (%AppData%\Kombos\settings.json) -
    /// τα tests παίρνουν αντίγραφο ασφαλείας του υπαρκτού αρχείου πριν τρέξουν και το επαναφέρουν στο τέλος,
    /// ώστε να μην πειράξουν πραγματικά αποθηκευμένα κλειδιά/ρυθμίσεις του χρήστη σε αυτό το μηχάνημα.</summary>
    public class SettingsStoreTests : IDisposable
    {
        private readonly string _filePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kombos", "settings.json");
        private readonly string? _backup;

        public SettingsStoreTests()
        {
            _backup = File.Exists(_filePath) ? File.ReadAllText(_filePath) : null;
        }

        public void Dispose()
        {
            if (_backup != null) File.WriteAllText(_filePath, _backup);
            else if (File.Exists(_filePath)) File.Delete(_filePath);
        }

        [Theory]
        [InlineData("never",false,false,false)]
        [InlineData("once",false,false,true)]
        [InlineData("once",true,false,false)]
        [InlineData("always",true,false,true)]
        [InlineData("always",false,true,false)]
        [InlineData("invalid",false,false,false)]
        public void IntroPolicy(string mode,bool attempted,bool minimized,bool expected)
        {
            Assert.Equal(expected,AppSettings.ShouldShowIntro(mode,attempted,minimized));
        }
        [Fact]
        public void IntroPolicyDefaultsAndPersistence()
        {
            Assert.Equal("never",new AppSettings().IntroMode);
            Assert.Equal("never",AppSettings.NormalizeIntroMode("invalid"));
            var dir=Path.Combine(Path.GetTempPath(),"kombos-intro-"+Guid.NewGuid().ToString("N"));
            try
            {
                var path=Path.Combine(dir,"settings.json");
                SettingsStore.SaveTo(path,new AppSettings{IntroMode="once",IntroAttempted=true});
                var saved=System.Text.Json.JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path))!;
                Assert.Equal("once",saved.IntroMode);Assert.True(saved.IntroAttempted);
                Assert.False(AppSettings.ShouldShowIntro(saved.IntroMode,saved.IntroAttempted,false));
            }
            finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        [Fact]
        public void Save_ThenLoad_RoundTripsPlainFields()
        {
            var settings = new AppSettings
            {
                Language = "EN",
                IsDark = true,
                CentralAgent = "ChatGPT",
                CustomInstructions = "keep replies short"
            };
            SettingsStore.Save(settings);

            var loaded = SettingsStore.Load();
            Assert.Equal("EN", loaded.Language);
            Assert.True(loaded.IsDark);
            Assert.Equal("ChatGPT", loaded.CentralAgent);
            Assert.Equal("keep replies short", loaded.CustomInstructions);
        }

        [Fact]
        public void Save_EncryptsApiKeysOnDisk_NotPlaintext()
        {
            var settings = new AppSettings { ApiKeys = new Dictionary<string, string> { ["Claude"] = "sk-ant-super-secret" } };
            SettingsStore.Save(settings);

            var rawJson = File.ReadAllText(_filePath);
            Assert.DoesNotContain("sk-ant-super-secret", rawJson);
        }

        [Fact]
        public void Save_ThenLoad_RoundTripsApiKeysDecrypted()
        {
            var settings = new AppSettings { ApiKeys = new Dictionary<string, string> { ["Claude"] = "sk-ant-super-secret" } };
            SettingsStore.Save(settings);

            var loaded = SettingsStore.Load();
            Assert.Equal("sk-ant-super-secret", loaded.ApiKeys["Claude"]);
        }

        [Fact]
        public void Load_OnLegacyPlaintextApiKey_MigratesInsteadOfLosingIt()
        {
            // Προσομοιώνει ένα settings.json γραμμένο από έκδοση πριν το v2.3.0 (πριν το DPAPI) - το
            // κλειδί είναι ακόμα σε καθαρό κείμενο μέσα στο ApiKeys dictionary.
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            File.WriteAllText(_filePath, "{\"ApiKeys\":{\"Claude\":\"legacy-plaintext-key\"}}");

            var loaded = SettingsStore.Load();
            Assert.Equal("legacy-plaintext-key", loaded.ApiKeys["Claude"]);
        }

        [Fact]
        public void Load_WhenFileMissing_ReturnsDefaults()
        {
            if (File.Exists(_filePath)) File.Delete(_filePath);
            var loaded = SettingsStore.Load();
            Assert.Equal("EL", loaded.Language);
            Assert.False(loaded.IsDark);
        }
        [Fact]
        public void AtomicSavePreservesCallerSecretsAndExistingFileOnFailure()
        {
            var dir = Path.Combine(Path.GetTempPath(), "kombos-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var file = Path.Combine(dir, "settings.json");
                var settings = new AppSettings { ApiKeys = new() { ["Claude"]="test-secret" }, AgentPasswords = new() { ["Claude"]="test-password" }, GatewayAccessTokenHash=GatewayServer.HashAccessToken(GatewayServer.CreateAccessToken()) };
                var keys = settings.ApiKeys;
                var passwords = settings.AgentPasswords;
                SettingsStore.SaveTo(file, settings);
                var prior = File.ReadAllText(file);
                Assert.DoesNotContain("test-secret", prior);
                Assert.DoesNotContain("test-password", prior);
                Assert.Same(keys, settings.ApiKeys);
                Assert.Same(passwords, settings.AgentPasswords);
                using (var locked = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    settings.Language = "DE";
                    Assert.ThrowsAny<IOException>(() => SettingsStore.SaveTo(file, settings));
                }
                Assert.Equal(prior, File.ReadAllText(file));
                Assert.Equal("test-secret", keys["Claude"]);
                Assert.Equal("test-password", passwords["Claude"]);
                Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
                SettingsStore.SaveTo(file, settings);
                Assert.Contains("\"DE\"", File.ReadAllText(file));
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
