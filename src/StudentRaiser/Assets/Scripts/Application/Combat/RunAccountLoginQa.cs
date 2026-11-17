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
        private IEnumerator AccountLoginChecks(string output)
        {
            if (!GamePreferences.IsDiagnostic) throw new InvalidOperationException("Save isolation required");
            DontDestroyOnLoad(gameObject);
            Application.runInBackground = true;
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            Application.logMessageReceived += (message, trace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception) return;
                File.WriteAllText(output + ".failure.txt", message + "\n" + trace);
                Application.Quit(21);
            };
            var checks = new List<string>();
            Action<bool, string> check = (pass, label) =>
            { if (!pass) throw new InvalidOperationException(label); checks.Add("PASS: " + label); };
            var go = new GameObject("Isolated account QA"); DontDestroyOnLoad(go);
            var account = go.AddComponent<GameAccountService>(); go.AddComponent<AccountSavePanel>();
            var type = typeof(GameAccountService);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Action<string, object> set = (name, value) => type.GetField(name, flags).SetValue(account, value);
            var sessionType = type.GetNestedType("Session", BindingFlags.NonPublic);
            var session = Activator.CreateInstance(sessionType);
            sessionType.GetField("accountId").SetValue(session, "qa-account");
            sessionType.GetField("token").SetValue(session, "isolated-fixture");
            sessionType.GetField("provider").SetValue(session, "google");
            set("session", session);
            Func<string, IEnumerator> fetch = scenario =>
            {
                set("server", Arg("-qa-account-server") + "/" + scenario);
                type.GetProperty("Busy", flags).SetValue(account, true);
                return (IEnumerator)type.GetMethod("FetchCloud", flags).Invoke(account, new object[] { true });
            };
            Action finish = () => type.GetProperty("Busy", flags).SetValue(account, false);
            Action<string, string, string> binding = (owner, revision, dirty) =>
            { SaveArchiveStore.SetMetadata("Owner", owner); SaveArchiveStore.SetMetadata("Revision", revision); SaveArchiveStore.SetMetadata("Dirty", dirty); };
            var local = SaveArchiveStore.Capture();
            AccountSavePanel.OpenFromSettings();
            yield return fetch("empty"); finish();
            check(!account.NeedsChoice && !AccountSavePanel.IsOpen, "First account uploads local save and closes login without extra clicks");
            check(SaveArchiveStore.GetMetadata("Owner") == "qa-account" && SaveArchiveStore.GetMetadata("Revision") == "1", "First upload binds the account revision");
            check(CouponSaveSnapshot.Matches(local, SaveArchiveStore.Capture()), "First login retains local progress");
            binding("qa-account", "1", "0"); GamePreferences.Save();
            check(SaveArchiveStore.GetMetadata("Dirty") == "0", "Unchanged background save does not invent an offline conflict");
            binding("qa-account", "1", "1");
            yield return fetch("same"); finish();
            check(!account.NeedsChoice && CouponSaveSnapshot.Matches(local, SaveArchiveStore.Capture()), "Same revision preserves unsent local progress");
            check(SaveArchiveStore.GetMetadata("Dirty") == "1", "Offline changes remain queued for upload");
            yield return fetch("newer"); finish();
            check(account.NeedsChoice && CouponSaveSnapshot.Matches(local, SaveArchiveStore.Capture()), "Diverged offline and remote progress is never overwritten automatically");
            yield return fetch("invalid"); finish();
            check(!account.CanChooseRecord && CouponSaveSnapshot.Matches(local, SaveArchiveStore.Capture()), "Corrupt remote save preserves local data");
            yield return fetch("offline"); finish();
            check(!account.CanChooseRecord && CouponSaveSnapshot.Matches(local, SaveArchiveStore.Capture()), "Network failure preserves local data");
            yield return fetch("race"); finish();
            check(account.NeedsChoice && CouponSaveSnapshot.Matches(local, SaveArchiveStore.Capture()), "Concurrent first upload fetches conflict without retrying an overwrite");

            binding("another-account", "9", "1");
            GameFrameRate.Selected = 60; GameMusicPreferences.Enabled = true;
            CombatAudioPreferences.Enabled = true; JoystickPreferences.Fixed = false;
            KnowledgeVisualPreferences.ShowMonsterHealthBars = true;
            KnowledgeEffectStyle.Selected = CombatEffectStyle.Cooked;
            var beforeRestore = SaveArchiveStore.Capture();
            var oldWallet = FindAnyObjectByType<SurvivalPermanentProgression>();
            yield return fetch("existing"); finish(); yield return null;
            var wallet = FindAnyObjectByType<SurvivalPermanentProgression>();
            check(oldWallet == null && wallet != null && wallet.PocketMoney == 777, "Existing account automatically reloads live gameplay with cloud wallet");
            check(!SaveArchiveStore.RequiresRestart && !account.ApplyingSave && !AccountSavePanel.IsOpen && account.SignedIn, "Automatic restore needs no confirmation or application restart and retains login");
            check(CouponSaveSnapshot.Matches(beforeRestore, SaveArchiveStore.BeforeRestore), "Previous device record remains in recovery backup");
            check(GameFrameRate.Selected == 30 && Application.targetFrameRate == 30 && !GameMusicPreferences.Enabled
                && !CombatAudioPreferences.Enabled && JoystickPreferences.Fixed && !KnowledgeVisualPreferences.ShowMonsterHealthBars
                && KnowledgeEffectStyle.Selected == CombatEffectStyle.Current, "All persisted settings caches refresh with the restored record");
            check(SaveArchiveStore.GetMetadata("Owner") == "qa-account" && SaveArchiveStore.GetMetadata("Revision") == "2", "Restored profile stays bound for automatic saves");
            binding("qa-account", "2", "0");
            yield return fetch("existing"); finish();
            check(wallet == FindAnyObjectByType<SurvivalPermanentProgression>(), "Matching saved login reconnects without a reload loop");

            AccountSavePanel.OpenFromSettings();
            binding("qa-account", "2", "0");
            yield return fetch("latest"); finish(); yield return null;
            check(wallet == null && FindAnyObjectByType<SurvivalPermanentProgression>().PocketMoney == 888,
                "Newer clean cloud record applies directly from paused settings");
            // Diagnostic scene listener skips the title; production returns to its normal title.
            GameTitleScreen.Show(); yield return null;
            check(GameTitleScreen.WaitingForStart && Time.timeScale == 0 && !AccountSavePanel.BlocksGameStart,
                "Restored game returns to a ready title with normal start available");
            check(FindObjectsByType<GameAccountService>(FindObjectsSortMode.None).Length == 1, "Scene reload retains exactly one account service");
            File.WriteAllText(output, string.Join("\n", checks));
            Application.Quit(0);
        }
    }
}
#endif
