using System;
using UnityEngine;

namespace StudentRaiser
{
    internal static class MonthlyExamRules
    {
        internal const int UnlockFloor = 3;
        private static readonly int[] Rewards = { 10, 15, 20, 25, 30, 40, 50, 60, 75, 100 };
        internal static int StageCount => Rewards.Length;
        internal static int Chests(int stage) => Rewards[stage - 1];

        internal static int PeriodAt(DateTime utc)
        {
            var korea = utc.AddHours(9);
            return korea.Year * 100 + korea.Month;
        }
        internal static bool ValidPeriod(int period) => period >= 202001 && period <= 999912 && period % 100 is >= 1 and <= 12;
        internal static string PeriodLabel(int period) => $"{period / 100}년 {period % 100}월";

        internal static int OpeningCount(int stage) => 3 + (stage - 1) / 3;
        internal static int SecondCount(int stage) => 3 + stage / 2;
        internal static KnowledgeChallenge Boss(int stage) => stage switch
        {
            3 => KnowledgeChallenge.David,
            6 => KnowledgeChallenge.Michelangelo,
            9 => KnowledgeChallenge.Oppenheimer,
            10 => KnowledgeChallenge.Einstein,
            _ => KnowledgeChallenge.MainExam
        };
        internal static int Seconds(int stage) => stage switch { 3 => 75, 6 => 90, 9 => 100, 10 => 110, _ => 45 };
        internal static float HealthScale(int stage) => stage switch { 3 => 1.05f, 6 => 1.4f, 9 => 2f, _ => 2.65f };
    }

    public sealed partial class SurvivalWaveDirector
    {
        private bool monthlySecondPhase;
        internal int MonthlyKillTarget => MonthlyExamRules.OpeningCount(Dungeon.MonthlyStage)
            + (MonthlyExamRules.Boss(Dungeon.MonthlyStage) == KnowledgeChallenge.MainExam
                ? MonthlyExamRules.SecondCount(Dungeon.MonthlyStage) : 0);

        private void BeginMonthlyExam()
        {
            monthlySecondPhase = false;
            SpawnMonthlyPack(MonthlyExamRules.OpeningCount(Dungeon.MonthlyStage), false);
        }

        private void AdvanceMonthlyExam()
        {
            var stage = Dungeon.MonthlyStage;
            var boss = MonthlyExamRules.Boss(stage);
            var cleared = boss == KnowledgeChallenge.MainExam ? Kills >= MonthlyKillTarget : soloBoss != null && !soloBoss.IsAlive;
            if (cleared) { Finish(true); return; }
            if (!player.IsAlive || Elapsed >= Dungeon.TimeLimit) { Finish(false); return; }
            if (monthlySecondPhase || Kills < MonthlyExamRules.OpeningCount(stage)) return;

            monthlySecondPhase = true;
            if (boss == KnowledgeChallenge.MainExam)
                SpawnMonthlyPack(MonthlyExamRules.SecondCount(stage), true);
            else
            {
                clock.BeginBoss();
                PracticeEnemy(boss).SetDifficultyMultipliers(MonthlyExamRules.HealthScale(stage), 1f + stage * .04f);
                BeginSoloBoss(boss);
                soloBoss.transform.position = player.transform.position + new Vector3(.4f, 1.95f, 0f);
            }
            dungeonProgression.OfferDungeonUpgrade();
        }

        private void SpawnMonthlyPack(int count, bool second)
        {
            var stage = Dungeon.MonthlyStage;
            for (var i = 0; i < count; i++)
            {
                var rank = stage >= 7 && i % 4 == 0 ? 10 : stage >= 4 && i % 3 == 0 ? 6 : 1 + (stage + i) % 3;
                var original = SurvivalWaveRules.ExamProfile(rank, 2);
                var profile = new SurvivalMobProfile(original.Role, 5 + stage * 2 + original.Health / 4,
                    original.Damage + stage / 3, original.Speed, original.Size);
                SpawnMob(rank, DungeonEntry(i, count, stage * 31f + (second ? 135f : 0f), 2.5f), profile);
            }
        }
    }

    public sealed partial class SurvivalPermanentProgression
    {
        internal bool MonthlyExamUnlocked => IsKnowledgeTestScene && TowerUnlocked && TowerHighest >= MonthlyExamRules.UnlockFloor;
        internal int MonthlyPeriod => Math.Max(wallet.monthlyExamPeriod, MonthlyExamRules.PeriodAt(DateTime.UtcNow));
        internal int MonthlyHighest => MonthlyHighestIn(MonthlyPeriod);
        internal int MonthlyHighestAvailable => MonthlyExamUnlocked ? Math.Min(MonthlyExamRules.StageCount, MonthlyHighest + 1) : 0;
        internal bool LastMonthlyFirstClear { get; private set; }

        private int MonthlyHighestIn(int period) => period == wallet.monthlyExamPeriod ? wallet.monthlyExamHighest : 0;
        internal bool CanEnterMonthlyExam(int stage) => CanTransact && stage >= 1 && stage <= MonthlyHighestAvailable;

        internal bool TryEnterMonthlyExam(int stage, bool abandon)
        {
            if (!CanTransact || !MonthlyExamUnlocked || (director.IsRunning && !abandon)) return false;
            var period = MonthlyPeriod;
            if (stage < 1 || stage > Math.Min(MonthlyExamRules.StageCount, MonthlyHighestIn(period) + 1)) return false;
            if (period != wallet.monthlyExamPeriod)
            {
                var next = wallet;
                next.monthlyExamPeriod = period;
                next.monthlyExamHighest = 0;
                SaveWallet(next);
            }
            director.StartDungeon(DungeonRun.Monthly(stage, period));
            return true;
        }

        private DungeonReward SettleMonthlyExam(ref Wallet next, DungeonRun run)
        {
            // Midnight during a run leaves that run attached to the month selected at entry.
            if (run.MonthlyPeriod != next.monthlyExamPeriod || run.MonthlyStage != next.monthlyExamHighest + 1) return default;
            LastMonthlyFirstClear = true;
            next.monthlyExamHighest = run.MonthlyStage;
            return new DungeonReward(0, 0, 0, 0, MonthlyExamRules.Chests(run.MonthlyStage));
        }

        private static void NormalizeMonthlyExamWallet(ref Wallet value)
        {
            if (!MonthlyExamRules.ValidPeriod(value.monthlyExamPeriod))
            {
                value.monthlyExamPeriod = 0;
                value.monthlyExamHighest = 0;
            }
            else value.monthlyExamHighest = Math.Clamp(value.monthlyExamHighest, 0, MonthlyExamRules.StageCount);
        }
    }
}
