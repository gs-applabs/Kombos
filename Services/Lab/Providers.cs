using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Kombos.Services.Lab
{
    /// <summary>KOM-03: σειρά παρόχων ανά εργασία. Το "local" σημαίνει το τοπικό μοντέλο Ollama.</summary>
    public sealed class RoutingRules
    {
        public const string Local = "local";
        public static readonly string[] Tasks = { "general", "code", "summarize", "translate" };

        public bool LocalFirst { get; set; } = true;
        public Dictionary<string, List<string>> Preferred { get; set; } = new();

        private static string DefaultPath => Path.Combine(AppPaths.Root, "routing-rules.json");

        public static RoutingRules Load(string? path = null)
        {
            try { return JsonFile.Load<RoutingRules>(path ?? DefaultPath) ?? new RoutingRules(); }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { return new RoutingRules(); }
        }

        public void Save(string? path = null) => JsonFile.Save(path ?? DefaultPath, this);

        /// <summary>Πρώτα το τοπικό (αν υπάρχει και ζητήθηκε), μετά οι προτιμήσεις της εργασίας, μετά οι υπόλοιποι.
        /// Ποτέ πάροχος που δεν είναι διαθέσιμος.</summary>
        public List<string> Order(string task, IReadOnlyList<string> available, bool localAvailable)
        {
            var preferred = Preferred.GetValueOrDefault(task) ?? new List<string>();
            IEnumerable<string> order = preferred.Where(p => available.Contains(p) || (p == Local && localAvailable));
            if (localAvailable && LocalFirst) order = new[] { Local }.Concat(order);
            order = order.Concat(available);
            if (localAvailable) order = order.Append(Local);
            return order.Distinct(StringComparer.Ordinal).ToList();
        }
    }

    internal static class LocalCapabilities
    {
        private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false })
        { Timeout = TimeSpan.FromSeconds(3), MaxResponseContentBufferSize = 1024 * 1024 };

        /// <summary>Ποια μοντέλα έχει ήδη το τοπικό Ollama. Δεν κατεβάζει τίποτα· κενή λίστα αν δεν τρέχει.</summary>
        public static async Task<List<string>> ModelsAsync(CancellationToken ct = default)
        {
            try { return ParseModels(await Http.GetStringAsync(LocalGatewayClient.Endpoint + "/models", ct)); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested) { return new(); }
        }

        // The native Linux host distinguishes an unavailable provider from a
        // successful empty catalog. Existing Windows callers retain their old API.
        internal static async Task<List<string>> DiscoverStrictAsync(CancellationToken ct=default)
        {
            var json=await Http.GetStringAsync(LocalGatewayClient.Endpoint+"/models",ct);
            ct.ThrowIfCancellationRequested();
            return ParseStrictModels(json);
        }

        internal static List<string> ParseStrictModels(string json)
        {
            using var doc=JsonDocument.Parse(json);
            if(doc.RootElement.ValueKind!=JsonValueKind.Object||
                !doc.RootElement.TryGetProperty("data",out var data)||data.ValueKind!=JsonValueKind.Array)
                throw new JsonException("Invalid local model catalog.");
            if(data.GetArrayLength()>10000)throw new InvalidDataException("Local model catalog exceeds limit.");
            var models=ParseModels(json).Distinct(StringComparer.Ordinal).ToList();
            if(data.GetArrayLength()>0&&models.Count==0)
                throw new JsonException("No valid local model identifiers.");
            return models;
        }

        internal static List<string> ParseModels(string json)
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return new();
            return data.EnumerateArray()
                .Select(m => m.ValueKind == JsonValueKind.Object && m.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() : null)
                .Where(id => LocalGatewayClient.ValidModel(id)).Select(id => id!).ToList();
        }
    }

    public sealed class EvalResult
    {
        public string Workload { get; set; } = "";
        public int Prompt { get; set; }
        public string Provider { get; set; } = "";
        public DateTime AtUtc { get; set; }
        public bool Success { get; set; }
        public long Milliseconds { get; set; }
        public long InputTokens { get; set; }
        public long OutputTokens { get; set; }
        public string Reply { get; set; } = "";
        /// <summary>Βαθμός 1-5 που δίνει μόνο ο χρήστης· 0 = αβαθμολόγητο. Η εφαρμογή δεν βαθμολογεί ποτέ μόνη της.</summary>
        public int Rating { get; set; }
    }

    public sealed record EvalSummary(string Provider, int Runs, int Succeeded, long MedianMilliseconds, long Tokens, double? AverageRating);

    /// <summary>KOM-03 / R45-KOM-03: ίδιες ερωτήσεις του χρήστη σε επιλεγμένους παρόχους, μόνο με πραγματικές κλήσεις.</summary>
    internal static class Evaluation
    {
        public const int MaxCalls = 50, MaxPromptChars = 20_000;

        public static async Task<List<EvalResult>> RunAsync(string workload, IReadOnlyList<string> prompts, IReadOnlyList<string> providers,
            Func<string, string, CancellationToken, Task<(string Reply, long In, long Out)>> call,
            Func<int, bool> approve, CancellationToken ct = default, Action<EvalResult>? onResult = null)
        {
            ct.ThrowIfCancellationRequested();
            if (prompts.Any(p => string.IsNullOrWhiteSpace(p) || p.Length > MaxPromptChars))
                throw new ArgumentException("Each evaluation prompt must contain 1-20000 characters.");
            int calls = checked(prompts.Count * providers.Count);
            if (calls == 0) throw new ArgumentException("Add at least one prompt and one provider.");
            if (calls > MaxCalls) throw new ArgumentException($"At most {MaxCalls} calls per evaluation ({calls} requested).");
            var results = new List<EvalResult>();
            if (!approve(calls)) return results;
            ct.ThrowIfCancellationRequested();
            for (int i = 0; i < prompts.Count; i++)
                foreach (var provider in providers)
                {
                    ct.ThrowIfCancellationRequested();
                    var result = new EvalResult { Workload = workload, Prompt = i + 1, Provider = provider, AtUtc = DateTime.UtcNow };
                    var watch = Stopwatch.StartNew();
                    try
                    {
                        var (reply, input, output) = await call(provider, prompts[i], ct);
                        result.Success = !string.IsNullOrWhiteSpace(reply);
                        var cleaned = Redactor.Clean(reply);
                        result.Reply = cleaned.Length > 8000 ? cleaned[..8000] : cleaned;
                        result.InputTokens = input;
                        result.OutputTokens = output;
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                    catch (Exception) { result.Success = false; }   // τα μηνύματα παρόχου δεν αποθηκεύονται
                    result.Milliseconds = watch.ElapsedMilliseconds;
                    results.Add(result);
                    // Persist or surface each completed call before another provider is contacted.
                    // A storage failure is not a provider failure; propagate it to stop the batch.
                    onResult?.Invoke(result);
                }
            return results;
        }

        public static List<EvalSummary> Summarize(IEnumerable<EvalResult> results) =>
            results.GroupBy(r => r.Provider).Select(group =>
            {
                var times = group.Where(r => r.Success).Select(r => r.Milliseconds).OrderBy(t => t).ToList();
                var median = times.Count == 0 ? 0 : (times[(times.Count - 1) / 2] + times[times.Count / 2]) / 2;
                var rated = group.Where(r => r.Rating is >= 1 and <= 5).Select(r => r.Rating).ToList();
                return new EvalSummary(group.Key, group.Count(), times.Count, median,
                    group.Sum(r => r.InputTokens + r.OutputTokens), rated.Count == 0 ? null : rated.Average());
            }).OrderBy(s => s.Provider, StringComparer.OrdinalIgnoreCase).ToList();

        public static string ToCsv(IEnumerable<EvalResult> results)
        {
            static string Cell(string value)
            {
                value = Redactor.Clean(value);
                if (value.Length > 0 && "=+-@".Contains(value[0])) value = "'" + value;   // όχι τύποι σε υπολογιστικό φύλλο
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            }
            var sb = new StringBuilder("workload,prompt,provider,at_utc,success,milliseconds,input_tokens,output_tokens,rating,reply\n");
            foreach (var r in results)
                sb.Append(string.Join(",", Cell(r.Workload), r.Prompt.ToString(CultureInfo.InvariantCulture), Cell(r.Provider),
                    r.AtUtc.ToString("O", CultureInfo.InvariantCulture), r.Success ? "true" : "false", r.Milliseconds.ToString(CultureInfo.InvariantCulture),
                    r.InputTokens.ToString(CultureInfo.InvariantCulture), r.OutputTokens.ToString(CultureInfo.InvariantCulture),
                    r.Rating.ToString(CultureInfo.InvariantCulture), Cell(r.Reply))).Append('\n');
            return sb.ToString();
        }
    }

    internal sealed class EvalStore
    {
        public const int MaxStored = 500;
        private readonly string _path;
        public EvalStore(string? path = null) => _path = path ?? Path.Combine(AppPaths.Root, "eval-results.json");
        public List<EvalResult> Load() => JsonFile.Load<List<EvalResult>>(_path) ?? new();
        public void Save(List<EvalResult> results) => JsonFile.Save(_path, results.TakeLast(MaxStored).ToList());
        public void Purge() { if (File.Exists(_path)) File.Delete(_path); }
    }
}
