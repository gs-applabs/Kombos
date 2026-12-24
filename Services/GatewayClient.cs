using System.Collections.Generic;
using System.Linq;

namespace Kombos.Services
{
    /// <summary>Ένας εξουσιοδοτημένος πελάτης της τοπικής πύλης: δικό του token (μόνο το hash αποθηκεύεται) και δικά του
    /// δικαιώματα. Remote = οι ρυθμισμένοι (πιθανώς επί πληρωμή) πάροχοι· Local = το τοπικό μοντέλο.</summary>
    public sealed record GatewayClientGrant(string Name, string TokenHash, bool AllowRemote, bool AllowLocal)
    {
        public const int MaxClients = 20;

        internal static bool ValidName(string name, IEnumerable<GatewayClientGrant> existing) =>
            name.Trim().Length is > 0 and <= 40 && name.All(c => !char.IsControl(c)) &&
            existing.All(c => !string.Equals(c.Name, name.Trim(), System.StringComparison.OrdinalIgnoreCase));
    }
}
