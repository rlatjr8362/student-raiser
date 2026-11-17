using System;

namespace StudentRaiser
{
    public enum SurvivalPhase { Waves, MiniBoss, Boss, Victory, Defeat }
    public enum SurvivalSpawnMode { WeightedRotation, Sequential }
    internal enum ExamMobRole { Swarm, Runner, Guard, Charger, Ranged }

    public sealed class SurvivalMobSequence
    {
        public int Count { get; }
        public int NextRank { get; private set; } = 1;

        public SurvivalMobSequence(int count)
        {
            Count = Math.Max(1, Math.Min(15, count));
        }

        public int TakeNext()
        {
            var rank = NextRank;
            NextRank = rank % Count + 1;
            return rank;
        }

        public void Reset() { NextRank = 1; }
    }

    public sealed class SurvivalWaveClock
    {
        public double Elapsed { get; private set; }
        public double MiniBossAt { get; }
        public SurvivalPhase Phase { get; private set; }
        private bool bossTriggered;

        public SurvivalWaveClock(double miniBossAt = 300d)
        {
            MiniBossAt = Math.Max(0.1d, miniBossAt);
        }

        public bool Advance(double deltaTime)
        {
            if (Phase == SurvivalPhase.Victory || Phase == SurvivalPhase.Defeat) return false;
            if (!(deltaTime > 0d) || double.IsInfinity(deltaTime)) return false;
            Elapsed += deltaTime;
            if (bossTriggered || Elapsed < MiniBossAt) return false;
            bossTriggered = true;
            return true;
        }

        public bool BeginMiniBoss()
        {
            if (Phase != SurvivalPhase.Waves || Elapsed < MiniBossAt) return false;
            Phase = SurvivalPhase.MiniBoss;
            return true;
        }

        public bool MiniBossDefeated()
        {
            if (Phase != SurvivalPhase.MiniBoss) return false;
            Phase = SurvivalPhase.Boss;
            return true;
        }

        internal void BeginBoss() => Phase = SurvivalPhase.Boss;

        public bool Finish(bool victory) => Finish(victory, false);

        internal bool Finish(bool victory, bool allowWaveVictory)
        {
            if (Phase == SurvivalPhase.Victory || Phase == SurvivalPhase.Defeat) return false;
            if (victory && Phase != SurvivalPhase.Boss && !allowWaveVictory) return false;
            Phase = victory ? SurvivalPhase.Victory : SurvivalPhase.Defeat;
            return true;
        }

        public void Reset()
        {
            Elapsed = 0d;
            bossTriggered = false;
            Phase = SurvivalPhase.Waves;
        }
    }

    public readonly struct SurvivalMobProfile
    {
        public readonly int Health;
        public readonly int Damage;
        public readonly float Speed;
        public readonly float Size;
        internal readonly ExamMobRole Role;

        public SurvivalMobProfile(int rank)
        {
            rank = Math.Max(1, Math.Min(15, rank));
            Health = 8 + rank * 4;
            Damage = 1 + rank;
            Speed = 1.05f + rank * 0.115f;
            Size = 0.85f + rank * 0.035f;
            Role = ExamMobRole.Swarm;
        }

        internal SurvivalMobProfile(ExamMobRole role, int health, int damage, float speed, float size)
        {
            Role = role;
            Health = health;
            Damage = damage;
            Speed = speed;
            Size = size;
        }
    }

