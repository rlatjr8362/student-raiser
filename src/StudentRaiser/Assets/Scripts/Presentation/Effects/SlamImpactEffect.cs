using UnityEngine;
using UnityEngine.Serialization;

namespace StudentRaiser
{
    public sealed class SlamImpactEffect : MonoBehaviour
    {
        [SerializeField] private PlayerFollowCamera followingCamera;
        [SerializeField] private Sprite debrisSprite;
        [SerializeField] private bool playSound = true;
        [SerializeField, Range(0f, 1f)] private float soundVolume = 0.45f;
        [FormerlySerializedAs("showRangeOverlay")]
        [SerializeField] private bool showImpactOverlay = true;

        private Material material;
        private Mesh discMesh;
        private MaterialPropertyBlock colorBlock;
        private SlamAttackTelegraph warning;
        private LineRenderer shockwave;
        private MeshRenderer flash;
        private SpriteRenderer[] fragments;
        private AudioSource audioSource;
        private AudioClip thud;
        private System.Func<Vector3> fractureOrigin;
        private SlamGroundFracture fracture;
        private float radius;
        private float effectAge = 1f;
        private const float EffectDuration = 0.48f;

        public bool IsWarningVisible => warning != null && warning.IsVisible;
        public int ImpactCount { get; private set; }
        internal SlamGroundFracture Fracture => fracture;

        internal void SetFractureOrigin(System.Func<Vector3> source)
        {
            fractureOrigin = source;
            if (source == null) { if (fracture != null) fracture.Clear(); return; }
            if (fracture != null) return;
            var child = new GameObject("David ground fracture - visual only");
            child.transform.SetParent(transform, false);
            fracture = child.AddComponent<SlamGroundFracture>();
        }

        public void SetCamera(PlayerFollowCamera camera)
        {
            followingCamera = camera;
        }

        private void Update()
        {
            Advance(Time.deltaTime);
        }

        public void ShowWarning(Vector3 point, float attackRadius)
        {
            EnsureReady();
            Clear();
            radius = Mathf.Max(0.1f, attackRadius);
            transform.position = point;
            warning.Show(radius, material);
        }

        public void UpdateWarning(float progress)
        {
            if (warning == null) return;
            warning.SetProgress(progress);
        }

        public void HideWarning()
        {
            if (warning != null) warning.Hide();
        }

        public void PlayImpact()
        {
            EnsureReady();
            HideWarning();
            effectAge = 0f;
            ImpactCount++;
            // The new cracks follow the visible ball; the locked damage circle remains unchanged.
            if (fractureOrigin != null) fracture.Play(fractureOrigin(), radius);
            KnowledgeSharpHitEffects.PlayCue(this, SkillEffectCue.DavidImpact,
                fractureOrigin != null ? fractureOrigin() : transform.position, Mathf.Min(3f, radius));
            shockwave.enabled = showImpactOverlay;
            flash.transform.localScale = Vector3.one * radius;
            foreach (var fragment in fragments) fragment.enabled = true;
            ApplyEffectFrame();
            if (followingCamera != null) followingCamera.Shake(0.16f, 0.18f);
            if (Application.isPlaying && playSound && !CombatAudio.HasService(this) && CombatAudioPreferences.Enabled)
            {
                EnsureAudio();
                audioSource.PlayOneShot(thud, Mathf.Clamp01(soundVolume * 2.2f) * CombatAudioPreferences.VolumePercent / 100f);
            }
        }

        public void Advance(float deltaTime)
        {
            if (effectAge >= EffectDuration || shockwave == null) return;
            effectAge = Mathf.Min(EffectDuration, effectAge + Mathf.Max(0f, deltaTime));
            ApplyEffectFrame();
        }

        public void Clear()
        {
            HideWarning();
            effectAge = EffectDuration;
            if (shockwave != null) shockwave.enabled = false;
            if (flash != null) flash.enabled = false;
            if (fragments != null) foreach (var fragment in fragments) fragment.enabled = false;
            if (audioSource != null) audioSource.Stop();
            if (fracture != null) fracture.Clear();
            if (followingCamera != null) followingCamera.ClearShake();
        }

