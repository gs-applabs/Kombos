using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Kombos
{
    // Local command discovery only; does not execute, call a provider or modify history.
    internal static class PaletteSearch
    {
        private static readonly CompareInfo Compare = CultureInfo.InvariantCulture.CompareInfo;
        private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        private static bool Contains(string value, string term) => Compare.IndexOf(value, term, Options) >= 0;

        internal static IReadOnlyList<PaletteItem> Find(IEnumerable<PaletteItem> items, string query)
        {
            if (query.Length > 300) return Array.Empty<PaletteItem>();
            query = query.Trim();
            if (query.Length == 0) return items.ToArray();
            var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            // Stable sorting: exact label, label prefix, full label phrase, then
            // all terms across label/category. Equal scores retain catalog order.
            return items.Where(i => terms.All(t => Contains(i.Label, t) || Contains(i.Category, t) || Contains(i.Id, t) || Contains(i.Shortcut,t)))
                .OrderBy(i => Compare.Compare(i.Label, query, Options) == 0 ? 0 :
                    Compare.IsPrefix(i.Label, query, Options) ? 1 :
                    Contains(i.Label, query) ? 2 : 3)
                .ToArray();
        }
    }
}
