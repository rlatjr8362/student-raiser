using System;

namespace StudentRaiser
{
    public enum MarbleSpikePhase { Warning, Rising, Holding, Shattering, Finished }

    public readonly struct MarblePoint
    {
        public readonly float X;
        public readonly float Y;
        public MarblePoint(float x, float y) { X = x; Y = y; }
    }

    public readonly struct MarbleArena
    {
        public readonly float MinX, MaxX, MinY, MaxY;
        public MarbleArena(float minX, float maxX, float minY, float maxY)
        { MinX = minX; MaxX = maxX; MinY = minY; MaxY = maxY; }
        public bool Contains(float x, float y, float padding) => x - padding >= MinX && x + padding <= MaxX
            && y - padding >= MinY && y + padding <= MaxY;
    }

    // The attack line leaves a straight, reachable escape route perpendicular to it.
    // Coordinates are snapshots; neither player movement nor camera movement retargets them.
    public sealed partial class MarbleEruptionPattern
    {
        public const int MaximumTargets = 8;
        private readonly MarblePoint[] targets;
        public int Count => targets.Length;
        public MarblePoint EscapePoint { get; }
        public MarblePoint Target(int index) => targets[index];

        private MarbleEruptionPattern(MarblePoint[] targets, MarblePoint escapePoint)
        { this.targets = targets; EscapePoint = escapePoint; }

        public static float MinimumWarning(float radius, float playerRadius, float moveSpeed,
            float escapePadding = .35f, float reactionTime = .25f)
            => (Math.Max(.1f, radius) + Math.Max(0f, playerRadius) + Math.Max(0f, escapePadding))
                / Math.Max(.1f, moveSpeed) + Math.Max(0f, reactionTime);

        public static bool TryCreate(float x, float y, float radius, float playerRadius, float spacing,
            bool triple, MarbleArena arena, out MarbleEruptionPattern pattern, bool allowVerticalPattern = false)
        {
            pattern = null;
            var effective = Math.Max(0.1f, radius) + Math.Max(0f, playerRadius);
            if (!arena.Contains(x, y, effective)) return false;
            var escapeDistance = effective + 0.35f;
            var escapeY = y - escapeDistance;
            if (!arena.Contains(x, escapeY, playerRadius)) escapeY = y + escapeDistance;
            if (!arena.Contains(x, escapeY, playerRadius)) return false;
            spacing = Math.Max(spacing, effective * 2f + 0.4f);
            var center = new MarblePoint(x, y);
            if (triple && arena.Contains(x - spacing, y, effective) && arena.Contains(x + spacing, y, effective))
            {
                pattern = new MarbleEruptionPattern(
                    new[] { center, new MarblePoint(x - spacing, y), new MarblePoint(x + spacing, y) }, new MarblePoint(x, escapeY));
                return true;
            }
            if (triple && allowVerticalPattern)
            {
                var below = Math.Min(spacing, y - arena.MinY - effective);
                var above = Math.Min(spacing, arena.MaxY - y - effective);
                var escapeX = x - escapeDistance;
                if (!arena.Contains(escapeX, y, playerRadius)) escapeX = x + escapeDistance;
                if (below >= escapeDistance && above >= escapeDistance && arena.Contains(escapeX, y, playerRadius))
                {
                    pattern = new MarbleEruptionPattern(
                        new[] { center, new MarblePoint(x, y - below), new MarblePoint(x, y + above) }, new MarblePoint(escapeX, y));
                    return true;
                }
            }
            pattern = new MarbleEruptionPattern(new[] { center }, new MarblePoint(x, escapeY));
            return true;
        }
    }

    // Pure timing rules shared by runtime visuals, damage and executable tests.
    public sealed class MarbleEruptionTimeline
    {
        public event Action<int> Erupted;
        public float Warning { get; }
        public float Interval { get; }
        public float Rise { get; }
        public float Hold { get; }
        public float Shatter { get; }
        public float Recovery { get; }
        public float Elapsed { get; private set; }
        public int Count { get; private set; }
        public int EruptedCount { get; private set; }
        public bool IsActive { get; private set; }
        public float LastShatterEnd => Warning + Math.Max(0, Count - 1) * Interval + Rise + Hold + Shatter;
        public float Duration => LastShatterEnd + Recovery;
        public bool IsRecovering => IsActive && Elapsed >= LastShatterEnd;

        public MarbleEruptionTimeline(float warning, float interval, float rise, float hold, float shatter, float recovery)
        {
            Warning = Math.Max(0.1f, warning);
            Interval = Math.Max(0.1f, interval);
            Rise = Math.Max(0.01f, rise);
            Hold = Math.Max(0f, hold);
            Shatter = Math.Max(0.01f, shatter);
            Recovery = Math.Max(0.1f, recovery);
        }

        public bool Begin(int count)
        {
            if (IsActive) return false;
            Count = Math.Max(1, Math.Min(MarbleEruptionPattern.MaximumTargets, count));
            Elapsed = 0f;
            EruptedCount = 0;
            IsActive = true;
            return true;
        }

        public void Advance(float deltaTime)
        {
            if (!IsActive || !(deltaTime > 0f)) return;
            var nextElapsed = Elapsed + deltaTime;
            var finished = nextElapsed >= Duration;
            Elapsed = finished ? Duration : nextElapsed;
            while (IsActive && EruptedCount < Count && Elapsed >= Warning + EruptedCount * Interval)
            {
                var index = EruptedCount++;
                Erupted?.Invoke(index);
            }
            if (IsActive && finished) IsActive = false;
        }

        public float Age(int index) => Elapsed - Warning - index * Interval;
        public MarbleSpikePhase Phase(int index)
        {
            var age = Age(index);
            if (age < 0f) return MarbleSpikePhase.Warning;
            if (age < Rise) return MarbleSpikePhase.Rising;
            if (age < Rise + Hold) return MarbleSpikePhase.Holding;
            if (age < Rise + Hold + Shatter) return MarbleSpikePhase.Shattering;
            return MarbleSpikePhase.Finished;
        }

        public void Cancel()
        {
            IsActive = false;
            Count = 0;
            Elapsed = 0f;
            EruptedCount = 0;
        }
    }
}
