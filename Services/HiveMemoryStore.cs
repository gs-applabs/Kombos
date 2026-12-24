using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Kombos.Services
{
    /// <summary>Μία κοινή, μόνιμη λίστα σύντομων γεγονότων/προτιμήσεων, αποθηκευμένη τοπικά και ενέσιμη
    /// στο system prompt ΚΑΘΕ agent (Claude και κάθε OpenAI-compatible εργαλείο) - αυτό είναι η πραγματική
    /// "συλλογική μνήμη" του Κόμβου ως nexus: κάτι που μαθαίνει ένας agent το ξέρουν όλοι από εκεί και πέρα.</summary>
    public static class HiveMemoryStore
    {
        public static string FilePath => Path.Combine(
            AppPaths.Root, "hive-memory.json");

        public static List<string> Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new List<string>();
                var json = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
            }
            catch { return new List<string>(); }
        }

        public static void Save(List<string> facts)
        {
            try
            {
                var dir = Path.GetDirectoryName(FilePath)!;
                Directory.CreateDirectory(dir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(facts));
            }
            catch { /* ένα αποτυχημένο save μνήμης δεν πρέπει ποτέ να ρίξει την εφαρμογή */ }
        }

        public const int MaxFacts = 500, MaxFactChars = 2000;

        public static string Export(List<string> facts) =>
            JsonSerializer.Serialize(facts.Select(Lab.Redactor.Clean), new JsonSerializerOptions { WriteIndented = true });

        /// <summary>Συγχώνευση εξαγμένης μνήμης: μόνο λίστα από κείμενα, χωρίς διπλά και με όρια (η μνήμη στέλνεται σε κάθε αίτημα).</summary>
        public static List<string> Merge(List<string> facts, string json)
        {
            var imported = JsonSerializer.Deserialize<List<string?>>(json) ?? new List<string?>();
            var merged = facts.ToList();
            var seen = new HashSet<string>(facts, StringComparer.OrdinalIgnoreCase);
            foreach (var item in imported)
            {
                var fact = item?.Trim() ?? "";
                if (fact.Length is 0 or > MaxFactChars || merged.Count >= MaxFacts) continue;
                if (seen.Add(fact)) merged.Add(fact);
            }
            return merged;
        }

        public static List<string> Add(List<string> facts, string fact)
        {
            fact = fact.Trim();
            if (string.IsNullOrEmpty(fact)) return facts;
            var updated = facts.Where(f => !string.Equals(f, fact, StringComparison.OrdinalIgnoreCase)).Append(fact).ToList();
            Save(updated);
            return updated;
        }
    }
}
