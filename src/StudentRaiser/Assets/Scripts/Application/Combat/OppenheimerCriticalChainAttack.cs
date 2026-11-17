using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth), typeof(BossChase), typeof(SpriteRenderer))]
    public sealed class OppenheimerCriticalChainAttack : MonoBehaviour, IAutoMoveHazardSource
    {
        [SerializeField] private PlayerHealth player;
        [SerializeField] private Camera arenaCamera;
        [SerializeField] private Sprite idleSprite, prepareSprite, criticalSprite, chainSprite;
        [SerializeField] private Sprite sphereSprite, explosionStart, explosionPeak, explosionFade;
        [SerializeField, Min(.1f)] private float warningDuration = 1.4f;
        [SerializeField, Min(.1f)] private float chainInterval = .7f;
        [SerializeField, Min(.1f)] private float damageRadius = .95f;
        [SerializeField, Min(.1f)] private float spacing = 3.1f;
        [SerializeField, Min(1)] private int damage = 18;
        [SerializeField, Min(.1f)] private float cooldownDuration = 1.8f;
        [SerializeField] private bool showRangeOverlay = true;
        [SerializeField] private bool allowVerticalPattern;
        [SerializeField, Min(0f)] private float escapePadding = .35f;
        [SerializeField, Min(0f)] private float reactionTime = .25f;
        [SerializeField, Tooltip("연쇄 반응의 폭발 위치와 순서를 무작위로 섞습니다.")]
        private bool randomizePattern = true;
        [SerializeField, Range(3, MarbleEruptionPattern.MaximumTargets)] private int scatterCount = 5;
        [SerializeField, Min(.1f)] private float scatterRadius = 5f;
        private EnemyHealth health;
        public int BaseDamage => damage;
        public int Damage => (health != null ? health : GetComponent<EnemyHealth>()).ScaleOutgoingDamage(damage);
        private BossChase chase;
        private SpriteRenderer body;
        private MarbleEruptionPattern pattern;
        private MarbleEruptionTimeline timeline;
        private ScienceBossVisuals visuals;
        private readonly ChargeView[] charges = new ChargeView[MarbleEruptionPattern.MaximumTargets];
        private float cooldown;
        private System.Random patternRandom;
        public int CompletedCasts { get; private set; }
        public int ImpactCount { get; private set; }
        public int TargetCount => pattern == null ? 0 : pattern.Count;
        public bool IsCasting => timeline != null && timeline.IsActive;
        public string SkillName => CompletedCasts % 2 == 0 ? "임계점" : "연쇄 반응";
        public Vector2 LockedTarget(int index) { var p = pattern.Target(index); return new Vector2(p.X, p.Y); }
        public Vector2 LockedEscapePoint => pattern == null ? (Vector2)transform.position
            : new Vector2(pattern.EscapePoint.X, pattern.EscapePoint.Y);
        public float WarningTime => timeline == null ? warningDuration : timeline.Warning;

        void IAutoMoveHazardSource.CollectHazards(List<AutoMoveHazard> hazards, float lookAhead)
        {
            if (!isActiveAndEnabled || !IsCasting || pattern == null) return;
            for (var index = timeline.EruptedCount; index < pattern.Count; index++)
                hazards.Add(new AutoMoveHazard(LockedTarget(index), damageRadius));
        }

        private sealed class ChargeView
        { public SpriteRenderer Sphere, Explosion; public EnemyAttackTelegraph Ring; }

        private void Start()
        {
            EnsureReady();
            if (player != null && idleSprite != null && prepareSprite != null && criticalSprite != null && chainSprite != null
                && sphereSprite != null && explosionStart != null && explosionPeak != null && explosionFade != null) return;
            Debug.LogError("StudentRaiser: 오펜하이머의 캐릭터·구체·폭발 이미지 연결을 확인하세요.", this);
            enabled = false;
        }

        private void Update()
        {
            if (Time.deltaTime > 0f) Advance(Time.deltaTime);
        }
        public void Advance(float deltaTime)
        {
            EnsureReady();
            if (player == null || !player.IsAlive || !health.IsAlive) { CancelAttack(); return; }
            if (IsCasting)
            {
                timeline.Advance(deltaTime);
                if (!player.IsAlive || !health.IsAlive) { CancelAttack(); return; }
                if (!timeline.IsActive)
                {
                    CompletedCasts++;
                    visuals.Clear(); pattern = null; body.sprite = idleSprite;
                    cooldown = cooldownDuration; chase.PausePursuit(false);
                }
                else Render();
                return;
            }
            cooldown = Mathf.Max(0f, cooldown - Mathf.Max(0f, deltaTime));
            if (cooldown <= 0f && Vector2.Distance(transform.position, player.transform.position) <= 8f) BeginAttack();
        }

        public bool BeginAttack()
        {
            EnsureReady();
            if (player == null || !player.IsAlive || !health.IsAlive || IsCasting || sphereSprite == null) return false;
            var p = player.transform.position;
            var camera = arenaCamera != null ? arenaCamera : Camera.main;
            var center = camera == null ? p : camera.transform.position;
            var hh = camera == null ? 8.2f : camera.orthographicSize;
            var hw = camera == null ? 4.6f : hh * camera.aspect;
            var arena = new MarbleArena(center.x - hw + .2f, center.x + hw - .2f,
                center.y - hh + .2f, center.y + hh - .2f);
            if (randomizePattern)
            {
                if (patternRandom == null) patternRandom = new System.Random(System.Guid.NewGuid().GetHashCode());
                var count = CompletedCasts % 2 == 1 ? scatterCount : 1;
                if (!MarbleEruptionPattern.TryCreateScattered(p.x, p.y, damageRadius, player.HitRadius,
                    spacing, scatterRadius, count, arena, patternRandom, out pattern)) return false;
            }
            else if (!MarbleEruptionPattern.TryCreate(p.x, p.y, damageRadius, player.HitRadius, spacing,
                CompletedCasts % 2 == 1, arena, out pattern, allowVerticalPattern)) return false;
            var movement = player.GetComponent<PlayerMovement>();
            var warning = Mathf.Max(warningDuration, MarbleEruptionPattern.MinimumWarning(damageRadius,
                player.HitRadius, movement == null ? 4f : movement.MoveSpeed, escapePadding, reactionTime));
            timeline = new MarbleEruptionTimeline(warning, chainInterval, .12f, .22f, .5f, .9f);
            timeline.Erupted += Explode;
            timeline.Begin(pattern.Count);
            EnsureVisuals();
            visuals.Show();
            for (var i = 0; i < pattern.Count; i++)
                charges[i].Ring.Circle(LockedTarget(i), damageRadius, EnemyAttackTheme.Critical, true);
            body.flipX = p.x < transform.position.x;
            body.sprite = prepareSprite;
            chase.PausePursuit(true);
            Render();
            CombatAudio.Play(this, CombatSound.NuclearWarning, p);
            return true;
        }

        private void Explode(int index)
        {
            if (!player.IsAlive || !health.IsAlive) { CancelAttack(); return; }
            ImpactCount++;
            KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.NuclearImpact, LockedTarget(index), damageRadius * 2f);
            body.sprite = CompletedCasts % 2 == 0 ? criticalSprite : chainSprite;
            var r = damageRadius + player.HitRadius;
            if (((Vector2)player.transform.position - LockedTarget(index)).sqrMagnitude <= r * r) player.ApplyDamage(Damage);
            if (!player.IsAlive) CancelAttack();
        }

        private void Render()
        {
            for (var i = 0; i < charges.Length; i++)
            {
                var view = charges[i];
                var valid = i < pattern.Count;
                if (!valid) { view.Sphere.enabled = view.Explosion.enabled = false; view.Ring.Hide(); continue; }
                var point = LockedTarget(i);
                var phase = timeline.Phase(i);
                view.Sphere.transform.position = point + Vector2.up * .35f;
                view.Sphere.enabled = phase == MarbleSpikePhase.Warning;
                var progress = Mathf.Clamp01(timeline.Elapsed / (timeline.Warning + i * timeline.Interval));
                if (showRangeOverlay && view.Sphere.enabled) view.Ring.SetProgress(progress);
                else if (showRangeOverlay && timeline.Age(i) >= 0f && timeline.Age(i) < .5f)
                    view.Ring.SetImpact(timeline.Age(i) / .5f);
                else view.Ring.Hide();
                view.Sphere.color = new Color(1f, Mathf.Lerp(.8f, .98f, progress), .65f, .8f + progress * .2f);
                ScienceBossVisuals.Width(view.Sphere, Mathf.Lerp(1.05f, 1.5f, progress));
                view.Explosion.transform.position = point;
                view.Explosion.enabled = phase == MarbleSpikePhase.Rising || phase == MarbleSpikePhase.Holding || phase == MarbleSpikePhase.Shattering;
                view.Explosion.sprite = phase == MarbleSpikePhase.Rising ? explosionStart
                    : phase == MarbleSpikePhase.Holding ? explosionPeak : explosionFade;
                ScienceBossVisuals.Width(view.Explosion, damageRadius * 3.2f);
                var fade = phase == MarbleSpikePhase.Shattering
                    ? 1f - Mathf.Clamp01((timeline.Age(i) - timeline.Rise - timeline.Hold) / timeline.Shatter) : 1f;
                view.Explosion.color = new Color(1f, 1f, 1f, fade);
            }
            if (timeline.IsRecovering) body.sprite = idleSprite;
        }

        public void ResetAttack()
        {
            EnsureReady(); CancelAttack(); CompletedCasts = ImpactCount = 0;
            cooldown = 1.8f; chase.PausePursuit(false);
        }
        public void CancelAttack()
        {
            CombatAudio.CancelWarning(this);
            if (timeline != null) timeline.Cancel(); pattern = null;
            if (visuals != null) visuals.Clear();
            if (body != null && idleSprite != null) body.sprite = idleSprite;
            if (chase != null) chase.PausePursuit(true);
        }
        private void EnsureReady()
        {
            if (health != null) return;
            health = GetComponent<EnemyHealth>(); chase = GetComponent<BossChase>(); body = GetComponent<SpriteRenderer>();
        }
        private void EnsureVisuals()
        {
            if (visuals != null) return;
            visuals = new ScienceBossVisuals(this, "Oppenheimer Fixed Experiments");
            for (var i = 0; i < charges.Length; i++)
            {
                charges[i] = new ChargeView { Sphere = visuals.Sprite("Experiment Sphere", sphereSprite, 3),
                    Explosion = visuals.Sprite("Explosion Frames", explosionStart, 6), Ring = EnemyAttackTelegraph.Create(visuals.Root.transform, "Critical reaction countdown") };
                ScienceBossVisuals.Width(charges[i].Sphere, 1.5f);
            }
        }
        private void OnDisable() { CancelAttack(); }
        private void OnDestroy() { if (visuals != null) visuals.Dispose(); }
    }
}
