using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Kombos.Models;

namespace Kombos.Services
{
    public class GatewayRequestLogEntry
    {
        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
        public string Agent { get; set; } = "";
        public bool Success { get; set; }
        public string Note { get; set; } = "";
    }

    /// <summary>Ένας agent στη σειρά προτεραιότητας δρομολόγησης - BaseUrl null σημαίνει Claude (χρησιμοποιεί
    /// τον δικό του client, όχι το γενικό OpenAI-compatible), αλλιώς OpenAI-compatible endpoint.</summary>
    public record GatewayAgentEntry(string Name, string ApiKey, string? BaseUrl, string? Model);

    /// <summary>"Κόμβος Gateway" (v4.6.0, ιδέα εμπνευσμένη από το OmniRoute - https://github.com/diegosouzapw/OmniRoute,
    /// MIT) - τοπική HTTP πύλη, OpenAI-compatible <c>/v1/chat/completions</c> endpoint. Δρομολογεί αυτόματα σε
    /// όποιο ήδη-αποθηκευμένο agent του Κόμβου είναι διαθέσιμο, με αυτόματο fallback στον επόμενο αν ο πρώτος
    /// αποτύχει (rate limit/quota/δίκτυο) - το ίδιο πνεύμα με το "automatic fallback across providers" του
    /// OmniRoute, αλλά ρυθμισμένο εξ ολοκλήρου μέσα από το ήδη υπάρχον, φιλικό GUI του Κόμβου (Ρυθμίσεις →
    /// Συμπεριφορά) αντί για .env αρχεία/CLI/Docker/ξεχωριστό dashboard.
    /// ΑΣΦΑΛΕΙΑ: ακούει ΜΟΝΟ σε 127.0.0.1 (loopback) - ποτέ "+" ή 0.0.0.0, άρα ποτέ προσβάσιμο από άλλη
    /// συσκευή στο δίκτυο. Δεν αντιγράφει κώδικα από το OmniRoute (MIT license θα το επέτρεπε, αλλά η
    /// αρχιτεκτονική/γλώσσα είναι εντελώς διαφορετική - Node.js εκεί, C#/.NET εδώ) - μόνο η ΙΔΕΑ της ενιαίας
    /// τοπικής πύλης με αυτόματο fallback υλοποιήθηκε από την αρχή.</summary>
    public class GatewayServer : IDisposable
    {
        private readonly Func<List<GatewayAgentEntry>> _getPriorityAgents;
        private readonly Action<GatewayRequestLogEntry> _onRequestLogged;
        private readonly Func<GatewayAgentEntry,string,List<ChatTurn>,CancellationToken,Task<ClaudeResult>> _send;
        private readonly TimeSpan _requestDeadline;
        private readonly Func<HttpListenerContext,object,Task> _writeSuccess;
        private readonly string? _accessTokenHash;
        /// <summary>Ονομασμένοι πελάτες με δικά τους δικαιώματα· αν υπάρχει έστω ένας, απαιτείται token.</summary>
        public IReadOnlyList<GatewayClientGrant> Clients { get; init; } = Array.Empty<GatewayClientGrant>();
        // Once credential-based access has been enabled, removal of the last
        // credential must not silently restore anonymous provider access.
        public bool RequireAuthorization { get; init; }
        private readonly GatewayAttemptBudget _attemptBudget;
        private readonly int _attemptsPerHour;
        private readonly string? _localModel;
        private readonly Func<string,string,List<ChatTurn>,CancellationToken,Task<ClaudeResult>> _sendLocal;
        private readonly object _lifecycle = new();
        private HttpListener? _listener;
        private CancellationTokenSource? _cts;

        /// <summary>Όρια (v4.9.7): μέγιστο μέγεθος body και μέγιστος αριθμός ταυτόχρονων requests - πέρα από αυτά 413 / 503.</summary>
        public const int MaxBodyBytes = 1_000_000;
        public const int MaxConcurrentRequests = 8;
        private readonly SemaphoreSlim _slots = new(MaxConcurrentRequests, MaxConcurrentRequests);

