using System;
using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    public sealed class PencilAutoAttack : MonoBehaviour
    {
        private const float FirstVolleyWindupFraction = .26f;

        [SerializeField] private EnemyHealth target;
        [SerializeField] private SpriteRenderer pencil;
        [SerializeField, Min(1)] private int damage = 10;
        [SerializeField, Min(0.05f)] private float attackInterval = 0.65f;
        [SerializeField, Min(0.1f)] private float attackRange = 8f;
        [SerializeField, Min(0.1f)] private float projectileSpeed = 12f;
        [SerializeField, Min(0.1f)] private float projectileLifetime = 2f;
        [SerializeField] private MonoBehaviour targetProvider;
        [SerializeField, Range(1, 8)] private int maximumTargets = 1;

        private readonly List<PencilProjectile> projectiles = new List<PencilProjectile>();
        private readonly List<EnemyHealth> targets = new List<EnemyHealth>(8);
        private float cooldown;
        private bool hasPreparedVolley;
        private int runPower;
        private int runRapid;
        private int runRange;
        private int runExtraTargets;
        private float buildDamageMultiplier = 1f;
        internal double PermanentDamageBonus { get; set; }
        internal double PermanentDamageMultiplier { get; set; } = 1d;
        internal Func<double, double> DamageRoll { get; set; }
        internal float RunDamageMultiplier { get; set; } = 1f;
        private float runIntervalMultiplier = 1f;
        internal float RunIntervalMultiplier
        {
            get => runIntervalMultiplier;
            set
            {
                var previousInterval = AttackInterval;
                runIntervalMultiplier = value;
                cooldown *= AttackInterval / previousInterval;
            }
        }
        internal event Action<EnemyHealth,Vector3> DetailedProjectileHit;
        internal SpriteRenderer PencilVisual => pencil;
        internal Sprite ProjectileArtwork { get; set; }
        internal Func<Vector3> ProjectileOrigin { get; set; }
        internal Func<float> ProjectileVisualScale { get; set; }
        internal event Action<EnemyHealth> VolleyPreparing;
        internal event Action<EnemyHealth> VolleyStarting;
        internal event Action<Vector3> VolleyLaunched;
        internal event Action<Vector3> ProjectileHit;
        internal event Action AttackReset;
        internal float FirstVolleyWindupProgress => 1f - Mathf.Clamp01(cooldown / (AttackInterval * FirstVolleyWindupFraction));
        public float AttackCycleProgress => 1f - Mathf.Clamp01(cooldown / AttackInterval);
        public uint VolleyCount { get; private set; }

        public EnemyHealth Target => target;
        public int Damage => (int)Math.Min(int.MaxValue, Math.Floor(ExactDamage));
        public double ExactDamage => CalculateDamage(buildDamageMultiplier, PermanentDamageBonus, runPower) * PermanentDamageMultiplier * RunDamageMultiplier;
        public float AttackInterval => Mathf.Max(.08f, CalculateInterval(runRapid) * RunIntervalMultiplier);
        public float AttackRange => Mathf.Max(0.1f, attackRange) + runRange;
        public int MaximumTargets => Mathf.Clamp(maximumTargets + runExtraTargets, 1, 8);
        public int ActiveProjectileCount => projectiles.Count;
        public bool IsInRange => target != null && target.isActiveAndEnabled && target.IsAlive && pencil != null
            && (target.AimPoint - pencil.transform.position).sqrMagnitude <= AttackRange * AttackRange;

        internal double CalculateDamage(float multiplier, double permanentDamage, int powerRank)
            => Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(1, damage) * multiplier)) + permanentDamage + powerRank * 5d;

        internal float CalculateInterval(int rapidRank) => rapidRank == 0 ? Mathf.Max(0.05f, attackInterval)
            : 0.05f + Mathf.Max(0f, attackInterval - 0.05f) / (1f + rapidRank * 0.3f);

        private void Start()
        {
            if ((target != null || targetProvider is IEnemyTargetProvider) && pencil != null && pencil.sprite != null) return;
            Debug.LogError("StudentRaiser: 자동공격의 적 또는 연필 참조를 확인하세요.", this);
            enabled = false;
        }

        private void Update()
        {
            if (Time.deltaTime > 0f) Tick(Time.deltaTime);
        }

        internal void SetRunUpgrades(int power, int rapid, int range, int extraTargets)
        {
            var previousInterval = AttackInterval;
            runPower = power;
            runRapid = rapid;
            runRange = range;
            runExtraTargets = extraTargets;
            // Keep the same point of the attack/gesture cycle when attack speed changes.
            cooldown *= AttackInterval / previousInterval;
        }

        internal void SetBuildDamageMultiplier(float multiplier)
        {
            buildDamageMultiplier = Mathf.Clamp(multiplier, .1f, 3f);
        }

        public void SetTarget(EnemyHealth enemy)
        {
            target = enemy;
        }

        public PencilProjectile Tick(float deltaTime)
        {
            projectiles.RemoveAll(projectile => projectile == null || projectile.IsFinished);
            cooldown -= Mathf.Max(0f, deltaTime);
            if (cooldown > 0f || pencil == null || pencil.sprite == null) return null;
            targets.Clear();
            if (targetProvider != null && targetProvider is IEnemyTargetProvider provider)
                provider.CollectTargets(pencil.transform.position, AttackRange, MaximumTargets, targets);
            else if (IsInRange) targets.Add(target);
            EnemyHealth primary = null;
            for (var i = 0; i < Mathf.Min(targets.Count, MaximumTargets); i++)
                if (targets[i] != null && targets[i].isActiveAndEnabled && targets[i].IsAlive) { primary = targets[i]; break; }
            if (primary == null)
            {
                cooldown = 0f;
                if (hasPreparedVolley) ResetAttackSequence();
                return null;
            }

            // The first throw needs its own anticipation. Subsequent throws prepare during cooldown.
            var prepare = VolleyPreparing;
            if (!hasPreparedVolley && prepare != null)
            {
                hasPreparedVolley = true;
                cooldown = AttackInterval * FirstVolleyWindupFraction;
                prepare(primary);
                return null;
            }

            VolleyStarting?.Invoke(primary);
            var origin = ProjectileOrigin?.Invoke() ?? pencil.transform.position;
            var artworkScale = ProjectileVisualScale?.Invoke() ?? .8f;
            Action<Vector3> reportHit = ProjectileHit == null ? null : ReportProjectileHit;
            PencilProjectile first = null;
            for (var i = 0; i < Mathf.Min(targets.Count, MaximumTargets); i++)
            {
                var enemy = targets[i];
                if (enemy == null || !enemy.isActiveAndEnabled || !enemy.IsAlive) continue;
                var damageToDeal = ExactDamage;
                var projectile = PencilProjectile.Spawn(pencil, enemy, DamageRoll?.Invoke(damageToDeal) ?? damageToDeal,
                    projectileSpeed, projectileLifetime, ProjectileArtwork, origin, artworkScale, reportHit,
                    (hit, point) => DetailedProjectileHit?.Invoke(hit,point), targetProvider as SurvivalWaveDirector);
                projectiles.Add(projectile);
                if (first == null) { first = projectile; target = enemy; }
            }
            if (first == null) return null;
            // Carry the fraction of the frame past the shot time, rather than losing it every shot.
            cooldown = Mathf.Max(0f, cooldown + AttackInterval);
            VolleyCount++;
            VolleyLaunched?.Invoke(origin);
            return first;
        }

        private void ReportProjectileHit(Vector3 point) => ProjectileHit?.Invoke(point);

        public void RestartEncounter()
        {
            ClearProjectiles();
            if (target != null) target.ResetHealth();
            cooldown = 0f;
            VolleyCount = 0;
            ResetAttackSequence();
        }

        private void OnDisable()
        {
            ClearProjectiles();
            ResetAttackSequence();
        }

        private void ResetAttackSequence()
        {
            hasPreparedVolley = false;
            AttackReset?.Invoke();
        }

        private void ClearProjectiles()
        {
            foreach (var projectile in projectiles)
                if (projectile != null) projectile.Despawn();
            projectiles.Clear();
        }
    }
}
