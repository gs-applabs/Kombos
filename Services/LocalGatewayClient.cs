using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kombos.Models;

namespace Kombos.Services
{
    // Explicit local-only route for an already-installed Ollama model.
    // No installation, model pull, proxy, redirect, remote URL or API key.
    internal static class LocalGatewayClient
    {
        internal const string Endpoint = "http://127.0.0.1:11434/v1";
        internal const string RouteName = "kombos-local";
        private const int MaxResponseBytes = 2 * 1024 * 1024;
        private static readonly HttpClient Http = new(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false
        });

        internal static bool ValidModel(string? model) =>
            model is { Length: > 0 and <= 128 } &&
            System.Linq.Enumerable.All(model, c =>
                char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':' or '/');

        internal static async Task<ClaudeResult> SendAsync(string model, string systemPrompt,
            List<ChatTurn> history, CancellationToken ct)
        {
            if (!ValidModel(model)) throw new ArgumentException("Invalid local model name.");
            var messages = new List<object> { new { role = "system", content = systemPrompt } };
            foreach (var (role, content) in history) messages.Add(new { role, content });
            var json = JsonSerializer.Serialize(new { model, messages, max_tokens = 1024, stream = false });
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint + "/chat/completions")
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) throw new HttpRequestException("Local provider request failed.");
            if (response.Content.Headers.ContentLength > MaxResponseBytes) throw new InvalidDataException("Local response too large.");
            await using var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var output = new MemoryStream();
            var buffer = new byte[16384];
            int count;
            while ((count = await input.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false)) != 0)
            {
                if (output.Length + count > MaxResponseBytes) throw new InvalidDataException("Local response too large.");
                output.Write(buffer, 0, count);
            }
            using var doc = JsonDocument.Parse(output.ToArray());
            var root = doc.RootElement;
            var choices = root.GetProperty("choices");
            if (choices.GetArrayLength() != 1) throw new JsonException("Invalid local response choices.");
            var text = choices[0].GetProperty("message").GetProperty("content").GetString();
            if (string.IsNullOrWhiteSpace(text)) throw new JsonException("Missing local response text.");
            long ReadUsage(string key) =>
                root.TryGetProperty("usage", out var usage) && usage.TryGetProperty(key, out var value) &&
                value.TryGetInt64(out var n) && n >= 0 && n <= int.MaxValue ? n : 0;
            return new ClaudeResult { ReplyText = text, InputTokens = ReadUsage("prompt_tokens"), OutputTokens = ReadUsage("completion_tokens") };
        }
    }
}