        public bool IsRunning => _listener?.IsListening == true;
        public int Port { get; private set; }

        public GatewayServer(Func<List<GatewayAgentEntry>> getPriorityAgents, Action<GatewayRequestLogEntry> onRequestLogged, string? accessTokenHash = null)
            : this(getPriorityAgents,onRequestLogged,SendProviderAsync,TimeSpan.FromSeconds(90), accessTokenHash: accessTokenHash) { }

        internal GatewayServer(Func<List<GatewayAgentEntry>> getPriorityAgents, Action<GatewayRequestLogEntry> onRequestLogged,
            string? accessTokenHash, GatewayAttemptBudget attemptBudget, int attemptsPerHour, string? localModel = null)
            : this(getPriorityAgents,onRequestLogged,SendProviderAsync,TimeSpan.FromSeconds(90), accessTokenHash:accessTokenHash, attemptBudget:attemptBudget, attemptsPerHour:attemptsPerHour, localModel:localModel) { }

        internal GatewayServer(Func<List<GatewayAgentEntry>> getPriorityAgents, Action<GatewayRequestLogEntry> onRequestLogged,
            Func<GatewayAgentEntry,string,List<ChatTurn>,CancellationToken,Task<ClaudeResult>> send, TimeSpan requestDeadline,
            Func<HttpListenerContext,object,Task>? writeSuccess = null, string? accessTokenHash = null,
            GatewayAttemptBudget? attemptBudget = null, int attemptsPerHour = 0, string? localModel = null,
            Func<string,string,List<ChatTurn>,CancellationToken,Task<ClaudeResult>>? sendLocal = null)
        {
            _getPriorityAgents = getPriorityAgents;
            _onRequestLogged = onRequestLogged;
            _send = send;
            if(requestDeadline <= TimeSpan.Zero)throw new ArgumentOutOfRangeException(nameof(requestDeadline));
            _requestDeadline = requestDeadline;
            _writeSuccess = writeSuccess ?? WriteJsonAsync;
            _accessTokenHash = accessTokenHash;
            _attemptBudget = attemptBudget ?? new GatewayAttemptBudget();
            _attemptsPerHour = Math.Clamp(attemptsPerHour, 0, 10000);
            _localModel = LocalGatewayClient.ValidModel(localModel) ? localModel : null;
            _sendLocal = sendLocal ?? LocalGatewayClient.SendAsync;
        }
        public static string CreateAccessToken() => Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        public static string HashAccessToken(string token) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        internal static bool IsAuthorized(string? expectedHash, string[]? headers)
        {
            if (string.IsNullOrEmpty(expectedHash)) return true;
            if (headers == null || headers.Length != 1 ||
                !System.Net.Http.Headers.AuthenticationHeaderValue.TryParse(headers[0], out var header) ||
                !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
                header.Parameter is not { Length: 64 } token) return false;
            try {
                var expected = Convert.FromHexString(expectedHash);
                var actual = Convert.FromHexString(HashAccessToken(token));
                return expected.Length == 32 && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(expected, actual);
            } catch (FormatException) { return false; }
        }

        internal const string LocalFirstRoute="kombos-local-first";
        private static readonly GatewayClientGrant FullAccess = new("", "", true, true);

        // A new hybrid route is never implicitly granted to legacy anonymous
        // clients. The caller must explicitly select it and have both grants.
        private bool CanUseLocalFirst(GatewayClientGrant grant)=>
            grant.AllowLocal&&grant.AllowRemote&&
            (!string.IsNullOrEmpty(_accessTokenHash)||Clients.Count>0);

        private IEnumerable<(GatewayAgentEntry Agent,bool Local)> Candidates(bool localOnly,bool localFirst,CancellationToken ct)
        {
            if(localOnly||localFirst)
            {
                ct.ThrowIfCancellationRequested();
                yield return (new GatewayAgentEntry(LocalGatewayClient.RouteName,"",LocalGatewayClient.Endpoint,_localModel),true);
                if(localOnly)yield break;
            }
            // Iterator: the remote provider snapshot is not even requested if
            // the local attempt succeeded or the request was cancelled.
            ct.ThrowIfCancellationRequested();
            foreach(var agent in _getPriorityAgents())
            {
                ct.ThrowIfCancellationRequested();
                yield return (agent,false);
            }
        }

