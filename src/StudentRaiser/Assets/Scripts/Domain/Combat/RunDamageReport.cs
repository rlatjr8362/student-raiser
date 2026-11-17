using System;
using System.Collections.Generic;

namespace StudentRaiser
{
    // Power identifies the permanent pencil here; upgrade cards never receive separate damage rows.
    internal sealed class RunDamageReport
    {
        private readonly Dictionary<RunUpgrade, double> damage = new Dictionary<RunUpgrade, double>();
        internal IEnumerable<RunUpgrade> Sources => damage.Keys;
        internal bool IsRecording { get; private set; }
        internal bool IsComplete { get; private set; }
        internal double Seconds { get; private set; }
        internal double TotalDamage { get; private set; }
        internal double TotalDps => Seconds > 0d ? TotalDamage / Seconds : 0d;

        internal void Begin()
        {
            damage.Clear();
            damage.Add(RunUpgrade.Power, 0d);
            Seconds = TotalDamage = 0d;
            IsComplete = false;
            IsRecording = true;
        }

        internal void Include(RunUpgrade source)
        {
            if (IsRecording && !damage.ContainsKey(source)) damage.Add(source, 0d);
        }

        internal void RecordHit(RunUpgrade source, double directDamage, double highlighterBonus = 0d)
        {
            Add(source, directDamage);
            Add(RunUpgrade.Highlighter, highlighterBonus);
        }

        private void Add(RunUpgrade source, double amount)
        {
            if (!IsRecording || !(amount > 0d) || double.IsNaN(amount) || double.IsInfinity(amount)) return;
            damage.TryGetValue(source, out var previous);
            damage[source] = previous + amount;
            TotalDamage += amount;
        }

        internal void Complete(double elapsed)
        {
            if (!IsRecording) return;
            Seconds = double.IsNaN(elapsed) || double.IsInfinity(elapsed) ? 0d : Math.Max(0d, elapsed);
            IsRecording = false;
            IsComplete = true;
        }

        internal double Damage(RunUpgrade source) => damage.TryGetValue(source, out var value) ? value : 0d;
        internal double Dps(RunUpgrade source) => Seconds > 0d ? Damage(source) / Seconds : 0d;
    }
}
