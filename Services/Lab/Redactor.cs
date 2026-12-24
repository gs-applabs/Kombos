using System.Text.RegularExpressions;

namespace Kombos.Services.Lab
{
    /// <summary>Απόκρυψη γνωστών μορφών κλειδιών και κωδικών πριν φύγει κείμενο προς πάροχο από ροή εργασίας ή
    /// εξαχθεί σε αρχείο. Πιάνει μόνο αναγνωρίσιμες μορφές· δεν είναι εγγύηση ότι δεν μένει κανένα μυστικό.</summary>
    internal static class Redactor
    {
        public const string Mask = "[REDACTED]";

        private static readonly Regex[] Whole =
        {
            new(@"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(-----END [A-Z ]*PRIVATE KEY-----|\z)", RegexOptions.Compiled),
            new(@"\b(sk-[A-Za-z0-9_-]{16,}|AIza[0-9A-Za-z_-]{30,}|gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{30,}|AKIA[0-9A-Z]{16}|xox[baprs]-[A-Za-z0-9-]{10,}|gsk_[A-Za-z0-9]{20,}|hf_[A-Za-z0-9]{30,})", RegexOptions.Compiled),
            new(@"\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}", RegexOptions.Compiled),
        };

        // Κρατά το όνομα του πεδίου και κρύβει μόνο την τιμή.
        private static readonly Regex Assigned = new(
            @"(?i)\b((?:api[_-]?key|secret|token|password|passwd|pwd|κωδικός)[""']?\s*[:=]\s*[""']?|bearer\s+)([^\s""',;]{8,})", RegexOptions.Compiled);

        public static string Clean(string text)
        {
            foreach (var pattern in Whole) text = pattern.Replace(text, Mask);
            return Assigned.Replace(text, m => m.Groups[2].Value.StartsWith(Mask) ? m.Value : m.Groups[1].Value + Mask);
        }
    }
}
