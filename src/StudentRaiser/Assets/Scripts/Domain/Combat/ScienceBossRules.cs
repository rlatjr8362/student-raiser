using System;

namespace StudentRaiser
{
    public enum EnergyPathPhase { Charging, Outbound, RewindWarning, Returning, Finished }

    // A fixed path: the return leg retraces the outbound leg, without homing on the student.
    public sealed class ReversibleEnergyPath
    {
        public float StartX { get; }
        public float StartY { get; }
        public float EndX { get; }
        public float EndY { get; }
        public float LaunchAt { get; }
        public float TravelTime { get; }
        public float ReturnAt { get; }
        public float EndAt => ReturnAt + TravelTime;

        public ReversibleEnergyPath(float startX, float startY, float endX, float endY,
            float launchAt, float travelTime, float returnAt)
        {
            StartX = startX; StartY = startY; EndX = endX; EndY = endY;
            LaunchAt = Math.Max(0f, launchAt);
            TravelTime = Math.Max(.1f, travelTime);
            ReturnAt = Math.Max(LaunchAt + TravelTime + .1f, returnAt);
        }

        public EnergyPathPhase Phase(float time)
        {
            if (time < LaunchAt) return EnergyPathPhase.Charging;
            if (time < LaunchAt + TravelTime) return EnergyPathPhase.Outbound;
            if (time < ReturnAt) return EnergyPathPhase.RewindWarning;
            if (time < EndAt) return EnergyPathPhase.Returning;
            return EnergyPathPhase.Finished;
        }

        public MarblePoint Position(float time)
        {
            var progress = time < ReturnAt ? Clamp((time - LaunchAt) / TravelTime)
                : 1f - Clamp((time - ReturnAt) / TravelTime);
            return new MarblePoint(StartX + (EndX - StartX) * progress, StartY + (EndY - StartY) * progress);
        }

        // Check each moving leg separately, including when a slow frame crosses the turnaround.
        public bool SweptHit(float previousTime, float time, bool returning, float x, float y, float radius)
        {
            var begin = returning ? ReturnAt : LaunchAt;
            var from = Math.Max(previousTime, begin);
            var to = Math.Min(time, begin + TravelTime);
            if (!(to > from)) return false;
            var a = Position(from);
            var b = Position(to);
            return ScienceBossRules.SegmentHits(a.X, a.Y, b.X, b.Y, x, y, radius);
        }

        private static float Clamp(float value) => Math.Max(0f, Math.Min(1f, value));
    }

    public static class ScienceBossRules
    {
        public static bool SegmentHits(float ax, float ay, float bx, float by, float x, float y, float radius)
        {
            var dx = bx - ax; var dy = by - ay;
            var length = dx * dx + dy * dy;
            var t = length > .000001f ? Math.Max(0f, Math.Min(1f, ((x - ax) * dx + (y - ay) * dy) / length)) : 0f;
            var px = ax + dx * t - x; var py = ay + dy * t - y;
            return px * px + py * py <= Math.Max(0f, radius) * Math.Max(0f, radius);
        }
    }
}
