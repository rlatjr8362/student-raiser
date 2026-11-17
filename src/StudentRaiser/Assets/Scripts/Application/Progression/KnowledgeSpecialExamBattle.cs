using System;
using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class SurvivalWaveDirector
    {
        private double defenseNextWaveAt;
        private double defenseWaveEndsAt;
        private long scoreBossDamageMilli;

        internal Vector2 AnswerBoxPosition { get; private set; }
        internal int AnswerBoxHealth { get; private set; }
        internal int DefenseWave { get; private set; }
        internal int DefenseWavesCleared { get; private set; }
        internal bool DefenseIntermission => !double.IsPositiveInfinity(defenseNextWaveAt);
        internal double DefensePhaseRemaining => Math.Max(0d, (DefenseIntermission ? defenseNextWaveAt : defenseWaveEndsAt) - Elapsed);
        internal long ScoreBossPoints => scoreBossDamageMilli / 1000;

        private void BeginSpecialExam()
        {
            if (Dungeon.Kind == DungeonKind.Defense)
            {
                AnswerBoxPosition = playerStart + new Vector3(0f, .9f, 0f);
                AnswerBoxHealth = SpecialExamRules.AnswerBoxMaxHealth;
                DefenseWave = 0;
                DefenseWavesCleared = 0;
                StartDefenseWave();
            }
            else
            {
                scoreBossDamageMilli = 0;
                clock.BeginBoss();
                var boss = KnowledgeChallenge.Einstein;
                PracticeEnemy(boss).SetDifficultyMultipliers(1f, 1f);
                BeginSoloBoss(boss);
                soloBoss.transform.position = player.transform.position + new Vector3(0f, 1.75f, 0f);
                soloBoss.RecordScoreDamage = AddScoreDamage;
            }
        }

        private void AdvanceSpecialExam()
        {
            if (Dungeon.Kind == DungeonKind.ScoreBoss)
            {
                if (!player.IsAlive) Finish(false);
                else if (Elapsed >= Dungeon.TimeLimit) Finish(true);
                else if (Elapsed >= 20d) dungeonProgression.OfferDungeonUpgrade();
                return;
            }

            if (!player.IsAlive || AnswerBoxHealth == 0) { Finish(false); return; }
            if (DefenseIntermission)
            {
                if (Elapsed >= defenseNextWaveAt) StartDefenseWave();
                return;
            }
            if (ActiveCount == 0)
            {
                DefenseWavesCleared = DefenseWave;
                if (DefenseWave == SpecialExamRules.DefenseWaves) { Finish(true); return; }
                defenseNextWaveAt = Elapsed + SpecialExamRules.DefenseBreakSeconds;
                if (DefenseWave % 2 == 1) dungeonProgression.OfferDungeonUpgrade(2 + DefenseWave / 2);
            }
            else if (Elapsed >= defenseWaveEndsAt)
                Finish(false);
        }

        private void StartDefenseWave()
        {
            DefenseWave++;
            defenseNextWaveAt = double.PositiveInfinity;
            defenseWaveEndsAt = Elapsed + SpecialExamRules.DefenseWaveSeconds;
            var count = 4 + DefenseWave * 2;
            var center = (Vector3)AnswerBoxPosition;
            for (var i = 0; i < count; i++)
            {
                var rank = DefenseWave >= 5 && i % 6 == 0 ? 10
                    : DefenseWave >= 3 && i % 5 == 0 ? 6
                    : i % 3 == 0 ? 3 : 1 + i % 2;
                var original = SurvivalWaveRules.ExamProfile(rank, 2);
                var attacksBox = original.Role == ExamMobRole.Swarm || original.Role == ExamMobRole.Runner;
                var profile = new SurvivalMobProfile(original.Role, (attacksBox ? 4 : 8) + original.Health / 5 + DefenseWave * 2,
                    1 + DefenseWave / 2, attacksBox ? 1.1f + DefenseWave * .08f : original.Speed, original.Size);
                SpawnMob(rank, DungeonEntry(i, count, DefenseWave * 29f, 3.5f, center), profile, attackAnswerBox: attacksBox);
            }
        }

        internal void DamageAnswerBox(int damage)
        {
            if (Dungeon.Kind == DungeonKind.Defense && IsRunning && !DefenseIntermission && damage > 0)
                AnswerBoxHealth = Math.Max(0, AnswerBoxHealth - damage);
        }

        private void AddScoreDamage(double damage)
        {
            if (Dungeon.Kind != DungeonKind.ScoreBoss || !IsRunning || !(damage > 0d)) return;
            const long maximum = 1_000_000_000_000_000_000L;
            var milli = (long)Math.Round(Math.Min(1e15, damage) * 1000d);
            scoreBossDamageMilli += Math.Min(maximum - scoreBossDamageMilli, milli);
        }
    }
}
