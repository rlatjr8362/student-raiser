using System;
using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    public enum SchoolStageLayout { Schoolyard, Hallway, Passage }

    // The repeated pattern is world anchored. Streaming the art never moves a collision shape.
    public sealed class SchoolStageGeometry
    {
        public const float ChunkSize = 24f;
        public const float HalfWidth = 4.2f;
        public SchoolStageLayout Layout { get; }
        private readonly List<Rect> scratch = new List<Rect>(32);

        public SchoolStageGeometry(SchoolStageLayout layout) { Layout = layout; }

        public Vector2 ClampLane(Vector2 point, float radius)
        {
            var limit = Mathf.Max(.1f, HalfWidth - radius);
            if (Layout == SchoolStageLayout.Hallway) point.y = Mathf.Clamp(point.y, -limit, limit);
            if (Layout == SchoolStageLayout.Passage) point.x = Mathf.Clamp(point.x, -limit, limit);
            return point;
        }

        public void Obstacles(int x, int y, List<Rect> output)
        {
            if (Layout == SchoolStageLayout.Schoolyard)
            {
                var offset = new Vector2(x * ChunkSize, y * ChunkSize);
                output.Add(At(offset + new Vector2(5f, 3.6f), new Vector2(3.1f, .85f)));
                output.Add(At(offset + new Vector2(-5.5f, -4.5f), new Vector2(3.1f, .85f)));
                output.Add(At(offset + new Vector2(-6f, 5.5f), new Vector2(2.7f, 1.05f)));
                output.Add(At(offset + new Vector2(6.5f, -6f), new Vector2(2.7f, 1.05f)));
            }
            else if (Layout == SchoolStageLayout.Hallway && y == 0)
            {
                output.Add(At(new Vector2(x * ChunkSize + 7f, 2.7f), new Vector2(3.1f, .85f)));
                output.Add(At(new Vector2(x * ChunkSize - 6f, -2.8f), new Vector2(2.7f, 1.05f)));
            }
            else if (Layout == SchoolStageLayout.Passage && x == 0)
            {
                output.Add(At(new Vector2(2.7f, y * ChunkSize + 7f), new Vector2(1.7f, .85f)));
                output.Add(At(new Vector2(-2.7f, y * ChunkSize - 6f), new Vector2(1.7f, 1.05f)));
            }
        }

        private static Rect At(Vector2 center, Vector2 size) => new Rect(center - size * .5f, size);
        private static Rect Expanded(Rect rect, float padding)
            => Rect.MinMaxRect(rect.xMin - padding, rect.yMin - padding, rect.xMax + padding, rect.yMax + padding);

        private void Nearby(Vector2 from, Vector2 to, float radius)
        {
            scratch.Clear();
            var minX = Layout == SchoolStageLayout.Passage ? 0 : Mathf.FloorToInt((Mathf.Min(from.x, to.x) - radius) / ChunkSize + .5f);
            var maxX = Layout == SchoolStageLayout.Passage ? 0 : Mathf.FloorToInt((Mathf.Max(from.x, to.x) + radius) / ChunkSize + .5f);
            var minY = Layout == SchoolStageLayout.Hallway ? 0 : Mathf.FloorToInt((Mathf.Min(from.y, to.y) - radius) / ChunkSize + .5f);
            var maxY = Layout == SchoolStageLayout.Hallway ? 0 : Mathf.FloorToInt((Mathf.Max(from.y, to.y) + radius) / ChunkSize + .5f);
            for (var y = minY; y <= maxY; y++) for (var x = minX; x <= maxX; x++) Obstacles(x, y, scratch);
        }

        public Vector2 Place(Vector2 point, float radius)
        {
            point = ClampLane(point, radius);
            Nearby(point, point, radius);
            foreach (var obstacle in scratch)
            {
                var rect = Expanded(obstacle, radius + .002f);
                if (!rect.Contains(point)) continue;
                var best = point; var distance = float.PositiveInfinity;
                for (var i = 0; i < 4; i++)
                {
                    var candidate = i == 0 ? new Vector2(rect.xMin, point.y) : i == 1 ? new Vector2(rect.xMax, point.y)
                        : i == 2 ? new Vector2(point.x, rect.yMin) : new Vector2(point.x, rect.yMax);
                    if ((ClampLane(candidate, radius) - candidate).sqrMagnitude > .00001f) continue;
                    var cost = (candidate - point).sqrMagnitude;
                    if (cost < distance) { best = candidate; distance = cost; }
                }
                point = best;
            }
            return ClampLane(point, radius);
        }

        public bool IsWalkable(Vector2 point, float radius)
        {
            if ((ClampLane(point, radius) - point).sqrMagnitude > .00001f) return false;
            Nearby(point, point, radius);
            foreach (var rect in scratch) if (Expanded(rect, radius).Contains(point)) return false;
            return true;
        }

        // Swept axis movement prevents tunnelling at low frame rates and slides along a blocked edge.
        public Vector2 Move(Vector2 from, Vector2 desired, float radius)
        {
            from = Place(from, radius);
            desired = ClampLane(desired, radius);
            Nearby(from, desired, radius);
            var x = desired.x;
            foreach (var obstacle in scratch)
            {
                var r = Expanded(obstacle, radius + .001f);
                if (from.y <= r.yMin || from.y >= r.yMax) continue;
                if (x > from.x && from.x <= r.xMin && x > r.xMin) x = r.xMin;
                else if (x < from.x && from.x >= r.xMax && x < r.xMax) x = r.xMax;
            }
            var y = desired.y;
            foreach (var obstacle in scratch)
            {
                var r = Expanded(obstacle, radius + .001f);
                if (x <= r.xMin || x >= r.xMax) continue;
                if (y > from.y && from.y <= r.yMin && y > r.yMin) y = r.yMin;
                else if (y < from.y && from.y >= r.yMax && y < r.yMax) y = r.yMax;
            }
            return new Vector2(x, y);
        }

        private static bool Crosses(Rect r, Vector2 a, Vector2 b)
        {
            var delta = b - a; var low = 0f; var high = 1f;
            for (var axis = 0; axis < 2; axis++)
            {
                var start = axis == 0 ? a.x : a.y; var step = axis == 0 ? delta.x : delta.y;
                var min = axis == 0 ? r.xMin : r.yMin; var max = axis == 0 ? r.xMax : r.yMax;
                if (Mathf.Abs(step) < .000001f) { if (start <= min || start >= max) return false; continue; }
                var t1 = (min - start) / step; var t2 = (max - start) / step;
                low = Mathf.Max(low, Mathf.Min(t1, t2)); high = Mathf.Min(high, Mathf.Max(t1, t2));
                if (low >= high) return false;
            }
            return high > .00001f && low < .99999f;
        }

        public Vector2 Waypoint(Vector2 from, Vector2 goal, float radius)
        {
            from = Place(from, radius);
            goal = Place(goal, radius);
            Nearby(from, goal, radius + .25f);
            // Route visibility must use Move's collision skin. A larger visibility rectangle
            // contains otherwise valid edge goals, making every corner route look blocked.
            var clearance = radius + .001f;
            Rect? first = null; var nearest = float.PositiveInfinity;
            foreach (var obstacle in scratch)
            {
                var rect = Expanded(obstacle, clearance);
                if (!Crosses(rect, from, goal)) continue;
                var distance = (rect.center - from).sqrMagnitude;
                if (distance < nearest) { first = rect; nearest = distance; }
            }
            if (!first.HasValue) return goal;
            var block = Expanded(first.Value, .08f);
            var best = from; var cost = float.PositiveInfinity;
            for (var i = 0; i < 4; i++)
            {
                var corner = new Vector2(i % 2 == 0 ? block.xMin : block.xMax, i < 2 ? block.yMin : block.yMax);
                // Reach the corner before discarding it; skipping it early can leave
                // the next segment still cutting through the obstacle.
                if ((corner - from).sqrMagnitude < .000001f) continue;
                if ((ClampLane(corner, radius) - corner).sqrMagnitude > .0001f) continue;
                var clear = true;
                foreach (var obstacle in scratch)
                    if (Crosses(Expanded(obstacle, clearance), from, corner)) { clear = false; break; }
                if (!clear) continue;
                // Include the route around the far corner; a near corner alone can be a dead end.
                var tail = Vector2.Distance(corner, goal);
                if (Crosses(first.Value, corner, goal))
                {
                    tail = float.PositiveInfinity;
                    for (var j = 0; j < 4; j++)
                    {
                        var far = new Vector2(j % 2 == 0 ? block.xMin : block.xMax, j < 2 ? block.yMin : block.yMax);
                        if ((ClampLane(far, radius) - far).sqrMagnitude > .0001f) continue;
                        if (Crosses(first.Value, corner, far) || Crosses(first.Value, far, goal)) continue;
                        tail = Mathf.Min(tail, Vector2.Distance(corner, far) + Vector2.Distance(far, goal));
                    }
                }
                var score = Vector2.Distance(from, corner) + tail;
                if (score < cost) { best = corner; cost = score; }
            }
            return best;
        }
    }
}
