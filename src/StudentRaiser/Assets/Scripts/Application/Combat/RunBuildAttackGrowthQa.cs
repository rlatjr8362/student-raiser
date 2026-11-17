#if UNITY_EDITOR || DEVELOPMENT_BUILD || RUN_BUILD_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace StudentRaiser
{
    internal sealed partial class RunBuildQa
    {
        [Serializable] private sealed class AttackGrowthReport
        {
            public string status;
            public List<string> passed = new List<string>(), failed = new List<string>();
        }
        [Serializable] private sealed class PreviousGrowthSave
        {
            public int saveVersion = 11, studentFocusLevel = 50, studentStaminaLevel = 200;
            public long pocketMoney = 1000000, goldMarks = 10000;
            public int[] extraStudentTicks = { 150, 50, 123, 456, 78, 901 };
            public int[] contractRanks = { 10, 20, 30, 40 };
            public int[] researchRanks = { 100, 50, 20 };
            public int discoveredSkills = (1 << 13) - 1;
            public int[] skillRanks = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 };
            public int[] skillAwakenings = { 0, 1, 2, 3, 0, 1, 2, 3, 0, 1, 2, 3, 0 };
            public int[] supportCopies = new int[26], supportTicks = new int[26], supportAwakening = new int[26];
            public int[] supportEquipped = { 4, 13, 0, 0, 23, 25 };
        }
        private static void SetField(object target, string name, object value)
            => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(target, value);
        private static object GetField(object target, string name)
            => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(target);

        private IEnumerator AttackGrowth(SurvivalWaveDirector director, SurvivalRunProgression run, SurvivalAutoMove auto,
            Report fixtureReport, string output)
        {
            var result = new AttackGrowthReport();
            void Check(bool condition, string label) { (condition ? result.passed : result.failed).Add(label); }
            bool Near(double a, double b) => Math.Abs(a - b) <= Math.Max(1d, Math.Abs(b)) * 1e-9;
            var permanent = director.GetComponent<SurvivalPermanentProgression>();
            const string key = "StudentRaiser.Knowledge.PermanentProgression";
            void Load(string json)
            {
                // The caller can only enter via -run-build-qa, which isolates every GamePreferences key.
                GamePreferences.SetString(key, json);
                Invoke(permanent, "LoadWallet");
                director.RestartRun(); auto.SetAutoHunt(false); run.SetAutoUpgrade(false);
            }
            var previous = new PreviousGrowthSave();
            foreach (var id in new[] { 3, 12, 22, 24 })
            { previous.supportCopies[id] = 5; previous.supportTicks[id] = 27; previous.supportAwakening[id] = id < 18 ? 1 : 0; }
            var oldJson = JsonUtility.ToJson(previous);
            Load(oldJson);
            Check(Near((double)permanent.StudentLevel(StudentUpgrade.Focus), 6.5d), "old attack and retired training merge into attack");
            Check(Near(permanent.StudentDamageBonus, 13d), "converted base damage contribution retained");
            Check(permanent.PocketMoney == previous.pocketMoney, "currency preserved during migration");
            Check(permanent.StudentLevel(StudentUpgrade.Stamina) == 2m, "health training preserved");
            var expected = new[] { 1.23m, 4.56m, .78m, 9.01m };
            for (var i = 0; i < 4; i++)
                Check(permanent.StudentLevel((StudentUpgrade)(i + 4)) == expected[i], "secondary stat index preserved " + i);
            Check(permanent.ContractRank(0) == 30 && permanent.ContractRank(1) == 30 && permanent.ContractRank(2) == 40,
                "contracts merge without shifting health or critical damage");
            Check(SurvivalPermanentProgression.StudentStats.Length == 7 && Enum.GetValues(typeof(StudentUpgrade)).Length == 7,
                "six combat stats and movement training remain active");
            run.SetManagementOpen(true);
            foreach (var invalid in new[] { -1, 2, 3, 9 })
                Check(!permanent.CanTrain((StudentUpgrade)invalid) && !permanent.TryTrain((StudentUpgrade)invalid), "retired or invalid purchase rejected " + invalid);
            Check(permanent.TryTrain(StudentUpgrade.Focus), "unified attack can still be trained");
            var saved = GamePreferences.GetString(key);
            Check((int)GetField(GetField(permanent, "wallet"), "saveVersion") == 13, "new schema saved on transaction");
            Load(saved); var normalized = JsonUtility.ToJson(GetField(permanent, "wallet"));
            Invoke(permanent, "LoadWallet");
            Check(normalized == JsonUtility.ToJson(GetField(permanent, "wallet")), "reloading new save is idempotent");
            Check(permanent.StudentLevel(StudentUpgrade.Focus) == 6.51m, "conversion not applied twice after saving");
            for (var i = 0; i < RunBuildRules.Weapons.Length; i++)
                Check(permanent.SkillDiscovered(i) && permanent.SkillRank(i) == previous.skillRanks[i]
                    && permanent.SkillAwakening(i) == previous.skillAwakenings[i], "skill progress retained " + RunBuildRules.Weapons[i]);
            foreach (var id in new[] { 3, 12, 22, 24 })
                Check(KnowledgeSupportCatalog.Get(id).Stat == SupportStat.Damage && permanent.SupportCopies(id) == 5
                    && permanent.SupportTicks(id) == 27 && permanent.SupportAwakening(id) == (id < 18 ? 1 : 0), "support item converted with progress " + id);
            Check(permanent.SupportEquipped(SupportSlot.Spirit) == 3 && permanent.SupportEquipped(SupportSlot.Wing) == 12
                && permanent.SupportEquipped(SupportSlot.Earring) == 22 && permanent.SupportEquipped(SupportSlot.Seal) == 24,
                "support equipment choices preserved");
            Check(Near(permanent.NextTrialHealth, (120d + permanent.EquipmentHealthBonus) * 1.086d), "health contract retains its effect");
            Check(Near(permanent.NextCriticalDamage, 150d + 45.6d + 2d + 4.8d), "critical contract retains its effect");

            var capped = new PreviousGrowthSave { studentFocusLevel = int.MaxValue,
                extraStudentTicks = new[] { int.MaxValue, int.MaxValue, 0, 0, 0, 0 }, contractRanks = new[] { 500, 500, 500, 500 } };
            Load(JsonUtility.ToJson(capped));
            Check(Near(permanent.StudentDamageBonus, int.MaxValue * .18d), "overflow conversion retains damage beyond training limit");
            Check(permanent.ContractRank(0) == 1000 && permanent.ContractRank(1) == 500 && permanent.ContractRank(2) == 500,
                "fully trained contracts retain all ranks");

            Load("{}");
            Check(permanent.StudentDamageBonus == 0d && permanent.ContractRank(0) == 0, "fresh save remains unchanged");
            Check(RunBuildRules.Weapons.Length == 13 && permanent.AppliedAttackMultiplier == 1d, "all 13 tools retained with fresh account balance");
            var basePencil = run.Weapon.ExactDamage;
            var neutral = new PreviousGrowthSave { studentFocusLevel = 500, extraStudentTicks = new int[6],
                contractRanks = new int[4], researchRanks = new int[3], skillRanks = new int[13], skillAwakenings = new int[13] };
            Load(JsonUtility.ToJson(neutral));
            Check(Near(run.Weapon.ExactDamage - basePencil, 10d), "attack training increases basic attack");
            var expansion = Expansion(run); SetField(expansion, "permanent", permanent);
            var baseline = new Dictionary<RunUpgrade, double>();
            foreach (var id in RunBuildRules.Weapons)
                if (id >= RunUpgrade.Compass && id != RunUpgrade.Bell && id != RunUpgrade.Guard)
                { run.BuildRanks[(int)id] = 1; baseline[id] = (double)Invoke(expansion, "Damage", id); }
            neutral.contractRanks = new[] { 100, 150, 0, 0 }; neutral.researchRanks = new[] { 100, 0, 0 };
            Load(JsonUtility.ToJson(neutral));
            Check(Near(permanent.AppliedAttackMultiplier, 1.4d), "research and merged contract contribute once to shared multiplier");
            expansion = Expansion(run); SetField(expansion, "permanent", permanent);
            foreach (var pair in baseline)
            {
                run.BuildRanks[(int)pair.Key] = 1;
                Check(Near((double)Invoke(expansion, "Damage", pair.Key), pair.Value * 1.4d), "attack multiplier applied once " + pair.Key);
            }
            var study = (SurvivalStudyAttacks)GetField(run, "studyAttacks"); SetField(study, "permanent", permanent);
            Check(Near((double)Invoke(study, "Roll", 10d), 14d), "original three tools share attack multiplier");
            var current = permanent.AppliedAttackMultiplier;
            run.SetManagementOpen(true);
            Check(permanent.TrySideGrowth(true, 0, 1), "attack contract purchase works");
            Check(permanent.AppliedAttackMultiplier == current, "paused purchase does not alter current combat snapshot");
            director.RestartRun();
            Check(Near(permanent.AppliedAttackMultiplier, current + .0012d), "next trial applies contract growth once");
            Check(Near(permanent.NextTrialPower().Basic, permanent.NextTrialAttack(KnowledgeCombatBuild.PencilMultiplier(StudyBuild.Precision))),
                "power display uses actual pencil damage with no extra stat");

            Load("{}");
            for (var i = 0; i < 3; i++)
            {
                director.RestartRun(); auto.SetAutoHunt(false); run.SetAutoUpgrade(false);
                var mob = SpawnFixture(director, director.Player.transform.position + new Vector3(.8f, .25f, 0));
                study = (SurvivalStudyAttacks)GetField(run, "studyAttacks");
                var hp = mob.Health.ExactCurrentHealth;
                study.Tick(.1f, i == 0 ? 1 : 0, 0, i == 1 ? 1 : 0, 0, i == 2 ? 1 : 0, 0);
                if (i == 1) { mob.Health.ApplyDamage(1); mob.Health.ApplyDamage(1); }
                Check(i == 0 ? run.SharpHitCount > 0 && mob.Health.ExactCurrentHealth < hp
                    : i == 1 ? run.HighlighterBurstCount > 0 && mob.Health.ExactCurrentHealth < hp - 2
                    : run.EraserPulseCount > 0 && mob.Health.ExactCurrentHealth < hp, "original tool live effect " + RunBuildRules.Weapons[i]);
            }
            yield return Fixtures(director, run, auto, fixtureReport, output + ".tools");
            Check(fixtureReport.status == "fixtures-pass", "ten expanded tools plus regeneration and revival pass live fixtures");
            File.WriteAllText(output + ".tools.json", JsonUtility.ToJson(fixtureReport, true));

            result.status = result.failed.Count == 0 ? "passed" : "failed";
            File.WriteAllText(output, JsonUtility.ToJson(result, true));
            Debug.Log("ATTACK_GROWTH_QA_" + result.status.ToUpperInvariant() + " " + output);
            Application.Quit(result.failed.Count == 0 ? 0 : 13);
        }

    }
}
#endif
