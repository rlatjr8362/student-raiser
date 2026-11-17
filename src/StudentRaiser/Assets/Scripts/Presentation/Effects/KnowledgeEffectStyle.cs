using UnityEngine;

namespace StudentRaiser
{
    public enum CombatEffectStyle { Current, Cooked }

    public static class KnowledgeEffectStyle
    {
        // Start with the newly approved selection, even if the old all-Cooked comparison was disabled.
        private const string Key = "StudentRaiser.UseOriginalCombatEffects.SelectedV1";
        private static CombatEffectStyle? cached;

        public static CombatEffectStyle Selected
        {
            get => cached ??= GamePreferences.GetInt(Key) == 1 ? CombatEffectStyle.Current : CombatEffectStyle.Cooked;
            set
            {
                if (Selected == value) return;
                cached = value;
                GamePreferences.SetInt(Key, value == CombatEffectStyle.Current ? 1 : 0);
                GamePreferences.Save();
                KnowledgeSharpHitEffects.ReloadAll();
            }
        }

        internal static T Load<T>(string name) where T : Object
        {
            if (Selected == CombatEffectStyle.Cooked)
            {
                var cooked = Resources.Load<T>("CombatEffects/Cooked/" + name);
                if (cooked != null) return cooked;
            }
            return Resources.Load<T>("CombatEffects/" + name);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetCache() => cached = null;
    }
}
