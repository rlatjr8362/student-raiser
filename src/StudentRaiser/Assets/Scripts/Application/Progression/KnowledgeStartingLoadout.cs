using System;
using System.Collections.Generic;

namespace StudentRaiser
{
    public sealed partial class SurvivalRunProgression
    {
        private const string StartingLoadoutKey = "StudentRaiser.Knowledge.StartingLoadoutV1";
        private const string AutoUpgradeKey = "StudentRaiser.Knowledge.AutoSkillSelection";
        private readonly List<RunUpgrade> startingLoadout = new List<RunUpgrade>(RunBuildRules.WeaponSlots);
        private IReadOnlyList<RunUpgrade> readOnlyStartingLoadout;
        private bool hasStartingLoadout;
        public IReadOnlyList<RunUpgrade> StartingLoadout => readOnlyStartingLoadout ??= startingLoadout.AsReadOnly();
        public const int StartingWeaponSlots = RunBuildRules.WeaponSlots;

        private void LoadRunPreparation()
        {
            AutoUpgradeEnabled = GamePreferences.GetInt(AutoUpgradeKey) == 1;
            startingLoadout.Clear();
            var saved = GamePreferences.GetString(StartingLoadoutKey);
            hasStartingLoadout = saved.StartsWith("v1;", StringComparison.Ordinal);
            if (!hasStartingLoadout) return;
            foreach (var entry in saved.Substring(3).Split(','))
                if (Enum.TryParse(entry, out RunUpgrade id) && Array.IndexOf(RunBuildRules.Weapons, id) >= 0
                    && !startingLoadout.Contains(id) && startingLoadout.Count < StartingWeaponSlots)
                    startingLoadout.Add(id);
        }

        public bool StartingWeaponUnlocked(RunUpgrade id)
        {
            var index = Array.IndexOf(RunBuildRules.Weapons, id);
            var permanent = GetComponent<SurvivalPermanentProgression>();
            if (index < 0 || permanent == null || !permanent.isActiveAndEnabled) return false;
            if (permanent.SkillDiscovered(index)) return true;
            // Owning a weapon also unlocks its matching combat tool, including old saves.
            if (index < 3)
                foreach (var gear in KnowledgeEquipmentCatalog.ForFamily((WeaponFamily)index))
                    if (permanent.IsOwned(gear.Id)) return true;
            return false;
        }

        public bool TryToggleStartingWeapon(RunUpgrade id)
        {
            if (!isActiveAndEnabled || !ExpandedCombat || EditingPriority || CurrentOffer.Count > 0
                || (!ManagementOpen && !(GetComponent<SurvivalPermanentProgression>().HasResult && !director.IsRunning)))
                return false;
            if (!startingLoadout.Remove(id))
            {
                if (!StartingWeaponUnlocked(id) || startingLoadout.Count >= StartingWeaponSlots) return false;
                startingLoadout.Add(id);
            }
            SaveStartingLoadout();
            return true;
        }

        internal void SaveStartingLoadout()
        {
            hasStartingLoadout = true;
            GamePreferences.SetString(StartingLoadoutKey, "v1;" + string.Join(",", startingLoadout));
            GamePreferences.Save();
        }

        private void ApplyStartingLoadout(KnowledgeCombatBuild build)
        {
            if (!hasStartingLoadout)
            {
                if (!director.IsTimedMainExam && !director.IsDungeon)
                    ranks[(int)KnowledgeCombatBuild.StartingSkill(build.ActiveBuild)] = 1;
                return;
            }
            var count = 0;
            foreach (var id in startingLoadout)
                if (StartingWeaponUnlocked(id) && count++ < StartingWeaponSlots) ranks[(int)id] = 1;
        }
    }
}