        /// <summary>Το δικαίωμα του αιτήματος ή null. Το γενικό token δίνει πλήρη πρόσβαση· χωρίς κανένα token και
        /// κανέναν πελάτη ισχύει η παλιά ανοιχτή loopback λειτουργία μόνο αν δεν απαιτείται εξουσιοδότηση.</summary>
        private GatewayClientGrant? Authorize(string[]? headers)
        {
            if (string.IsNullOrEmpty(_accessTokenHash) && Clients.Count == 0 && !RequireAuthorization) return FullAccess;
            if (!string.IsNullOrEmpty(_accessTokenHash) && IsAuthorized(_accessTokenHash, headers)) return FullAccess;
            foreach (var client in Clients)
                if (!string.IsNullOrEmpty(client.TokenHash) && IsAuthorized(client.TokenHash, headers)) return client;
            return null;
        }

        /// <summary>Only loopback host names, optionally with a numeric port.</summary>
        internal static bool IsLoopbackHost(string? host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            int colon = host.IndexOf(':');
            if (colon >= 0 && !ushort.TryParse(host.AsSpan(colon + 1), System.Globalization.NumberStyles.None, null, out _)) return false;
            var name = colon < 0 ? host : host[..colon];
            return name == "127.0.0.1" || name.Equals("localhost", StringComparison.OrdinalIgnoreCase);
        }

        private static Task<ClaudeResult> SendProviderAsync(GatewayAgentEntry agent,string systemPrompt,List<ChatTurn> history,CancellationToken ct) =>
            agent.BaseUrl == null
                ? new ClaudeClient { ApiKey = agent.ApiKey }.SendAsync(systemPrompt, history, cancellationToken: ct)
                : OpenAiCompatibleClient.SendAsync(agent.BaseUrl, agent.Model!, agent.ApiKey, systemPrompt, history, ct);

        public bool TryStart(int port, out string? error)
        {
            lock (_lifecycle)
            {
                Stop();
                if (port is < 1 or > 65535) { error = "Invalid port."; return false; }
                var listener = new HttpListener();
                try
                {
                    listener.Prefixes.Add($"http://127.0.0.1:{port}/");
                    listener.Start();
                    var cts = new CancellationTokenSource();
                    _listener = listener;
                    _cts = cts;
                    Port = port;
                    var token = cts.Token;
                    _ = Task.Run(() => AcceptLoopAsync(listener, token));
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    listener.Close();
                    error = ex.Message;
                    return false;
                }
            }
        }

        public void Stop()
        {
            lock (_lifecycle)
            {
                var listener = _listener;
                var cts = _cts;
                _listener = null;
                _cts = null;
                Port = 0;
                try { cts?.Cancel(); } finally
                {
                    try { listener?.Close(); } catch { }
                    cts?.Dispose();
                }
            }
        }

        public void Dispose() => Stop();

