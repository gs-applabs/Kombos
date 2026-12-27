using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Kombos.Models;
using Kombos.Services;
using Kombos.Services.Lab;

namespace Kombos
{
    public partial class MainWindow
    {
        private LabWindow? _labWindow;

        internal void OpenLabWindow()
        {
            if (_labWindow != null) { _labWindow.Activate(); return; }
            _labWindow = new LabWindow(this);
            _labWindow.Closed += (_, _) => _labWindow = null;
            _labWindow.Show();
        }

        internal List<string> MemoryFacts => _hiveMemory.ToList();

        internal void ReplaceMemory(List<string> facts)
        {
            _hiveMemory = facts;
            HiveMemoryStore.Save(facts);
        }

        /// <summary>Σειρά παρόχων για μια εργασία: ρυθμισμένοι πάροχοι και, αν όντως απαντά, το τοπικό μοντέλο.</summary>
        internal async Task<(List<string> Order, string? LocalModel)> ResolveLabProvidersAsync(string task, CancellationToken ct)
        {
            var models = await LocalCapabilities.ModelsAsync(ct);
            var localModel = models.Contains(_gatewayLocalModel) ? _gatewayLocalModel : models.FirstOrDefault();
            var available = GetGatewayPriorityAgents().Select(a => a.Name).ToList();
            return (RoutingRules.Load().Order(task, available, localModel != null), localModel);
        }

        // Freeze the requested route model for evaluation; no secret is retained in the result.
        internal string LabRequestedModel(string provider,string? localModel)
        {
            if(provider==RoutingRules.Local)return localModel??throw new InvalidOperationException("No local model.");
            var agent=GetGatewayPriorityAgents().FirstOrDefault(a=>a.Name==provider)
                ??throw new InvalidOperationException("Provider is not configured: "+provider);
            return agent.BaseUrl==null?ClaudeClient.Model:
                !string.IsNullOrWhiteSpace(agent.Model)?agent.Model:throw new InvalidOperationException("No configured model.");
        }

        internal static void RequireSameLabModel(string? expected,string actual)
        {
            if(expected!=null&&!string.Equals(expected,actual,StringComparison.Ordinal))
                throw new InvalidOperationException("Requested model changed. Start a new evaluation.");
        }

        /// <summary>Μία πραγματική κλήση σε συγκεκριμένο πάροχο, χωρίς ιστορικό συζήτησης και χωρίς σιωπηλό fallback.</summary>
        internal async Task<(string Reply, long In, long Out)> CallProviderAsync(string provider, string? localModel, string prompt, CancellationToken ct,string? expectedModel=null)
        {
            const string system = "You are a helpful assistant.";
            var history = new List<ChatTurn> { new() { Role = "user", Content = prompt } };
            ClaudeResult result;
            if (provider == RoutingRules.Local)
            {
                if (localModel == null) throw new InvalidOperationException("No local model.");
                RequireSameLabModel(expectedModel,localModel);
                result = await LocalGatewayClient.SendAsync(localModel, system, history, ct);
            }
            else
            {
                var agent = GetGatewayPriorityAgents().FirstOrDefault(a => a.Name == provider)
                    ?? throw new InvalidOperationException("Provider is not configured: " + provider);
                RequireSameLabModel(expectedModel,agent.BaseUrl==null?ClaudeClient.Model:agent.Model??"");
                result = agent.BaseUrl == null
                    ? await new ClaudeClient { ApiKey = agent.ApiKey }.SendAsync(system, history, cancellationToken: ct)
                    : await OpenAiCompatibleClient.SendAsync(agent.BaseUrl, agent.Model!, agent.ApiKey, system, history, ct);
            }
            return (result.ReplyText, result.InputTokens, result.OutputTokens);
        }
    }
}
