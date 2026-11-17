using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    [RequireComponent(typeof(EnemyHealth), typeof(SpriteRenderer))]
    public sealed class SurvivalMob : MonoBehaviour
    {
        private enum AttackPhase { Idle, Warning, Charging, Impact }
        private const float ChargeSpeed = 7.6f;
        private const float ChargeRadius = .48f;
        private const float ShotRadius = .86f;
        private SurvivalWaveDirector owner;
        private PlayerHealth player;
        private SpriteRenderer body;
        private EnemyHealth health;
        private SurvivalMobProfile profile;
        private Vector2 previousPlayerPosition;
        private ScienceBossVisuals attackVisuals;
        private EnemyAttackTelegraph attackOutline;
        private float warningDuration;
        private AttackPhase attack;
        private float attackTimer;
        private float attackCooldown;
        private Vector2 attackStart;
        private Vector2 attackEnd;
        private bool chargeHit;
        private ScienceBossVisuals shieldVisual;
        private LineRenderer shieldEdge;
        private Vector2 shieldForward;
        private bool attackAnswerBox;
        private float answerBoxCooldown;
        private ScienceBossVisuals eliteVisual;

        public EnemyHealth Health => health;
        public int Rank { get; private set; }
        public int ActiveIndex { get; set; }
        public bool IsSpawned { get; private set; }
        public bool IsElite { get; private set; }
        public float Radius => profile.Size * 0.3f;
        internal float MoveSpeed => attack == AttackPhase.Warning || attack == AttackPhase.Impact ? 0f : profile.Speed;
        internal float KnockbackScale => profile.Role == ExamMobRole.Guard ? .35f : 1f;
        internal bool HasMobWarning => IsSpawned && health.IsAlive && attack == AttackPhase.Warning;
        internal ExamMobRole Role => profile.Role;

        public void Spawn(SurvivalWaveDirector director, PlayerHealth target, Sprite sprite, int rank, Vector3 position,
            float healthMultiplier = 1f, float damageMultiplier = 1f, SurvivalMobProfile? examProfile = null,
            bool dungeonShield = false, bool attackAnswerBox = false, bool elite = false)
        {
            owner = director;
            player = target;
            Rank = rank;
            IsElite = elite;
            profile = examProfile ?? new SurvivalMobProfile(rank);
            this.attackAnswerBox = attackAnswerBox;
            answerBoxCooldown = .8f;
            if (body == null) body = GetComponent<SpriteRenderer>();
            if (health == null) health = GetComponent<EnemyHealth>();
            transform.position = SchoolStageMap.PlaceActor(this, position, Radius);
            transform.localScale = Vector3.one * profile.Size;
            body.sprite = sprite;
            body.flipX = false;
            previousPlayerPosition = target.transform.position;
            CancelSpecialAttack();
            attackCooldown = .45f + rank % 3 * .15f;
            health.SetDifficultyMultipliers(healthMultiplier, damageMultiplier);
            health.ConfigureForSpawn(profile.Health, new Vector2(0.62f, 0.62f));
            eliteVisual?.Clear();
            if (elite)
            {
                if (eliteVisual == null)
                {
                    eliteVisual = new ScienceBossVisuals(this, "Rare elite marker");
                    eliteVisual.Root.transform.SetParent(transform, false);
                    var ring = eliteVisual.Line("Elite gold rim", true);
                    ring.useWorldSpace = false;
                    ring.positionCount = 24;
                    ring.widthMultiplier = .035f;
                    ring.sortingOrder = body.sortingOrder - 1;
                    ring.startColor = ring.endColor = new Color(1f, .73f, .22f, .9f);
                    for (var i = 0; i < 24; i++)
                    {
                        var angle = i * Mathf.PI * 2f / 24f;
                        ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * .46f,
                            body.sprite.bounds.min.y + .03f + Mathf.Sin(angle) * .08f, 0f));
                    }
                }
                eliteVisual.Show();
            }
            health.ModifyIncomingDamage = dungeonShield ? ShieldedDamage : null;
            if (dungeonShield)
            {
                shieldForward = ((Vector2)(target.transform.position - position)).normalized;
                if (shieldEdge == null)
                {
                    shieldVisual = new ScienceBossVisuals(this, "Dungeon Shield");
                    shieldEdge = shieldVisual.Line("Shield Front", false);
                    shieldEdge.positionCount = 13;
                    shieldEdge.widthMultiplier = .075f;
                    shieldEdge.startColor = shieldEdge.endColor = new Color(.35f, .78f, 1f, .95f);
                }
                shieldVisual.Show();
                UpdateShield();
            }
            IsSpawned = true;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            if (Time.deltaTime > 0f) Advance(Time.deltaTime);
        }

        public void Advance(float deltaTime)
        {
            if (!IsSpawned || owner == null || !owner.IsRunning) return;
            if (!health.IsAlive) { owner.Recycle(this, true); return; }
            if (player == null || !player.IsAlive) return;
            var dt = Mathf.Max(0f, deltaTime);
            var playerPosition = (Vector2)player.transform.position;
            if (attackAnswerBox)
            {
                AdvanceTowardAnswerBox(dt, playerPosition);
                return;
            }
            var playerVelocity = dt > .0001f ? Vector2.ClampMagnitude((playerPosition - previousPlayerPosition) / dt, 5f) : Vector2.zero;
            previousPlayerPosition = playerPosition;
            if (attack != AttackPhase.Idle)
            {
                AdvanceAttack(dt, playerPosition);
                return;
            }
            var position = transform.position;
            var away = (Vector2)position - playerPosition;
            var spacing = Radius + player.HitRadius;
            if (Mathf.Abs(away.x) > 0.05f) body.flipX = away.x > 0f;
            if (TryBeginSpecial(dt, playerPosition, playerVelocity, away.magnitude)) return;
            var destination = playerPosition + away.normalized * spacing;
            if (profile.Role == ExamMobRole.Runner) destination += playerVelocity * .34f;
            else if (profile.Role == ExamMobRole.Ranged)
            {
                var range = away.magnitude;
                destination = range >= 3.5f && range <= 4.5f
                    ? (Vector2)position : playerPosition + away.normalized * 4f;
            }
            var destination3D = (Vector3)destination;
            destination3D.z = position.z;
            var step = Vector3.MoveTowards(position, destination3D, profile.Speed * health.RunMoveFactor * dt);
            step += (Vector3)owner.Separation(this) * (dt * 0.8f);
            // The stand-off point can fall inside a bench even while the player is outside.
            // Route approaches toward the player, retaining the original stopping step and
            // ranged retreat/holding behavior when the direct route is clear.
            var routeGoal = profile.Role == ExamMobRole.Ranged && away.magnitude <= 4.5f
                ? destination3D : new Vector3(playerPosition.x, playerPosition.y, position.z);
            transform.position = SchoolStageMap.ChaseStep(this, position, routeGoal, step, Radius);
            if (health.ModifyIncomingDamage != null) UpdateShield();
            if (Vector2.Distance(transform.position, player.transform.position) <= spacing + 0.08f)
                owner.TryContactDamage(health.ScaleOutgoingDamage(profile.Damage));
        }

        private void AdvanceTowardAnswerBox(float dt, Vector2 playerPosition)
        {
            var position = (Vector2)transform.position;
            var toBox = owner.AnswerBoxPosition - position;
            var reach = Radius + .46f;
            if (Mathf.Abs(toBox.x) > .05f) body.flipX = toBox.x < 0f;
            var distance = toBox.magnitude;
            var step = Vector2.ClampMagnitude(toBox, Mathf.Min(profile.Speed * dt, Mathf.Max(0f, distance - reach)));
            transform.position = position + step + owner.Separation(this) * (dt * .45f);
            if (Vector2.Distance(transform.position, playerPosition) <= Radius + player.HitRadius + .08f)
                owner.TryContactDamage(health.ScaleOutgoingDamage(profile.Damage));
            if (distance > reach + .12f) return;
            answerBoxCooldown -= dt;
            if (answerBoxCooldown > 0f) return;
            answerBoxCooldown += 1.35f;
            owner.DamageAnswerBox(profile.Damage);
        }

        private bool TryBeginSpecial(float dt, Vector2 target, Vector2 playerVelocity, float distance)
        {
            var charger = profile.Role == ExamMobRole.Charger;
            if (!charger && profile.Role != ExamMobRole.Ranged) return false;
            attackCooldown = Mathf.Max(0f, attackCooldown - dt);
            if (attackCooldown > 0f || distance > (charger ? 3.6f : 5.2f) || distance < .25f
                || !owner.HasRoomForMobWarning()) return false;

            attackStart = transform.position;
            // Upper exam shooters lead the student's current movement, then lock the target for the entire warning.
            var aimLead = !charger && owner.IsTimedMainExam ? (Rank >= 15 ? .5f : Rank >= 12 ? .35f : 0f) : 0f;
            attackEnd = charger ? attackStart + (target - attackStart).normalized * Mathf.Min(4.6f, distance + .9f)
                : target + playerVelocity * aimLead;
            attack = AttackPhase.Warning;
            attackTimer = charger ? .74f : .92f - aimLead * .25f;
            warningDuration = attackTimer;
            chargeHit = false;
            ShowAttackOutline(charger);
            CombatAudio.Play(this, charger ? CombatSound.MobChargeWarning : CombatSound.MobSpellWarning, attackStart);
            return true;
        }

        private void AdvanceAttack(float dt, Vector2 playerPosition)
        {
            if (attack == AttackPhase.Charging)
            {
                var from = (Vector2)transform.position;
                var to = Vector2.MoveTowards(from, attackEnd, ChargeSpeed * dt);
                transform.position = SchoolStageMap.ResolveMovement(this, transform.position,
                    new Vector3(to.x, to.y, transform.position.z), Radius);
                var blocked = ((Vector2)transform.position - to).sqrMagnitude > .00001f;
                to = transform.position;
                attackOutline.Lane(to, attackEnd, ChargeRadius, EnemyAttackTheme.Charge, IsElite);
                attackOutline.SetTravel(1f);
                if (!chargeHit && new AutoMoveHazard(from, to, ChargeRadius).DistanceTo(playerPosition) <= ChargeRadius + player.HitRadius)
                {
                    chargeHit = true;
                    owner.TryContactDamage(health.ScaleOutgoingDamage(profile.Damage));
                }
                if (blocked || to == attackEnd) CancelSpecialAttack();
                return;
            }

            attackTimer -= dt;
            if (attack == AttackPhase.Warning) attackOutline.SetProgress(1f - attackTimer / warningDuration);
            else if (attack == AttackPhase.Impact) attackOutline.SetImpact(1f - attackTimer / .15f);
            if (attackTimer > 0f) return;
            if (attack == AttackPhase.Impact) { CancelSpecialAttack(); return; }
            if (profile.Role == ExamMobRole.Charger)
            {
                CombatAudio.CancelWarning(this);
                attack = AttackPhase.Charging;
                KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.MobCharge, transform.position, .6f);
                attackOutline.SetTravel(0f);
                return;
            }

            if (Vector2.Distance(playerPosition, attackEnd) <= ShotRadius + player.HitRadius)
                owner.TryContactDamage(health.ScaleOutgoingDamage(profile.Damage));
            attack = AttackPhase.Impact;
            CombatAudio.CancelWarning(this);
            KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.MobShotImpact, attackEnd, ShotRadius * 2f);
            attackTimer = .15f;
            // Preserve the original recovery time; the pooled impact cue supplies the remaining tail.
            attackOutline.SetImpact(0f);
        }

        private void ShowAttackOutline(bool charger)
        {
            if (attackVisuals == null)
            {
                attackVisuals = new ScienceBossVisuals(this, "Mob Attack Warning");
                attackOutline = EnemyAttackTelegraph.Create(attackVisuals.Root.transform, "Locked attack surface");
            }
            attackVisuals.Show();
            if (charger) attackOutline.Lane(attackStart, attackEnd, ChargeRadius, EnemyAttackTheme.Charge, IsElite);
            else attackOutline.Circle(attackEnd, ShotRadius, EnemyAttackTheme.Spell, IsElite);
        }

        internal void CollectAttackHazard(List<AutoMoveHazard> hazards)
        {
            if (attack == AttackPhase.Charging)
                hazards.Add(new AutoMoveHazard(transform.position, attackEnd, ChargeRadius));
            else if (HasMobWarning)
                hazards.Add(profile.Role == ExamMobRole.Charger
                    ? new AutoMoveHazard(attackStart, attackEnd, ChargeRadius)
                    : new AutoMoveHazard(attackEnd, ShotRadius));
        }

        internal void CancelSpecialAttack()
        {
            CombatAudio.CancelWarning(this);
            if (attack != AttackPhase.Idle)
            {
                attack = AttackPhase.Idle;
                attackCooldown = profile.Role == ExamMobRole.Charger ? 3.1f : 3.5f;
            }
            attackVisuals?.Clear();
        }

        private double ShieldedDamage(double damage)
        {
            var fromGuard = ((Vector2)(player.transform.position - transform.position)).normalized;
            var blocked = Vector2.Dot(shieldForward, fromGuard) > .5f;
            if (blocked && damage > 0d) CombatAudio.Play(this, CombatSound.MobShieldBlock, transform.position);
            return blocked ? damage * .45d : damage;
        }

        private void UpdateShield()
        {
            var side = new Vector2(-shieldForward.y, shieldForward.x);
            var center = (Vector2)transform.position;
            for (var i = 0; i < shieldEdge.positionCount; i++)
            {
                var angle = Mathf.Lerp(-Mathf.PI / 3f, Mathf.PI / 3f, (float)i / (shieldEdge.positionCount - 1));
                shieldEdge.SetPosition(i, center + (shieldForward * Mathf.Cos(angle) + side * Mathf.Sin(angle)) * (Radius + .25f));
            }
        }

        public void ReturnToPool()
        {
            if (IsSpawned && health != null && !health.IsAlive)
                KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.MobDefeat, health.AimPoint, .65f);
            IsSpawned = false;
            IsElite = false;
            CancelSpecialAttack();
            health.ModifyIncomingDamage = null;
            shieldVisual?.Clear();
            eliteVisual?.Clear();
            gameObject.SetActive(false);
        }

        private void OnDisable() { CancelSpecialAttack(); shieldVisual?.Clear(); eliteVisual?.Clear(); }

        private void OnDestroy()
        {
            attackVisuals?.Dispose();
            shieldVisual?.Dispose();
            eliteVisual?.Dispose();
        }
    }
}
