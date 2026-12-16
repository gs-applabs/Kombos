using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Kombos.Services
{
    /// <summary>Process-local rolling hour provider-attempt quota. Each dispatch,
    /// including failed attempts and fallback, spends one slot. Not a monetary
    /// or token guarantee; no refund on uncertain transport outcomes.</summary>
    internal sealed class GatewayAttemptBudget
    {
        private readonly object _gate = new();
        private readonly Queue<long> _attempts = new();
        private const int MaxTracked = 10000;
        private static readonly long Window = 3600L * Stopwatch.Frequency;

        internal bool TrySpend(int limit)
        {
            if (limit is < 0 or > MaxTracked) throw new ArgumentOutOfRangeException(nameof(limit));
            lock (_gate)
            {
                var now = Stopwatch.GetTimestamp();
                while (_attempts.Count > 0 && now - _attempts.Peek() >= Window) _attempts.Dequeue();
                if (limit != 0 && _attempts.Count >= limit) return false;
                // Keep a bounded history even when the quota is disabled.
                if (_attempts.Count == MaxTracked) _attempts.Dequeue();
                _attempts.Enqueue(now);
                return true;
            }
        }
    }
}
