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

    public sealed record SearchCoverage(List<SearchHit> Hits, int ExaminedFiles, int IndexedFiles,
        int SkippedFiles, bool LimitReached);

    public enum CitationState { Verified, Moved, Changed, Missing }
    public enum CitationRelocationState { Unchanged, Unique, Ambiguous, Changed, Missing }
    public sealed record CitationRelocation(CitationRelocationState State,Citation? Target=null);

    /// <summary>KOM-02: τοπική αναζήτηση αποσπασμάτων (BM25) με παραπομπές που επαληθεύονται. Το ευρετήριο
    /// περιεχομένου ζει μόνο στη μνήμη· στον δίσκο μένει μόνο ό,τι ο χρήστης κρατά στο σημειωματάριο. Καμία
    /// κλήση δικτύου.</summary>
    internal static class Retrieval
    {
        public const int ChunkLines = 20, Overlap = 5, MaxFiles = 5000;
        public const long MaxFileBytes = 2 * 1024 * 1024;
        public const int MaxLinesPerFile = 100_000, MaxCorpusChars = 12_000_000, MaxChunks = 30_000;
        public const int MaxQueryChars = 4096, MaxQueryTerms = 128;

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

        private static string[]? ReadLines(string path, CancellationToken ct = default)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (stream.Length > MaxFileBytes) return null;
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                var buffer = new char[16 * 1024];
                var text = new StringBuilder();
                int read;
                while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    if ((long)text.Length + read > MaxFileBytes) return null;
                    text.Append(buffer, 0, read);
                }
                using var lines = new StringReader(text.ToString());
                var result = new List<string>();
                string? line;
                while ((line = lines.ReadLine()) != null)
                {
                    ct.ThrowIfCancellationRequested();
                    if (result.Count == MaxLinesPerFile) return null;
                    result.Add(line);
                }
                return result.ToArray();
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public static List<SearchHit> Search(string root, IEnumerable<string> relativeFiles, string query, int top = 8, CancellationToken ct = default)
            => SearchWithCoverage(root, relativeFiles, query, top, ct).Hits;

        public static SearchCoverage SearchWithCoverage(string root, IEnumerable<string> relativeFiles, string query,
            int top = 8, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            if (query.Length > MaxQueryChars) throw new ArgumentException("Search query is too long.");
            var wanted = Terms(query).Distinct().ToList();
            if (wanted.Count > MaxQueryTerms) throw new ArgumentException("Too many search terms.");
            if (wanted.Count == 0 || top <= 0) return new(new(), 0, 0, 0, false);
            top = Math.Min(top, 100);
            var wantedSet = wanted.ToHashSet(StringComparer.Ordinal);
            var documentFrequency = wanted.ToDictionary(t => t, _ => 0);
            // Keep only matched passage metadata/quote, not all corpus text and dictionaries.
            var matches = new List<(Citation Citation, Dictionary<string, int> Counts, int Length)>();
            int examined = 0, indexed = 0, skipped = 0, corpusChars = 0, chunkCount = 0;
            long totalTerms = 0;
            bool limited = false;

            foreach (var file in relativeFiles.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                ct.ThrowIfCancellationRequested();
                if (examined == MaxFiles) { limited = true; break; }
                examined++;
                string[]? lines;
                try
                {
                    if(ProjectPaths.IsOutputPath(file)){skipped++;continue;}
                    var path=ProjectPaths.Resolve(root,file);
                    if(ProjectPaths.IsOutputPath(Path.GetRelativePath(root,path))){skipped++;continue;}
                    lines=ReadLines(path,ct);
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or ArgumentException)
                { skipped++; continue; }
                if (lines == null) { skipped++; continue; }
                var chars = lines.Sum(line => (long)line.Length + 1);
                int fileChunks = lines.Length == 0 ? 0 :
                    1 + Math.Max(0, (lines.Length - ChunkLines + ChunkLines - Overlap - 1) / (ChunkLines - Overlap));
                // Admit a complete file or stop: no undisclosed partial-file ranking.
                if (corpusChars + chars > MaxCorpusChars || chunkCount + fileChunks > MaxChunks)
                { limited = true; break; }
                corpusChars += (int)chars;
                indexed++;
                for (int start = 0; start < lines.Length; start += ChunkLines - Overlap)
                {
                    ct.ThrowIfCancellationRequested();
                    int count = Math.Min(ChunkLines, lines.Length - start);
                    var text = string.Join("\n", lines, start, count);
                    var terms = Terms(text);
                    chunkCount++;
                    totalTerms += terms.Count;
                    var counts = terms.Where(wantedSet.Contains).GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
                    if (counts.Count > 0)
                    {
                        foreach (var term in counts.Keys) documentFrequency[term]++;
                        var quote = text.Length > 1200 ? text[..1200] : text;
                        matches.Add((new Citation(file, start + 1, start + count, HashText(text), quote), counts, terms.Count));
                    }
                    if (start + count >= lines.Length) break;
                }
            }

            var average = Math.Max(1, chunkCount == 0 ? 0 : (double)totalTerms / chunkCount);
            var hits = new List<SearchHit>();
            foreach (var match in matches)
            {
                ct.ThrowIfCancellationRequested();
                double score = 0;
                foreach (var (term, tf) in match.Counts)
                {
                    var idf = Math.Log(1 + (chunkCount - documentFrequency[term] + 0.5) / (documentFrequency[term] + 0.5));
                    score += idf * tf * 2.2 / (tf + 1.2 * (0.25 + 0.75 * match.Length / average));
                }
                hits.Add(new SearchHit(match.Citation, score));
            }

            var result = new List<SearchHit>();
            foreach (var hit in hits.OrderByDescending(h => h.Score).ThenBy(h => h.Citation.File, StringComparer.OrdinalIgnoreCase).ThenBy(h => h.Citation.StartLine))
            {
                ct.ThrowIfCancellationRequested();
                if (result.Any(r => string.Equals(r.Citation.File, hit.Citation.File, StringComparison.OrdinalIgnoreCase) &&
                    r.Citation.StartLine <= hit.Citation.EndLine && hit.Citation.StartLine <= r.Citation.EndLine)) continue;
                result.Add(hit);
                if (result.Count == top) break;
            }
            return new(result, examined, indexed, skipped, limited);
        }

        /// <summary>Ξαναδιαβάζει το αρχείο: ίδιο κείμενο στις ίδιες γραμμές, μετακινημένο, αλλαγμένο ή χαμένο.</summary>
        public static CitationState Verify(string root, Citation citation)
        {
            string[]? lines;
            try { lines = ReadLines(ProjectPaths.Resolve(root, citation.File)); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or ArgumentException) { return CitationState.Missing; }
            if (lines == null) return CitationState.Missing;
            long length = (long)citation.EndLine - citation.StartLine + 1;
            if (citation.StartLine < 1 || length <= 0 || length > ChunkLines) return CitationState.Changed;
            int size = (int)length;
            bool At(int start)
            {
                if(start<0||start>lines.Length-size||citation.Quote==null)return false;
                string text=string.Join("\n",lines,start,size);
                return string.Equals(text.Length>1200?text[..1200]:text,citation.Quote,StringComparison.Ordinal)&&HashText(text)==citation.Hash;
            }
            if (At(citation.StartLine - 1)) return CitationState.Verified;
            for (int start = 0; start + size <= lines.Length; start++)
                if (At(start)) return CitationState.Moved;
            return CitationState.Changed;
        }

        // Resolve an actual new range, not merely a matching hash somewhere.
        // Never guess among identical passages or change a stored quote.
        public static CitationRelocation Locate(string root,Citation citation,CancellationToken ct=default)
        {
            ct.ThrowIfCancellationRequested();
            long size=(long)citation.EndLine-citation.StartLine+1;
            if(citation.StartLine<1||size<1||size>ChunkLines||
                string.IsNullOrEmpty(citation.Hash)||citation.Quote==null)
                return new(CitationRelocationState.Changed);
            string[]? lines;
            try{lines=ReadLines(ProjectPaths.Resolve(root,citation.File),ct);}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
            {return new(CitationRelocationState.Missing);}
            if(lines==null)return new(CitationRelocationState.Missing);
            bool At(int index)
            {
                if(index<0||index>lines.Length-size)return false;
                string text=string.Join("\n",lines,index,(int)size);
                return HashText(text)==citation.Hash&&
                    string.Equals(text.Length>1200?text[..1200]:text,citation.Quote,StringComparison.Ordinal);
            }
            if(At(citation.StartLine-1))return new(CitationRelocationState.Unchanged,citation);
            int found=-1;
            for(int i=0;i+size<=lines.Length;i++)
            {
                ct.ThrowIfCancellationRequested();
                if(!At(i))continue;
                if(found>=0)return new(CitationRelocationState.Ambiguous);
                found=i;
            }
            if(found<0)return new(CitationRelocationState.Changed);
            return new(CitationRelocationState.Unique,citation with{StartLine=found+1,EndLine=found+(int)size});
        }
    }

    public sealed record EvidenceEntry(string Id, string ProjectRoot, string Query, Citation Citation, string Note, DateTime AddedUtc);
    internal sealed record EvidenceVerification(EvidenceEntry Entry,CitationState State);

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

        // Explicit relocation is allowed only for the same saved entry and
        // a freshly confirmed, unique exact passage. Retain the note, ID,
        // timestamp, project, query, quote and hash; never edit source files.
        public bool TryRelocate(EvidenceEntry original,Citation target)
        {
            var entries=Load();
            int index=entries.FindIndex(e=>e.Id==original.Id);
            if(index<0||entries[index]!=original)return false;
            var located=Retrieval.Locate(original.ProjectRoot,original.Citation);
            if(located.State!=CitationRelocationState.Unique||located.Target!=target)return false;
            entries[index]=original with{Citation=target};
            JsonFile.Save(_path,entries);
            return true;
        }

        internal static List<EvidenceEntry> ForProject(IEnumerable<EvidenceEntry> entries,string? root)=>
            root==null?entries.ToList():entries.Where(e=>string.Equals(e.ProjectRoot,root,StringComparison.OrdinalIgnoreCase)).ToList();

        internal int PurgeProject(string root,IReadOnlyCollection<string> expectedIds)
        {
            if(string.IsNullOrWhiteSpace(root))throw new ArgumentException("Project required.");
            var all=Load();
            var scoped=ForProject(all,root);
            if(!scoped.Select(e=>e.Id).ToHashSet(StringComparer.Ordinal).SetEquals(expectedIds))
                throw new InvalidOperationException("Evidence scope changed. Refresh before deleting.");
            JsonFile.Save(_path,all.Where(e=>!string.Equals(e.ProjectRoot,root,StringComparison.OrdinalIgnoreCase)).ToList());
            return scoped.Count;
        }

        public void Remove(string id) => JsonFile.Save(_path, Load().Where(e => e.Id != id).ToList());

        public void Purge() { if (System.IO.File.Exists(_path)) System.IO.File.Delete(_path); }

        public string ExportMarkdown() => ExportMarkdown(Load());

        internal static List<EvidenceVerification> VerifyEntries(IEnumerable<EvidenceEntry> entries)=>
            entries.Select(e=>new EvidenceVerification(e,Retrieval.Verify(e.ProjectRoot,e.Citation))).ToList();

        internal static string ExportMarkdown(IEnumerable<EvidenceEntry> entries)=>ExportVerified(VerifyEntries(entries));

        internal static string ExportVerified(IEnumerable<EvidenceVerification> entries)
        {
            var sb = new StringBuilder("# Evidence notebook\n");
            foreach (var item in entries)
            {
                var e=item.Entry;
                var state=item.State;
                sb.Append($"\n## {e.Citation.Label} [{state}]\n\n");
                if (e.Note.Length > 0) sb.Append(e.Note).Append("\n\n");
                sb.Append($"Project: {e.ProjectRoot}\n\nQuery: {e.Query} · {e.AddedUtc:yyyy-MM-dd HH:mm} UTC · sha256-prefix:{e.Citation.Hash}\n\n");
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
