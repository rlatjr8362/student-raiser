using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth), typeof(BossChase), typeof(SpriteRenderer))]
    public sealed class EinsteinTimeAttack : MonoBehaviour, IAutoMoveHazardSource
    {
        [SerializeField] private PlayerHealth player;
        [SerializeField] private Sprite idleSprite, shotPrepare, shotFire, rewindPrepare, rewindActivate;
        [SerializeField] private Sprite bulletSprite, clockSprite;
        [SerializeField, Min(.2f)] private float prepareDuration = .9f;
        [SerializeField, Min(.1f)] private float shotInterval = .18f;
        [SerializeField, Min(.5f)] private float flightDuration = 1.5f;
        [SerializeField, Min(.5f)] private float rewindWarning = .85f;
        [SerializeField, Min(.1f)] private float projectileSpeed = 6f;
        [SerializeField, Min(.05f)] private float projectileRadius = .18f;
        [SerializeField, Min(1)] private int damage = 12;
        [SerializeField, Min(.1f)] private float recoveryDuration = .95f;
        [SerializeField, Min(.1f)] private float cooldownDuration = 1.8f;
        [SerializeField] private bool showTrajectory = true;
        private const int BulletCount = 5;
        private readonly Bullet[] bullets = new Bullet[BulletCount];
        private EnemyHealth health;
        public int BaseDamage => damage;
        public int Damage => (health != null ? health : GetComponent<EnemyHealth>()).ScaleOutgoingDamage(damage);
        private BossChase chase;
        private SpriteRenderer body, clock;
        private ScienceBossVisuals visuals;
        private bool casting;
        private float age, rewindAt, returnAt, finishAt, cooldown, lastHitAt;
        private Vector3 clockPosition;
        public bool IsCasting => casting;
        public bool IsRewinding => casting && age >= rewindAt;
        public string SkillName => IsRewinding ? "시간 되감기" : "시간차 탄환";
        public int CompletedCasts { get; private set; }
        public int HitCount { get; private set; }
        public float ReturnTime => returnAt;

        void IAutoMoveHazardSource.CollectHazards(List<AutoMoveHazard> hazards, float lookAhead)
        {
            if (!isActiveAndEnabled || !casting) return;
            foreach (var bullet in bullets)
            {
                if (!bullet.OutboundHit) AddPathHazard(hazards, bullet.Path, bullet.Path.LaunchAt, lookAhead);
                if (!bullet.ReturnHit) AddPathHazard(hazards, bullet.Path, bullet.Path.ReturnAt, lookAhead);
            }
        }

        private void AddPathHazard(List<AutoMoveHazard> hazards, ReversibleEnergyPath path, float start, float lookAhead)
        {
            var fromTime = Mathf.Max(age, start);
            var toTime = Mathf.Min(age + lookAhead, start + path.TravelTime);
            if (toTime <= fromTime) return;
            var from = path.Position(fromTime);
            var to = path.Position(toTime);
            hazards.Add(new AutoMoveHazard(new Vector2(from.X, from.Y), new Vector2(to.X, to.Y), projectileRadius));
        }

        private sealed class Bullet
        {
            public SpriteRenderer Sprite;
            public EnemyAttackTelegraph Warning;
            public Vector2 Origin, End;
            public bool ReverseWarning;
            public ReversibleEnergyPath Path;
            public bool OutboundHit, ReturnHit;
        }

        private void Start()
        {
            EnsureReady();
            if (player != null && idleSprite != null && shotPrepare != null && shotFire != null
                && rewindPrepare != null && rewindActivate != null && bulletSprite != null && clockSprite != null) return;
            Debug.LogError("StudentRaiser: 아인슈타인의 시간 기술 이미지 연결을 확인하세요.", this);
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
            if (!casting)
            {
                cooldown = Mathf.Max(0f, cooldown - Mathf.Max(0f, deltaTime));
                if (cooldown <= 0f && Vector2.Distance(transform.position, player.transform.position) <= 8f) BeginAttack();
                return;
            }
            var previous = age;
            var next = age + Mathf.Max(0f, deltaTime);
            age = Mathf.Min(finishAt, next);
            if (previous < rewindAt && age >= rewindAt)
                CombatAudio.Play(this, CombatSound.TimeReverseWarning, clockPosition);
            foreach (var bullet in bullets)
                if (previous < bullet.Path.LaunchAt && age >= bullet.Path.LaunchAt)
                    KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.TimeCast, bullet.Sprite.transform.position, .5f);
            if (previous < returnAt && age >= returnAt)
                KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.TimeRewind, clockPosition, 1.6f);
            foreach (var bullet in bullets)
            {
                CheckHit(bullet, previous, false);
                if (!player.IsAlive) { CancelAttack(); return; }
                CheckHit(bullet, previous, true);
                if (!player.IsAlive) { CancelAttack(); return; }
            }
            if (next >= finishAt)
            {
                casting = false; CompletedCasts++; visuals.Clear(); body.sprite = idleSprite;
                cooldown = cooldownDuration; chase.PausePursuit(false);
                return;
            }
            Render();
        }

        public bool BeginAttack()
        {
            EnsureReady();
            if (player == null || !player.IsAlive || !health.IsAlive || casting || bulletSprite == null || clockSprite == null) return false;
            EnsureVisuals();
            var target = player.transform.position;
            body.flipX = target.x < transform.position.x;
            var origin = (Vector2)transform.position + new Vector2(body.flipX ? -.7f : .7f, 2.1f);
            var direction = ((Vector2)target - origin).normalized;
            if (direction.sqrMagnitude < .01f) direction = Vector2.down;
            rewindAt = prepareDuration + (BulletCount - 1) * shotInterval + flightDuration;
            returnAt = rewindAt + rewindWarning;
            finishAt = returnAt + flightDuration + recoveryDuration;
            var angle = Mathf.Atan2(direction.y, direction.x);
            for (var i = 0; i < BulletCount; i++)
            {
                var aim = angle + (i - (BulletCount - 1) * .5f) * 16f * Mathf.Deg2Rad;
                var end = origin + new Vector2(Mathf.Cos(aim), Mathf.Sin(aim)) * (projectileSpeed * flightDuration);
                bullets[i].Path = new ReversibleEnergyPath(origin.x, origin.y, end.x, end.y,
                    prepareDuration + i * shotInterval, flightDuration, returnAt);
                bullets[i].OutboundHit = bullets[i].ReturnHit = false;
                bullets[i].Origin = origin; bullets[i].End = end;
                bullets[i].ReverseWarning = false;
                bullets[i].Warning.Lane(origin, end, projectileRadius, EnemyAttackTheme.Time, true);
            }
            clockPosition = transform.position + Vector3.up * 4.2f;
            age = 0f; lastHitAt = -100f; casting = true;
            chase.PausePursuit(true);
            visuals.Show(); Render();
            CombatAudio.Play(this, CombatSound.TimeWarning, origin);
            return true;
        }

        private void CheckHit(Bullet bullet, float previous, bool returning)
        {
            if ((returning ? bullet.ReturnHit : bullet.OutboundHit) || age - lastHitAt < .35f) return;
            var point = player.transform.position;
            if (!bullet.Path.SweptHit(previous, age, returning, point.x, point.y, projectileRadius + player.HitRadius)) return;
            var blockedBefore = player.TotalDamageBlocked;
            var healthDamage = player.ApplyDamage(Damage);
            // A shielded contact consumes the bullet too; otherwise it can damage health on the next frame.
            if (healthDamage <= 0 && player.TotalDamageBlocked == blockedBefore) return;
            if (returning) bullet.ReturnHit = true; else bullet.OutboundHit = true;
            lastHitAt = age; HitCount++;
            KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.TimeHit, point, .55f);
        }

        private void Render()
        {
            body.sprite = age < prepareDuration ? shotPrepare : age < rewindAt ? shotFire
                : age < returnAt ? rewindPrepare : age < returnAt + flightDuration ? rewindActivate : idleSprite;
            foreach (var bullet in bullets)
            {
                var phase = bullet.Path.Phase(age);
                var point = bullet.Path.Position(age);
                bullet.Sprite.transform.position = new Vector3(point.X, point.Y, 0f);
                bullet.Sprite.enabled = phase != EnergyPathPhase.Finished && age >= bullet.Path.LaunchAt - .2f;
                bullet.Sprite.color = phase == EnergyPathPhase.RewindWarning || phase == EnergyPathPhase.Returning
                    ? new Color(.75f, .35f, 1f, 1f) : Color.white;
                if (showTrajectory && age >= rewindAt && age < returnAt)
                {
                    if (!bullet.ReverseWarning)
                    {
                        bullet.Warning.Lane(bullet.End, bullet.Origin, projectileRadius, EnemyAttackTheme.Rewind, true);
                        bullet.ReverseWarning = true;
                    }
                    bullet.Warning.SetProgress((age - rewindAt) / rewindWarning, .85f);
                }
                else if (showTrajectory && phase == EnergyPathPhase.Charging)
                    bullet.Warning.SetProgress(age / bullet.Path.LaunchAt, .68f);
                else bullet.Warning.Hide();
            }
            clock.enabled = age >= rewindAt && age < returnAt + flightDuration;
            clock.transform.position = clockPosition;
            clock.transform.localRotation = Quaternion.Euler(0f, 0f, (age - rewindAt) * 80f);
        }

        public void ResetAttack()
        {
            EnsureReady(); CancelAttack(); CompletedCasts = HitCount = 0;
            cooldown = 2f; chase.PausePursuit(false);
        }
        public void CancelAttack()
        {
            CombatAudio.CancelWarning(this);
            casting = false;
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
            visuals = new ScienceBossVisuals(this, "Einstein Fixed Time Paths");
            for (var i = 0; i < BulletCount; i++)
            {
                bullets[i] = new Bullet { Sprite = visuals.Sprite("Energy Bullet", bulletSprite, 6),
                    Warning = EnemyAttackTelegraph.Create(visuals.Root.transform, "Time direction and countdown") };
                ScienceBossVisuals.Width(bullets[i].Sprite, .95f);
                KnowledgeAttackTrail.Configure(bullets[i].Sprite, AttackTrailStyle.Time, visuals.SharedMaterial);
            }
            clock = visuals.Sprite("Rewind Clock", clockSprite, 8);
            ScienceBossVisuals.Width(clock, 2.2f);
        }
        private void OnDisable() { CancelAttack(); }
        private void OnDestroy() { if (visuals != null) visuals.Dispose(); }
    }
}
