using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    public enum ExperiencePickupKind { Magnet, MapSweep }

    public static class SurvivalLootRules
    {
        public const double MagnetChance = .0035d; // 0.35%; a capped floor pool still limits actual drops.
        public const double MapSweepChance = .0005d; // 0.05%; disjoint from the local magnet interval.
        public static bool TryRoll(double roll, out ExperiencePickupKind kind)
        {
            kind = roll < MapSweepChance ? ExperiencePickupKind.MapSweep : ExperiencePickupKind.Magnet;
            return roll >= 0d && roll < MagnetChance + MapSweepChance;
        }
    }

    public sealed partial class SurvivalRunProgression
    {
        private const float MagnetDuration = 10f;
        private const float MagnetRadius = 6.5f;
        private readonly List<int> dropValues = new List<int>();
        private readonly HashSet<SpriteRenderer> pullingDrops = new HashSet<SpriteRenderer>();
        private readonly List<ExperiencePickup> experiencePickups = new List<ExperiencePickup>();
        private Texture2D recoveryArtwork;
        private Sprite magnetSprite, sweepSprite;
        private float magnetRemaining;
        public int DroppedExperienceCount => drops.Count;
        public int RarePickupCount => experiencePickups.Count;
        public int CollectedExperience { get; private set; }
        public int MagnetPickupCount { get; private set; }
        public int MapSweepPickupCount { get; private set; }
        private sealed class ExperiencePickup
        { public ExperiencePickupKind Kind; public SpriteRenderer Renderer; }

        private void TryDropExperiencePickup(Vector3 position)
        {
            if (experiencePickups.Count >= 4 || !director.IsTimedMainExam) return;
            if (SurvivalLootRules.TryRoll(UnityEngine.Random.value, out var kind)) SpawnExperiencePickup(kind, position);
        }

        internal void SpawnExperiencePickup(ExperiencePickupKind kind, Vector3 position)
        {
            var item = new GameObject(kind == ExperiencePickupKind.Magnet ? "희귀 자석 · 주변 경험치 회수" : "초희귀 전체 경험치 회수");
            item.transform.SetParent(transform, false);
            item.transform.position = SchoolStageMap.PlaceActor(this, position, .12f);
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 6;
            renderer.sprite = GetExperiencePickupSprite(kind);
            experiencePickups.Add(new ExperiencePickup { Kind = kind, Renderer = renderer });
        }

        internal void PullExperience(Vector3 origin, float radius)
        {
            var squared = radius * radius;
            foreach (var fragment in drops)
                if (((Vector2)(fragment.transform.position - origin)).sqrMagnitude <= squared) pullingDrops.Add(fragment);
        }

        internal void TickExperienceDrops(float deltaTime)
        {
            if (director == null || director.Player == null || deltaTime <= 0f) return;
            var playerPosition = director.Player.transform.position;
            magnetRemaining = Mathf.Max(0f, magnetRemaining - deltaTime);
            for (var i = experiencePickups.Count - 1; i >= 0; i--)
            {
                var pickup = experiencePickups[i];
                if ((pickup.Renderer.transform.position - playerPosition).sqrMagnitude > .75f * .75f) continue;
                if (pickup.Kind == ExperiencePickupKind.Magnet) { MagnetPickupCount++; magnetRemaining = MagnetDuration; }
                else { MapSweepPickupCount++; PullExperience(playerPosition, float.PositiveInfinity); }
                pickup.Renderer.gameObject.SetActive(false);
                Destroy(pickup.Renderer.gameObject);
                experiencePickups.RemoveAt(i);
            }
            if (magnetRemaining > 0f) PullExperience(playerPosition, MagnetRadius);
            var collectedThisFrame = 0;
            var previousLevel = Level;
            for (var i = drops.Count - 1; i >= 0; i--)
            {
                var fragment = drops[i];
                var distance = Vector3.Distance(fragment.transform.position, playerPosition);
                if (pullingDrops.Contains(fragment))
                    fragment.transform.position = Vector3.MoveTowards(fragment.transform.position, playerPosition,
                        (10f + distance * 3.5f) * deltaTime);
                if ((fragment.transform.position - playerPosition).sqrMagnitude > PickupRadius * PickupRadius) continue;
                var value = ModifyExperience(dropValues[i]);
                RecycleFragment(i);
                collectedThisFrame++;
                CollectedExperience += value;
                Experience += value;
                while (Experience >= ExperienceRequired)
                {
                    Experience -= ExperienceRequired;
                    Level++;
                    if (RunActive) PendingChoices++;
                }
            }
            if (collectedThisFrame > 0) CombatAudio.ExperienceCollected(this, collectedThisFrame, Level - previousLevel);
            if (RunActive && PendingChoices > 0 && offer.Count == 0) { DrawOffer(); RefreshPause(); }
        }

        private void FinishExperienceDrops()
        {
            if (director.Phase != SurvivalPhase.Victory) { ClearRunDrops(); return; }
            // Final-boss red XP and remaining floor XP visibly travel to the student on the result screen.
            ClearExperiencePickups();
            PullExperience(director.Player.transform.position, float.PositiveInfinity);
            PendingChoices = 0; offer.Clear(); EditingPriority = ManagementOpen = false;
            studyAttacks?.Reset(); RefreshPause();
        }

        private void ClearExperiencePickups()
        {
            foreach (var pickup in experiencePickups) if (pickup.Renderer != null)
            { pickup.Renderer.gameObject.SetActive(false); Destroy(pickup.Renderer.gameObject); }
            experiencePickups.Clear();
            pullingDrops.Clear();
            magnetRemaining = 0f;
        }

        private Sprite GetExperiencePickupSprite(ExperiencePickupKind kind)
        {
            if (kind == ExperiencePickupKind.Magnet && magnetSprite != null) return magnetSprite;
            if (kind == ExperiencePickupKind.MapSweep && sweepSprite != null) return sweepSprite;
            if (recoveryArtwork == null) recoveryArtwork = Resources.Load<Texture2D>("KnowledgeLoot/RecoveryPickupsV3");
            if (recoveryArtwork == null) return null;

            const float worldSize = .4f;
            var frame = kind == ExperiencePickupKind.Magnet
                ? new Rect(191, 136, 556, 592) : new Rect(1033, 138, 572, 604);
            var scale = new Vector2(recoveryArtwork.width / 1774f, recoveryArtwork.height / 887f);
            var rect = new Rect(frame.position * scale, frame.size * scale);
            var sprite = Sprite.Create(recoveryArtwork, rect, Vector2.one * .5f,
                Mathf.Max(rect.width, rect.height) / worldSize, 0, SpriteMeshType.FullRect);
            sprite.name = kind == ExperiencePickupKind.Magnet ? "Knowledge magnet" : "Collect-all knowledge envelope";
            if (kind == ExperiencePickupKind.Magnet) magnetSprite = sprite;
            else sweepSprite = sprite;
            return sprite;
        }

        private void DisposeExperienceArtwork()
        {
            if (magnetSprite != null) Destroy(magnetSprite);
            if (sweepSprite != null) Destroy(sweepSprite);
        }
    }
}
