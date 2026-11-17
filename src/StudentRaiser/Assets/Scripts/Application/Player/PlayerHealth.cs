using System;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PlayerHealth : MonoBehaviour
    {
        internal const int ShieldLimit = 30;
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField, Min(0f)] private float hitRadius = 0.28f;
        private SpriteRenderer body;
        private Color originalColor;
        private float flashRemaining;
        private float shieldRemaining;
        internal double PermanentHealthBonus { get; set; }
        internal float RunDamageReduction { get; set; }
        internal Func<bool> ReviveOnDefeat { get; set; }
        private float reviveSafety;
        internal int BaseMaxHealth => Mathf.Max(1, maxHealth);

        public double ExactMaxHealth => Math.Round(BaseMaxHealth + PermanentHealthBonus, 2);
        public double ExactCurrentHealth { get; private set; }
        public int MaxHealth => (int)Math.Min(int.MaxValue, Math.Ceiling(ExactMaxHealth));
        public int CurrentHealth => (int)Math.Min(int.MaxValue, Math.Ceiling(ExactCurrentHealth));
        public bool IsAlive => ExactCurrentHealth > 0d;
        public float HitRadius => Mathf.Max(0f, hitRadius);
        public int Shield { get; private set; }
        public float ShieldSecondsRemaining => shieldRemaining;
        public int TotalDamageBlocked { get; private set; }

        private void Awake()
        {
            ResetHealth();
        }

        private void Update()
        {
            reviveSafety = Mathf.Max(0f,reviveSafety-Time.deltaTime);
            if (shieldRemaining > 0f)
            {
                shieldRemaining = Mathf.Max(0f, shieldRemaining - Time.deltaTime);
                if (shieldRemaining == 0f) Shield = 0;
            }
            if (flashRemaining <= 0f) return;
            flashRemaining = Mathf.Max(0f, flashRemaining - Time.deltaTime);
            if (flashRemaining == 0f && IsAlive) GetBody().color = originalColor;
        }

        public int ApplyDamage(int damage)
        {
            if (damage <= 0 || !IsAlive || reviveSafety>0f) return 0;
            var blocked = Mathf.Min(Shield, damage);
            Shield -= blocked;
            TotalDamageBlocked += blocked;
            if (blocked > 0) KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.GuardPulse, transform.position, .9f, .22f);
            damage -= blocked;
            if (damage == 0) return 0;
            return (int)Math.Ceiling(ApplyHealthDamage(Math.Max(1d,damage*(1d-Mathf.Clamp(RunDamageReduction,0f,.16f)))));
        }

        internal void PreserveHealthAfterRestart(double remainingHealth)
        {
            if (ExactCurrentHealth > remainingHealth)
                ApplyHealthDamage(ExactCurrentHealth - remainingHealth);
        }

        private double ApplyHealthDamage(double damage)
        {
            var applied = Math.Min(ExactCurrentHealth, damage);
            if (applied > 0d) KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.PlayerHit, transform.position, .4f);
            ExactCurrentHealth = Math.Round(ExactCurrentHealth - applied, 2);
            if (!IsAlive) ReviveOnDefeat?.Invoke();
            GetBody().color = IsAlive ? new Color(1f, 0.35f, 0.3f) : new Color(0.45f, 0.4f, 0.35f, 0.6f);
            flashRemaining = IsAlive ? 0.16f : 0f;
            if (!IsAlive) SetControls(false);
            return applied;
        }

        public void ResetHealth()
        {
            reviveSafety=0f;
            GetBody().color = originalColor;
            ExactCurrentHealth = ExactMaxHealth;
            flashRemaining = 0f;
            ClearShield();
            TotalDamageBlocked = 0;
            SetControls(true);
        }

        internal void GrantShield(int amount, float duration)
        {
            if (!IsAlive || amount <= 0 || duration <= 0f) return;
            // A pulse refreshes one capped shield; it never heals, stacks, or raises maximum health.
            Shield = Mathf.Max(Shield, Mathf.Min(ShieldLimit, amount));
            shieldRemaining = Mathf.Max(shieldRemaining, Mathf.Min(3f, duration));
        }

        internal void ClearShield() { Shield = 0; shieldRemaining = 0f; }

        internal double Heal(double amount)
        {
            if(!IsAlive || !(amount>0d))return 0d;
            var before=ExactCurrentHealth;
            ExactCurrentHealth=Math.Round(Math.Min(ExactMaxHealth,ExactCurrentHealth+amount),4);
            if (ExactCurrentHealth > before)
                KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.Heal, transform.position, .65f);
            return ExactCurrentHealth-before;
        }
        internal bool Revive(float fraction,float safety)
        {
            if(IsAlive)return false;
            ExactCurrentHealth=Math.Max(1d,Math.Round(ExactMaxHealth*Mathf.Clamp01(fraction),2));
            reviveSafety=Mathf.Clamp(safety,0f,1.2f);ClearShield();SetControls(true);
            KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.Revive, transform.position, 1.6f);
            return true;
        }

        private void SetControls(bool active)
        {
            var movement = GetComponent<PlayerMovement>();
            var input = GetComponent<PlayerMovementInput>();
            var attack = GetComponent<PencilAutoAttack>();
            if (movement != null) { movement.SetMoveInput(Vector2.zero); movement.enabled = active; }
            if (input != null) input.enabled = active;
            if (attack != null) attack.enabled = active;
        }

        private SpriteRenderer GetBody()
        {
            if (body != null) return body;
            body = GetComponent<SpriteRenderer>();
            originalColor = body.color;
            return body;
        }
    }
}
