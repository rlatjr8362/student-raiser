using System;
using UnityEngine;

namespace StudentRaiser
{
    internal enum RaidDifficulty { Intro = 1, Standard, Advanced, Final }

    internal readonly struct RaidExam
    {
        internal readonly string Title;
        internal readonly KnowledgeChallenge Boss;
        internal readonly int Seconds;
        internal readonly float HealthMultiplier, DamageMultiplier;
        internal readonly DungeonReward FirstReward, RepeatReward;

        internal RaidExam(string title, KnowledgeChallenge boss, int seconds, float healthMultiplier, float damageMultiplier,
            int firstPieces, int firstChests, int repeatPieces, int repeatChests)
        {
            Title = title;
            Boss = boss;
            Seconds = seconds;
            HealthMultiplier = healthMultiplier;
            DamageMultiplier = damageMultiplier;
            FirstReward = new DungeonReward(0, firstPieces, 0, 0, firstChests);
            RepeatReward = new DungeonReward(0, repeatPieces, 0, 0, repeatChests);
        }
    }

    internal static class KnowledgeRaidRules
    {
        internal const int UnlockFloor = 5;
        private static readonly RaidExam[] Exams =
        {
            new RaidExam("입문", KnowledgeChallenge.David,        90, 1.35f, 1.05f, 12, 30, 3,  5),
            new RaidExam("보통", KnowledgeChallenge.Michelangelo, 100, 2.1f,  1.25f, 20, 50, 5,  8),
            new RaidExam("심화", KnowledgeChallenge.Oppenheimer,  110, 3f,    1.5f,  30, 80, 8, 12),
            new RaidExam("최종", KnowledgeChallenge.Einstein,     120, 4f,    1.75f, 45, 120, 12, 18)
        };

        internal static int Count => Exams.Length;
        internal static bool Valid(RaidDifficulty difficulty) => (uint)((int)difficulty - 1) < Exams.Length;
        internal static RaidExam Get(RaidDifficulty difficulty) => Exams[(int)difficulty - 1];
    }

    public sealed partial class SurvivalWaveDirector
    {
        private void BeginRaid()
        {
            var exam = KnowledgeRaidRules.Get(Dungeon.RaidDifficulty);
            clock.BeginBoss();
            PracticeEnemy(exam.Boss).SetDifficultyMultipliers(exam.HealthMultiplier, exam.DamageMultiplier);
            BeginSoloBoss(exam.Boss);
            soloBoss.transform.position = player.transform.position + new Vector3(.4f, 1.95f, 0f);
        }

        private void AdvanceRaid()
        {
            if (soloBoss != null && !soloBoss.IsAlive) { Finish(true); return; }
            if (!player.IsAlive || Elapsed >= Dungeon.TimeLimit) { Finish(false); return; }
            if (Elapsed >= 20d) dungeonProgression.OfferDungeonUpgrade(Elapsed >= 45d ? 3 : 2);
        }
    }

    public sealed partial class SurvivalPermanentProgression
    {
        internal int RaidHighestClear => wallet.raidHighestClear;
        internal bool RaidUnlocked => IsKnowledgeTestScene && TowerUnlocked && TowerHighest >= KnowledgeRaidRules.UnlockFloor;
        internal int RaidHighestAvailable => RaidUnlocked ? Math.Min(RaidHighestClear + 1, KnowledgeRaidRules.Count) : 0;
        internal bool LastRaidFirstClear { get; private set; }

        internal bool CanEnterRaid(RaidDifficulty difficulty) => CanTransact && KnowledgeRaidRules.Valid(difficulty)
            && (int)difficulty <= RaidHighestAvailable;

        internal bool TryEnterRaid(RaidDifficulty difficulty, bool abandon)
        {
            if (!CanEnterRaid(difficulty) || (director.IsRunning && !abandon)) return false;
            director.StartDungeon(DungeonRun.SoloRaid(difficulty));
            return true;
        }

        private DungeonReward SettleRaid(ref Wallet next, RaidDifficulty difficulty)
        {
            var rank = (int)difficulty;
            var exam = KnowledgeRaidRules.Get(difficulty);
            LastRaidFirstClear = rank == next.raidHighestClear + 1;
            if (!LastRaidFirstClear) return exam.RepeatReward;
            next.raidHighestClear = rank;
            return exam.FirstReward;
        }
    }
}