        private void ApplyEffectFrame()
        {
            var t = Mathf.Clamp01(effectAge / EffectDuration);
            var alpha = 1f - t;
            shockwave.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, radius, Mathf.Sqrt(t));
            SetColor(shockwave, new Color(1f, 0.84f, 0.3f, alpha));
            flash.enabled = showImpactOverlay && effectAge < 0.09f;
            SetColor(flash, new Color(1f, 0.94f, 0.67f, Mathf.Max(0f, 1f - effectAge / 0.09f) * 0.65f));
            for (var i = 0; i < fragments.Length; i++)
            {
                var angle = i * Mathf.PI * 2f / fragments.Length + 0.2f;
                var distance = radius * Mathf.Lerp(0.1f, 0.8f + (i % 3) * 0.2f, t);
                var fragment = fragments[i];
                fragment.transform.localPosition = new Vector3(Mathf.Cos(angle) * distance,
                    Mathf.Sin(angle) * distance + Mathf.Sin(t * Mathf.PI) * 0.4f, 0f);
                fragment.transform.localRotation = Quaternion.Euler(0f, 0f, i * 43f + t * 210f);
                fragment.transform.localScale = Vector3.one * ((0.07f + (i % 3) * 0.025f) * (1f - t * 0.5f));
                fragment.color = i % 2 == 0 ? new Color(0.98f, 0.88f, 0.65f, alpha) : new Color(0.65f, 0.62f, 0.55f, alpha);
                fragment.enabled = t < 1f;
            }
            if (t >= 1f) shockwave.enabled = false;
        }

        private void EnsureReady()
        {
            if (material != null) return;
            material = new Material(Shader.Find("Sprites/Default")) { name = "Slam Ground Material" };
            colorBlock = new MaterialPropertyBlock();
            discMesh = MakeDisc();
            var telegraph = new GameObject("David slam attack warning");
            telegraph.transform.SetParent(transform, false);
            warning = telegraph.AddComponent<SlamAttackTelegraph>();
            shockwave = MakeRing("Slam Shockwave", 0.09f, 0);
            flash = MakeFill("Contact Flash", 0);
            fragments = new SpriteRenderer[12];
            for (var i = 0; i < fragments.Length; i++)
            {
                var part = new GameObject("Stone Fragment");
                part.transform.SetParent(transform, false);
                var sprite = part.AddComponent<SpriteRenderer>();
                sprite.sprite = debrisSprite;
                sprite.sortingOrder = 4;
                fragments[i] = sprite;
            }
            Clear();
        }

        private LineRenderer MakeRing(string name, float width, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            var ring = child.AddComponent<LineRenderer>();
            ring.sharedMaterial = material;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.widthMultiplier = width;
            ring.positionCount = 64;
            ring.sortingOrder = order;
            for (var i = 0; i < 64; i++)
            {
                var angle = i * Mathf.PI * 2f / 64f;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
            }
            return ring;
        }

        private MeshRenderer MakeFill(string name, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = discMesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static Mesh MakeDisc()
        {
            var vertices = new Vector3[65];
            var colors = new Color[65];
            for (var i = 0; i < colors.Length; i++) colors[i] = Color.white;
            var triangles = new int[64 * 3];
            for (var i = 0; i < 64; i++)
            {
                var angle = i * Mathf.PI * 2f / 64f;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % 64 + 1;
            }
            var mesh = new Mesh { name = "Slam Disc", vertices = vertices, colors = colors, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void SetColor(Renderer renderer, Color color)
        {
            colorBlock.SetColor("_Color", color);
            renderer.SetPropertyBlock(colorBlock);
        }

        private void EnsureAudio()
        {
            if (audioSource != null) return;
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            const int rate = 22050;
            var samples = new float[(int)(rate * 0.22f)];
            var noise = new System.Random(83);
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / rate;
                var decay = Mathf.Exp(-t * 24f);
                samples[i] = (Mathf.Sin(2f * Mathf.PI * (90f * t - 70f * t * t)) * 0.7f
                    + ((float)noise.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 60f) * 0.3f) * decay;
            }
            thud = AudioClip.Create("Iron Ball Thud", samples.Length, 1, rate, false);
            thud.SetData(samples, 0);
        }

        private void OnDestroy()
        {
            Release(material);
            Release(discMesh);
            Release(thud);
        }

        private static void Release(Object resource)
        {
            if (resource == null) return;
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }
    }
}
