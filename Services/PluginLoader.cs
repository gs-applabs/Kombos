using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

using Kombos.Plugins;

namespace Kombos.Services
{
    public class LoadedPlugin
    {
        public string Name { get; init; } = "";
        public string Version { get; init; } = "";
        public string FolderName { get; init; } = "";
        public IKombosPlugin Instance { get; init; } = null!;
    }

    /// <summary>Ίδιο μοτίβο με το επίσημο tutorial της Microsoft για .NET plugins: όταν ο δικός μας resolver
    /// δεν βρει το assembly (π.χ. είναι το ίδιο το Kombos.dll - ο κεντρικός host, όχι dependency του plugin),
    /// το Load() επιστρέφει null και το runtime πέφτει αυτόματα πίσω στο Default context, δηλαδή ΞΑΝΑΧΡΗΣΙΜΟΠΟΙΕΙ
    /// το ήδη φορτωμένο Kombos.dll του host αντί να φορτώσει δεύτερο, ασύμβατο αντίγραφο (κρίσιμο - αλλιώς το
    /// IKombosPlugin του plugin δεν θα ταίριαζε τύπο με το IKombosPlugin του host).</summary>
    internal class PluginLoadContext : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver _resolver;
        private readonly string _folder;
        internal static readonly string HostAssemblyName = typeof(IKombosPlugin).Assembly.GetName().Name!;

        public PluginLoadContext(string name, string pluginDllPath) : base(name, isCollectible: true)
        {
            _resolver = new AssemblyDependencyResolver(pluginDllPath);
            _folder = Path.GetDirectoryName(Path.GetFullPath(pluginDllPath))!;
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            // Ο host δεν φορτώνεται ποτέ δεύτερη φορά από αντίγραφο μέσα στον φάκελο του plugin.
            if (string.Equals(assemblyName.Name, HostAssemblyName, StringComparison.OrdinalIgnoreCase)) return null;
            var path = ResolveDependency(assemblyName);
            return path != null ? LoadFromAssemblyPath(path) : null;
        }

