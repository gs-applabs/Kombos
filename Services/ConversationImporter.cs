using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

using Kombos.Models;

namespace Kombos.Services
{
    /// <summary>Εισαγωγή συζητήσεων από αρχεία εξαγωγής ChatGPT/Claude.ai (v4.5.0) - ΤΟΠΙΚΟ parsing ενός JSON
    /// αρχείου που ο χρήστης ήδη έχει (μέσω του "Data export" της κάθε υπηρεσίας) - καμία ζωντανή κλήση
    /// API/scraping, δεν υπάρχει ούτε θα μπορούσε να υπάρξει επίσημο API γι' αυτό. Αναγνωρίζει το σχήμα από
    /// τα κλειδιά JSON: το ChatGPT export έχει ανά συζήτηση ένα δέντρο "mapping" (κόμβοι με parent/children),
    /// το Claude.ai export έχει μια ήδη-ταξινομημένη λίστα "chat_messages". Best-effort: μια συζήτηση με
    /// απροσδόκητο σχήμα απλά παραλείπεται αντί να ρίξει όλη την εισαγωγή.</summary>
    public static class ConversationImporter
    {
        public static List<Conversation> ImportFromJson(string json)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var items = root.ValueKind == JsonValueKind.Array
                ? root.EnumerateArray().ToList()
                : new List<JsonElement> { root };

            var result = new List<Conversation>();
            foreach (var item in items)
            {
                try
                {
                    Conversation? conv = null;
                    if (item.TryGetProperty("mapping", out _)) conv = ImportChatGptConversation(item);
                    else if (item.TryGetProperty("chat_messages", out _)) conv = ImportClaudeConversation(item);

                    if (conv != null && conv.History.Count > 0) result.Add(conv);
                }
                catch { /* μία κατεστραμμένη εγγραφή δεν πρέπει να ρίξει όλη την εισαγωγή */ }
            }
            return result;
        }

        /// <summary>Follow the selected ChatGPT branch in parent order when current_node
        /// is provided. Older exports without a selection retain the chronological fallback.
        /// Invalid selected paths are rejected rather than mixing alternative replies.</summary>
        private static IEnumerable<JsonElement> SelectedNodes(JsonElement item, JsonElement mapping)
        {
            if (!item.TryGetProperty("current_node", out var current) || current.ValueKind == JsonValueKind.Null)
                return mapping.EnumerateObject().Select(p => p.Value);
            if (current.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(current.GetString()))
                throw new JsonException("Invalid current_node.");
            var id = current.GetString()!;
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var nodes = new List<JsonElement>();
            while (true)
            {
                if (!visited.Add(id) || !mapping.TryGetProperty(id, out var node) ||
                    node.ValueKind != JsonValueKind.Object)
                    throw new JsonException("Invalid or cyclic selected conversation path.");
                nodes.Add(node);
                if (!node.TryGetProperty("parent", out var parent) || parent.ValueKind == JsonValueKind.Null)
                    break;
                if (parent.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(parent.GetString()))
                    throw new JsonException("Invalid parent.");
                id = parent.GetString()!;
            }
            nodes.Reverse();
            return nodes;
        }

        private static Conversation ImportChatGptConversation(JsonElement item)
        {
            var title = item.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? "" : "";
            var turns = new List<(double Time, ChatTurn Turn)>();

            if (item.TryGetProperty("mapping", out var mapping) && mapping.ValueKind == JsonValueKind.Object)
            {
                foreach (var node in SelectedNodes(item, mapping))
                {
                    if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty("message", out var msg) || msg.ValueKind != JsonValueKind.Object) continue;
                    if (!msg.TryGetProperty("author", out var author) || author.ValueKind != JsonValueKind.Object) continue;

                    var role = author.TryGetProperty("role", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() ?? "" : "";
                    if (role != "user" && role != "assistant") continue;

                    string text = "";
                    if (msg.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Object &&
                        content.TryGetProperty("parts", out var parts) && parts.ValueKind == JsonValueKind.Array)
                    {
                        text = string.Join("\n", parts.EnumerateArray()
                            .Where(p => p.ValueKind == JsonValueKind.String)
                            .Select(p => p.GetString()));
                    }
                    if (string.IsNullOrWhiteSpace(text)) continue;

                    double time = msg.TryGetProperty("create_time", out var ct) && ct.ValueKind == JsonValueKind.Number && ct.TryGetDouble(out var timestamp) && double.IsFinite(timestamp) ? timestamp : 0;
                    turns.Add((time, new ChatTurn { Role = role, Content = text }));
                }
            }

            return new Conversation
            {
                Id = Guid.NewGuid().ToString("N"),
                Title = string.IsNullOrWhiteSpace(title) ? "ChatGPT import" : title,
                History = (item.TryGetProperty("current_node", out var selected) && selected.ValueKind == JsonValueKind.String
                    ? turns : turns.OrderBy(x => x.Time).ToList()).Select(x => x.Turn).ToList(),
                UpdatedAtUtc = DateTime.UtcNow.ToString("O")
            };
        }

        private static Conversation ImportClaudeConversation(JsonElement item)
        {
            var title = item.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? "" : "";
            var turns = new List<ChatTurn>();

            if (item.TryGetProperty("chat_messages", out var messages) && messages.ValueKind == JsonValueKind.Array)
            {
                foreach (var m in messages.EnumerateArray())
                {
                    if (m.ValueKind != JsonValueKind.Object) continue;
                    var sender = m.TryGetProperty("sender", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() ?? "" : "";
                    if (sender is not ("human" or "assistant")) continue;
                    var text = m.TryGetProperty("text", out var tx) && tx.ValueKind == JsonValueKind.String ? tx.GetString() ?? "" : "";
                    if (string.IsNullOrWhiteSpace(text)) continue;
                    turns.Add(new ChatTurn { Role = sender == "human" ? "user" : "assistant", Content = text });
                }
            }

            return new Conversation
            {
                Id = Guid.NewGuid().ToString("N"),
                Title = string.IsNullOrWhiteSpace(title) ? "Claude.ai import" : title,
                History = turns,
                UpdatedAtUtc = DateTime.UtcNow.ToString("O")
            };
        }
    }
}
