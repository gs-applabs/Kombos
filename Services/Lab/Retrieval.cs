using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Kombos.Services.Lab
{
    public sealed record Citation(string File, int StartLine, int EndLine, string Hash, string Quote)
    {
        public string Label => $"{File}:{StartLine}-{EndLine}";
    }

    public sealed record SearchHit(Citation Citation, double Score);

    public enum CitationState { Verified, Moved, Changed, Missing }

    /// <summary>KOM-02: τοπική αναζήτηση αποσπασμάτων (BM25) με παραπομπές που επαληθεύονται. Το ευρετήριο
    /// περιεχομένου ζει μόνο στη μνήμη· στον δίσκο μένει μόνο ό,τι ο χρήστης κρατά στο σημειωματάριο. Καμία
    /// κλήση δικτύου.</summary>
    internal static class Retrieval
    {
        public const int ChunkLines = 20, Overlap = 5, MaxFiles = 5000;
        public const long MaxFileBytes = 2 * 1024 * 1024;

        /// <summary>Πεζά χωρίς τόνους: "Άδεια" και "αδεια" ταιριάζουν.</summary>
        public static List<string> Terms(string text)
        {
            var result = new List<string>();
            var word = new StringBuilder();
            foreach (var c in text.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(c)) { var lower = char.ToLowerInvariant(c); word.Append(lower == 'ς' ? 'σ' : lower); }
                else if (word.Length > 0) { result.Add(word.ToString()); word.Clear(); }
            }
            if (word.Length > 0) result.Add(word.ToString());
            return result;
        }

        private static string HashText(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..32];

        private static string[]? ReadLines(string path)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length > MaxFileBytes) return null;
                return System.IO.File.ReadAllLines(path);
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public static List<SearchHit> Search(string root, IEnumerable<string> relativeFiles, string query, int top = 8, CancellationToken ct = default)
        {
            var wanted = Terms(query).Distinct().ToList();
            if (wanted.Count == 0) return new List<SearchHit>();

            var chunks = new List<(string File, int Start, int End, string Text, Dictionary<string, int> Counts, int Length)>();
            foreach (var file in relativeFiles.Take(MaxFiles))
            {
                ct.ThrowIfCancellationRequested();
                string[]? lines;
                try { lines = ReadLines(ProjectPaths.Resolve(root, file)); }
                catch (UnauthorizedAccessException) { continue; }
                if (lines == null) continue;
                for (int start = 0; start < lines.Length; start += ChunkLines - Overlap)
                {
                    int count = Math.Min(ChunkLines, lines.Length - start);
                    var text = string.Join("\n", lines, start, count);
                    var terms = Terms(text);
                    var counts = terms.Where(wanted.Contains).GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
                    chunks.Add((file, start + 1, start + count, text, counts, terms.Count));
                    if (start + count >= lines.Length) break;
                }
            }
            if (chunks.Count == 0) return new List<SearchHit>();

            var average = Math.Max(1, chunks.Average(c => c.Length));
            var documentFrequency = wanted.ToDictionary(t => t, t => chunks.Count(c => c.Counts.ContainsKey(t)));
            var hits = new List<SearchHit>();
            foreach (var chunk in chunks.Where(c => c.Counts.Count > 0))
            {
                double score = 0;
                foreach (var (term, tf) in chunk.Counts)
                {
                    var idf = Math.Log(1 + (chunks.Count - documentFrequency[term] + 0.5) / (documentFrequency[term] + 0.5));
                    score += idf * tf * 2.2 / (tf + 1.2 * (0.25 + 0.75 * chunk.Length / average));
                }
                var quote = chunk.Text.Length > 1200 ? chunk.Text[..1200] : chunk.Text;
                hits.Add(new SearchHit(new Citation(chunk.File, chunk.Start, chunk.End, HashText(chunk.Text), quote), score));
            }

            // Επικαλυπτόμενα κομμάτια του ίδιου αρχείου: μένει το καλύτερο.
            var result = new List<SearchHit>();
            foreach (var hit in hits.OrderByDescending(h => h.Score).ThenBy(h => h.Citation.File, StringComparer.OrdinalIgnoreCase).ThenBy(h => h.Citation.StartLine))
            {
                if (result.Any(r => r.Citation.File == hit.Citation.File && r.Citation.StartLine <= hit.Citation.EndLine && hit.Citation.StartLine <= r.Citation.EndLine)) continue;
                result.Add(hit);
                if (result.Count == top) break;
            }
            return result;
        }

        /// <summary>Ξαναδιαβάζει το αρχείο: ίδιο κείμενο στις ίδιες γραμμές, μετακινημένο, αλλαγμένο ή χαμένο.</summary>
        public static CitationState Verify(string root, Citation citation)
        {
            string[]? lines;
            try { lines = ReadLines(ProjectPaths.Resolve(root, citation.File)); }
            catch (UnauthorizedAccessException) { return CitationState.Missing; }
            if (lines == null) return CitationState.Missing;
            int size = citation.EndLine - citation.StartLine + 1;
            if (size <= 0) return CitationState.Changed;
            bool At(int start) => start >= 0 && start + size <= lines.Length && HashText(string.Join("\n", lines, start, size)) == citation.Hash;
            if (At(citation.StartLine - 1)) return CitationState.Verified;
            for (int start = 0; start + size <= lines.Length; start++)
                if (At(start)) return CitationState.Moved;
            return CitationState.Changed;
        }
    }

    public sealed record EvidenceEntry(string Id, string ProjectRoot, string Query, Citation Citation, string Note, DateTime AddedUtc);

    /// <summary>Σημειωματάριο τεκμηρίων: ό,τι ο χρήστης κράτησε ρητά, με εξαγωγή και οριστική διαγραφή.</summary>
    internal sealed class EvidenceNotebook
    {
        private readonly string _path;
        public EvidenceNotebook(string? path = null) => _path = path ?? Path.Combine(AppPaths.Root, "evidence-notebook.json");

        public List<EvidenceEntry> Load() => JsonFile.Load<List<EvidenceEntry>>(_path) ?? new();

        public EvidenceEntry Add(string projectRoot, string query, Citation citation, string note)
        {
            var all = Load();
            var entry = new EvidenceEntry(Guid.NewGuid().ToString("N"), projectRoot, query, citation, note.Trim(), DateTime.UtcNow);
            all.Add(entry);
            JsonFile.Save(_path, all);
            return entry;
        }

        public void Remove(string id) => JsonFile.Save(_path, Load().Where(e => e.Id != id).ToList());

        public void Purge() { if (System.IO.File.Exists(_path)) System.IO.File.Delete(_path); }

        public string ExportMarkdown()
        {
            var sb = new StringBuilder("# Evidence notebook\n");
            foreach (var e in Load())
            {
                var state = Retrieval.Verify(e.ProjectRoot, e.Citation);
                sb.Append($"\n## {e.Citation.Label} [{state}]\n\n");
                if (e.Note.Length > 0) sb.Append(e.Note).Append("\n\n");
                sb.Append($"Query: {e.Query} · {e.AddedUtc:yyyy-MM-dd HH:mm} UTC · sha256:{e.Citation.Hash}\n\n");
                foreach (var line in e.Citation.Quote.Split('\n')) sb.Append("> ").Append(line).Append('\n');
            }
            return Redactor.Clean(sb.ToString());
        }
    }

    /// <summary>Ατομική αποθήκευση JSON. Αρχείο που δεν διαβάζεται δεν αντικαθίσταται σιωπηλά από άδειο.</summary>
    internal static class JsonFile
    {
        private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

        public static T? Load<T>(string path) where T : class
        {
            if (!System.IO.File.Exists(path)) return null;
            return JsonSerializer.Deserialize<T>(System.IO.File.ReadAllText(path));
        }

        public static void Save<T>(string path, T value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                System.IO.File.WriteAllText(tmp, JsonSerializer.Serialize(value, Indented));
                System.IO.File.Move(tmp, path, overwrite: true);
            }
            finally { if (System.IO.File.Exists(tmp)) System.IO.File.Delete(tmp); }
        }
    }
}
