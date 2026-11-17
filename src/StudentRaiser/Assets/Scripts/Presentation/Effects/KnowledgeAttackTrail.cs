using UnityEngine;
using UnityEngine.Rendering;

namespace StudentRaiser
{
    public enum AttackTrailStyle { None, Prism, Wind, Chalk, Falling, Time }

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(2500)]
    public sealed class KnowledgeAttackTrail : MonoBehaviour
    {
        private SpriteRenderer source;
        private TrailRenderer trail;

        internal static void Configure(SpriteRenderer renderer, AttackTrailStyle style, Material material)
        {
            var effect = renderer.GetComponent<KnowledgeAttackTrail>();
            if (style == AttackTrailStyle.None)
            {
                if (effect != null)
                {
                    effect.enabled = false;
                    if (effect.trail != null) effect.trail.enabled = false;
                }
                return;
            }
            if (effect == null) effect = renderer.gameObject.AddComponent<KnowledgeAttackTrail>();
            effect.enabled = true;
            effect.source = renderer;
            effect.ConfigureTrail(style, material);
        }

        private void ConfigureTrail(AttackTrailStyle style, Material material)
        {
            if (trail == null) trail = gameObject.AddComponent<TrailRenderer>();
            trail.enabled = true;
            trail.sharedMaterial = material;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.numCornerVertices = 2;
            trail.numCapVertices = 2;
            trail.minVertexDistance = .035f;
            trail.sortingLayerID = source.sortingLayerID;
            trail.sortingOrder = -5;
            trail.time = style == AttackTrailStyle.Prism ? .34f : .16f;
            trail.widthMultiplier = style == AttackTrailStyle.Prism ? .11f : .065f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            var colors = style == AttackTrailStyle.Prism
                ? new[]
                {
                    new GradientColorKey(new Color(1f, .96f, .78f), 0f),
                    new GradientColorKey(new Color(1f, .45f, .68f), .2f),
                    new GradientColorKey(new Color(.45f, .95f, 1f), .45f),
                    new GradientColorKey(new Color(.55f, .62f, 1f), .7f),
                    new GradientColorKey(new Color(.55f, 1f, .7f), 1f)
                }
                : new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(style == AttackTrailStyle.Falling ? new Color(1f, .77f, .42f)
                        : style == AttackTrailStyle.Time ? new Color(.55f, .8f, 1f)
                        : new Color(.7f, .94f, 1f), 1f)
                };
            var gradient = new Gradient();
            gradient.SetKeys(colors, new[]
            {
                new GradientAlphaKey(.85f, 0f),
                new GradientAlphaKey(.35f, .65f),
                new GradientAlphaKey(0f, 1f)
            });
            trail.colorGradient = gradient;
            trail.Clear();
            trail.emitting = source.enabled;
        }

        private void LateUpdate()
        {
            if (trail == null || source == null) return;
            var visible = source.enabled && !source.forceRenderingOff;
            if (trail.emitting == visible) return;
            if (visible) trail.Clear();
            trail.emitting = visible;
        }

        private void OnEnable()
        {
            if (trail == null) return;
            trail.Clear();
            trail.emitting = source != null && source.enabled;
        }

        private void OnDisable()
        {
            if (trail == null) return;
            trail.emitting = false;
            trail.Clear();
        }
    }
}
