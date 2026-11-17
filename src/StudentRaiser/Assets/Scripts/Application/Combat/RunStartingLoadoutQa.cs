#if UNITY_EDITOR || DEVELOPMENT_BUILD || RUN_BUILD_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace StudentRaiser
{
    internal sealed partial class RunBuildQa
    {
        private IEnumerator StartingLoadoutChecks(SurvivalWaveDirector director, SurvivalRunProgression run,
            SurvivalAutoMove auto, string output)
        {
            Application.logMessageReceived += (message, trace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception) return;
                File.WriteAllText(output + ".failure.txt", message + "\n" + trace);
                Application.Quit(21);
            };
            Time.captureDeltaTime = 0f;
            Application.targetFrameRate = 60;
            var checks = new List<string>();
            Action<bool, string> check = (pass, label) =>
            { if (!pass) throw new InvalidOperationException(label); checks.Add(label); };
            var permanent = director.GetComponent<SurvivalPermanentProgression>();
            var builds = director.GetComponent<KnowledgeCombatBuild>();
            var challenges = director.GetComponent<KnowledgeChallengeProgression>();
            var hud = director.GetComponent<KnowledgeTestHud>();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var page = typeof(KnowledgeTestHud).GetNestedType("Page", BindingFlags.NonPublic);
            Action<string> open = name => Invoke(hud, "OpenPage", Enum.Parse(page, name));
            Action<RunUpgrade[]> offer = ids =>
            {
                var cards = (List<RunUpgrade>)typeof(SurvivalRunProgression).GetField("offer", flags).GetValue(run);
                cards.Clear(); cards.AddRange(ids);
                typeof(SurvivalRunProgression).GetField("<PendingChoices>k__BackingField", flags).SetValue(run, 1);
                Invoke(run, "StartAutoDelay"); Invoke(run, "RefreshPause");
            };
            director.enabled = false; run.Weapon.enabled = false;
            auto.SetAutoHunt(false); run.SetAutoUpgrade(false);
            check(run.StartingLoadout.Count == 0 && run.ToolCount == 0, "Existing new-save main exam remains pencil-only");
            check(!run.TryToggleStartingWeapon(RunUpgrade.Sharp), "Battle cannot mutate next-run preparation");
            open("Skills");
            check(run.StartingWeaponUnlocked(RunUpgrade.Sharp), "Owned starter pencil unlocks sharp for old saves");
            check(!run.StartingWeaponUnlocked(RunUpgrade.Guard), "Undiscovered weapon remains locked");
            check(!run.TryToggleStartingWeapon(RunUpgrade.Guard), "Locked weapon cannot be selected");
            check(!run.TryToggleStartingWeapon((RunUpgrade)999), "Invalid weapon ID rejected");
            check(!run.TryToggleStartingWeapon(RunUpgrade.Rapid), "Passive cannot bypass weapon-only preparation");
            var selected = new[] { RunUpgrade.Sharp, RunUpgrade.Highlighter, RunUpgrade.PaperPlane, RunUpgrade.Guard };
            foreach (var id in selected) permanent.RecordSkillDiscovery(id);
            permanent.RecordSkillDiscovery(RunUpgrade.Apple);
            foreach (var id in selected) check(run.TryToggleStartingWeapon(id), "Select unlocked " + id);
            check(!run.TryToggleStartingWeapon(RunUpgrade.Apple), "Fifth starting tool rejected");
            check(run.ToolCount == 0, "Editing preparation does not alter current ranks");
            check(builds.TrySelect(StudyBuild.Highlighter), "Specialization can be saved with composition");
            Invoke(run, "LoadRunPreparation");
            check(run.StartingLoadout.SequenceEqual(selected), "Save reload preserves composition and order");
            director.RestartRun(); director.enabled = false; run.Weapon.enabled = false;
            Time.timeScale = 0f;
            check(run.ToolCount == 4 && selected.All(id => run.GetRank(id) == 1), "Main exam starts with all four tools at rank one");
            check(run.Level == 1 && run.PendingChoices == 0 && run.PassiveCount == 0, "Starting tools do not consume levels or grant passives");
            check(builds.ActiveBuild == StudyBuild.Highlighter, "Selected specialization applies at start");
            var attack = run.Weapon.ExactDamage;
            open("Skills");
            var walletField = typeof(SurvivalPermanentProgression).GetField("wallet", flags);
            var wallet = walletField.GetValue(permanent);
            wallet.GetType().GetField("studentFocusLevel").SetValue(wallet, 1000);
            walletField.SetValue(permanent, wallet);
            director.RestartRun(); director.enabled = false; run.Weapon.enabled = false;
            Time.timeScale = 0f;
            check(run.Weapon.ExactDamage > attack, "Permanent attack growth applies to composed run");
            open("Skills");
            yield return PreparationCapture(output, "composition");
            check(challenges.TrySelect(KnowledgeChallenge.David), "Practice can use prepared composition");
            director.RestartRun(); director.enabled = false; run.Weapon.enabled = false; Time.timeScale = 0f;
            check(run.ToolCount == 4 && selected.All(id => run.GetRank(id) == 1), "Practice uses identical starting composition");
            open("Skills"); challenges.TrySelect(KnowledgeChallenge.MainExam);
            director.RestartRun(); director.enabled = false; run.Weapon.enabled = false;
            auto.SetAutoHunt(true);
            check(!run.AutoUpgradeEnabled, "Enabling AUTO movement preserves manual skill selection");
            typeof(SurvivalRunProgression).GetField("<Level>k__BackingField", flags).SetValue(run, 2);
            offer(new[] { RunUpgrade.Power, RunUpgrade.Rapid, RunUpgrade.Pickup });
            yield return new WaitForSecondsRealtime(1.05f);
            check(run.CurrentOffer.Count == 3 && run.PendingChoices == 1 && Time.timeScale == 0f,
                "AUTO movement with selection OFF waits for manual card and pauses battle");
            check(auto.AutoHuntEnabled, "Manual choice does not turn AUTO movement off");
            yield return PreparationCapture(output, "manual-choice-auto-moving");
            check(run.TryChooseUpgrade(RunUpgrade.Rapid), "Player may manually choose a non-first card during AUTO");
            check(run.PendingChoices == 0 && run.GetRank(RunUpgrade.Rapid) == 1, "Manual selection consumes exactly one offer");
            run.SetAutoUpgrade(true);
            offer(new[] { RunUpgrade.Power, RunUpgrade.Rapid, RunUpgrade.Pickup });
            yield return new WaitForSecondsRealtime(1.05f);
            check(run.CurrentOffer.Count == 0 && run.PendingChoices == 0, "Selection ON consumes offered card after delay");
            run.SetAutoUpgrade(false);
            auto.SetAutoHunt(false); auto.SetAutoHunt(true);
            check(!run.AutoUpgradeEnabled, "AUTO off/on does not re-enable disabled selection");
            Invoke(run, "LoadRunPreparation");
            check(!run.AutoUpgradeEnabled, "Selection OFF persists after preference reload");
            run.SetAutoUpgrade(true); auto.SetAutoHunt(false);
            check(run.AutoUpgradeEnabled, "Disabling AUTO movement preserves selection ON");
            Invoke(run, "LoadRunPreparation");
            check(run.AutoUpgradeEnabled, "Selection ON persists after preference reload");
            auto.SetAutoHunt(true); run.SetAutoUpgrade(false); open("Auto");
            yield return PreparationCapture(output, "auto-settings");
            open("Skills");
            foreach (var id in selected) check(run.TryToggleStartingWeapon(id), "Remove " + id);
            Invoke(run, "LoadRunPreparation");
            director.RestartRun(); director.enabled = false; run.Weapon.enabled = false; Time.timeScale = 0f;
            check(run.ToolCount == 0, "Explicit empty composition persists and starts with pencil only");
            GamePreferences.SetString("StudentRaiser.Knowledge.StartingLoadoutV1", "v1;999,Power,Sharp,Sharp,Highlighter,PaperPlane,Guard,Apple");
            Invoke(run, "LoadRunPreparation");
            check(run.StartingLoadout.SequenceEqual(selected), "Malformed save rejects invalid, duplicate, passive and excess IDs");
            director.RestartRun(); director.enabled = false; run.Weapon.enabled = false; Time.timeScale = 0f;
            check(run.ToolCount == 4, "Repeated restart does not stack ranks or overflow slots");
            director.StartDungeon(DungeonRun.Tower(1)); director.enabled = false; run.Weapon.enabled = false;
            check(run.ToolCount == 4 && selected.All(id => run.GetRank(id) == 1), "Dungeon entry also receives prepared tools at rank one");
            director.RestartRun(); director.enabled = false; run.Weapon.enabled = false; Time.timeScale = 0f;
            open("Skills");
            check(run.TryToggleStartingWeapon(RunUpgrade.Guard), "High-level discovered tool removable");
            GamePreferences.SetString("StudentRaiser.Knowledge.StartingLoadoutV1", "v1;Bell");
            Invoke(run, "LoadRunPreparation"); director.RestartRun();
            check(run.GetRank(RunUpgrade.Bell) == 0, "Forged locked saved weapon is not granted at restart");
            File.WriteAllLines(output + ".checks.txt", checks);
            File.WriteAllText(output, "PASS " + checks.Count + " starting loadout / independent auto-selection checks; 9 framebuffer captures.");
            Debug.Log("STARTING_LOADOUT_QA_PASS " + checks.Count);
            Application.Quit(0);
        }

        private IEnumerator PreparationCapture(string output, string name)
        {
            foreach (var size in new[] { new Vector2Int(450, 800), new Vector2Int(360, 800), new Vector2Int(576, 1024) })
            {
                // A hidden launch at the already-selected size has no swapchain frame yet.
                Screen.SetResolution(size.x + 1, size.y, FullScreenMode.Windowed);
                for (var i = 0; i < 8; i++) yield return null;
                Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
                for (var i = 0; i < 15; i++) yield return null;
                // Prime the first DX12 readback as well as the frames after a resolution change.
                ScreenCapture.CaptureScreenshot(output + "." + name + "." + size.x + "x" + size.y + ".png");
                yield return new WaitForEndOfFrame();
                for (var i = 0; i < 8; i++) yield return null;
                ScreenCapture.CaptureScreenshot(output + "." + name + "." + size.x + "x" + size.y + ".png");
                yield return new WaitForEndOfFrame(); yield return null;
            }
        }
    }
}
#endif
