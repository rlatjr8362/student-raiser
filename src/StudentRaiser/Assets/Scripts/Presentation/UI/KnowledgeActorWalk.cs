using UnityEngine;

namespace StudentRaiser
{
    // Frame animation only: never bend/stretch artwork or animate gameplay transforms.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(2100)]
    public sealed class KnowledgeActorWalk : MonoBehaviour
    {
        private SpriteRenderer visual, view;
        private Transform motion;
        private PlayerHealth player;
        private EnemyHealth enemy;
        private SurvivalMob mob;
        private BossSlamAttack slam;
        private MarbleEruptionAttack marble;
        private OppenheimerCriticalChainAttack critical;
        private EinsteinTimeAttack timeAttack;
        private Vector3 lastPosition;
        private ActorWalkClip clip;
        private string clipId;
        private bool configured, student, previousHidden;
        private double phase;
        public bool IsWalking { get; private set; }
        public bool IsShowing => view != null && view.enabled;
        public ActorWalkRig Rig { get; private set; }
        public SpriteRenderer WalkingRenderer => view;
        public int CurrentFrame { get; private set; }
        public int FrameCount => clip == null ? 0 : clip.Frames.Length;

        internal void Configure(SpriteRenderer renderer, Transform movement, PlayerHealth target,
            EnemyHealth health = null)
        {
            if (configured) Restore();
            visual = renderer; motion = movement; player = target; enemy = health;
            student = health == null;
            mob = health == null ? null : health.GetComponent<SurvivalMob>();
            slam = health == null ? null : health.GetComponent<BossSlamAttack>();
            marble = health == null ? null : health.GetComponent<MarbleEruptionAttack>();
            critical = health == null ? null : health.GetComponent<OppenheimerCriticalChainAttack>();
            timeAttack = health == null ? null : health.GetComponent<EinsteinTimeAttack>();
            previousHidden = renderer.forceRenderingOff;
            lastPosition = movement.position;
            configured = true;
            DrawPose(0d, false);
        }

        private void OnEnable()
        {
            if (configured && motion != null) lastPosition = motion.position;
            phase = 0d;
        }

        private void LateUpdate()
        {
            if (!configured || visual == null || motion == null) return;
            var displacement = (Vector2)(motion.position - lastPosition);
            lastPosition = motion.position;
            if (Time.deltaTime <= 0f) return;
            var distance = displacement.magnitude;
            var height = visual.sprite == null ? 1f : visual.sprite.bounds.size.y * Mathf.Abs(visual.transform.lossyScale.y);
            if (!CanWalk())
            { Restore(); return; }
            if (distance < .0001f || distance > Mathf.Max(2f, height * 1.5f))
            {
                DrawPose(0d, false);
                return;
            }
            // A complete stride covers about a body height, without a bouncing/stretching effect.
            var frequency = Mathf.Clamp(distance / Time.deltaTime / Mathf.Max(.35f, height * 1.2f), .65f, 2.2f);
            phase += Time.deltaTime * frequency * Mathf.PI * 2d;
            DrawPose(phase);
        }

        private bool CanWalk() => visual.enabled && visual.sprite != null && !previousHidden
            && (player == null || player.IsAlive) && (enemy == null || enemy.IsAlive)
            && !(slam != null && slam.isActiveAndEnabled && slam.Phase != SlamPhase.Idle)
            && !(marble != null && marble.isActiveAndEnabled && marble.IsCasting)
            && !(critical != null && critical.isActiveAndEnabled && critical.IsCasting)
            && !(timeAttack != null && timeAttack.isActiveAndEnabled && timeAttack.IsCasting);

        private void ResolveClip()
        {
            Rig = student ? ActorWalkRig.Student : slam != null ? ActorWalkRig.David
                : marble != null ? ActorWalkRig.Michelangelo : critical != null ? ActorWalkRig.Oppenheimer
                : timeAttack != null ? ActorWalkRig.Einstein : ActorWalkRig.SmallWalker;
            if (mob != null && mob.Rank == 9) Rig = ActorWalkRig.Flying;
            var id = mob != null ? "mob" + mob.Rank.ToString("00") : Rig.ToString().ToLowerInvariant();
            if (id == clipId && clip != null) return;
            clipId = id;
            clip = ActorWalkClip.Load(id);
        }

        internal bool DrawPose(double cycle, bool moving = true)
        {
            if (!configured || !CanWalk()) { Restore(); return false; }
            ResolveClip();
            if (clip == null) { Restore(); return false; }
            if (view == null)
            {
                var child = new GameObject("Walking frames - visual only");
                child.transform.SetParent(visual.transform, false);
                view = child.AddComponent<SpriteRenderer>();
            }
            var normalized = cycle / (System.Math.PI * 2d);
            normalized -= System.Math.Floor(normalized);
            CurrentFrame = moving
                ? Mathf.Min(clip.Frames.Length - 1, (int)(normalized * clip.Frames.Length))
                : clip.Frames.Length - 1;
            view.sprite = clip.Frames[CurrentFrame];
            view.sharedMaterial = visual.sharedMaterial;
            view.sortingLayerID = visual.sortingLayerID;
            view.sortingOrder = visual.sortingOrder;
            view.color = visual.color;
            // David's combat sprite uses the left-side iron ball as its facing reference.
            // The walking sheet faces right, so only the displayed gait needs the opposite flip.
            view.flipX = visual.flipX ^ (Rig == ActorWalkRig.David);
            view.flipY = visual.flipY;
            view.maskInteraction = visual.maskInteraction;
            var source = visual.sprite;
            var sourceSize = source.rect.size / source.pixelsPerUnit;
            view.transform.localScale = Vector3.one * (sourceSize.y * clip.HeightScale);
            view.transform.localPosition = new Vector3(
                (source.rect.width * clip.SourceAnchorX - source.pivot.x) / source.pixelsPerUnit * (visual.flipX ? -1f : 1f),
                (source.rect.height * clip.SourceGroundY - source.pivot.y) / source.pixelsPerUnit * (visual.flipY ? -1f : 1f), 0f);
            view.enabled = true;
            visual.forceRenderingOff = true;
            IsWalking = moving;
            return true;
        }

        private void Restore()
        {
            if (visual != null && configured) visual.forceRenderingOff = previousHidden;
            if (view != null) view.enabled = false;
            IsWalking = false;
        }
        private void OnDisable() => Restore();
        private void OnDestroy()
        {
            Restore();
            if (view != null)
            {
                if (Application.isPlaying) Destroy(view.gameObject);
                else DestroyImmediate(view.gameObject);
            }
        }
    }
}
