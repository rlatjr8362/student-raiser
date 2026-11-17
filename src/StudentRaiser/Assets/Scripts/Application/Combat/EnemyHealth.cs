using System;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class EnemyHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 120;
        [SerializeField, Min(0f)] private float hitFlashDuration = 0.12f;
        [SerializeField] private Color hitFlashColor = Color.white;
        [SerializeField] private bool useBodyHitbox;
        [SerializeField] private Vector2 bodyHitboxOffset = new Vector2(0f, 1.8f);
        [SerializeField] private Vector2 bodyHitboxSize = new Vector2(1.75f, 3.2f);

        private SpriteRenderer body;
        private Color originalColor;
        private float flashRemaining;
        private float highlightRemaining;
        private float runSlowRemaining;
        internal float RunMoveFactor { get; private set; }=1f;

        public int BaseMaxHealth => Mathf.Max(1, maxHealth);
        public float HealthMultiplier { get; private set; } = 1f;
        public float OutgoingDamageMultiplier { get; private set; } = 1f;
        public int MaxHealth => Mathf.CeilToInt(BaseMaxHealth * HealthMultiplier);
        public int CurrentHealth => (int)Math.Ceiling(ExactCurrentHealth);
        public double ExactCurrentHealth { get; private set; }
        public uint LifeVersion { get; private set; }
        public bool IsAlive => ExactCurrentHealth > 0d;
        public bool IsHighlighted => highlightRemaining > 0f;
        public event Action<EnemyHealth, int> DamageApplied;
        internal Func<double, double> ModifyIncomingDamage { get; set; }
        internal Action<double> RecordScoreDamage { get; set; }

        internal void SetDifficultyMultipliers(float health, float outgoingDamage, bool clampCurrentHealth = false)
        {
            HealthMultiplier = float.IsNaN(health) || float.IsInfinity(health) ? 1f : Mathf.Clamp(health, 1f, 1000f);
            OutgoingDamageMultiplier = float.IsNaN(outgoingDamage) || float.IsInfinity(outgoingDamage)
                ? 1f : Mathf.Clamp(outgoingDamage, 1f, 100f);
            if (clampCurrentHealth) ExactCurrentHealth = Math.Min(ExactCurrentHealth, MaxHealth);
        }

        public int ScaleOutgoingDamage(int baseDamage) => baseDamage <= 0 ? 0
            : Mathf.CeilToInt(baseDamage * OutgoingDamageMultiplier);
        public Bounds HitBounds
        {
            get
            {
                if (!useBodyHitbox) return GetBody().bounds;
                var center = transform.TransformPoint(new Vector3(bodyHitboxOffset.x, bodyHitboxOffset.y, 0f));
                var right = transform.TransformVector(Vector3.right * Mathf.Max(0.01f, bodyHitboxSize.x) * 0.5f);
                var up = transform.TransformVector(Vector3.up * Mathf.Max(0.01f, bodyHitboxSize.y) * 0.5f);
                var extents = new Vector3(Mathf.Abs(right.x) + Mathf.Abs(up.x),
                    Mathf.Abs(right.y) + Mathf.Abs(up.y), 0.01f);
                return new Bounds(center, extents * 2f);
            }
        }
        public Vector3 AimPoint => HitBounds.center;

        private void Awake()
        {
            ResetHealth();
        }

        private void Update()
        {
            runSlowRemaining=Mathf.Max(0f,runSlowRemaining-Time.deltaTime);
            if(runSlowRemaining==0f)RunMoveFactor=1f;
            if (highlightRemaining > 0f)
            {
                highlightRemaining = Mathf.Max(0f, highlightRemaining - Time.deltaTime);
                if (highlightRemaining == 0f) ClearHighlight();
            }
            if (flashRemaining <= 0f) return;
            flashRemaining = Mathf.Max(0f, flashRemaining - Time.deltaTime);
            if (flashRemaining == 0f && IsAlive) GetBody().color = RestingColor;
        }

        internal static double HighlightBonus(double damage) => Math.Floor(damage * 3d / 10d);

        public int ApplyDamage(int damage) => (int)Math.Min(int.MaxValue, Math.Ceiling(ApplyDamage((double)damage)));

        internal double ApplyDamage(double damage) => ApplyDamage(damage, null, RunUpgrade.Power);

        internal double ApplyDamage(double damage, SurvivalWaveDirector director, RunUpgrade source)
        {
            if (!(damage > 0d) || !IsAlive) return 0d;
            if (ModifyIncomingDamage != null) damage = ModifyIncomingDamage(damage);
            var record = RecordScoreDamage;
            var bonusDamage = 0d;
            double applied;
            if (record != null)
            {
                // Score the full hit and status bonus while the timed target stays alive.
                applied = Math.Round(damage + (highlightRemaining > 0f ? HighlightBonus(damage) : 0d), 3);
                if (highlightRemaining > 0f) bonusDamage = Math.Max(0d, applied - damage);
                record(applied);
            }
            else
            {
                applied = Math.Min(damage, ExactCurrentHealth);
                if (highlightRemaining > 0f)
                {
                    bonusDamage = Math.Min(ExactCurrentHealth - applied, HighlightBonus(applied));
                    applied += bonusDamage;
                }
                // A half-strength burst can deal half of one hundredth of damage.
                ExactCurrentHealth = Math.Round(ExactCurrentHealth - applied, 3);
            }
            GetBody().color = IsAlive
                ? hitFlashColor
                : new Color(originalColor.r * 0.55f, originalColor.g * 0.55f, originalColor.b * 0.55f, 0.45f);
            flashRemaining = IsAlive ? hitFlashDuration : 0f;
            if (IsAlive && flashRemaining == 0f) GetBody().color = RestingColor;
            director?.DamageReport.RecordHit(source, applied - bonusDamage, bonusDamage);
            DamageApplied?.Invoke(this, (int)Math.Min(int.MaxValue, Math.Ceiling(applied)));
            return applied;
        }

        public void ResetHealth()
        {
            runSlowRemaining=0f;RunMoveFactor=1f;
            GetBody().color = originalColor;
            ExactCurrentHealth = MaxHealth;
            flashRemaining = 0f;
            highlightRemaining = 0f;
            unchecked { LifeVersion++; }
        }

        private Color RestingColor => highlightRemaining > 0f
            ? Color.Lerp(originalColor, new Color(0.9f, 1f, 0.22f, originalColor.a), 0.65f)
            : originalColor;

        internal void ApplyRunSlow(float factor,float seconds)
        {
            if(!IsAlive || seconds<=0f)return;
            RunMoveFactor=Mathf.Min(RunMoveFactor,Mathf.Clamp(factor,.5f,1f));
            runSlowRemaining=Mathf.Max(runSlowRemaining,Mathf.Min(seconds,1.7f));
        }

        internal void Highlight(float duration)
        {
            highlightRemaining = duration;
            if (IsAlive && flashRemaining == 0f) GetBody().color = RestingColor;
        }

        internal void ClearHighlight()
        {
            highlightRemaining = 0f;
            if (IsAlive && flashRemaining == 0f) GetBody().color = originalColor;
        }

        internal bool TryKnockback(Vector2 direction, float distance)
        {
            // Boss transforms and their locked attack points remain unchanged.
            var mob = GetComponent<SurvivalMob>();
            if (!IsAlive || mob == null || !mob.IsSpawned || distance <= 0f || direction.sqrMagnitude < .0001f)
                return false;
            var position = transform.position;
            var desired = position + (Vector3)(direction.normalized * Mathf.Min(distance, 2f) * mob.KnockbackScale);
            transform.position = SchoolStageMap.ResolveMovement(this, position, desired, mob.Radius);
            mob.CancelSpecialAttack();
            return true;
        }

        public void ConfigureForSpawn(int health, Vector2 hitboxSize)
        {
            maxHealth = Mathf.Max(1, health);
            useBodyHitbox = true;
            bodyHitboxOffset = Vector2.zero;
            bodyHitboxSize = hitboxSize;
            hitFlashColor = new Color(1f, 0.55f, 0.4f);
            ResetHealth();
        }

        private SpriteRenderer GetBody()
        {
            if (body != null) return body;
            body = GetComponent<SpriteRenderer>();
            originalColor = body.color;
            return body;
        }

        private void OnDrawGizmosSelected()
        {
            if (!useBodyHitbox) return;
            var bounds = HitBounds;
            Gizmos.color = new Color(1f, 0.5f, 0.2f);
            Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
    }
}
