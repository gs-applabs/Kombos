using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Kombos.Services
{
    public class ProjectFileEntry
    {
        public string RelativePath { get; set; } = "";
        public string Hash { get; set; } = "";
        public long LastModifiedTicks { get; set; }
    }

    public class ProjectIndex
    {
        public string RootPath { get; set; } = "";
        public List<ProjectFileEntry> Files { get; set; } = new();
        public DateTime LastIndexedUtc { get; set; }
    }

    /// <summary>Τοπικό ευρετήριο ενός project-φακέλου - δέντρο αρχείων + hash/ημερομηνία ανά αρχείο, ΟΧΙ
    /// περιεχόμενο. Αντί ο agent να διαβάζει ΟΛΟΚΛΗΡΟ το project σε κάθε μήνυμα (ό,τι έκανε το παλιό
    /// "εισαγωγή φακέλου"), βλέπει μόνο το δέντρο (φτηνό σε tokens) και το Kombos φέρνει στοχευμένα μόνο το
    /// συγκεκριμένο αρχείο που χρειάζεται (βλ. MainWindow.ReadProjectFileAsContext). Re-index μετά από μια
    /// μικρή αλλαγή σαρώνει ΜΟΝΟ τα αρχεία που άλλαξαν (σύγκριση hash), όχι όλο το δέντρο από την αρχή.</summary>
    public static class ProjectMemoryStore
    {
        private static readonly string[] ImportableExtensions =
        {
            ".txt", ".md", ".json", ".yaml", ".yml", ".xml", ".csv",
            ".cs", ".xaml", ".py", ".js", ".jsx", ".ts", ".tsx", ".html", ".css",
            ".java", ".kt", ".go", ".rb", ".php", ".c", ".cpp", ".h", ".hpp", ".sql", ".sh", ".csproj", ".sln"
        };
        private static readonly string[] ExcludedDirNames =
        {
            "bin", "obj", "node_modules", ".git", ".vs", "dist", "build", "packages", ".idea", Lab.ProjectPaths.OutputFolder
        };

        private static string IndexRoot => Path.Combine(
            AppPaths.Root, "projects");

        private static string IndexFilePath(string projectRootPath)
        {
            var hash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(projectRootPath.ToLowerInvariant())))[..16];
            return Path.Combine(IndexRoot, hash, "index.json");
        }

        // Skip excluded folders before descending and never enumerate a reparse point.
        private static IEnumerable<string> EnumerateProjectFiles(string rootPath, System.Threading.CancellationToken ct)
        {
            if ((File.GetAttributes(rootPath) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
                throw new IOException("Project root must be a regular directory.");
            var pending = new Stack<string>();
            pending.Push(rootPath);
            var options = new EnumerationOptions { RecurseSubdirectories = false,
                IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            while (pending.Count > 0)
            {
                ct.ThrowIfCancellationRequested();
                var directory = pending.Pop();
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) continue;
                foreach (var entry in Directory.EnumerateFileSystemEntries(directory, "*", options))
                {
                    ct.ThrowIfCancellationRequested();
                    FileAttributes attributes;
                    try { attributes = File.GetAttributes(entry); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
                    if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        if (!ExcludedDirNames.Contains(Path.GetFileName(entry), StringComparer.OrdinalIgnoreCase))
                            pending.Push(entry);
                    }
                    else if (ImportableExtensions.Contains(Path.GetExtension(entry), StringComparer.OrdinalIgnoreCase))
                        yield return entry;
                }
            }
        }

        public const int ReadContextChars = 20_000;
        public const int SearchFileChars = 1_000_000;

        // The extra character indicates truncation without allocating the rest of the file.
        public static async System.Threading.Tasks.Task<(string Text, bool Truncated)> ReadBoundedTextAsync(
            string path, int maxChars)
        {
            if (maxChars < 1 || maxChars > SearchFileChars) throw new ArgumentOutOfRangeException(nameof(maxChars));
            using var reader = new StreamReader(path, detectEncodingFromByteOrderMarks: true);
            var buffer = new char[maxChars + 1];
            var count = await reader.ReadBlockAsync(buffer.AsMemory()).ConfigureAwait(false);
            return (new string(buffer, 0, Math.Min(count, maxChars)), count > maxChars);
        }

        /// <summary>Χτίζει ή ενημερώνει το ευρετήριο ενός project - rehash μόνο για αρχεία των οποίων άλλαξε
        /// η ημερομηνία τροποποίησης από την τελευταία φορά.</summary>
        /// <summary>Αρχεία μεγαλύτερα από αυτό το όριο δεν διαβάζονται καθόλου για hash (καταγράφεται "large" + μέγεθος/ημερομηνία).</summary>
        public const long MaxHashFileBytes = 64L * 1024 * 1024;

        /// <summary>Ίδιο με το <see cref="BuildOrUpdateIndex"/> αλλά σε νήμα παρασκηνίου, με πρόοδο και ακύρωση - το UI δεν παγώνει.</summary>
        public static System.Threading.Tasks.Task<ProjectIndex> BuildOrUpdateIndexAsync(string rootPath, IProgress<int>? progress = null, System.Threading.CancellationToken ct = default) =>
            System.Threading.Tasks.Task.Run(() => BuildOrUpdateIndex(rootPath, progress, ct), ct);

        public static ProjectIndex BuildOrUpdateIndex(string rootPath, IProgress<int>? progress = null, System.Threading.CancellationToken ct = default)
        {
            var existing = LoadIndex(rootPath);
            var existingByPath = existing?.Files.ToDictionary(f => f.RelativePath) ?? new Dictionary<string, ProjectFileEntry>();

            var index = new ProjectIndex { RootPath = rootPath, LastIndexedUtc = DateTime.UtcNow };
            int done = 0;
            progress?.Report(0);
            foreach (var file in EnumerateProjectFiles(rootPath, ct))
            {
                ct.ThrowIfCancellationRequested();
                if (++done % 50 == 0) progress?.Report(done);
                var relPath = Path.GetRelativePath(rootPath, file);
                string safePath;
                try { safePath = Lab.ProjectPaths.Resolve(rootPath, relPath); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { continue; }
                var mtimeTicks = File.GetLastWriteTimeUtc(safePath).Ticks;

                if (existingByPath.TryGetValue(relPath, out var prior) && prior.LastModifiedTicks == mtimeTicks)
                {
                    index.Files.Add(prior);
                    continue;
                }

                string hash;
                try
                {
                    // streaming hash: το αρχείο δεν φορτώνεται ολόκληρο στη μνήμη· τεράστια αρχεία δεν διαβάζονται καθόλου
                    using var fs = File.OpenRead(safePath);
                    if (fs.Length > MaxHashFileBytes) hash = "large";
                    else
                    {
                        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                        var buffer = new byte[64 * 1024];
                        int read;
                        while ((read = fs.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            ct.ThrowIfCancellationRequested();
                            hasher.AppendData(buffer, 0, read);
                        }
                        hash = Convert.ToHexString(hasher.GetHashAndReset())[..16];
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
                index.Files.Add(new ProjectFileEntry { RelativePath = relPath, Hash = hash, LastModifiedTicks = mtimeTicks });
            }

            ct.ThrowIfCancellationRequested();
            SaveIndex(index, ct);
            progress?.Report(done);
            return index;
        }

        /// <summary>Διαγράφει το τοπικό ευρετήριο ενός project (διαδρομές και hashes)· τα αρχεία του δεν αγγίζονται.</summary>
        public static void DeleteIndex(string projectRootPath)
        {
            var path = IndexFilePath(projectRootPath);
            if (File.Exists(path)) File.Delete(path);
        }

        public static ProjectIndex? LoadIndex(string rootPath)
        {
            try
            {
                var path = IndexFilePath(rootPath);
                if (!File.Exists(path)) return null;
                return JsonSerializer.Deserialize<ProjectIndex>(File.ReadAllText(path));
            }
            catch { return null; }
        }

        private static void SaveIndex(ProjectIndex index, System.Threading.CancellationToken ct)
        {
            var path = IndexFilePath(index.RootPath);
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            try
            {
                File.WriteAllText(temp, JsonSerializer.Serialize(index));
                ct.ThrowIfCancellationRequested();
                File.Move(temp, path, overwrite: true);
            }
            finally
            {
                if (File.Exists(temp))
                    try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>Το δέντρο αρχείων σε συμπαγή μορφή κειμένου - αυτό (όχι το περιεχόμενο) στέλνεται στον
        /// agent ώστε να ξέρει τι υπάρχει στο project και να ζητήσει στοχευμένα το συγκεκριμένο αρχείο.</summary>
        public static string BuildTreeText(ProjectIndex index) =>
            string.Join("\n", index.Files.Select(f => f.RelativePath).OrderBy(p => p, StringComparer.OrdinalIgnoreCase));
    }
}