    public static class SurvivalWaveRules
    {
        internal const int ExamCheckpointSeconds = 5 * 60;
        internal const int ExamBossCount = 4;
        internal const int ExamDuration = ExamCheckpointSeconds * ExamBossCount;
        private const int IntroRunnerPhase = 1;
        private const int EarlyEliteAtSeconds = 2 * 60;
        private const int EarlyChargerAtSeconds = 3 * 60;
        internal static readonly int[] OpeningPack = { 1, 1, 2, 1, 2, 1 };
        // Each row is a repeating sequence of packs. A new phase starts at its first pack.
        private static readonly int[][][] ExamPacks =
        {
            new[] { new[] { 1, 1, 2 }, new[] { 2, 1, 1 }, new[] { 1, 2, 2 } },
            new[] { new[] { 1, 2, 1, 3 }, new[] { 2, 1, 1 }, new[] { 1, 1, 2 }, new[] { 2, 1, 1, 2 } },
            new[] { new[] { 8, 2, 1, 2 }, new[] { 4, 1, 2, 1 }, new[] { 1, 2, 1, 3 }, new[] { 4, 5, 1, 2 } },
            new[] { new[] { 8, 2, 1, 3, 2 }, new[] { 9, 2, 1, 5, 2 }, new[] { 4, 5, 2, 3, 1 }, new[] { 8, 3, 2, 5, 1 } },
            new[] { new[] { 6, 7, 2, 7, 5, 3 }, new[] { 8, 5, 2, 7, 3, 5 }, new[] { 9, 5, 7, 11, 2, 7 }, new[] { 10, 7, 5, 8, 3, 7 } },
            new[] { new[] { 10, 8, 7, 11, 5, 7, 9, 3 }, new[] { 9, 7, 5, 11, 8, 10, 7, 3 }, new[] { 12, 4, 2, 11, 7, 8, 5, 7 }, new[] { 7, 7, 5, 11, 10, 9, 8, 3 } },
            // 13-15 are reserved for the thirteen scheduled rare elites, not ordinary packs.
            new[] { new[] { 12, 11, 7, 10, 8, 5, 7, 9, 11, 7 }, new[] { 9, 8, 11, 7, 10, 5, 12, 7, 11, 8 }, new[] { 10, 7, 11, 7, 5, 8, 9, 12, 7, 11 }, new[] { 9, 7, 11, 11, 8, 12, 10, 5, 7, 8 } },
        };
        private static readonly float[] ExamIntervals = { 1.65f, 1.65f, 1.65f, 1.25f, 1.05f, .88f, .70f };
        private static readonly SurvivalMobProfile[] ExamProfiles =
        {
            new SurvivalMobProfile(ExamMobRole.Swarm,   11,  2, 1.25f, .80f),
            new SurvivalMobProfile(ExamMobRole.Swarm,   16,  3, 1.40f, .89f),
            new SurvivalMobProfile(ExamMobRole.Runner,  10,  2, 2.30f, .74f),
            new SurvivalMobProfile(ExamMobRole.Guard,   36,  5, 0.95f, 1.23f),
            new SurvivalMobProfile(ExamMobRole.Runner,  17,  4, 2.48f, .88f),
            new SurvivalMobProfile(ExamMobRole.Charger, 29,  6, 1.55f, 1.04f),
            new SurvivalMobProfile(ExamMobRole.Swarm,   22,  4, 1.65f, .91f),
            new SurvivalMobProfile(ExamMobRole.Guard,   48,  7, 1.02f, 1.30f),
            new SurvivalMobProfile(ExamMobRole.Charger, 35,  7, 1.62f, 1.08f),
            new SurvivalMobProfile(ExamMobRole.Ranged,  25,  6, 1.38f, .96f),
            new SurvivalMobProfile(ExamMobRole.Runner,  24,  5, 3.03f, .87f),
            new SurvivalMobProfile(ExamMobRole.Ranged,  33,  8, 1.55f, 1.08f),
            new SurvivalMobProfile(ExamMobRole.Guard,   65,  9, 1.12f, 1.42f),
            new SurvivalMobProfile(ExamMobRole.Charger, 50, 10, 1.78f, 1.18f),
            new SurvivalMobProfile(ExamMobRole.Ranged,  43,  9, 1.60f, 1.22f),
        };
        private static readonly int[,] Weights =
        {
            { 55, 30, 15, 0, 0, 0, 0, 0, 0, 0 },
            { 0, 20, 35, 30, 15, 0, 0, 0, 0, 0 },
            { 0, 0, 0, 20, 30, 30, 20, 0, 0, 0 },
            { 0, 0, 0, 0, 0, 15, 30, 35, 20, 0 },
            { 0, 0, 0, 0, 0, 0, 10, 25, 35, 30 }
        };
        private static readonly float[] Intervals = { 1.35f, 1.1f, 0.9f, 0.72f, 0.58f };
        // Calibrated against combined run upgrades (power, rapid fire, extra pencils and skills).
        // Fixed encounter progression: training/equipment gains never increase these values dynamically.
        private static readonly double[] ExamHealthTimes = { 0d, 120d, 300d, 600d, 900d, 1200d };
        private static readonly float[] ExamHealthCurve = { 1f, 1f, 2.25f, 4.5f, 8.5f, 13f };
        internal static readonly int[] EliteMinutes = { 3, 4, 7, 8, 9, 11, 12, 13, 14, 16, 17, 18, 19 };
        internal static int ExamMobLimit(double elapsed) => elapsed >= 900d ? 144 : elapsed >= 600d ? 128 : 96;

