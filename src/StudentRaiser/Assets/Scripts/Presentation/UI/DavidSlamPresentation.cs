using System;
using UnityEngine;

namespace StudentRaiser
{
    // Drawn poses only: no scaling/moving the boss root, collider or locked damage area.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(2300)]
    public sealed class DavidSlamPresentation : MonoBehaviour
    {
        [Serializable] private sealed class Ball { public float x, y; }
        [Serializable] private sealed class Description { public Ball[] balls; }
        private SpriteRenderer source, view;
        private BossSlamAttack slam;
        private KnowledgeActorWalk walking;
        private ActorWalkClip clip;
        private Ball[] balls;
        private Sprite reference;
        private bool previousHidden, configured;
        public bool IsShowing { get; private set; }
        public int CurrentFrame { get; private set; }
        public SpriteRenderer AttackRenderer => view;
        internal Vector3 BallGroundPoint => FrameBallPoint(CurrentFrame);
        public Vector3 ImpactGroundPoint => FrameBallPoint(5);

        internal void Configure(SpriteRenderer renderer, BossSlamAttack attack)
        {
            if (configured) return;
            clip = ActorWalkClip.Load("david-slam", "DavidSlamV2");
            var description = Resources.Load<TextAsset>("DavidSlamV2/david-slam-clip");
            if (clip == null || description == null) return;
            balls = JsonUtility.FromJson<Description>(description.text).balls;
            if (balls == null || balls.Length != 8) return;
            source = renderer; slam = attack; reference = renderer.sprite;
            walking = renderer.GetComponent<KnowledgeActorWalk>();
            previousHidden = source.forceRenderingOff;
            var child = new GameObject("David iron-ball slam frames - visual only");
            child.transform.SetParent(source.transform, false);
            view = child.AddComponent<SpriteRenderer>(); view.enabled = false;
            configured = true;
            BindFracture();
        }

        private void BindFracture()
        { if (slam != null && slam.GroundEffect != null) slam.GroundEffect.SetFractureOrigin(() => ImpactGroundPoint); }
        private void OnEnable() { if (configured) BindFracture(); }
        private void LateUpdate() => RefreshPresentation();

        internal void RefreshPresentation()
        {
            if (!configured || !source.enabled || !slam.isActiveAndEnabled || slam.Phase == SlamPhase.Idle)
            { Restore(); return; }
            var progress = slam.PhaseProgress;
            switch (slam.Phase)
            {
                case SlamPhase.Prepare: CurrentFrame = progress < .16f ? 0 : progress < .44f ? 1 : 2; break;
                case SlamPhase.Swing: CurrentFrame = progress < .48f ? 3 : 4; break;
                case SlamPhase.Impact: CurrentFrame = progress < .55f ? 5 : 6; break;
                // Hold the ball against the ground briefly before lifting it again.
                default: CurrentFrame = progress < .26f ? 6 : 7; break;
            }
            view.sprite = clip.Frames[CurrentFrame];
            view.sharedMaterial = source.sharedMaterial;
            view.sortingLayerID = source.sortingLayerID; view.sortingOrder = source.sortingOrder;
            view.color = source.color; view.flipX = source.flipX; view.flipY = source.flipY;
            view.maskInteraction = source.maskInteraction;
            view.transform.localScale = Vector3.one * FrameScale;
            view.transform.localPosition = GroundAnchor;
            view.enabled = true; source.forceRenderingOff = true; IsShowing = true;
        }

        private float FrameScale => reference.rect.height / reference.pixelsPerUnit * clip.HeightScale;
        private Vector3 GroundAnchor => new Vector3(
            (reference.rect.width * clip.SourceAnchorX - reference.pivot.x) / reference.pixelsPerUnit * (source.flipX ? -1 : 1),
            (reference.rect.height * clip.SourceGroundY - reference.pivot.y) / reference.pixelsPerUnit * (source.flipY ? -1 : 1), 0);
        private Vector3 FrameBallPoint(int frame)
        {
            if (!configured) return slam != null ? slam.LockedPoint : transform.position;
            var sprite = clip.Frames[frame]; var ball = balls[frame];
            var local = new Vector3((ball.x * sprite.rect.width - sprite.pivot.x) / sprite.pixelsPerUnit,
                (ball.y * sprite.rect.height - sprite.pivot.y) / sprite.pixelsPerUnit, 0) * FrameScale;
            if (source.flipX) local.x = -local.x;
            if (source.flipY) local.y = -local.y;
            return source.transform.TransformPoint(GroundAnchor + local);
        }

        private void Restore()
        {
            if (!IsShowing) return;
            if (source != null) source.forceRenderingOff = walking != null && walking.IsShowing ? true : previousHidden;
            if (view != null) view.enabled = false;
            IsShowing = false;
        }
        private void OnDisable()
        {
            Restore();
            if (slam != null && slam.GroundEffect != null) slam.GroundEffect.SetFractureOrigin(null);
        }
        private void OnDestroy() { if (view != null) Destroy(view.gameObject); }
    }
}
