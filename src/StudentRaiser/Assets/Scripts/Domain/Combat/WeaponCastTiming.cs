using System;

namespace StudentRaiser
{
    internal static class WeaponCastTiming
    {
        internal static float Progress(float remaining, float interval)
            => interval <= 0f ? 1f : 1f - Math.Min(1f, Math.Max(0f, remaining / interval));

        // Speed changes preserve the fraction already charged, including while paused.
        internal static void SetInterval(ref float remaining, ref float interval, float nextInterval)
        {
            nextInterval = Math.Max(.01f, nextInterval);
            if (interval > 0f) remaining *= nextInterval / interval;
            interval = nextInterval;
        }
    }
}
