using System;
using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalWaveDirector))]
    [DefaultExecutionOrder(250)]
    public sealed partial class SurvivalRunProgression : MonoBehaviour
    {
        [SerializeField] private PencilAutoAttack weapon;

        private const string PriorityKey = "StudentRaiser.Knowledge.UpgradePriority";
        private const float AutoChoiceDelay = 0.8f;
        private readonly List<SpriteRenderer> drops = new List<SpriteRenderer>();
        private readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
        private readonly int[] ranks = new int[RunUpgradeCard.Count];
        private readonly List<RunUpgrade> offer = new List<RunUpgrade>(3);
        private readonly List<RunUpgrade> eligible = new List<RunUpgrade>(RunUpgradeCard.Count);
        private readonly List<RunUpgrade> priority = new List<RunUpgrade>(RunUpgradeCard.Count);
        private SurvivalWaveDirector director;
        private SurvivalStudyAttacks studyAttacks;
        private RunExpansionCombat expandedAttacks;
        private PlayerMovement movement;
        private Texture2D fragmentArtwork;
        private Sprite fragmentSprite, bonusFragmentSprite;
        private bool ownsPause;
        private float previousTimeScale;
        private float autoChooseAt;

        public PencilAutoAttack Weapon => weapon;
        public bool RunActive => isActiveAndEnabled && director.IsRunning && director.Player.IsAlive;
        public bool AutoUpgradeEnabled { get; private set; }
        public bool EditingPriority { get; private set; }
        public bool ManagementOpen { get; private set; }
        public IReadOnlyList<RunUpgrade> CurrentOffer => offer;
        public IReadOnlyList<RunUpgrade> UpgradePriority => priority;
        public int Level { get; private set; } = 1;
        public int Experience { get; private set; }
        public int ExperienceRequired => director != null && director.IsTimedMainExam
            ? SurvivalWaveRules.ExamExperienceRequired(Level) : 3 + (Level - 1) * 2;
        public int PendingChoices { get; private set; }
        public int RerollsRemaining { get; private set; }
        public int SharpHitCount => studyAttacks == null ? 0 : studyAttacks.SharpHitCount;
        public int HighlighterBurstCount => studyAttacks == null ? 0 : studyAttacks.HighlighterBurstCount;
        public int HighlighterChainHitCount => studyAttacks == null ? 0 : studyAttacks.HighlighterChainHitCount;
        public int EraserPulseCount => studyAttacks == null ? 0 : studyAttacks.EraserPulseCount;
        public int EraserPushCount => studyAttacks == null ? 0 : studyAttacks.EraserPushCount;
        public float PickupRadius => (ExpandedCombat ? 1f : .6f) + GetRank(RunUpgrade.Pickup) * 0.45f;

        public int GetRank(RunUpgrade upgrade) => ranks[(int)upgrade];

        public float GetWeaponCastProgress(RunUpgrade upgrade)
        {
            if (GetRank(upgrade) <= 0) return 0f;
            return upgrade == RunUpgrade.Sharp || upgrade == RunUpgrade.Highlighter || upgrade == RunUpgrade.Eraser
                ? studyAttacks?.GetCastProgress(upgrade) ?? 0f
                : expandedAttacks?.GetCastProgress(upgrade) ?? 0f;
        }

        internal void CollectFragmentPositions(List<Vector2> positions)
        {
            positions.Clear();
            foreach (var fragment in drops) positions.Add(fragment.transform.position);
            foreach (var pickup in experiencePickups) positions.Add(pickup.Renderer.transform.position);
        }

        private void OnEnable()
        {
            director = GetComponent<SurvivalWaveDirector>();
            if (weapon == null)
            {
                Debug.LogError("지식 조각 테스트에 연필 자동공격 참조가 필요합니다.", this);
                enabled = false;
                return;
            }

            studyAttacks ??= new SurvivalStudyAttacks(director);
            expandedAttacks ??= new RunExpansionCombat(director, this);
            movement = director.Player != null ? director.Player.GetComponent<PlayerMovement>() : null;
            LoadPriority();
            LoadRunPreparation();
            director.ExperienceDropped += DropFragment;
            director.RunRestarted += ResetProgression;
            director.RunEnded += FinishExperienceDrops;
            ResetProgression();
        }

        private void Update()
        {
            if (AutoUpgradeEnabled && !EditingPriority && !ManagementOpen && offer.Count > 0 && Time.unscaledTime >= autoChooseAt)
                TryChooseUpgrade(ChooseAutoUpgrade());
        }

        private void LateUpdate()
        {
            if (!director.IsRunning && director.Phase == SurvivalPhase.Victory)
            { TickExperienceDrops(Time.unscaledDeltaTime); return; }
            if (Time.deltaTime <= 0f || !RunActive || ownsPause) return;
            CollectNearbyFragments();
            if (!ownsPause)
            {
                expandedAttacks.Tick(Time.deltaTime);
                studyAttacks.Tick(Time.deltaTime, GetRank(RunUpgrade.Sharp), GetRank(RunUpgrade.SharpPower),
                    GetRank(RunUpgrade.Highlighter), GetRank(RunUpgrade.HighlighterSpread),
                    GetRank(RunUpgrade.Eraser), GetRank(RunUpgrade.EraserPower));
            }
        }

        private void CollectNearbyFragments()
        {
            TickExperienceDrops(Time.deltaTime);
        }

        public bool TryChooseUpgrade(RunUpgrade upgrade)
        {
            if (!RunActive || EditingPriority || ManagementOpen || !offer.Contains(upgrade)) return false;
            if (upgrade != RunUpgrade.Recovery && !RunBuildRules.Eligible(ranks, upgrade, Level, director.Elapsed, ExpandedCombat)) return false;

            if (upgrade == RunUpgrade.Recovery) director.Player.Heal(8d);
            else ranks[(int)upgrade]++;
            GetComponent<SurvivalPermanentProgression>()?.RecordSkillDiscovery(upgrade);
            ApplyRanks();
            PendingChoices--;
            offer.Clear();
            if (PendingChoices > 0) DrawOffer();
            RefreshPause();
            return true;
        }

        public void SetAutoUpgrade(bool enabled)
        {
            AutoUpgradeEnabled = enabled;
            GamePreferences.SetInt(AutoUpgradeKey, enabled ? 1 : 0);
            GamePreferences.Save();
            StartAutoDelay();
        }

        public bool TryRerollOffer()
        {
            if (!RunActive || EditingPriority || ManagementOpen || offer.Count == 0 || RerollsRemaining <= 0)
                return false;
            RebuildEligible();
            if (eligible.Count <= offer.Count) return false;
            offer.Clear();
            DrawOffer();
            RerollsRemaining--;
            StartAutoDelay();
            return true;
        }

        public void SetEditingPriority(bool open)
        {
            if (!isActiveAndEnabled) return;
            EditingPriority = open;
            StartAutoDelay();
            RefreshPause();
        }

        public void SetManagementOpen(bool open)
        {
            if (!isActiveAndEnabled) return;
            ManagementOpen = open;
            StartAutoDelay();
            RefreshPause();
        }

        public void MovePriority(int index, int offset)
        {
            if (!EditingPriority || (offset != -1 && offset != 1)) return;
            var next = index + offset;
            if (index < 0 || index >= priority.Count || next < 0 || next >= priority.Count) return;
            var upgrade = priority[index];
            priority[index] = priority[next];
            priority[next] = upgrade;
            SortOffer();
            GamePreferences.SetString(PriorityKey, string.Join(",", priority));
            GamePreferences.Save();
        }

        private void LoadPriority()
        {
            priority.Clear();
            foreach (var entry in GamePreferences.GetString(PriorityKey).Split(','))
            {
                if (Enum.TryParse(entry, out RunUpgrade upgrade) && (int)upgrade >= 0
                    && (int)upgrade < ranks.Length && !priority.Contains(upgrade))
                    priority.Add(upgrade);
            }

            for (var index = 0; index < ranks.Length; index++)
                if (!priority.Contains((RunUpgrade)index)) priority.Add((RunUpgrade)index);
        }

        private void RebuildEligible()
        {
            eligible.Clear();
            var build = GetComponent<KnowledgeCombatBuild>();
            var combatBuilds = build != null && build.isActiveAndEnabled;
            for (var index = 0; index < ranks.Length; index++)
            {
                if (!combatBuilds && index >= (int)RunUpgrade.Eraser) continue;
                var upgrade = (RunUpgrade)index;
                var card = RunUpgradeCard.Get(upgrade);
                if (RunBuildRules.Eligible(ranks, upgrade, Level, director.Elapsed, ExpandedCombat))
                    eligible.Add(upgrade);
            }
        }

        private void DrawOffer()
        {
            RunBuildRules.Draw(ranks, Level, director.Elapsed, () => UnityEngine.Random.value, offer, ExpandedCombat);
            SortOffer();
            StartAutoDelay();
        }

        private void SortOffer()
        {
            offer.Sort((first, second) => priority.IndexOf(first).CompareTo(priority.IndexOf(second)));
        }

        private void StartAutoDelay()
        {
            autoChooseAt = Time.unscaledTime + AutoChoiceDelay;
        }

        private void ApplyRanks()
        {
            RefreshPassiveLoadout();
            var build = GetComponent<KnowledgeCombatBuild>();
            if (weapon != null)
            {
                weapon.SetBuildDamageMultiplier(build != null && build.isActiveAndEnabled ? build.PencilDamageMultiplier : 1f);
                weapon.SetRunUpgrades(GetRank(RunUpgrade.Power), ExpandedCombat ? 0 : GetRank(RunUpgrade.Rapid),
                    GetRank(RunUpgrade.Range), GetRank(RunUpgrade.ExtraPencil));
                weapon.RunDamageMultiplier = DamageScale;
                weapon.RunIntervalMultiplier = CooldownScale;
            }
            studyAttacks?.RefreshCastIntervals();
            expandedAttacks?.RefreshCastIntervals();
            if (movement != null) movement.RunSpeedBonus = GetRank(RunUpgrade.MoveSpeed) * (ExpandedCombat ? .08f : .12f);
            if (director.Player != null) director.Player.RunDamageReduction = GetRank(RunUpgrade.Armor)*.04f;
        }

        private void DropFragment(Vector3 position, int value)
        {
            if (director.IsDungeon) return;
            SpriteRenderer fragment;
            if (pool.Count > 0) fragment = pool.Pop();
            else
            {
                var piece = new GameObject("지식 조각");
                piece.transform.SetParent(transform, false);
                fragment = piece.AddComponent<SpriteRenderer>();
            }

            fragment.transform.position = SchoolStageMap.PlaceActor(this, position, .12f);
            fragment.sprite = GetFragmentSprite(value > 1);
            fragment.sortingOrder = -5;
            fragment.color = Color.white;
            fragment.gameObject.SetActive(true);
            drops.Add(fragment);
            dropValues.Add(Mathf.Max(1, value));
            TryDropExperiencePickup(position);
        }

        internal void OfferDungeonUpgrade(int maximumLevel = 2)
        {
            if (!RunActive || !director.IsDungeon || Level >= maximumLevel || PendingChoices > 0) return;
            Level++;
            PendingChoices++;
            DrawOffer();
            RefreshPause();
        }

        private Sprite GetFragmentSprite(bool bonus = false)
        {
            var cached = bonus ? bonusFragmentSprite : fragmentSprite;
            if (cached != null) return cached;
            if (fragmentArtwork == null) fragmentArtwork = Resources.Load<Texture2D>("KnowledgeLoot/KnowledgeNotesV2");
            if (fragmentArtwork == null) return null;

            // Trim the transparent atlas margins, including after max-size import downscaling.
            var frame = bonus ? new Rect(1011, 134, 590, 574) : new Rect(186, 180, 516, 513);
            var scale = new Vector2(fragmentArtwork.width / 1774f, fragmentArtwork.height / 887f);
            var rect = new Rect(frame.position * scale, frame.size * scale);
            var worldSize = bonus ? .45f : .35f;
            var sprite = Sprite.Create(fragmentArtwork, rect, Vector2.one * .5f,
                Mathf.Max(rect.width, rect.height) / worldSize, 0, SpriteMeshType.FullRect);
            sprite.name = bonus ? "Starred knowledge notes" : "Torn knowledge note";
            if (bonus) bonusFragmentSprite = sprite;
            else fragmentSprite = sprite;
            return sprite;
        }

        private void RecycleFragment(int index)
        {
            var fragment = drops[index];
            var lastIndex = drops.Count - 1;
            drops[index] = drops[lastIndex];
            dropValues[index] = dropValues[lastIndex];
            drops.RemoveAt(lastIndex);
            dropValues.RemoveAt(lastIndex);
            pullingDrops.Remove(fragment);
            fragment.gameObject.SetActive(false);
            pool.Push(fragment);
        }

        private void ResetProgression()
        {
            ClearRunDrops();
            Level = 1;
            Experience = 0;
            CollectedExperience = MagnetPickupCount = MapSweepPickupCount = 0;
            Array.Clear(ranks, 0, ranks.Length);
            revivalUsed=false; experienceRemainder=0d;
            var build = GetComponent<KnowledgeCombatBuild>();
            var hasBuild = build != null && build.isActiveAndEnabled;
            RerollsRemaining = hasBuild ? 2 : 0;
            if (hasBuild) ApplyStartingLoadout(build);
            studyAttacks?.ResetStatistics();
            expandedAttacks?.Reset();
            ApplyRanks();
        }

        private void ClearRunDrops()
        {
            while (drops.Count > 0) RecycleFragment(drops.Count - 1);
            ClearExperiencePickups();
            PendingChoices = 0;
            offer.Clear();
            EditingPriority = false;
            ManagementOpen = false;
            studyAttacks?.Reset();
            expandedAttacks?.Reset();
            RefreshPause();
        }

        private void RefreshPause()
        {
            var shouldPause = PendingChoices > 0 || EditingPriority || ManagementOpen;
            if (ownsPause == shouldPause) return;
            if (shouldPause)
            {
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            else Time.timeScale = previousTimeScale;
            ownsPause = shouldPause;
        }

        private void OnDisable()
        {
            if (director != null)
            {
                director.ExperienceDropped -= DropFragment;
                director.RunRestarted -= ResetProgression;
                director.RunEnded -= FinishExperienceDrops;
            }
            ResetProgression();
        }

        private void OnDestroy()
        {
            if (fragmentSprite != null) Destroy(fragmentSprite);
            if (bonusFragmentSprite != null) Destroy(bonusFragmentSprite);
            DisposeExperienceArtwork();
            studyAttacks?.Dispose();
            expandedAttacks?.Dispose();
        }
    }
}
