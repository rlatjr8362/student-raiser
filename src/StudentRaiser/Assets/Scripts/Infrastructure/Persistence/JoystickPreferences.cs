using UnityEngine;

namespace StudentRaiser
{
    internal static class JoystickPreferences
    {
        private const string FixedKey = "StudentRaiser.Joystick.Fixed";
        private const string XKey = "StudentRaiser.Joystick.X";
        private const string YKey = "StudentRaiser.Joystick.Y";
        private static bool? fixedPosition;
        private static Vector2? position;

        internal static bool Fixed
        {
            get => fixedPosition ??= GamePreferences.GetInt(FixedKey) == 1;
            set
            {
                if (Fixed == value) return;
                fixedPosition = value;
                GamePreferences.SetInt(FixedKey, value ? 1 : 0);
                GamePreferences.Save();
            }
        }

        // Safe-area coordinates survive different resolutions and screen aspect ratios.
        internal static Vector2 Position
        {
            get => position ??= new Vector2(Decode(GamePreferences.GetInt(XKey), .18f),
                Decode(GamePreferences.GetInt(YKey), .26f));
            set
            {
                position = new Vector2(Mathf.Clamp01(value.x), Mathf.Clamp01(value.y));
                GamePreferences.SetInt(XKey, Mathf.RoundToInt(position.Value.x * 10000f) + 1);
                GamePreferences.SetInt(YKey, Mathf.RoundToInt(position.Value.y * 10000f) + 1);
                GamePreferences.Save();
            }
        }

        private static float Decode(int value, float fallback)
            => value >= 1 && value <= 10001 ? (value - 1) / 10000f : fallback;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetCache() { fixedPosition = null; position = null; }
    }
}
