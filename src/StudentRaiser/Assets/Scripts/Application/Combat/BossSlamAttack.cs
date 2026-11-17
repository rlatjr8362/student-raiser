using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossChase), typeof(EnemyHealth), typeof(SpriteRenderer))]
    public sealed class BossSlamAttack : MonoBehaviour, IAutoMoveHazardSource
    {
        [SerializeField] private PlayerHealth player;
        [SerializeField] private SlamImpactEffect groundEffect;
        [SerializeField] private Sprite idleSprite;
        [SerializeField] private Sprite prepareSprite;
        [SerializeField] private Sprite swingSprite;
        [SerializeField] private Sprite impactSprite;
        [SerializeField] private Sprite recoverySprite;
        [SerializeField] private Vector2 contactOffset = new Vector2(-1.5f, 0f);
        [SerializeField, Min(0.1f)] private float triggerRange = 1.4f;
        [SerializeField, Min(0.1f)] private float damageRadius = 1.25f;
        [SerializeField, Min(1)] private int damage = 20;
        [SerializeField, Min(0.01f)] private float prepareDuration = 0.9f;
        [SerializeField, Min(0.01f)] private float swingDuration = 0.12f;
        [SerializeField, Min(0.01f)] private float impactDuration = 0.14f;
        [SerializeField, Min(0.01f)] private float recoveryDuration = 0.7f;
        [SerializeField, Min(0f)] private float cooldownDuration = 1f;
        [SerializeField, Min(0f)] private float minimumReactionTime;

        private BossChase chase;
        private EnemyHealth health;
        private SpriteRenderer body;
        private SlamAttackTimeline timeline;
        private float cooldown = 1f;
        private float castPrepareDuration;
        private Vector3 lockedPoint;

        public SlamPhase Phase => timeline == null ? SlamPhase.Idle : timeline.Phase;
        public float PhaseProgress => timeline == null ? 0f : timeline.Progress;
        internal SlamImpactEffect GroundEffect => groundEffect;
        public Vector3 ContactPoint => transform.TransformPoint(new Vector3(
            body != null && body.flipX ? -contactOffset.x : contactOffset.x, contactOffset.y, 0f));
        public Vector3 LockedPoint => lockedPoint;
        public float DamageRadius => damageRadius;
        public int BaseDamage => damage;
        public int Damage => (health != null ? health : GetComponent<EnemyHealth>()).ScaleOutgoingDamage(damage);
        public float TimeToImpact => Mathf.Max(0.01f, timeline != null && timeline.IsActive ? castPrepareDuration : prepareDuration)
            + Mathf.Max(0.01f, swingDuration);

        void IAutoMoveHazardSource.CollectHazards(List<AutoMoveHazard> hazards, float lookAhead)
        {
            if (isActiveAndEnabled && (Phase == SlamPhase.Prepare || Phase == SlamPhase.Swing))
                hazards.Add(new AutoMoveHazard(lockedPoint, damageRadius));
        }

        public void Bind(PlayerHealth target, SlamImpactEffect effect)
        {
            player = target;
            groundEffect = effect;
        }

        private void Start()
        {
            EnsureReady();
            if (player != null && groundEffect != null && idleSprite != null && prepareSprite != null
                && swingSprite != null && impactSprite != null && recoverySprite != null) return;
            Debug.LogError("StudentRaiser: 철구 공격의 4단계 그림과 학생·이펙트 참조를 확인하세요.", this);
            enabled = false;
        }

        private void Update()
        {
            if (Time.deltaTime > 0f) Advance(Time.deltaTime);
        }

        public void Advance(float deltaTime)
        {
            EnsureReady();
            if (player == null || groundEffect == null) return;
            if (!health.IsAlive)
            {
                CancelAttack();
                return;
            }
            if (!player.IsAlive && Phase != SlamPhase.Impact && Phase != SlamPhase.Recovery)
            {
                CancelAttack();
                return;
            }
            if (timeline.IsActive)
            {
                timeline.Advance(deltaTime);
                if (Phase == SlamPhase.Prepare || Phase == SlamPhase.Swing)
                {
                    var elapsed = Phase == SlamPhase.Prepare
                        ? timeline.Progress * castPrepareDuration
                        : castPrepareDuration + timeline.Progress * Mathf.Max(.01f, swingDuration);
                    groundEffect.UpdateWarning(elapsed / TimeToImpact);
                }
                return;
            }

            chase.SetTargetOffset(transform.position - ContactPoint);
            cooldown = Mathf.Max(0f, cooldown - Mathf.Max(0f, deltaTime));
            if (cooldown > 0f || !player.IsAlive) return;
            if (Vector2.Distance(ContactPoint, player.transform.position) <= triggerRange) BeginAttack();
        }

        public bool BeginAttack()
        {
            EnsureReady();
            if (player == null || groundEffect == null || !player.IsAlive || !health.IsAlive || timeline.IsActive) return false;
            lockedPoint = ContactPoint;
            if (minimumReactionTime > 0f)
            {
                var speed = player.TryGetComponent<PlayerMovement>(out var movement) ? movement.MoveSpeed : 4f;
                var distance = Vector2.Distance(lockedPoint, player.transform.position);
                var escape = Mathf.Max(0f, damageRadius + player.HitRadius + .12f - distance) / Mathf.Max(.1f, speed);
                ConfigureTimeline(Mathf.Max(prepareDuration, escape + minimumReactionTime - Mathf.Max(.01f, swingDuration)));
            }
            chase.PausePursuit(true);
            groundEffect.ShowWarning(lockedPoint, damageRadius);
            return timeline.Begin();
        }

        public void ResetAttack()
        {
            EnsureReady();
            timeline.Cancel();
            body.sprite = idleSprite;
            cooldown = 1f;
            if (groundEffect != null) groundEffect.Clear();
            chase.PausePursuit(false);
        }

        public bool OverlapsPlayer()
        {
            if (player == null) return false;
            var radius = Mathf.Max(0f, damageRadius) + player.HitRadius;
            return ((Vector2)(player.transform.position - lockedPoint)).sqrMagnitude <= radius * radius;
        }

        private void EnterPhase(SlamPhase phase)
        {
            switch (phase)
            {
                case SlamPhase.Prepare:
                    body.sprite = prepareSprite;
                    CombatAudio.Play(this, CombatSound.DavidWarning, lockedPoint);
                    break;
                case SlamPhase.Swing: body.sprite = swingSprite; break;
                case SlamPhase.Impact:
                    CombatAudio.CancelWarning(this);
                    body.sprite = impactSprite;
                    groundEffect.PlayImpact();
                    if (player.IsAlive && OverlapsPlayer()) player.ApplyDamage(Damage);
                    break;
                case SlamPhase.Recovery: body.sprite = recoverySprite; break;
                default:
                    body.sprite = idleSprite;
                    cooldown = cooldownDuration;
                    chase.PausePursuit(!player.IsAlive || !health.IsAlive);
                    break;
            }
        }

        private void CancelAttack()
        {
            CombatAudio.CancelWarning(this);
            timeline.Cancel();
            body.sprite = idleSprite;
            if (groundEffect != null) groundEffect.HideWarning();
            chase.PausePursuit(true);
        }

        private void EnsureReady()
        {
            if (timeline != null) return;
            chase = GetComponent<BossChase>();
            health = GetComponent<EnemyHealth>();
            body = GetComponent<SpriteRenderer>();
            if (idleSprite == null) idleSprite = body.sprite;
            ConfigureTimeline(prepareDuration);
        }

        private void ConfigureTimeline(float prepare)
        {
            if (timeline != null && castPrepareDuration == prepare) return;
            castPrepareDuration = prepare;
            timeline = new SlamAttackTimeline(prepare, swingDuration, impactDuration, recoveryDuration);
            timeline.PhaseEntered += EnterPhase;
        }

        private void OnDisable()
        {
            if (timeline != null) CancelAttack();
        }
    }
}
