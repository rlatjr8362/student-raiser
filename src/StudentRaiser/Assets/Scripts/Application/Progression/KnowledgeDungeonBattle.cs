using System;
using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class SurvivalWaveDirector
    {
        private SurvivalRunProgression dungeonProgression;
        private SurvivalMob dungeonManager;
        private int dungeonPack;
        private bool towerReinforcements;

        internal DungeonRun Dungeon { get; private set; }
        internal bool IsDungeon => Dungeon.Kind != DungeonKind.None;
        internal bool DungeonManagerDefeated { get; private set; }
        internal EnemyHealth DungeonManagerHealth => dungeonManager != null ? dungeonManager.Health : null;
        internal int DungeonKillTarget => Dungeon.Kind == DungeonKind.LostProperty ? KnowledgeDungeonRules.FarmKills
            : Dungeon.BossFloor ? TowerOpeningSize : TowerOpeningSize + TowerReinforcementSize;
        private int TowerOpeningSize => Dungeon.Floor == 1 ? 3 : 4;
        private int TowerReinforcementSize => 3 + Dungeon.Floor / 3;

        internal void StartDungeon(DungeonRun run) => RestartRun(run);

        private void BeginDungeon()
        {
            dungeonProgression = GetComponent<SurvivalRunProgression>();
            dungeonPack = 0;
            towerReinforcements = false;
            dungeonManager = null;
            DungeonManagerDefeated = false;
            if (Dungeon.IsSpecial) BeginSpecialExam();
            else if (Dungeon.Kind == DungeonKind.Raid) BeginRaid();
            else if (Dungeon.Kind == DungeonKind.Monthly) BeginMonthlyExam();
            else if (Dungeon.Kind == DungeonKind.Tower) SpawnTowerPack(TowerOpeningSize, false);
            else SpawnFarmPack();
        }

        private void AdvanceDungeon(float dt)
        {
            if (dungeonProgression.CurrentOffer.Count > 0) return;
            clock.Advance(Dungeon.Kind == DungeonKind.Defense ? dt : Math.Min(dt, Math.Max(0d, Dungeon.TimeLimit - clock.Elapsed)));
            for (var i = active.Count - 1; i >= 0; i--)
                if (!active[i].Health.IsAlive) Recycle(active[i], true);

            if (Dungeon.IsSpecial) { AdvanceSpecialExam(); return; }
            if (Dungeon.Kind == DungeonKind.Raid) { AdvanceRaid(); return; }
            if (Dungeon.Kind == DungeonKind.Monthly) { AdvanceMonthlyExam(); return; }

            var farm = Dungeon.Kind == DungeonKind.LostProperty;
            var completed = farm ? Kills >= KnowledgeDungeonRules.FarmKills && DungeonManagerDefeated
                : Dungeon.BossFloor ? soloBoss != null && !soloBoss.IsAlive
                : Kills >= DungeonKillTarget;
            if (completed) { Finish(true); return; }
            if (!player.IsAlive || clock.Elapsed >= Dungeon.TimeLimit) { Finish(false); return; }

            if (farm)
            {
                var interval = Dungeon.Awakened ? 4 : 5;
                var packCount = KnowledgeDungeonRules.FarmKills / KnowledgeDungeonRules.FarmPackSize;
                while (dungeonPack < packCount && clock.Elapsed >= dungeonPack * interval) SpawnFarmPack();
                if (Kills >= KnowledgeDungeonRules.FarmPackSize) dungeonProgression.OfferDungeonUpgrade();
            }
            else if (!towerReinforcements && Kills == TowerOpeningSize)
            {
                towerReinforcements = true;
                if (Dungeon.BossFloor)
                {
                    clock.BeginMiniBoss();
                    clock.MiniBossDefeated();
                    var boss = KnowledgeDungeonRules.FloorBoss(Dungeon.Floor);
                    // The shared boss assets still receive main-exam stats when that mode starts.
                    PracticeEnemy(boss).SetDifficultyMultipliers(1f + (Dungeon.Floor - 10) * .11f, 1f + Dungeon.Floor * .02f);
                    BeginSoloBoss(boss);
                }
                else SpawnTowerPack(TowerReinforcementSize, true);
                dungeonProgression.OfferDungeonUpgrade();
            }
        }

        private void SpawnTowerPack(int count, bool second)
        {
            var floor = Dungeon.Floor;
            for (var i = 0; i < count; i++)
            {
                var guard = floor % 10 == 5 && i % 2 == 0;
                var rank = guard ? (floor > 10 ? 8 : 4)
                    : floor % 10 == 8 && i % 2 == 0 ? (floor > 20 ? 14 : 6)
                    : floor >= 17 && i % 3 == 0 ? 10
                    : floor >= 7 && i % 3 == 1 ? 3 : 1 + (i + floor) % 2;
                var original = SurvivalWaveRules.ExamProfile(rank, 2);
                var hp = guard ? 22 + floor : Mathf.CeilToInt(original.Health * (.65f + .035f * floor));
                var profile = new SurvivalMobProfile(original.Role, hp, original.Damage + floor / 10, original.Speed, original.Size);
                SpawnMob(rank, DungeonEntry(i, count, second ? 180f : 0f, 2.6f), profile, guard);
            }
        }

        private void SpawnFarmPack()
        {
            var count = KnowledgeDungeonRules.FarmPackSize;
            for (var i = 0; i < count; i++)
            {
                var rank = 1 + (dungeonPack + i) % 2;
                var profile = new SurvivalMobProfile(ExamMobRole.Swarm, Dungeon.Awakened ? 9 : 7,
                    Dungeon.Awakened ? 3 : 2, 1.6f, .78f);
                SpawnMob(rank, DungeonEntry(i, count, 47f * dungeonPack, Dungeon.Awakened ? 1.9f : 2.5f), profile);
            }
            dungeonPack++;
            if (dungeonPack * count != KnowledgeDungeonRules.FarmKills) return;
            var manager = new SurvivalMobProfile(ExamMobRole.Charger, Dungeon.Awakened ? 150 : 105, 8, 1.48f, 1.48f);
            dungeonManager = SpawnMob(6, DungeonEntry(0, 1, 90f, 2.9f), manager);
        }

        private Vector3 DungeonEntry(int index, int count, float degrees, float distance, Vector3? center = null)
        {
            var angle = (degrees + index * 360f / count) * Mathf.Deg2Rad;
            var horizontal = Mathf.Min(distance, arenaCamera.orthographicSize * arenaCamera.aspect * .78f);
            return (center ?? player.transform.position) + new Vector3(Mathf.Cos(angle) * horizontal, Mathf.Sin(angle) * distance, 0f);
        }
    }
}
