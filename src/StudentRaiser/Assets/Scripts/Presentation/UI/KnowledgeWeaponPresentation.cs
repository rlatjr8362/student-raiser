using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalPermanentProgression))]
    public sealed class KnowledgeWeaponPresentation : MonoBehaviour
    {
        // Keep all four attack illustrations small relative to the student, preserving their proportions.
        private const float AttackArtworkScale = .5f;

        private PencilAutoAttack weapon;
        private KnowledgeSharpHitEffects effects;
        private SpriteRenderer placeholder;
        private bool previousHidden;
        private Sprite previousArtwork;
        private Sprite pencilArtwork;
        public Sprite SharpArtwork { get; private set; }
        public Sprite HighlighterArtwork { get; private set; }
        public Sprite EraserArtwork { get; private set; }

        private void OnEnable()
        {
            var director = GetComponent<SurvivalWaveDirector>();
            if (director == null || director.Player == null) return;
            weapon = director.Player.GetComponent<PencilAutoAttack>();
            if (weapon == null) return;
            pencilArtwork ??= LoadArtwork("PencilV2");
            SharpArtwork ??= LoadArtwork("SharpV2");
            HighlighterArtwork ??= LoadArtwork("HighlighterV2");
            EraserArtwork ??= LoadArtwork("EraserV1");
            if (pencilArtwork == null) return;
            placeholder = weapon.PencilVisual;
            previousArtwork = weapon.ProjectileArtwork;
            weapon.ProjectileArtwork = pencilArtwork;
            effects = KnowledgeSharpHitEffects.GetOrCreate(director);
            if (effects != null)
            {
                weapon.VolleyLaunched += effects.PlayPencilLaunch;
                weapon.ProjectileHit += effects.PlayPencilHit;
            }
            if (placeholder == null) return;
            previousHidden = placeholder.forceRenderingOff;
            // The hand already contains a pencil in StudentHero. Keep this transform as the attack origin only.
            placeholder.forceRenderingOff = true;
        }

        private static Sprite LoadArtwork(string name)
        {
            var texture = Resources.Load<Texture2D>("KnowledgeUI/" + name);
            if (texture == null) return null;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), Mathf.Max(texture.width, texture.height) / AttackArtworkScale, 0, SpriteMeshType.FullRect);
            sprite.name = "Knowledge " + name;
            return sprite;
        }

        private void OnDisable()
        {
            if (placeholder != null) placeholder.forceRenderingOff = previousHidden;
            if (weapon != null)
            {
                weapon.ProjectileArtwork = previousArtwork;
                if (effects != null)
                {
                    weapon.VolleyLaunched -= effects.PlayPencilLaunch;
                    weapon.ProjectileHit -= effects.PlayPencilHit;
                }
            }
            effects?.StopPencilEffects();
            effects = null;
        }

        private void OnDestroy()
        {
            if (pencilArtwork != null) Destroy(pencilArtwork);
            if (SharpArtwork != null) Destroy(SharpArtwork);
            if (HighlighterArtwork != null) Destroy(HighlighterArtwork);
            if (EraserArtwork != null) Destroy(EraserArtwork);
        }
    }
}
