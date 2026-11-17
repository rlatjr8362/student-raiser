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
        private IEnumerator SkillGauges(SurvivalWaveDirector director, SurvivalRunProgression run,
            SurvivalAutoMove auto, string output)
        {
            Application.logMessageReceived += (message, trace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception) return;
                File.WriteAllText(output + ".failure.txt", message + "\n" + trace);
                Application.Quit(21);
            };
            Time.captureDeltaTime = 0f;
            var checks = new List<string>();
            var study = (SurvivalStudyAttacks)typeof(SurvivalRunProgression)
                .GetField("studyAttacks", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(run);
            var expansion = Expansion(run);
            Action reset = () =>
            {
                director.RestartRun();
                director.enabled = false;
                run.Weapon.enabled = false;
                auto.SetAutoHunt(false);
                run.SetAutoUpgrade(false);
                foreach (var mob in director.GetComponentsInChildren<SurvivalMob>()) director.Recycle(mob, false);
                Array.Clear(run.BuildRanks, 0, run.BuildRanks.Length);
                Invoke(run, "ApplyRanks");
                Time.timeScale = 0f;
            };
            Action<float> tickStudy = dt => study.Tick(dt, run.GetRank(RunUpgrade.Sharp), 0,
                run.GetRank(RunUpgrade.Highlighter), 0, run.GetRank(RunUpgrade.Eraser), 0);
            Action<string, float, float> near = (label, actual, expected) =>
            {
                if (Mathf.Abs(actual - expected) > .002f)
                    throw new InvalidOperationException(label + ": " + actual + " expected " + expected);
                checks.Add(label + " = " + actual.ToString("0.000"));
            };
            foreach (var id in RunBuildRules.Weapons)
            {
                reset();
                yield return null;
                run.BuildRanks[(int)id] = 1;
                Invoke(run, "ApplyRanks");
                near(id + " acquired ready", run.GetWeaponCastProgress(id), 1f);
                SpawnFixture(director, director.Player.transform.position + new Vector3(.5f, 1f));
                var basic = id == RunUpgrade.Sharp || id == RunUpgrade.Highlighter || id == RunUpgrade.Eraser;
                Action<float> tick = basic ? tickStudy : expansion.Tick;
                if (id == RunUpgrade.Trail) director.Player.transform.position += Vector3.right;
                tick(0f);
                near(id + " actual cast resets gauge", run.GetWeaponCastProgress(id), 0f);
                var interval = id == RunUpgrade.Sharp ? SurvivalStudyAttacks.SharpInterval(true)
                    : id == RunUpgrade.Highlighter ? SurvivalStudyAttacks.HighlighterInterval(false)
                    : id == RunUpgrade.Eraser ? SurvivalStudyAttacks.EraserInterval(false)
                    : RunWeaponBalance.Interval(id, 1);
                if (id == RunUpgrade.Compass)
                {
                    tick(.5f);
                    near("Compass includes active duration", run.GetWeaponCastProgress(id), .5f / (2f + interval));
                    var casts = expansion.CastCounts[0];
                    for (var frame = 0; frame < 400 && expansion.CastCounts[0] == casts; frame++) tick(.01f);
                    if (expansion.CastCounts[0] == casts) throw new InvalidOperationException("Compass did not recast");
                    near("Compass actual recast resets", run.GetWeaponCastProgress(id), 0f);
                    continue;
                }
                tick(interval * .25f);
                near(id + " quarter cycle", run.GetWeaponCastProgress(id), .25f);
                run.BuildRanks[(int)RunUpgrade.Rapid] = 3;
                Invoke(run, "ApplyRanks");
                near(id + " speed upgrade preserves charge", run.GetWeaponCastProgress(id), .25f);
                tick(interval * run.CooldownScale * .25f);
                near(id + " charges at upgraded speed", run.GetWeaponCastProgress(id), .5f);
                var before = run.GetWeaponCastProgress(id);
                run.BuildRanks[(int)RunUpgrade.Guard] = 1;
                Invoke(run, "ApplyRanks");
                near(id + " acquiring another weapon preserves charge", run.GetWeaponCastProgress(id), before);
                if (id == RunUpgrade.Bell || id == RunUpgrade.Guard)
                {
                    run.BuildRanks[(int)id] = 5;
                    Invoke(run, "ApplyRanks");
                    near(id + " level interval preserves charge", run.GetWeaponCastProgress(id), .5f);
                    interval = RunWeaponBalance.Interval(id, 5);
                }
                if (id == RunUpgrade.Trail) director.Player.transform.position += Vector3.right;
                tick(interval * run.CooldownScale * .501f);
                near(id + " next actual cast resets", run.GetWeaponCastProgress(id), 0f);
                yield return null;
                near(id + " paused frame holds charge", run.GetWeaponCastProgress(id), 0f);
            }

            reset();
            // A ready targeted weapon holds full instead of inventing casts without a target.
            run.BuildRanks[(int)RunUpgrade.Apple] = 1;
            Invoke(run, "ApplyRanks");
            expansion.Tick(30f);
            near("No target holds ready", run.GetWeaponCastProgress(RunUpgrade.Apple), 1f);
            SpawnFixture(director, director.Player.transform.position + Vector3.up);
            expansion.Tick(0f);
            near("Target returns: actual cast resets", run.GetWeaponCastProgress(RunUpgrade.Apple), 0f);

            var pencil = run.Weapon;
            pencil.RestartEncounter();
            pencil.Tick(0f);
            pencil.Tick(pencil.AttackInterval * .26f);
            near("Pencil actual volley resets", pencil.AttackCycleProgress, 0f);
            pencil.Tick(pencil.AttackInterval * .25f);
            near("Pencil quarter cycle", pencil.AttackCycleProgress, .25f);
            run.BuildRanks[(int)RunUpgrade.Rapid] = 3;
            Invoke(run, "ApplyRanks");
            near("Pencil speed change preserves charge", pencil.AttackCycleProgress, .25f);
            pencil.Tick(pencil.AttackInterval * .25f);
            near("Pencil faster cycle", pencil.AttackCycleProgress, .5f);

            reset();
            run.BuildRanks[(int)RunUpgrade.Sharp] = 1;
            run.BuildRanks[(int)RunUpgrade.Eraser] = 1;
            run.BuildRanks[(int)RunUpgrade.Apple] = 1;
            Invoke(run, "ApplyRanks");
            SpawnFixture(director, director.Player.transform.position + Vector3.up);
            tickStudy(0f); expansion.Tick(0f);
            tickStudy(.5f); expansion.Tick(.5f);
            foreach (var size in new[] { new Vector2Int(450, 800), new Vector2Int(360, 800), new Vector2Int(576, 1024) })
            {
                Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
                for (var frame = 0; frame < 5; frame++) yield return null;
                ScreenCapture.CaptureScreenshot(output + "." + size.x + "x" + size.y + ".png");
                yield return new WaitForEndOfFrame();
                yield return null;
            }
            reset();
            near("Restart clears unowned gauge", run.GetWeaponCastProgress(RunUpgrade.Apple), 0f);
            File.WriteAllLines(output + ".checks.txt", checks);
            File.WriteAllText(output, "PASS " + checks.Count + " skill gauge checks and 3 framebuffer captures.");
            Debug.Log("SKILL_GAUGE_QA_PASS " + checks.Count);
            Application.Quit(0);
        }
    }
}
#endif
