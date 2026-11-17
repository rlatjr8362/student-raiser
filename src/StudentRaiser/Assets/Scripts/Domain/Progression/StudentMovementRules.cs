using System;

namespace StudentRaiser
{
    internal static class StudentMovementRules
    {
        internal const double SpeedPerTick = .001d;
        internal const double MaximumBonusRatio = .20d;

        internal static int MaximumTrainingTicks(double baseSpeed)
            => (int)Math.Min(int.MaxValue, Math.Floor(Math.Max(0d, baseSpeed)
                * MaximumBonusRatio / SpeedPerTick + 1e-6d));

        internal static double Speed(double baseSpeed, long trainingTicks, double runBonus = 0d)
        {
            var ticks = Math.Max(0L, Math.Min(MaximumTrainingTicks(baseSpeed), trainingTicks));
            // Both sources use the unchanged base speed; neither compounds the other.
            return Math.Min(baseSpeed * (1d + MaximumBonusRatio),
                baseSpeed * (1d + Math.Max(0d, runBonus)) + ticks * SpeedPerTick);
        }
    }
}
