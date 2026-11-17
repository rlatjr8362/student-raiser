using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth), typeof(BossChase), typeof(SpriteRenderer))]
    public sealed class MarbleEruptionAttack : MonoBehaviour, IAutoMoveHazardSource
    {
        [SerializeField] private PlayerHealth player;
        [SerializeField] private MarbleEruptionEffect effect;
        [SerializeField] private Camera arenaCamera;
        [SerializeField] private Sprite idleSprite;
        [SerializeField] private Sprite pointingSprite;
        [SerializeField, Min(0.1f)] private float attackRange = 7f;
        [SerializeField, Min(0.1f)] private float damageRadius = 0.85f;
        [SerializeField, Min(1)] private int damage = 20;
        [SerializeField, Min(1)] private int singleCastsBeforeTriple = 2;
        [SerializeField, Min(0.1f)] private float targetSpacing = 2.8f;
        [SerializeField, Min(0.1f)] private float warningDuration = 1.15f;
        [SerializeField, Min(0.1f)] private float eruptionInterval = 0.65f;
        [SerializeField, Min(0.01f)] private float riseDuration = 0.22f;
        [SerializeField, Min(0f)] private float holdDuration = 0.3f;
        [SerializeField, Min(0.01f)] private float shatterDuration = 0.5f;
        [SerializeField, Min(0.1f)] private float recoveryDuration = 0.9f;
        [SerializeField, Min(0.1f)] private float cooldownDuration = 1.8f;
        [SerializeField] private bool allowVerticalPattern;
        [SerializeField, Tooltip("단일 공격 단계 이후 기둥의 위치와 솟는 순서를 무작위로 섞습니다.")]
        private bool randomizePattern = true;
        [SerializeField, Range(3, MarbleEruptionPattern.MaximumTargets)] private int scatterCount = 5;
        [SerializeField, Min(.1f)] private float scatterRadius = 5f;

        private EnemyHealth health;
        private BossChase chase;
        private SpriteRenderer body;
        private MarbleEruptionTimeline timeline;
        private MarbleEruptionPattern pattern;
        private float cooldown;
        private System.Random patternRandom;
        public int CompletedCasts { get; private set; }
        public int ImpactCount { get; private set; }
        public int TargetCount => pattern == null ? 0 : pattern.Count;
        public bool IsCasting => timeline != null && timeline.IsActive;
        public bool IsWarning => IsCasting && timeline.EruptedCount < timeline.Count;
        public bool IsRecovering => IsCasting && timeline.IsRecovering;
        public float DamageRadius => damageRadius;
        public int BaseDamage => damage;
        public int Damage => (health != null ? health : GetComponent<EnemyHealth>()).ScaleOutgoingDamage(damage);
        public float TimeToFirstEruption => timeline == null ? warningDuration : timeline.Warning;
        public Vector2 LockedTarget(int index) { var point = pattern.Target(index); return new Vector2(point.X, point.Y); }
        public Vector2 LockedEscapePoint => pattern == null ? (Vector2)transform.position
            : new Vector2(pattern.EscapePoint.X, pattern.EscapePoint.Y);

        void IAutoMoveHazardSource.CollectHazards(List<AutoMoveHazard> hazards, float lookAhead)
        {
            if (!isActiveAndEnabled || !IsWarning || pattern == null) return;
            for (var index = timeline.EruptedCount; index < pattern.Count; index++)
                hazards.Add(new AutoMoveHazard(LockedTarget(index), damageRadius));
        }

        private void Start()
        {
            EnsureReady();
            if (player != null && effect != null && effect.HasAssets && idleSprite != null && pointingSprite != null) return;
            Debug.LogError("StudentRaiser: 대리석 솟구침의 학생·효과·지시 자세 이미지를 확인하세요.", this);
            enabled = false;
        }

        private void Update()
        {
            if (Time.deltaTime > 0f) Advance(Time.deltaTime);
        }

        public void Advance(float deltaTime)
        {
            EnsureReady();
            if (player == null || !player.IsAlive || !health.IsAlive)
            {
                CancelAttack();
                return;
            }
            if (IsCasting)
            {
                timeline.Advance(deltaTime);
                // An impact may defeat the student and cancel the timeline inside the callback.
                if (!player.IsAlive || !health.IsAlive) { CancelAttack(); return; }
                if (!timeline.IsActive)
                {
                    CompletedCasts++;
                    FinishCast();
                }
                else
                {
                    effect.Render(timeline, damageRadius);
                    if (timeline.IsRecovering) body.sprite = idleSprite;
                }
                return;
            }
            cooldown = Mathf.Max(0f, cooldown - Mathf.Max(0f, deltaTime));
            if (cooldown <= 0f && Vector2.Distance(transform.position, player.transform.position) <= attackRange)
                BeginAttack();
        }

        public bool BeginAttack()
        {
            EnsureReady();
            if (player == null || !player.IsAlive || !health.IsAlive || IsCasting || effect == null || !effect.HasAssets) return false;
            var position = player.transform.position;
            // The current prototype has an unbounded floor. Restrict warnings to the visible area.
            var camera = arenaCamera != null ? arenaCamera : Camera.main;
            var center = camera == null ? position : camera.transform.position;
            var halfHeight = camera == null ? 8.2f : camera.orthographicSize;
            var halfWidth = camera == null ? 4.6f : halfHeight * camera.aspect;
            var arena = new MarbleArena(center.x - halfWidth + 0.25f, center.x + halfWidth - 0.25f,
                center.y - halfHeight + 0.25f, center.y + halfHeight - 0.25f);
            if (randomizePattern)
            {
                if (patternRandom == null) patternRandom = new System.Random(System.Guid.NewGuid().GetHashCode());
                var count = CompletedCasts >= singleCastsBeforeTriple ? scatterCount : 1;
                if (!MarbleEruptionPattern.TryCreateScattered(position.x, position.y, damageRadius, player.HitRadius,
                    targetSpacing, scatterRadius, count, arena, patternRandom, out pattern)) return false;
            }
            else if (!MarbleEruptionPattern.TryCreate(position.x, position.y, damageRadius, player.HitRadius,
                targetSpacing, CompletedCasts >= singleCastsBeforeTriple, arena, out pattern, allowVerticalPattern)) return false;
            var movement = player.GetComponent<PlayerMovement>();
            var speed = movement == null ? 4f : movement.MoveSpeed;
            var escapeTime = MarbleEruptionPattern.MinimumWarning(damageRadius, player.HitRadius, speed);
            var warning = allowVerticalPattern ? Mathf.Max(warningDuration, escapeTime) : warningDuration;
            timeline = new MarbleEruptionTimeline(warning, eruptionInterval,
                riseDuration, holdDuration, shatterDuration, recoveryDuration);
            timeline.Erupted += Erupt;
            timeline.Begin(pattern.Count);
            body.flipX = position.x < transform.position.x;
            body.sprite = pointingSprite;
            chase.PausePursuit(true);
            effect.Show(pattern, damageRadius);
            effect.Render(timeline, damageRadius);
            CombatAudio.Play(this, CombatSound.MarbleWarning, position);
            return true;
        }

        private void Erupt(int index)
        {
            if (!player.IsAlive || !health.IsAlive) { CancelAttack(); return; }
            ImpactCount++;
            var point = LockedTarget(index);
            KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.MarbleImpact, point, damageRadius * 2f);
            var radius = damageRadius + player.HitRadius;
            if (((Vector2)player.transform.position - point).sqrMagnitude <= radius * radius)
                player.ApplyDamage(Damage);
            if (!player.IsAlive) CancelAttack();
        }

        public void ResetAttack()
        {
            EnsureReady();
            CancelAttack();
            CompletedCasts = 0;
            ImpactCount = 0;
            cooldown = 1.6f;
            chase.PausePursuit(false);
        }

        public void CancelAttack()
        {
            CombatAudio.CancelWarning(this);
            if (timeline != null) timeline.Cancel();
            pattern = null;
            if (effect != null) effect.Clear();
            if (body != null && idleSprite != null) body.sprite = idleSprite;
            if (chase != null) chase.PausePursuit(true);
        }

        private void FinishCast()
        {
            effect.Clear();
            body.sprite = idleSprite;
            pattern = null;
            cooldown = cooldownDuration;
            chase.PausePursuit(false);
        }

        private void EnsureReady()
        {
            if (health != null) return;
            health = GetComponent<EnemyHealth>();
            chase = GetComponent<BossChase>();
            body = GetComponent<SpriteRenderer>();
            if (idleSprite == null) idleSprite = body.sprite;
        }

        private void OnDisable() { CancelAttack(); }
    }
}