        private async Task AcceptLoopAsync(HttpListener listener, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await listener.GetContextAsync(); }
                catch { break; } // ο listener σταμάτησε (Stop() κλήθηκε)
                if (!_slots.Wait(0))
                {
                    await RejectBusyAsync(ctx); // πολλά ταυτόχρονα requests: άμεση απάντηση 503, χωρίς δουλειά
                    continue;
                }
                // Never pass the cancellation token to Task.Run: a cancelled queued
                // delegate would skip finally and leak the concurrency permit.
                _ = Task.Run(async () =>
                {
                    try { await HandleRequestAsync(ctx, ct); }
                    finally { try { ctx.Response.Close(); } catch { } _slots.Release(); }
                });
            }
        }

        private static async Task RejectBusyAsync(HttpListenerContext ctx)
        {
            try
            {
                ctx.Response.StatusCode = 503;
                await WriteJsonAsync(ctx, new { error = "Too many concurrent requests." });
            }
            catch { /* ο πελάτης έφυγε */ }
        }

        /// <summary>Διαβάζει το body με άνω όριο· επιστρέφει null αν το ξεπερνά (δεν φορτώνεται ποτέ ολόκληρο στη μνήμη).</summary>
        internal static async Task<string?> ReadBodyLimitedAsync(Stream input, int maxBytes, CancellationToken ct = default)
        {
            using var ms = new MemoryStream();
            var buffer = new byte[16 * 1024];
            int n;
            // Η ανάγνωση σώματος του HttpListener δεν διακόπτεται από το token όσο εκκρεμεί: χωρίς το WaitAsync
            // ένας πελάτης που σταματά στη μέση κρατά τη θέση του πέρα από την προθεσμία του αιτήματος.
            while ((n = await input.ReadAsync(buffer.AsMemory(), ct).AsTask().WaitAsync(ct)) > 0)
            {
                if (ms.Length + n > maxBytes) return null;
                ms.Write(buffer, 0, n);
            }
            return new UTF8Encoding(false, true).GetString(ms.ToArray());
        }

        private async Task HandleRequestAsync(HttpListenerContext ctx, CancellationToken shutdown)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(shutdown);
            deadline.CancelAfter(_requestDeadline);
            var ct = deadline.Token;
            try
            {
                // Πριν από οτιδήποτε άλλο: η πύλη απαντά μόνο στα δικά της loopback ονόματα. Μια σελίδα που
                // στρέφει το δικό της όνομα στο 127.0.0.1 (DNS rebinding) στέλνει εκείνο το όνομα στο Host.
                if (!IsLoopbackHost(ctx.Request.UserHostName))
                {
                    ctx.Response.StatusCode = 403;
                    await WriteJsonAsync(ctx, new { error = "Unexpected Host header." });
                    return;
                }
                var discover = ctx.Request.Url?.AbsolutePath == "/v1/models" && ctx.Request.HttpMethod == "GET";
                if (!discover && (ctx.Request.Url?.AbsolutePath != "/v1/chat/completions" || ctx.Request.HttpMethod != "POST"))
                {
                    ctx.Response.StatusCode = 404;
                    await WriteJsonAsync(ctx, new { error = "Supported endpoints: GET /v1/models, POST /v1/chat/completions." });
                    return;
                }

                // Προστασία από CSRF/κατάχρηση: μια ιστοσελίδα του browser δεν πρέπει να μπορεί να ξοδέψει τα αποθηκευμένα κλειδιά.
                // Browser fetch metadata is another explicit browser signal even
                // if an intermediary omitted Origin. Native loopback clients are
                // still allowed; this does not authenticate local processes.
                if (!string.IsNullOrEmpty(ctx.Request.Headers["Origin"]) ||
                    ctx.Request.Headers["Sec-Fetch-Site"] != null ||
                    ctx.Request.Headers["Sec-Fetch-Mode"] != null)
                {
                    ctx.Response.StatusCode = 403;
                    await WriteJsonAsync(ctx,new {error="Browser requests are not allowed."});
                    return;
                }
                if (!discover && CheckRequestSafety(ctx.Request.Headers["Origin"], ctx.Request.ContentType, ctx.Request.ContentLength64) is { } unsafeRequest)
                {
                    ctx.Response.StatusCode = unsafeRequest.Status;
                    await WriteJsonAsync(ctx, new { error = unsafeRequest.Error });
                    return;
                }

                var grant = Authorize(ctx.Request.Headers.GetValues("Authorization"));
                if (grant == null)
                {
                    ctx.Response.StatusCode = 401;
                    ctx.Response.Headers["WWW-Authenticate"] = "Bearer";
                    await WriteJsonAsync(ctx, new { error = "Local gateway authorization required." });
                    return;
                }
                if (discover)
                {
                    if (ctx.Request.HasEntityBody)
                    {
                        ctx.Response.StatusCode = 400;
                        await WriteJsonAsync(ctx, new { error = "Model discovery does not accept a body." });
                        return;
                    }
                    // Advertise the actual routing contract: one automatic virtual
                    // model, not provider-specific choices that the gateway cannot honor.
                    // Discovery must never call providers or expose stored credentials.
                    ct.ThrowIfCancellationRequested();
                    var configured = grant.AllowRemote && _getPriorityAgents().Count > 0;
                    ct.ThrowIfCancellationRequested();
                    var models = new List<object>();
                    if (configured)
                        models.Add(new { id = "kombos-auto", @object = "model", created = 0, owned_by = "kombos" });
                    if (_localModel != null && grant.AllowLocal)
                        models.Add(new { id = LocalGatewayClient.RouteName, @object = "model", created = 0, owned_by = "local" });
                    if(configured&&_localModel!=null&&CanUseLocalFirst(grant))
                        models.Add(new {id=LocalFirstRoute,@object="model",created=0,owned_by="kombos"});
                    ctx.Response.Headers["Cache-Control"] = "no-store";
                    await WriteJsonAsync(ctx, new { @object = "list", data = models });
                    return;
                }

                if (ctx.Request.ContentLength64 > MaxBodyBytes)
                {
                    ctx.Response.StatusCode = 413;
                    await WriteJsonAsync(ctx, new { error = $"Request body too large (max {MaxBodyBytes} bytes)." });
                    return;
                }
                var bodyText = await ReadBodyLimitedAsync(ctx.Request.InputStream, MaxBodyBytes, ct);
                if (bodyText == null)
                {
                    ctx.Response.StatusCode = 413;
                    await WriteJsonAsync(ctx, new { error = $"Request body too large (max {MaxBodyBytes} bytes)." });
                    return;
                }
                using var doc = JsonDocument.Parse(bodyText);
                var root = doc.RootElement;
                RejectDuplicateFields(root);
                if (root.ValueKind != JsonValueKind.Object)
                    throw new JsonException("Expected object.");

                // Do not silently drop requested capabilities or route a named model to
                // a different paid provider. Omitted model remains a legacy auto route.
                foreach (var property in root.EnumerateObject())
                {
                    if (property.Name is not ("model" or "messages" or "stream"))
                    {
                        ctx.Response.StatusCode = 400;
                        await WriteJsonAsync(ctx, new { error = "Unsupported completion option: " + property.Name });
                        return;
                    }
                }
                bool localOnly = false, localFirst=false;
                if (root.TryGetProperty("model", out var requestedModel))
                {
                    if (requestedModel.ValueKind != JsonValueKind.String ||
                        requestedModel.GetString() is not ("kombos-auto" or LocalGatewayClient.RouteName or LocalFirstRoute))
                    {
                        ctx.Response.StatusCode = 400;
                        await WriteJsonAsync(ctx, new { error = "Supported routes: kombos-auto, configured kombos-local and authorized kombos-local-first." });
                        return;
                    }
                    localOnly = requestedModel.GetString() == LocalGatewayClient.RouteName;
                    localFirst = requestedModel.GetString() == LocalFirstRoute;
                }

                if (localFirst ? !CanUseLocalFirst(grant) : localOnly ? !grant.AllowLocal : !grant.AllowRemote)
                {
                    ctx.Response.StatusCode = 403;
                    await WriteJsonAsync(ctx, new { error = "This client is not allowed to use that route." });
                    return;
                }

                if((localOnly||localFirst)&&_localModel==null)
                {
                    ctx.Response.StatusCode=503;
                    await WriteJsonAsync(ctx,new {error="Local model is not configured."});
                    return;
                }

                // This endpoint implements a single JSON completion, not SSE.
                // Reject unsupported streaming before provider selection or billing.
                if (root.TryGetProperty("stream", out var stream) &&
                    stream.ValueKind != JsonValueKind.False)
                {
                    ctx.Response.StatusCode = 400;
                    await WriteJsonAsync(ctx, new { error = "Streaming is not supported by this gateway." });
                    return;
                }

                var history = new List<ChatTurn>();
                var systemMessages = new List<string>();
                if (root.TryGetProperty("messages", out var messagesEl) && messagesEl.ValueKind == JsonValueKind.Array)
                {
                    if (messagesEl.GetArrayLength() > 256) throw new JsonException("Too many messages.");
                    foreach (var m in messagesEl.EnumerateArray())
                    {
                        if (m.ValueKind != JsonValueKind.Object ||
                            !m.TryGetProperty("role", out var r) || r.ValueKind != JsonValueKind.String ||
                            !m.TryGetProperty("content", out var c) || c.ValueKind != JsonValueKind.String)
                            throw new JsonException("Invalid message.");
                        foreach (var property in m.EnumerateObject())
                            if (property.Name is not ("role" or "content"))
                                throw new JsonException("Unsupported message option.");
                        var role = r.GetString();
                        var content = c.GetString()!;
                        if (role == "system")
                        {
                            // Only leading system messages can be represented by
                            // the provider's separate system-prompt parameter.
                            if (history.Count != 0) throw new JsonException("System message after conversation began.");
                            systemMessages.Add(content);
                            continue;
                        }
                        if (role is not ("user" or "assistant")) throw new JsonException("Unsupported role.");
                        history.Add(new ChatTurn { Role = role, Content = content });
                    }
                }

                if (!history.Exists(m => m.Role == "user"))
                {
                    ctx.Response.StatusCode = 400;
                    await WriteJsonAsync(ctx, new { error = "Λείπει τουλάχιστον ένα μήνυμα χρήστη." });
                    return;
                }

                var systemPrompt = systemMessages.Count == 0 ? "You are a helpful assistant." : string.Join("\n\n", systemMessages);
                ct.ThrowIfCancellationRequested();
                var agents = Candidates(localOnly,localFirst,ct);

                // Aliases of the same provider configuration are not independent fallbacks.
                // Credentials remain in request-local memory and never enter diagnostics.
                var attempted = new HashSet<(string? Endpoint, string? Model, string Key)>();
                foreach (var candidate in agents)
                {
                    var agent=candidate.Agent;
                    if (!attempted.Add((agent.BaseUrl?.TrimEnd('/'), agent.BaseUrl == null ? null : agent.Model, agent.ApiKey))) continue;
                    ct.ThrowIfCancellationRequested();
                    if (!_attemptBudget.TrySpend(_attemptsPerHour))
                    {
                        ctx.Response.StatusCode = 429;
                        await WriteJsonAsync(ctx, new { error = "Local hourly provider-attempt budget exhausted." });
                        return;
                    }
                    ClaudeResult result;
                    try
                    {
                        ct.ThrowIfCancellationRequested();
                        result = candidate.Local
                            ? await _sendLocal(_localModel!, systemPrompt, history, ct)
                            : await _send(agent,systemPrompt,history,ct);
                        ct.ThrowIfCancellationRequested();
                        // A blank completion is not a successful answer. In particular,
                        // the explicit local route must fail locally, never select remote providers.
                        if (string.IsNullOrWhiteSpace(result.ReplyText)) throw new InvalidDataException("Empty completion.");
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                    catch (Exception)
                    {
                        // Some transports surface cancellation as IOException or another generic failure.
                        // Never bill a fallback or report provider failure after our deadline.
                        ct.ThrowIfCancellationRequested();
                        LogSafely(new GatewayRequestLogEntry { Agent = agent.Name, Success = false, Note = ClientNote(grant, "Provider request failed.") });
                        continue;
                    }
                    // A client disconnect or serialization error must not trigger
                    // a second paid request after the provider already succeeded.
                    LogSafely(new GatewayRequestLogEntry { Agent = agent.Name, Success = true, Note = ClientNote(grant, $"{history.Count} μηνύματα") });
                    await _writeSuccess(ctx, new
                    {
                        id = "kombos-" + Guid.NewGuid().ToString("N")[..12],
                        @object = "chat.completion",
                        model = agent.Name,
                        choices = new object[] { new { index = 0, message = new { role = "assistant", content = result.ReplyText }, finish_reason = "stop" } },
                        usage = new { prompt_tokens = result.InputTokens, completion_tokens = result.OutputTokens, total_tokens = result.InputTokens + result.OutputTokens }
                    });
                    return;
                }

                ct.ThrowIfCancellationRequested();
                if(attempted.Count==0)
                {
                    ctx.Response.StatusCode=503;
                    await WriteJsonAsync(ctx,new {error="No configured provider available."});
                    return;
                }
                ctx.Response.StatusCode = 502;
                await WriteJsonAsync(ctx, new { error = localOnly ? "Local provider failed." : "All configured providers failed." });
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                try { ctx.Response.StatusCode = 504; await WriteJsonAsync(ctx, new { error = "Request cancelled or timed out." }); } catch { }
            }
            catch (Exception ex) when (ex is JsonException or DecoderFallbackException)
            {
                try
                {
                    ctx.Response.StatusCode = 400;
                    await WriteJsonAsync(ctx, new { error = "Μη έγκυρο JSON στο σώμα του αιτήματος." });
                }
                catch { /* η σύνδεση μπορεί να έχει ήδη κλείσει */ }
            }
            catch (Exception)
            {
                try
                {
                    ctx.Response.StatusCode = 500;
                    await WriteJsonAsync(ctx, new { error = "Internal gateway error." });
                }
                catch { /* η σύνδεση μπορεί να έχει ήδη κλείσει */ }
            }
        }

        /// <summary>Έλεγχος ασφάλειας ΠΡΙΝ διαβαστεί το σώμα. Επιστρέφει null αν το αίτημα είναι αποδεκτό, αλλιώς (κωδικός, μήνυμα).
        /// • Origin: οι browsers το στέλνουν σε κάθε cross-origin αίτημα· οι πελάτες API (curl, SDK, Open WebUI server-side) όχι. Αν υπάρχει → 403
        ///   (μια ιστοσελίδα δεν πρέπει να χρησιμοποιεί την τοπική πύλη). • Content-Type: μόνο application/json (οι OpenAI-συμβατοί πελάτες
        ///   το στέλνουν πάντα) - αναγκάζει τον browser σε preflight, που η πύλη δεν εγκρίνει ποτέ. • Content-Length: αν δηλώνεται, ≤ MaxBodyBytes.</summary>
        private static string ClientNote(GatewayClientGrant grant, string note) => grant.Name.Length == 0 ? note : grant.Name + " · " + note;

        private void LogSafely(GatewayRequestLogEntry entry)
        {
            try { _onRequestLogged(entry); } catch { /* diagnostics must not retry a paid request */ }
        }

        public static (int Status, string Error)? CheckRequestSafety(string? origin, string? contentType, long contentLength)
        {
            if (!string.IsNullOrEmpty(origin))
                return (403, "Αιτήματα από σελίδες browser (κεφαλίδα Origin) δεν επιτρέπονται στην τοπική πύλη.");
            if (contentType == null || !System.Net.Http.Headers.MediaTypeHeaderValue.TryParse(contentType, out var media) ||
                !string.Equals(media.MediaType, "application/json", StringComparison.OrdinalIgnoreCase) ||
                System.Linq.Enumerable.Any(media.Parameters, p => string.IsNullOrWhiteSpace(p.Value)))
                return (415, "Απαιτείται Content-Type: application/json.");
            if (contentLength > MaxBodyBytes)
                return (413, "Το αίτημα είναι υπερβολικά μεγάλο.");
            return null;
        }

        private static void RejectDuplicateFields(JsonElement element)
        {
            if(element.ValueKind==JsonValueKind.Object)
            {
                var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var field in element.EnumerateObject())
                {
                    if(!names.Add(field.Name))throw new JsonException("Ambiguous request field.");
                    RejectDuplicateFields(field.Value);
                }
            }
            else if(element.ValueKind==JsonValueKind.Array)
                foreach(var item in element.EnumerateArray())RejectDuplicateFields(item);
        }

        private static async Task WriteJsonAsync(HttpListenerContext ctx, object payload)
        {
            var json = JsonSerializer.Serialize(payload);
            var bytes = Encoding.UTF8.GetBytes(json);
            ctx.Response.ContentType = "application/json";
            ctx.Response.ContentLength64 = bytes.Length;
            await ctx.Response.OutputStream.WriteAsync(bytes);
            ctx.Response.OutputStream.Close();
        }
    }
}
