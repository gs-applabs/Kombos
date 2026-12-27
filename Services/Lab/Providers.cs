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
            try
            {
                var rules=JsonFile.Load<RoutingRules>(path ?? DefaultPath) ?? new RoutingRules();
                rules.Preferred ??= new();
                return rules;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { return new RoutingRules(); }
        }

        public void Save(string? path = null) => JsonFile.Save(path ?? DefaultPath, this);

        /// <summary>Πρώτα το τοπικό (αν υπάρχει και ζητήθηκε), μετά οι προτιμήσεις της εργασίας, μετά οι υπόλοιποι.
        /// Ποτέ πάροχος που δεν είναι διαθέσιμος.</summary>
        public List<string> Order(string task, IReadOnlyList<string> available, bool localAvailable)
        {
            var preferred = Preferred?.GetValueOrDefault(task) ?? new List<string>();
            var eligible = available.Where(p => !string.IsNullOrWhiteSpace(p) &&
                (p != Local || localAvailable)).Distinct(StringComparer.Ordinal).ToArray();
            IEnumerable<string> order = preferred.Where(p => eligible.Contains(p,StringComparer.Ordinal) || (p == Local && localAvailable));
            if (localAvailable && LocalFirst) order = new[] { Local }.Concat(order);
            order = order.Concat(eligible);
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

        internal static List<string> ParseModels(string json)
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return new();
            return data.EnumerateArray()
                .Select(m => m.ValueKind == JsonValueKind.Object && m.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() : null)
                .Where(id => LocalGatewayClient.ValidModel(id)).Select(id => id!).ToList();
        }
    }

    // Billing evidence is user-reconciled, not an API quote, estimate or
    // independently verified invoice. Unknown is represented by null, never 0.
    public sealed record EvalBilling(decimal Amount,string Currency,string Source,DateTime RecordedUtc)
    {
        public bool IsValid=>Amount is >=0 and <=1000000000m &&
            Currency is {Length:3}&&Currency.All(c=>c is >= 'A' and <= 'Z')&&
            Source is "invoice" or "usage_dashboard"&&RecordedUtc.Kind==DateTimeKind.Utc;
    }

    public sealed record EvalBillingTotal(string Currency,decimal Amount,int RecordedCalls);
    public sealed record EvalBillingCoverage(int RecordedCalls,int TotalCalls,IReadOnlyList<EvalBillingTotal> Totals);

    public sealed class EvalResult
    {
        public string Workload { get; set; } = "";
        public int Prompt { get; set; }
        public string Provider { get; set; } = "";
        public string RequestedModel { get; set; } = "";
        public EvalBilling? Billing { get; set; }
        public DateTime AtUtc { get; set; }
        public bool Success { get; set; }
        public long Milliseconds { get; set; }
        public long InputTokens { get; set; }
        public long OutputTokens { get; set; }
        public string Reply { get; set; } = "";
        /// <summary>Βαθμός 1-5 που δίνει μόνο ο χρήστης· 0 = αβαθμολόγητο. Η εφαρμογή δεν βαθμολογεί ποτέ μόνη της.</summary>
        public int Rating { get; set; }
    }

    public sealed record EvalSummary(string Provider, int Runs, int Succeeded, long MedianMilliseconds, long Tokens, double? AverageRating, string RequestedModel = "");

    /// <summary>KOM-03 / R45-KOM-03: ίδιες ερωτήσεις του χρήστη σε επιλεγμένους παρόχους, μόνο με πραγματικές κλήσεις.</summary>
    internal static class Evaluation
    {
        public const int MaxCalls = 50, MaxPromptChars = 20_000;

        public static async Task<List<EvalResult>> RunAsync(string workload, IReadOnlyList<string> prompts, IReadOnlyList<string> providers,
            Func<string, string, CancellationToken, Task<(string Reply, long In, long Out)>> call,
            Func<int, bool> approve, CancellationToken ct = default, Action<EvalResult>? onResult = null,
            IReadOnlyDictionary<string,string>? requestedModels=null)
        {
            ct.ThrowIfCancellationRequested();
            if (prompts.Any(p => string.IsNullOrWhiteSpace(p) || p.Length > MaxPromptChars))
                throw new ArgumentException("Each evaluation prompt must contain 1-20000 characters.");
            int calls = checked(prompts.Count * providers.Count);
            if (calls == 0) throw new ArgumentException("Add at least one prompt and one provider.");
            if (calls > MaxCalls) throw new ArgumentException($"At most {MaxCalls} calls per evaluation ({calls} requested).");
            var models=requestedModels==null?new Dictionary<string,string>():
                requestedModels.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
            if(requestedModels!=null&&providers.Any(p=>!models.TryGetValue(p,out var model)||string.IsNullOrWhiteSpace(model)))
                throw new ArgumentException("Every selected provider needs a requested model.");
            var results = new List<EvalResult>();
            if (!approve(calls)) return results;
            ct.ThrowIfCancellationRequested();
            for (int i = 0; i < prompts.Count; i++)
                foreach (var provider in providers)
                {
                    ct.ThrowIfCancellationRequested();
                    var model=Redactor.Clean(models.GetValueOrDefault(provider)??"");
                    var result = new EvalResult { Workload = workload, Prompt = i + 1, Provider = provider,
                        RequestedModel=model.Length>256?model[..256]:model,AtUtc = DateTime.UtcNow };
                    var watch = Stopwatch.StartNew();
                    try
                    {
                        var (reply, input, output) = await call(provider, prompts[i], ct);
                        ct.ThrowIfCancellationRequested();
                        result.Success = !string.IsNullOrWhiteSpace(reply);
                        var cleaned = Redactor.Clean(reply);
                        result.Reply = cleaned.Length > 8000 ? cleaned[..8000] : cleaned;
                        result.InputTokens = input;
                        result.OutputTokens = output;
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                    catch (Exception) { result.Success = false; }   // τα μηνύματα παρόχου δεν αποθηκεύονται
                    ct.ThrowIfCancellationRequested();
                    result.Milliseconds = watch.ElapsedMilliseconds;
                    results.Add(result);
                    // Persist or surface each completed call before another provider is contacted.
                    // A storage failure is not a provider failure; propagate it to stop the batch.
                    onResult?.Invoke(result);
                }
            return results;
        }

        public static List<EvalSummary> Summarize(IEnumerable<EvalResult> results) =>
            results.GroupBy(r => (r.Provider,Model:r.RequestedModel??"")).Select(group =>
            {
                var times = group.Where(r => r.Success).Select(r => r.Milliseconds).OrderBy(t => t).ToList();
                var median = times.Count == 0 ? 0 : (times[(times.Count - 1) / 2] + times[times.Count / 2]) / 2;
                var rated = group.Where(r => r.Success && r.Rating is >= 1 and <= 5).Select(r => r.Rating).ToList();
                return new EvalSummary(group.Key.Provider, group.Count(), times.Count, median,
                    group.Sum(r => r.InputTokens + r.OutputTokens), rated.Count == 0 ? null : rated.Average(),group.Key.Model);
            }).OrderBy(s => s.Provider, StringComparer.OrdinalIgnoreCase).ThenBy(s=>s.RequestedModel,StringComparer.Ordinal).ToList();

        internal static EvalBilling CreateBilling(string amount,string currency,string source,CultureInfo culture)
        {
            // No grouping separators: 1,000 must not be silently interpreted
            // as either one or one thousand across locales.
            const NumberStyles style=NumberStyles.AllowDecimalPoint;
            if(!decimal.TryParse(amount.Trim(),style,culture,out var value)&&
                !decimal.TryParse(amount.Trim(),style,CultureInfo.InvariantCulture,out value))
                throw new ArgumentException("Enter a non-negative billed amount without grouping separators.");
            var evidence=new EvalBilling(value,currency.Trim().ToUpperInvariant(),source,DateTime.UtcNow);
            if(!evidence.IsValid)throw new ArgumentException("Invalid billing amount, currency code or evidence source.");
            return evidence;
        }

        internal static EvalBillingCoverage BillingCoverage(IEnumerable<EvalResult> results)
        {
            var rows=results.ToList();
            var known=rows.Where(r=>r.Billing is {IsValid:true}).Select(r=>r.Billing!).ToList();
            var totals=known.GroupBy(b=>b.Currency,StringComparer.Ordinal).OrderBy(g=>g.Key,StringComparer.Ordinal)
                .Select(g=>new EvalBillingTotal(g.Key,g.Sum(b=>b.Amount),g.Count())).ToList();
            return new(known.Count,rows.Count,totals);
        }

        public static string ToCsv(IEnumerable<EvalResult> results)
        {
            static string Cell(string value)
            {
                value = Redactor.Clean(value);
                var first = value.TrimStart();
                // Spreadsheet applications may interpret a formula after leading whitespace.
                // Preserve the text, but force a literal cell for either case.
                if (value.Length > 0 && (char.IsControl(value[0]) ||
                    first.Length > 0 && "=+-@".Contains(first[0]))) value = "'" + value;
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            }
            var sb = new StringBuilder("workload,prompt,provider,requested_model,at_utc,success,milliseconds,input_tokens,output_tokens,rating,reply,billed_amount_user_reported,billing_currency,billing_source,billing_recorded_utc\n");
            foreach (var r in results)
            {
                var billing=r.Billing is {IsValid:true}?r.Billing:null;
                sb.Append(string.Join(",", Cell(r.Workload), r.Prompt.ToString(CultureInfo.InvariantCulture), Cell(r.Provider),Cell(r.RequestedModel??""),
                    r.AtUtc.ToString("O", CultureInfo.InvariantCulture), r.Success ? "true" : "false", r.Milliseconds.ToString(CultureInfo.InvariantCulture),
                    r.InputTokens.ToString(CultureInfo.InvariantCulture), r.OutputTokens.ToString(CultureInfo.InvariantCulture),
                    r.Rating.ToString(CultureInfo.InvariantCulture), Cell(r.Reply),
                    billing?.Amount.ToString(CultureInfo.InvariantCulture)??"",Cell(billing?.Currency??""),
                    Cell(billing?.Source??""),billing?.RecordedUtc.ToString("O",CultureInfo.InvariantCulture)??"")).Append('\n');
            }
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
        // Reload the current snapshot before saving. A stale selection or
        // ambiguous legacy identity must never update a different call.
        internal List<EvalResult> RecordBilling(EvalResult selected,EvalBilling? billing)
        {
            if(billing!=null&&!billing.IsValid)throw new ArgumentException("Invalid billing evidence.");
            var rows=Load();
            var matches=rows.Where(r=>SameCall(r,selected)).ToList();
            if(matches.Count!=1||matches[0].Billing!=selected.Billing)
                throw new InvalidOperationException("The selected call or its billing evidence changed. Reload the evaluation.");
            matches[0].Billing=billing;
            Save(rows);
            return rows;
        }

        internal static bool SameCall(EvalResult a,EvalResult b)=>
            a.Workload==b.Workload&&a.Prompt==b.Prompt&&a.Provider==b.Provider&&
            a.RequestedModel==b.RequestedModel&&a.AtUtc==b.AtUtc;

        public void Purge() { if (File.Exists(_path)) File.Delete(_path); }
    }
}
