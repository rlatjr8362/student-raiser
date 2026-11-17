using System;

namespace StudentRaiser
{
    internal static class SpecialExamRules
    {
        internal const int DefenseUnlockFloor = 3, ScoreUnlockFloor = 5;
        internal const int DefenseWaves = 6, DefenseWaveSeconds = 25, DefenseBreakSeconds = 3, AnswerBoxMaxHealth = 120;
        private static readonly long[] ScoreGoals = { 100, 300, 600, 1000 };
        private static readonly int[] Research = { 0, 4, 8, 14, 22 };
        private static readonly int[] ScoreChests = { 0, 0, 5, 10, 20 };
        internal static int ScoreTierCount => ScoreGoals.Length;
        internal static long ScoreGoal(int tier) => ScoreGoals[tier - 1];

        internal static int ScoreTier(long points)
        {
            var tier = 0;
            while (tier < ScoreGoals.Length && points >= ScoreGoals[tier]) tier++;
            return tier;
        }

        internal static DungeonReward DefenseReward(int waves, int paidWaves)
        {
            var extra = Math.Max(0, waves - paidWaves);
            return new DungeonReward(extra * 5, extra * 2, 0, 0, waves == DefenseWaves && paidWaves < DefenseWaves ? 20 : 0);
        }

        internal static DungeonReward ScoreReward(int tier, int paidTier)
        {
            if (tier <= paidTier) return default;
            return new DungeonReward(0, 0, 0, 0, ScoreChests[tier] - ScoreChests[paidTier], Research[tier] - Research[paidTier]);
        }

        internal static int UnlockFloor(DungeonKind kind) => kind == DungeonKind.Defense ? DefenseUnlockFloor : ScoreUnlockFloor;
    }

    public sealed partial class SurvivalPermanentProgression
    {
        internal int BestDefenseWave => wallet.defenseBestWave;
        internal long BestBossPoints => wallet.bossBestPoints;
        internal int DefensePaidToday => wallet.defenseRewardDay >= DailyKey ? wallet.defensePaidWave : 0;
        internal int BossPaidToday => wallet.bossRewardDay >= DailyKey ? wallet.bossPaidTier : 0;
        internal bool LastSpecialPersonalBest { get; private set; }

        internal bool SpecialExamUnlocked(DungeonKind kind) => (kind == DungeonKind.Defense || kind == DungeonKind.ScoreBoss)
            && TowerUnlocked && TowerHighest >= SpecialExamRules.UnlockFloor(kind);

        internal bool CanEnterSpecialExam(DungeonKind kind) => CanTransact && SpecialExamUnlocked(kind);

        internal bool TryEnterSpecialExam(DungeonKind kind, bool abandon)
        {
            if (!CanEnterSpecialExam(kind) || (director.IsRunning && !abandon)) return false;
            director.StartDungeon(DungeonRun.Special(kind));
            return true;
        }

        private DungeonReward SettleSpecialExam(ref Wallet next, DungeonKind kind, out bool save)
        {
            var today = DailyKey;
            if (kind == DungeonKind.Defense)
            {
                var waves = director.DefenseWavesCleared;
                var paid = next.defenseRewardDay >= today ? next.defensePaidWave : 0;
                LastSpecialPersonalBest = waves > next.defenseBestWave;
                if (LastSpecialPersonalBest) next.defenseBestWave = waves;
                if (waves > paid)
                {
                    next.defenseRewardDay = Math.Max(next.defenseRewardDay, today);
                    next.defensePaidWave = waves;
                }
                save = LastSpecialPersonalBest || waves > paid;
                return SpecialExamRules.DefenseReward(waves, paid);
            }

            var points = director.ScoreBossPoints;
            var tier = SpecialExamRules.ScoreTier(points);
            var paidTier = next.bossRewardDay >= today ? next.bossPaidTier : 0;
            LastSpecialPersonalBest = points > next.bossBestPoints;
            if (LastSpecialPersonalBest) next.bossBestPoints = points;
            if (tier > paidTier)
            {
                next.bossRewardDay = Math.Max(next.bossRewardDay, today);
                next.bossPaidTier = tier;
            }
            save = LastSpecialPersonalBest || tier > paidTier;
            return SpecialExamRules.ScoreReward(tier, paidTier);
        }

        private static void NormalizeSpecialExamWallet(ref Wallet value)
        {
            value.defenseBestWave = Math.Clamp(value.defenseBestWave, 0, SpecialExamRules.DefenseWaves);
            value.defensePaidWave = Math.Clamp(value.defensePaidWave, 0, SpecialExamRules.DefenseWaves);
            value.bossPaidTier = Math.Clamp(value.bossPaidTier, 0, SpecialExamRules.ScoreTierCount);
            value.bossBestPoints = Math.Max(0L, value.bossBestPoints);
        }
    }
}
