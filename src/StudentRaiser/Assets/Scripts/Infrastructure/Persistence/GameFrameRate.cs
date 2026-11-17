using UnityEngine;

namespace StudentRaiser
{
    internal static class GameFrameRate
    {
        private const string SaveKey = "StudentRaiser.FrameRate";
        private static int? selected;

        internal static int Selected
        {
            get => selected ??= Normalize(GamePreferences.GetInt(SaveKey));
            set
            {
                var next = Normalize(value);
                if (Selected != next)
                {
                    selected = next;
                    GamePreferences.SetInt(SaveKey, next);
                    GamePreferences.Save();
                }
                Apply();
            }
        }

        // Missing or obsolete values use the smooth default.
        internal static int Normalize(int value) => value == 30 ? 30 : 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetCache() => selected = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        internal static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Selected;
        }
    }
}
