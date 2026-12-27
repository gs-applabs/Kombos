using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Kombos.Services
{
    public class AppSettings
    {
        public string Language { get; set; } = "EL";
        public bool IsDark { get; set; } = false;
        /// <summary>"" = παλιά αποθηκευμένα ρυθμίσεις χωρίς αυτό το πεδίο· μεταναστεύει από το IsDark στο LoadSettings.
        /// Αλλιώς "Light"/"Dark"/"System" (Enum.ToString() του AppThemeMode).</summary>
        public string ThemeMode { get; set; } = "";
        /// <summary>"owner/repo" για τον προαιρετικό, χειροκίνητο έλεγχο νέας έκδοσης (v4.5.0) - κενό
        /// σημαίνει "δεν έχει οριστεί ακόμα", ο έλεγχος απλά δεν τρέχει.</summary>
        public string UpdateCheckRepo { get; set; } = "";
        /// <summary>"Κόμβος Gateway" (v4.6.0, OmniRoute-style τοπική πύλη) - απενεργοποιημένο by default,
        /// ο χρήστης το ενεργοποιεί ρητά από τις Ρυθμίσεις.</summary>
        public bool GatewayEnabled { get; set; } = false;
        public int GatewayPort { get; set; } = 8420;
        public int GatewayAttemptsPerHour { get; set; } = 0;
        public string GatewayLocalModel { get; set; } = "";
        public string GatewayAccessTokenHash { get; set; } = "";
        public bool GatewayRequireAuthorization { get; set; }
        public List<GatewayClientGrant> GatewayClients { get; set; } = new();
        /// <summary>Αυτόματη συνέχιση σε άλλο agent όταν το Claude πλησιάζει στο όριό του (v4.6.0) - βλ.
        /// MainWindow.TryAutoContinueOnLimitAsync. Προεπιλογή true κατόπιν ρητού αιτήματος χρήστη.</summary>
        public bool AutoContinueOnClaudeLimit { get; set; } = true;
        /// <summary>Ο agent που διάλεξε ο χρήστης ΤΗΝ ΠΡΩΤΗ ΦΟΡΑ που το Claude έφτασε στο όριό του (v4.6.0) -
        /// κενό μέχρι τότε. Από εκεί και πέρα το Κόμβος τον χρησιμοποιεί αυτόματα, χωρίς να ξαναρωτήσει,
        /// ώστε η συζήτηση να συνεχίζει απρόσκοπτα - βλ. MainWindow.GetAssistantReplyAsync.</summary>
        public string RememberedFallbackAgent { get; set; } = "";
        public bool SidebarRight { get; set; } = false;
        public string Transparency { get; set; } = "None";
        public string BgStyle { get; set; } = "None";
        public string CentralAgent { get; set; } = "Claude";
        public string Skin { get; set; } = "Modern";
        public string ChatTextScale { get; set; } = "Normal";
        public List<string> PinnedTools { get; set; } = new();
        public List<string> DisabledPlugins { get; set; } = new();
        public bool AlwaysOnTop { get; set; } = false;
        public bool StartWithWindows { get; set; } = false;
        public bool StartMinimized { get; set; } = false;
        public List<string> DisabledForegroundCommands { get; set; } = new();
        public string IntroMode { get; set; } = "never";
        public bool IntroAttempted { get; set; }
        internal static string NormalizeIntroMode(string? mode) => mode is "once" or "always" ? mode : "never";
        internal static bool ShouldShowIntro(string? mode, bool attempted, bool minimized) =>
            !minimized && (mode == "always" || mode == "once" && !attempted);
        public bool SoundOnReply { get; set; } = false;
        public bool OnboardingSeen { get; set; } = false;
        /// <summary>Οδηγός καλωσορίσματος (v4.9.0): η τελευταία "major.minor" έκδοση για την οποία εμφανίστηκε.</summary>
        public string GuideSeenVersion { get; set; } = "";
        public bool GuideDontShow { get; set; } = false;
        /// <summary>Η βιτρίνα "Οικογένεια Opsis" προσφέρθηκε ήδη μία φορά μετά τον οδηγό.</summary>
        public bool SuiteOffered { get; set; } = false;
        /// <summary>Αυτόματη ειδοποίηση για νέες εκδόσεις (1 έλεγχος GitHub / 24ωρο).</summary>
        public bool NotifyNewVersions { get; set; } = true;
        public bool UseWindowsReleaseBalloon { get; set; } = true;
        public string CustomInstructions { get; set; } = "";
        /// <summary>Απομακρυσμένοι MCP servers, μία γραμμή ανά server με μορφή "όνομα|https://url" - μόνο για
        /// τον Claude (mcp_servers param του Messages API). Απλή μορφή αντί για πλήρες UI λίστας, σκόπιμα.</summary>
        public string McpServersRaw { get; set; } = "";
        /// <summary>Προαιρετικός φάκελος (π.χ. OneDrive/Dropbox/δικτυακός δίσκος) όπου αποθηκεύονται οι
        /// συζητήσεις ΑΝΤΙ για το προεπιλεγμένο %AppData% - επιτρέπει να τις μοιράζεσαι ανάμεσα σε
        /// υπολογιστές μέσω ενός ήδη υπαρκτού μηχανισμού συγχρονισμού αρχείων. Κενό = προεπιλογή.</summary>
        public string ConversationsSyncFolder { get; set; } = "";
        /// <summary>Κλειδιά API ανά όνομα εργαλείου/agent. Το SettingsStore τα κρυπτογραφεί με DPAPI (δεμένα
        /// στον τρέχοντα λογαριασμό Windows) πριν τα γράψει στο δίσκο - εδώ, στη μνήμη, παραμένουν πάντα σε
        /// καθαρό κείμενο.</summary>
        public Dictionary<string, string> ApiKeys { get; set; } = new();
        /// <summary>Προαιρετικό username ανά εργαλείο/agent - απλή τοπική υπενθύμιση για λογαριασμούς που
        /// συνδέεσαι μέσω browser (όχι API key), ΔΕΝ χρησιμοποιείται από το Kombos για αυτόματη σύνδεση πουθενά.</summary>
        public Dictionary<string, string> AgentUsernames { get; set; } = new();
        /// <summary>Προαιρετικό password ανά εργαλείο/agent - ίδια λογική με το username, κρυπτογραφημένο με
        /// DPAPI στο δίσκο ακριβώς όπως τα ApiKeys. Καθαρά τοπική αποθήκευση για δική σου αναφορά· το Kombos
        /// δεν το στέλνει πουθενά και δεν το συμπληρώνει αυτόματα σε καμία φόρμα ιστοσελίδας.</summary>
        public Dictionary<string, string> AgentPasswords { get; set; } = new();
        /// <summary>Ο φάκελος του τρέχοντος "ενεργού" project (Project Memory, v3.6.0) - μαζί με το τοπικό
        /// ευρετήριο σε %AppData%\Kombos\projects\, επιτρέπει στοχευμένα /readfile και /verify χωρίς να
        /// χρειάζεται να ξαναγίνει "εισαγωγή φακέλου" σε κάθε επανεκκίνηση.</summary>
        public string ActiveProjectPath { get; set; } = "";
    }

    /// <summary>Αποθηκεύει ρυθμίσεις χρήστη (γλώσσα, θέμα, θέση sidebar) σε %AppData%\Kombos\settings.json,
    /// ανεξάρτητα από τον φάκελο bin/ που σβήνεται σε κάθε rebuild.</summary>
    public static class SettingsStore
    {
        private static readonly string FilePath = Path.Combine(
            AppPaths.Root, "settings.json");

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var json = File.ReadAllText(FilePath);
                    var settings = JsonSerializer.Deserialize<AppSettings>(json);
                    if (settings != null)
                    {
                        var decrypted = new Dictionary<string, string>();
                        foreach (var kv in settings.ApiKeys)
                            // TryUnprotect() -> null σημαίνει παλιό (προ-v2.3.0) κλειδί σε καθαρό κείμενο, ή ένα
                            // settings.json που μεταφέρθηκε σε άλλο λογαριασμό/μηχάνημα όπου το DPAPI δεν μπορεί
                            // να το αποκρυπτογραφήσει - στην πράξη σχεδόν πάντα το πρώτο (μετανάστευση), οπότε
                            // περνάμε την τιμή ως έχει αντί να σβήσουμε σιωπηλά ένα υπαρκτό κλειδί του χρήστη.
                            // Θα κρυπτογραφηθεί κανονικά στην επόμενη αποθήκευση.
                            decrypted[kv.Key] = DpapiProtector.TryUnprotect(kv.Value) ?? kv.Value;
                        settings.ApiKeys = decrypted;

                        var decryptedPasswords = new Dictionary<string, string>();
                        foreach (var kv in settings.AgentPasswords)
                            decryptedPasswords[kv.Key] = DpapiProtector.TryUnprotect(kv.Value) ?? kv.Value;
                        settings.AgentPasswords = decryptedPasswords;
                        settings.IntroMode = AppSettings.NormalizeIntroMode(settings.IntroMode);
                        return settings;
                    }
                }
            }
            catch { /* corrupt/missing file - use defaults */ }
            return new AppSettings();
        }

        private static readonly object SaveLock = new();

        public static void Save(AppSettings settings)
        {
            TrySave(settings);
        }

        internal static bool TrySave(AppSettings settings)
        {
            try { SaveTo(FilePath, settings); return true; }
            catch { return false; /* preserve previous complete settings on write failure */ }
        }

        // Serialize an independent copy. Never replace the caller's live keys,
        // even temporarily: a DPAPI or disk failure must not corrupt runtime state.
        internal static void SaveTo(string filePath, AppSettings settings)
        {
            lock (SaveLock)
            {
                var snapshot = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))
                    ?? throw new InvalidDataException("Invalid settings snapshot.");
                var encryptedKeys = new Dictionary<string, string>();
                foreach (var kv in snapshot.ApiKeys)
                    if (!string.IsNullOrEmpty(kv.Value)) encryptedKeys[kv.Key] = DpapiProtector.Protect(kv.Value);
                var encryptedPasswords = new Dictionary<string, string>();
                foreach (var kv in snapshot.AgentPasswords)
                    if (!string.IsNullOrEmpty(kv.Value)) encryptedPasswords[kv.Key] = DpapiProtector.Protect(kv.Value);
                snapshot.ApiKeys = encryptedKeys;
                snapshot.AgentPasswords = encryptedPasswords;
                // Same-volume atomic replace; no plaintext is ever written.
                // Do not preserve an old plaintext settings file as a backup.
                var dir = Path.GetDirectoryName(filePath)!;
                Directory.CreateDirectory(dir);
                var tmp = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(tmp, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
                    if (File.Exists(filePath)) File.Replace(tmp, filePath, null, ignoreMetadataErrors: true);
                    else File.Move(tmp, filePath);
                }
                finally { if (File.Exists(tmp)) File.Delete(tmp); }
            }
        }
    }
}
