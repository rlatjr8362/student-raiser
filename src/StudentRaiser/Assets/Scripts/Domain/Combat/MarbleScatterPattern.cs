using System;

namespace StudentRaiser
{
    public sealed partial class MarbleEruptionPattern
    {
        // A snapshot of scattered impacts with one clear, straight escape corridor.
        // Callers can still select the original line factory when scattering is disabled.
        public static bool TryCreateScattered(float x, float y, float radius, float playerRadius,
            float spacing, float spread, int requestedCount, MarbleArena arena, Random random,
            out MarbleEruptionPattern pattern)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            pattern = null;
            var effective = Math.Max(.1f, radius) + Math.Max(0f, playerRadius);
            if (!arena.Contains(x, y, effective)) return false;
            var count = Math.Max(1, Math.Min(MaximumTargets, requestedCount));
            var escapeDistance = effective + .35f;
            var corridorRadius = effective + .12f;
            var minimumSpacing = Math.Max(.1f, spacing);
            var spreadRadius = Math.Max(.1f, spread);
            MarblePoint[] best = null;
            var bestEscape = new MarblePoint();

            // Bounded rejection sampling, including narrow portrait arenas and large attack radii.
            for (var directionAttempt = 0; directionAttempt < 24; directionAttempt++)
            {
                var direction = random.NextDouble() * Math.PI * 2d;
                var escape = new MarblePoint(x + (float)Math.Cos(direction) * escapeDistance,
                    y + (float)Math.Sin(direction) * escapeDistance);
                if (!arena.Contains(escape.X, escape.Y, Math.Max(0f, playerRadius) + .05f)) continue;
                var points = new MarblePoint[count];
                points[0] = new MarblePoint(x, y);
                var placed = 1;
                for (var attempt = 0; attempt < 192 && placed < count; attempt++)
                {
                    var angle = random.NextDouble() * Math.PI * 2d;
                    var distance = (float)Math.Sqrt(random.NextDouble()) * spreadRadius;
                    var point = new MarblePoint(x + (float)Math.Cos(angle) * distance,
                        y + (float)Math.Sin(angle) * distance);
                    if (!arena.Contains(point.X, point.Y, effective)) continue;
                    // The first target starts under the student. Every other target leaves the whole route clear.
                    if (SegmentDistanceSquared(x, y, escape.X, escape.Y, point.X, point.Y)
                        <= corridorRadius * corridorRadius) continue;
                    var separated = true;
                    for (var i = 0; i < placed; i++)
                    {
                        var dx = points[i].X - point.X;
                        var dy = points[i].Y - point.Y;
                        if (dx * dx + dy * dy < minimumSpacing * minimumSpacing)
                        { separated = false; break; }
                    }
                    if (separated) points[placed++] = point;
                }
                if (best == null || placed > best.Length)
                {
                    best = new MarblePoint[placed];
                    Array.Copy(points, best, placed);
                    bestEscape = escape;
                }
                if (placed == count) break;
            }
            if (best == null) return false;
            // Mix the eruption order too, so the center is not always the first impact.
            for (var i = best.Length - 1; i > 0; i--)
            {
                var other = random.Next(i + 1);
                var swap = best[i];
                best[i] = best[other];
                best[other] = swap;
            }
            pattern = new MarbleEruptionPattern(best, bestEscape);
            return true;
        }

        private static float SegmentDistanceSquared(float ax, float ay, float bx, float by, float x, float y)
        {
            var dx = bx - ax;
            var dy = by - ay;
            var length = dx * dx + dy * dy;
            var t = length > .000001f
                ? Math.Max(0f, Math.Min(1f, ((x - ax) * dx + (y - ay) * dy) / length)) : 0f;
            var px = ax + dx * t - x;
            var py = ay + dy * t - y;
            return px * px + py * py;
        }
    }
}
