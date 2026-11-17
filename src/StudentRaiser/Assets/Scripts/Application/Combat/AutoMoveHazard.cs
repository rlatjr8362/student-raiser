using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    internal interface IAutoMoveHazardSource
    {
        void CollectHazards(List<AutoMoveHazard> hazards, float lookAhead);
    }

    internal readonly struct AutoMoveHazard
    {
        private readonly Vector2 start;
        private readonly Vector2 end;
        public float Radius { get; }

        public AutoMoveHazard(Vector2 center, float radius) : this(center, center, radius) { }

        public AutoMoveHazard(Vector2 start, Vector2 end, float radius)
        {
            this.start = start;
            this.end = end;
            Radius = radius;
        }

        public float DistanceTo(Vector2 point)
        {
            var segment = end - start;
            var lengthSquared = segment.sqrMagnitude;
            var along = lengthSquared > 0f
                ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared)
                : 0f;
            return Vector2.Distance(point, start + segment * along);
        }
    }
}
