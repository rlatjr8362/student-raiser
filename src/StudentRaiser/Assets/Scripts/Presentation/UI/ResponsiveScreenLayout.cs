using UnityEngine;

namespace StudentRaiser
{
    // One coordinate system for drawing, hit testing and joystick placement. No device-name checks.
    internal readonly struct ResponsiveScreenLayout
    {
        internal readonly Rect SafeArea;
        internal readonly Vector2 Origin;
        internal readonly float Scale, Width, Height;
        internal readonly bool Wide;
        internal static ResponsiveScreenLayout Current => new ResponsiveScreenLayout(Screen.width, Screen.height, Screen.safeArea);
        internal float NavigationX => (Width - 450f) * .5f;
        internal float WalletX => Width - 142f;
        internal float AutoX => Width - 152f;
        internal float SettingsX => Width - 52f;
        internal float CameraHeightFactor => Mathf.Clamp(Height / 800f, .625f, 1f);

        internal ResponsiveScreenLayout(float screenWidth, float screenHeight, Rect safeArea)
        {
            screenWidth = Mathf.Max(1f, screenWidth);
            screenHeight = Mathf.Max(1f, screenHeight);
            var min = new Vector2(Mathf.Clamp(safeArea.xMin, 0f, screenWidth), Mathf.Clamp(safeArea.yMin, 0f, screenHeight));
            var max = new Vector2(Mathf.Clamp(safeArea.xMax, min.x, screenWidth), Mathf.Clamp(safeArea.yMax, min.y, screenHeight));
            SafeArea = max.x - min.x < 1f || max.y - min.y < 1f
                ? new Rect(0, 0, screenWidth, screenHeight) : new Rect(min, max - min);
            Wide = SafeArea.width >= SafeArea.height * 1.15f;
            Scale = Mathf.Max(.001f, Wide ? Mathf.Min(SafeArea.width / 900f, SafeArea.height / 500f)
                : Mathf.Min(SafeArea.width / 450f, SafeArea.height / 800f));
            Width = SafeArea.width / Scale;
            Height = SafeArea.height / Scale;
            Origin = new Vector2(SafeArea.xMin, screenHeight - SafeArea.yMax);
        }

        internal Vector2 ToCanvas(Vector2 screenPoint, float screenHeight)
            => (new Vector2(screenPoint.x, screenHeight - screenPoint.y) - Origin) / Scale;

        internal bool NeedsVerticalScroll(float contentHeight, float viewportHeight)
            => (contentHeight - viewportHeight) * Scale > 1f;

        internal Rect MenuViewport(float contentHeight, bool navigation)
        {
            var available = Mathf.Max(1f, Height - (navigation ? 88f : 16f));
            var h = Mathf.Min(contentHeight, available);
            var scroll = NeedsVerticalScroll(contentHeight, h);
            // Keep the content anchored when a scrollbar appears, but create no scroll area if it fits.
            return new Rect(Wide ? Width - 478f : (Width - 450f) * .5f, 8f, scroll ? 466f : 450f, h);
        }

        internal bool AllowsGameplayPointer(Vector2 local)
        {
            if (!new Rect(0, 0, Width, Height).Contains(local)) return false;
            var top = Height - 132f;
            return !new Rect(WalletX, 8, 134, 64).Contains(local)
                && !new Rect(16, top + 8, 200, 36).Contains(local)
                && !new Rect(16, top + 50, 200, 30).Contains(local)
                && !new Rect(AutoX, top + 8, 92, 36).Contains(local)
                && !new Rect(SettingsX, top + 8, 36, 36).Contains(local)
                && !new Rect(NavigationX + 12, Height - 40, 426, 30).Contains(local);
        }

        internal bool CanPlaceJoystick(Vector2 screenPoint, float screenHeight, float radius)
        {
            var p = ToCanvas(screenPoint, screenHeight);
            var r = radius / Scale;
            if (p.x < r + 8 || p.x > Width - r - 8 || p.y < r + 110 || p.y > Height - r - 74) return false;
            var top = Height - 132f;
            return !CircleOverlaps(p, r, new Rect(16, top + 8, 200, 72))
                && !CircleOverlaps(p, r, new Rect(AutoX, top + 8, 92, 36))
                && !CircleOverlaps(p, r, new Rect(SettingsX, top + 8, 36, 36));
        }

        private static bool CircleOverlaps(Vector2 center, float radius, Rect rect)
        {
            var nearest = new Vector2(Mathf.Clamp(center.x, rect.xMin, rect.xMax), Mathf.Clamp(center.y, rect.yMin, rect.yMax));
            return (center - nearest).sqrMagnitude <= radius * radius;
        }

        internal Vector2 JoystickCenter(Vector2 normalized, float screenHeight, float radius)
        {
            var preferred = MobileJoystickState.ScreenPosition(normalized, SafeArea, radius);
            if (CanPlaceJoystick(preferred, screenHeight, radius)) return preferred;
            // Rotation or unfolding can put a stored position under a button; keep the preference,
            // but move this session's control to the closest usable point.
            var best = SafeArea.center;
            var distance = float.PositiveInfinity;
            for (var y = 0; y <= 20; y++)
            for (var x = 0; x <= 20; x++)
            {
                var point = new Vector2(SafeArea.xMin + SafeArea.width * x / 20f, SafeArea.yMin + SafeArea.height * y / 20f);
                var d = (point - preferred).sqrMagnitude;
                if (d >= distance || !CanPlaceJoystick(point, screenHeight, radius)) continue;
                best = point; distance = d;
            }
            return best;
        }

        internal Rect WideTitleLogo
        {
            get
            {
                var w = Mathf.Min(Width * .40f, Height * .64f);
                return new Rect(Width * .75f - w * .5f, Height * .22f, w, w * 270f / 400f);
            }
        }
        internal Rect WideTitleButton(float seconds)
        {
            var w = Mathf.Min(Width * .34f, Height * .62f);
            return new Rect(Width * .75f - w * .5f, Height * .70f + GameTitleScreen.ButtonOffsetAt(seconds, Height),
                w, w * 174f / 502f);
        }
        internal Rect ToScreenRect(Rect canvasRect)
            => new Rect(Origin + canvasRect.position * Scale, canvasRect.size * Scale);
    }
}
