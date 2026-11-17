using UnityEngine;

namespace StudentRaiser
{
    // Installed only by the knowledge test's presentation owner. Never mirror gameplay transforms.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(2000)]
    public sealed class KnowledgeActorFacing : MonoBehaviour
    {
        private const float TargetDeadZone = .08f;
        private SpriteRenderer visual;
        private Transform motion;
        private PlayerHealth player;
        private PencilAutoAttack weapon;
        private EnemyHealth enemy;
        private SurvivalMob mob;
        private BossSlamAttack slam;
        private MarbleEruptionAttack marble;
        private OppenheimerCriticalChainAttack critical;
        private EinsteinTimeAttack timeAttack;
        private Vector3 lastPosition;
        private uint lifeVersion;
        private bool student, configured, previousFlip, wasCasting;
        private KnowledgeActorWalk walking;

        public SpriteRenderer Visual => visual;
        public bool FacingRight { get; private set; } = true;
        public bool NativeFacesRight { get; private set; } = true;

        internal void ConfigureStudent(SpriteRenderer renderer, PlayerHealth target, PencilAutoAttack attack)
        {
            CaptureRenderer(renderer);
            student = true;
            player = target;
            motion = target.transform;
            weapon = attack;
            NativeFacesRight = true;
            FacingRight = true;
            lastPosition = motion.position;
            configured = true;
            ConfigureWalking();
            ApplyFacing();
        }

        internal void ConfigureEnemy(SpriteRenderer renderer, EnemyHealth health, PlayerHealth target)
        {
            CaptureRenderer(renderer);
            student = false;
            enemy = health;
            player = target;
            motion = health.transform;
            mob = health.GetComponent<SurvivalMob>();
            slam = health.GetComponent<BossSlamAttack>();
            marble = health.GetComponent<MarbleEruptionAttack>();
            critical = health.GetComponent<OppenheimerCriticalChainAttack>();
            timeAttack = health.GetComponent<EinsteinTimeAttack>();
            configured = true;
            ConfigureWalking();
            BeginLife();
        }

        private void CaptureRenderer(SpriteRenderer renderer)
        {
            visual = renderer;
            previousFlip = renderer.flipX;
        }

        private void ConfigureWalking()
        {
            walking = visual.GetComponent<KnowledgeActorWalk>();
            if (walking == null) walking = visual.gameObject.AddComponent<KnowledgeActorWalk>();
            walking.Configure(visual, motion, player, enemy);
            walking.enabled = true;
        }

        private void OnEnable()
        {
            if (!configured) return;
            if (walking != null) walking.enabled = true;
            lastPosition = motion.position;
            if (!student) BeginLife();
            else ApplyFacing();
        }

        private void BeginLife()
        {
            lifeVersion = enemy.LifeVersion;
            // The worm's head leads to the left. David's iron-ball/contact point also leads left;
            // declaring David right-facing would repeatedly invert his pursuit offset near the player.
            var david = slam != null && marble == null && critical == null && timeAttack == null;
            NativeFacesRight = mob != null ? mob.Rank != 14 : !david;
            FacingRight = NativeFacesRight;
            wasCasting = false;
            lastPosition = motion.position;
            if (player != null) FaceHorizontal(player.transform.position.x - motion.position.x);
            ApplyFacing();
        }

        private void LateUpdate() => RefreshFacing(Time.deltaTime);

        internal void RefreshFacing(float deltaTime)
        {
            if (!configured || visual == null || motion == null) return;
            var position = motion.position;
            var displacement = position - lastPosition;
            lastPosition = position;
            if (enemy != null && enemy.LifeVersion != lifeVersion) BeginLife();
            if (deltaTime <= 0f || player == null || !player.IsAlive || (enemy != null && !enemy.IsAlive))
            {
                ApplyFacing();
                return;
            }

            if (student)
            {
                // Real movement is shared by manual input and AUTO. Near-vertical movement keeps
                // the last pose instead of turning for tiny avoidance/separation corrections.
                var moving = ((Vector2)displacement).sqrMagnitude > .000001f;
                if (moving)
                {
                    if (Mathf.Abs(displacement.x) > .001f
                        && Mathf.Abs(displacement.x) > Mathf.Abs(displacement.y) * .12f)
                        FacingRight = displacement.x > 0f;
                }
                else if (weapon != null && weapon.isActiveAndEnabled && weapon.IsInRange)
                    FaceHorizontal(weapon.Target.AimPoint.x - position.x);
            }
            else
            {
                var casting = (slam != null && slam.isActiveAndEnabled && slam.Phase != SlamPhase.Idle)
                    || (marble != null && marble.isActiveAndEnabled && marble.IsCasting)
                    || (critical != null && critical.isActiveAndEnabled && critical.IsCasting)
                    || (timeAttack != null && timeAttack.isActiveAndEnabled && timeAttack.IsCasting);
                if (casting)
                {
                    // The skill selects its cast direction before locking warning/impact coordinates.
                    // Keep that direction through every animation frame and recovery frame.
                    if (!wasCasting) FacingRight = visual.flipX ? !NativeFacesRight : NativeFacesRight;
                }
                else FaceHorizontal(player.transform.position.x - position.x);
                wasCasting = casting;
            }
            // Runs after legacy chase/facing writes, which assumed every source picture faced right.
            ApplyFacing();
        }

        private void FaceHorizontal(float horizontal)
        {
            if (Mathf.Abs(horizontal) > TargetDeadZone) FacingRight = horizontal > 0f;
        }

        private void ApplyFacing() => visual.flipX = FacingRight != NativeFacesRight;

        private void OnDisable()
        {
            if (walking != null) walking.enabled = false;
            if (visual != null) visual.flipX = previousFlip;
        }
    }
}