        internal static int ExamCheckpoint(double elapsed)
            => (int)(Math.Max(0d, Math.Min(ExamDuration, elapsed)) / ExamCheckpointSeconds);

        private static int ExamBand(double elapsed) => Math.Min(ExamBossCount - 1, ExamCheckpoint(elapsed));

        internal static int ExamPackPhase(double elapsed)
        {
            if (elapsed < 75d) return 0;
            if (elapsed < EarlyEliteAtSeconds) return IntroRunnerPhase;
            if (elapsed < EarlyChargerAtSeconds) return 2;
            return 3 + ExamBand(elapsed);
        }

        internal static float ExamSpawnInterval(int phase) => ExamIntervals[phase];

        internal static int[] ExamPack(int phase, int index) => ExamPacks[phase][index % ExamPacks[phase].Length];

        internal static SurvivalMobProfile ExamProfile(int rank, int phase)
        {
            var profile = ExamProfiles[rank - 1];
            if (phase == IntroRunnerPhase && profile.Role == ExamMobRole.Runner)
                return new SurvivalMobProfile(profile.Role, profile.Health, profile.Damage, 1.9f, profile.Size);
            return profile;
        }

        internal static int ExamExperienceRequired(int level)
        {
            if(level<=3)return level<=1?4:level==2?12:24;
            var progress = Math.Max(0, level - 1);
            var regularCost = 22 + progress * 5 + progress * progress / 5;
            var earlyDiscount = Math.Max(0, 12 - progress * 5);
            return regularCost - earlyDiscount;
        }

        internal static float ExamMobHealth(double elapsed, int stage)
        {
            var time = !(elapsed > 0d) ? 0d : Math.Min(ExamDuration, elapsed);
            var timeScale = ExamHealthCurve[ExamHealthCurve.Length - 1];
            for (var i = 1; i < ExamHealthTimes.Length; i++)
            {
                if (time > ExamHealthTimes[i]) continue;
                var progress = (float)((time - ExamHealthTimes[i - 1]) / (ExamHealthTimes[i] - ExamHealthTimes[i - 1]));
                timeScale = ExamHealthCurve[i - 1] + (ExamHealthCurve[i] - ExamHealthCurve[i - 1]) * progress;
                break;
            }
            // Use the same +25% per-stage progression as the main-exam boss health factor.
            var stageScale = 1f + .25f * (Math.Max(1, Math.Min(100, stage)) - 1);
            return timeScale * stageScale;
        }

        internal static float ExamMobDamage(double elapsed, int stage)
            => (1f + 0.15f * ExamBand(elapsed)) * (1f + 0.05f * (stage - 1));

        public static int Rotation(double elapsed)
        {
            return (int)(Math.Floor(Math.Max(0d, elapsed) / 60d) % 5d);
        }

        public static int Weight(int rotation, int rank)
        {
            return Weights[Math.Max(0, Math.Min(4, rotation)), Math.Max(1, Math.Min(10, rank)) - 1];
        }

        public static int PickRank(int rotation, int ticket)
        {
            ticket = Math.Max(0, Math.Min(99, ticket));
            for (var rank = 1; rank <= 10; rank++)
            {
                ticket -= Weight(rotation, rank);
                if (ticket < 0) return rank;
            }
            return 10;
        }

        public static float SpawnInterval(int rotation, bool bossBattle)
        {
            return Intervals[Math.Max(0, Math.Min(4, rotation))] * (bossBattle ? 1.6f : 1f);
        }
    }
}