        /// <summary>Μόνο αρχεία που καλύπτει η έγκριση (το hash του PluginTrust: τα .dll του ίδιου του φακέλου).
        /// Ένα .deps.json δεν μπορεί να στρέψει τη φόρτωση σε υποφάκελο ή αλλού.</summary>
        internal string? ResolveDependency(AssemblyName assemblyName)
        {
            var path = _resolver.ResolveAssemblyToPath(assemblyName);
            if (path == null || !path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), _folder, StringComparison.OrdinalIgnoreCase)) return null;
            PluginTrust.EnsureNoReparsePoints(path);
            return path;
        }
    }

    /// <summary>Φορτώνει plugins από %AppData%\Kombos\plugins\&lt;φάκελος&gt;\*.dll, το καθένα στο δικό του
    /// AssemblyLoadContext (isolation ανά plugin, resolver για τα δικά του dependencies) - ένα σπασμένο ή
    /// κακογραμμένο plugin ΔΕΝ πρέπει ποτέ να ρίξει το ίδιο το Kombos, οπότε κάθε βήμα φόρτωσης είναι
    /// τυλιγμένο σε try/catch με καταγραφή αντί για throw.</summary>
    public static class PluginLoader
    {
        public static string PluginsRoot => Path.Combine(
            AppPaths.Root, "plugins");

        /// <summary>Επίσημα plugins που έρχονται ΜΑΖΙ με την εγκατάσταση του Kombos (φάκελος PluginsBundled
        /// δίπλα στο .exe) - η πηγή της γκαλερί "Λήψη &amp; Ενσωμάτωση" στις Ρυθμίσεις. "Εγκατάσταση" απλά
        /// αντιγράφει από εδώ στο PluginsRoot· δεν χρειάζεται δίκτυο, άρα κανένα ζήτημα εμπιστοσύνης σε
        /// κώδικα από το διαδίκτυο.</summary>
        public static string BundledPluginsRoot => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PluginsBundled");

        /// <summary>Ονόματα φακέλων μέσα στο BundledPluginsRoot που περιέχουν έστω ένα .dll.</summary>
        public static List<string> GetBundledPluginFolders()
        {
            try
            {
                if (!Directory.Exists(BundledPluginsRoot)) return new List<string>();
                return Directory.GetDirectories(BundledPluginsRoot)
                    .Where(d => Directory.GetFiles(d, "*.dll").Length > 0)
                    .Select(d => Path.GetFileName(d)!)
                    .ToList();
            }
            catch { return new List<string>(); }
        }

        /// <summary>Αντιγράφει ένα bundled plugin στο ενεργό PluginsRoot - ενεργοποιείται μετά από
        /// επανεκκίνηση (ο ήδη τρέχων PluginLoader.LoadAll έχει ήδη τρέξει μία φορά στην εκκίνηση).</summary>
        public static void InstallBundledPlugin(string folderName)
        {
            var source = ResolveUnder(BundledPluginsRoot, folderName);
            var dest = ResolveUnder(PluginsRoot, folderName);
            Directory.CreateDirectory(dest);
            foreach (var file in PluginTrust.DllFiles(source))
            {
                var target = Path.Combine(dest, Path.GetFileName(file));
                PluginTrust.EnsureNoReparsePoints(target);
                File.Copy(file, target, overwrite: true);
            }
            ApproveFolder(folderName); // ο χρήστης πάτησε "Εγκατάσταση" σε plugin που έρχεται με την εφαρμογή
        }

        /// <summary>Nexus Marketplace (v4.5.0) - γενική εγκατάσταση: αντιγράφει τα δοσμένα .dll σε νέο
        /// φάκελο κάτω από το PluginsRoot, ίδιο αποτέλεσμα με το InstallBundledPlugin αλλά για ΟΠΟΙΑΔΗΠΟΤΕ
        /// πηγή .dll (τοπικός φάκελος ή κατεβασμένο Git repo) - βλ. Services/PluginMarketplace.cs.</summary>
        public static void InstallFromDllFiles(string pluginName, IEnumerable<string> dllPaths)
        {
            var dest = ResolveUnder(PluginsRoot, pluginName);
            Directory.CreateDirectory(dest);
            foreach (var file in dllPaths)
            {
                PluginTrust.EnsureNoReparsePoints(file);
                var target = Path.Combine(dest, Path.GetFileName(file));
                PluginTrust.EnsureNoReparsePoints(target);
                File.Copy(file, target, overwrite: true);
            }
            ApproveFolder(pluginName); // ρητή ενέργεια του χρήστη (τοπικός φάκελος / Git repo που διάλεξε ο ίδιος)
        }

        /// <summary>Πλήρης αφαίρεση ενός εγκατεστημένου plugin (bundled ή τρίτου) από το PluginsRoot.</summary>
        public static void UninstallPlugin(string folderName)
        {
            var dir = ResolveUnder(PluginsRoot, folderName);
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }

        /// <summary>Επιστρέφει τη διαδρομή <paramref name="root"/>\<paramref name="name"/> ΜΟΝΟ αν το όνομα είναι απλό όνομα φακέλου
        /// (χωρίς διαχωριστικά, ".." ή απόλυτη διαδρομή) και το αποτέλεσμα μένει μέσα στο root. Αλλιώς ρίχνει ArgumentException -
        /// αποτρέπει path traversal ώστε η εγκατάσταση/απεγκατάσταση να μη γράφει ή διαγράφει εκτός του PluginsRoot.</summary>
        public static string ResolveUnder(string root, string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 ||
                name.Trim('.').Length == 0 || name.EndsWith(' ') || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                System.Text.RegularExpressions.Regex.IsMatch(name.Split('.')[0].TrimEnd(' '), @"\A(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])\z",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                throw new ArgumentException("Μη έγκυρο όνομα φακέλου plugin.", nameof(name));
            var rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.Combine(rootFull, name));
            if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Το plugin βγαίνει εκτός του φακέλου plugins.", nameof(name));
            PluginTrust.EnsureNoReparsePoints(full);
            return full;
        }

        /// <summary>Εγκρίνει ρητά τον φάκελο ενός plugin (καταγράφει το SHA-256 όλων των .dll του) - καλείται μόνο όταν ο χρήστης
        /// ο ίδιος ζήτησε την εγκατάσταση (γκαλερί/Nexus) ή αποδέχθηκε το παράθυρο έγκρισης.</summary>
        public static void ApproveFolder(string folderName, PluginAllowListStore? store = null)
        {
            var hash = PluginTrust.FolderHash(ResolveUnder(PluginsRoot, folderName));
            if (hash.Length > 0) (store ?? new PluginAllowListStore()).Set(folderName, hash);
        }

        /// <param name="approve">Καλείται για plugin που ΔΕΝ είναι έμπιστο (άγνωστο ή αλλαγμένο)· αν λείπει ή επιστρέψει false,
        /// το plugin δεν φορτώνεται.</param>
        public static List<LoadedPlugin> LoadAll(IKombosHost host, ISet<string> disabledFolders,
            Func<PluginApproval, bool>? approve = null, PluginAllowListStore? store = null) =>
            LoadAll(PluginsRoot, host, disabledFolders, approve, store);

        internal static List<LoadedPlugin> LoadAll(string pluginsRoot, IKombosHost host, ISet<string> disabledFolders,
            Func<PluginApproval, bool>? approve, PluginAllowListStore? store)
        {
            store ??= new PluginAllowListStore();
            var loaded = new List<LoadedPlugin>();
            try
            {
                if (!Directory.Exists(pluginsRoot)) return loaded;

                foreach (var dir in Directory.GetDirectories(pluginsRoot))
                {
                    var folderName = Path.GetFileName(dir);
                    if (disabledFolders.Contains(folderName)) continue;

                    try
                    {
                    if (PluginTrust.DllFiles(dir).Count == 0) continue;

                    // Εμπιστοσύνη: ο φάκελος του χρήστη είναι εγγράψιμος - φορτώνονται μόνο plugins ίδια με τα bundled του
                    // Program Files ή εγκεκριμένα με hash.
                    var trust = PluginTrust.Evaluate(dir, store.Load(), BundledPluginsRoot);
                    if (trust.State != PluginTrustState.Trusted)
                    {
                        if (approve == null || !approve(trust))
                        {
                            host.Log($"Plugin '{folderName}' ({trust.State}) δεν φορτώθηκε: δεν έχει εγκριθεί (SHA-256 {trust.Hash[..Math.Min(12, trust.Hash.Length)]}…).");
                            continue;
                        }
                        store.Set(folderName, trust.Hash);
                    }

                        // Recheck the approved content after the user prompt, before loading.
                        if (!string.Equals(PluginTrust.FolderHash(dir), trust.Hash, StringComparison.OrdinalIgnoreCase))
                            throw new UnauthorizedAccessException("Plugin changed after approval.");
                        var pluginType = FindPluginType(folderName, dir, out var loadError);
                        if (pluginType == null && loadError != null) throw loadError;
                        if (pluginType == null)
                        {
                            host.Log($"Plugin '{folderName}': δεν βρέθηκε κλάση που υλοποιεί IKombosPlugin.");
                            continue;
                        }

                        if (Activator.CreateInstance(pluginType) is not IKombosPlugin plugin) continue;
                        plugin.Initialize(host);
                        loaded.Add(new LoadedPlugin { Name = plugin.Name, Version = plugin.Version, FolderName = folderName, Instance = plugin });
                    }
                    catch (Exception ex)
                    {
                        host.Log($"Plugin '{folderName}' απέτυχε να φορτωθεί: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                host.Log($"Plugin loader: {ex.Message}");
            }
            return loaded;
        }

        /// <summary>Ο φάκελος μπορεί να έχει και βιβλιοθήκες του plugin: η κλάση αναζητείται σε όλα τα .dll, όχι μόνο στο πρώτο.</summary>
        private static Type? FindPluginType(string folderName, string dir, out Exception? loadError)
        {
            loadError = null;
            foreach (var dll in PluginTrust.DllFiles(dir))
            {
                if (string.Equals(Path.GetFileNameWithoutExtension(dll), PluginLoadContext.HostAssemblyName, StringComparison.OrdinalIgnoreCase)) continue;
                var context = new PluginLoadContext(folderName, dll);
                try
                {
                    var type = context.LoadFromAssemblyPath(dll).GetTypes().FirstOrDefault(t =>
                        typeof(IKombosPlugin).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);
                    if (type != null) return type;
                }
                catch (Exception ex) { loadError ??= ex; }
                context.Unload();
            }
            return null;
        }
    }
}
