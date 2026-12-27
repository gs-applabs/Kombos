using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Kombos.Services
{
    public record ReleaseInfo(string Tag, string Version, string HtmlUrl);

    public class UpdateNoticeState
    {
        public string ETag { get; set; } = "";
        public string LatestTag { get; set; } = "";
        public string LatestUrl { get; set; } = "";
        /// <summary>Η τελευταία έκδοση για την οποία ο χρήστης ειδοποιήθηκε (μία φορά ανά έκδοση).</summary>
        public string NotifiedVersion { get; set; } = "";
        public DateTime LastCheckUtc { get; set; }
    }

    /// <summary>Αποθηκεύει ETag + "ποια έκδοση είπαμε ήδη στον χρήστη" σε ένα μικρό JSON (%AppData%\Kombos).</summary>
    public class UpdateNoticeStore
    {
        // All check/presentation state transactions are serialized in this process.
        private static readonly object Gate = new();
        private static readonly System.Collections.Generic.HashSet<string> Presenting =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly string _path;
        // A failed disk write must not cause another popup during this process lifetime.
        private string _acceptedVersion = "";

        public UpdateNoticeStore(string? path = null) =>
            _path = Path.GetFullPath(path ?? Path.Combine(AppPaths.Root, "update-notice.json"));

        private static string Newest(string? first, string? second)
        {
            var a = VersionComparer.IsNewer(first, "0") ? first! : "";
            var b = VersionComparer.IsNewer(second, "0") ? second! : "";
            return VersionComparer.IsNewer(b, a.Length == 0 ? "0" : a) ? b : a;
        }

        private UpdateNoticeState LoadCore()
        {
            UpdateNoticeState state = new();
            try
            {
                if (File.Exists(_path))
                    state = JsonSerializer.Deserialize<UpdateNoticeState>(File.ReadAllText(_path)) ?? new();
            }
            catch { /* Optional update cache; keep the in-process accepted watermark. */ }
            _acceptedVersion = Newest(_acceptedVersion, state.NotifiedVersion);
            state.NotifiedVersion = _acceptedVersion;
            return state;
        }

        public UpdateNoticeState Load()
        {
            lock (Gate) return LoadCore();
        }

        private void WriteCore(UpdateNoticeState state)
        {
            string? temp = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                temp = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(stream, state);
                    stream.Flush(flushToDisk: true);
                }
                // Same-directory replacement: readers see the old or the complete new JSON.
                if (File.Exists(_path)) File.Replace(temp, _path, null);
                else File.Move(temp, _path);
            }
            catch { /* An optional update cache cannot prevent normal application use. */ }
            finally
            {
                if (temp != null) { try { File.Delete(temp); } catch { } }
            }
        }

        public void Save(UpdateNoticeState state) => MergeAndSave(state);

        internal UpdateNoticeState MergeAndSave(UpdateNoticeState state)
        {
            lock (Gate)
            {
                var current = LoadCore();
                _acceptedVersion = Newest(current.NotifiedVersion, state.NotifiedVersion);
                // A network check that started before another check/presentation must not
                // roll back a newer completed check or the already accepted notification.
                var next = state.LastCheckUtc >= current.LastCheckUtc ? state : current;
                next.NotifiedVersion = _acceptedVersion;
                WriteCore(next);
                return next;
            }
        }

        public void MarkNotified(string version)
        {
            lock (Gate)
            {
                var state = LoadCore();
                if (!VersionComparer.IsNewer(version, state.NotifiedVersion.Length == 0 ? "0" : state.NotifiedVersion)) return;
                _acceptedVersion = state.NotifiedVersion = version;
                WriteCore(state);
            }
        }

        internal bool TryPresentOnce(string version, Func<bool> present)
        {
            lock (Gate)
            {
                var state = LoadCore();
                if (!VersionComparer.IsNewer(version, state.NotifiedVersion.Length == 0 ? "0" : state.NotifiedVersion) ||
                    !Presenting.Add(_path)) return false;
                try
                {
                    if (!present()) return false;
                    MarkNotified(version);
                    return true;
                }
                finally { Presenting.Remove(_path); }
            }
        }
    }

    /// <summary>Αυτόματος, αθόρυβος έλεγχος νέας έκδοσης: ένα μόνο GET στο GitHub Releases API (ETag/If-None-Match,
    /// timeout 8 s, σφάλματα αγνοούνται, drafts/pre-releases αγνοούνται). Καμία τηλεμετρία.</summary>
    public class UpdateNotifier
    {
        private readonly HttpClient _http;
        private readonly UpdateNoticeStore _store;
        private readonly string _repo;
        private readonly string _current;

        public UpdateNotifier(HttpClient http, UpdateNoticeStore store, string repo, string currentVersion)
        {
            _http = http; _store = store; _repo = repo; _current = currentVersion;
        }

        /// <summary>Επιστρέφει την έκδοση ΜΟΝΟ αν είναι νεότερη ΚΑΙ δεν έχει ήδη ανακοινωθεί· αλλιώς null.</summary>
        public async Task<ReleaseInfo?> CheckAsync(CancellationToken ct = default)
        {
            try
            {
                var state = _store.Load();
                using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{_repo}/releases/latest");
                req.Headers.UserAgent.Add(new ProductInfoHeaderValue("Kombos", _current));
                req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
                if (!string.IsNullOrEmpty(state.ETag) && EntityTagHeaderValue.TryParse(state.ETag, out var etag))
                    req.Headers.IfNoneMatch.Add(etag);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(8));
                using var resp = await _http.SendAsync(req, cts.Token);

                if (resp.StatusCode == HttpStatusCode.NotModified)
                {
                    // τίποτα νέο από την τελευταία φορά - χρησιμοποίησε ό,τι ξέρουμε ήδη
                }
                else if (resp.IsSuccessStatusCode)
                {
                    using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(cts.Token));
                    var root = doc.RootElement;
                    bool draft = root.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True;
                    bool pre = root.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True;
                    var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
                    var url = root.TryGetProperty("html_url", out var u) ? u.GetString() ?? "" : "";
                    if (draft || pre) return null;
                    state.LatestTag = tag; state.LatestUrl = url;
                    state.ETag = resp.Headers.ETag?.ToString() ?? "";
                }
                else return null;

                state.LastCheckUtc = DateTime.UtcNow;
                state = _store.MergeAndSave(state);

                if (!VersionComparer.IsNewer(state.LatestTag, _current)) return null;
                var version = state.LatestTag.TrimStart('v', 'V');
                if (!VersionComparer.IsNewer(version, string.IsNullOrWhiteSpace(state.NotifiedVersion) ? "0" : state.NotifiedVersion)) return null;
                if (!IsAllowedReleaseUrl(state.LatestUrl)) return null;
                if (string.Equals(_repo, UpdateInstaller.OfficialRepository, StringComparison.OrdinalIgnoreCase) &&
                    !UpdateInstaller.IsOfficialReleaseUrl(state.LatestUrl, state.LatestTag)) return null;
                return new ReleaseInfo(state.LatestTag, version, state.LatestUrl);
            }
            catch { return null; }
        }

        /// <summary>Ο χρήστης ενημερώθηκε (ή απέρριψε) για αυτή την έκδοση - δεν ξαναεμφανίζεται.</summary>
        public void MarkNotified(string version) => _store.MarkNotified(version);

#if OPSIS_WPF_CANDIDATE
        private readonly Opsis.UI.Wpf.NotificationRouter _notifications = new();
#endif
        public bool TryPresent(ReleaseInfo info, bool native, string title, string body, Func<bool> custom, Func<bool> windows)
        {
            if (!VersionComparer.IsNewer(info.Version, _current)) return false;
            return _store.TryPresentOnce(info.Version, () =>
            {
#if OPSIS_WPF_CANDIDATE
                if (!VersionComparer.TryParse(info.Version, out var parts, out _)) return false;
                var result = _notifications.Present(new Opsis.UI.Wpf.NotificationMessage(
                    "kombos.release:" + string.Join(".", parts), title, body),
                    native ? Opsis.UI.Wpf.NotificationChannel.WindowsBalloon : Opsis.UI.Wpf.NotificationChannel.Custom,
                    _ => custom(), _ => windows());
                return result is Opsis.UI.Wpf.NotificationResult.Accepted or Opsis.UI.Wpf.NotificationResult.Duplicate;
#else
                return native ? windows() : custom();
#endif
            });
        }

        public static bool IsAllowedReleaseUrl(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps &&
            (u.Host == "github.com" || u.Host.EndsWith(".github.com", StringComparison.Ordinal));
    }
}
