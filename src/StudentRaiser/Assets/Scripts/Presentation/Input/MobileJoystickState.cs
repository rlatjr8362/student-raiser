using UnityEngine;

namespace StudentRaiser
{
    // Pointer ownership stays in PlayerMovementInput. This state has no frame-dependent smoothing.
    internal struct MobileJoystickState
    {
        internal const float DeadZone = .08f;
        internal Vector2 Origin { get; private set; }
        internal Vector2 Direction { get; private set; }
        internal Vector2 Deflection { get; private set; }

        internal void Begin(Vector2 center) { Origin = center; Direction = Deflection = Vector2.zero; }

        internal void Move(Vector2 pointer, float radius)
        {
            radius = Mathf.Max(1f, radius);
            var offset = pointer - Origin;
            // Both modes keep the center chosen at touch-down until that gesture is released.
            Deflection = Vector2.ClampMagnitude(offset / radius, 1f);
            Direction = Deflection.sqrMagnitude > DeadZone * DeadZone ? Deflection.normalized : Vector2.zero;
        }

        internal void Release() { Direction = Deflection = Vector2.zero; }

        internal static Vector2 ScreenPosition(Vector2 normalized, Rect safeArea, float radius)
        {
            var margin = Mathf.Max(0f, radius) + 8f;
            var xMargin = Mathf.Min(margin, safeArea.width * .5f);
            var yMargin = Mathf.Min(margin, safeArea.height * .5f);
            return new Vector2(Mathf.Clamp(safeArea.xMin + Mathf.Clamp01(normalized.x) * safeArea.width,
                    safeArea.xMin + xMargin, safeArea.xMax - xMargin),
                Mathf.Clamp(safeArea.yMin + Mathf.Clamp01(normalized.y) * safeArea.height,
                    safeArea.yMin + yMargin, safeArea.yMax - yMargin));
        }
    }
}
