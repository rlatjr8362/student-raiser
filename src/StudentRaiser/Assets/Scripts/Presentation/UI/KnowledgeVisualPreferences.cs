using UnityEngine;

namespace StudentRaiser
{
    internal static class KnowledgeVisualPreferences
    {
        private const string HiddenBarsKey = "StudentRaiser.HideMonsterHealthBars";
        private static bool? showMonsterHealthBars;

        internal static bool ShowMonsterHealthBars
        {
            get => showMonsterHealthBars ??= GamePreferences.GetInt(HiddenBarsKey) == 0;
            set
            {
                showMonsterHealthBars = value;
                GamePreferences.SetInt(HiddenBarsKey, value ? 0 : 1);
                GamePreferences.Save();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetCache() => showMonsterHealthBars = null;
    }
}
