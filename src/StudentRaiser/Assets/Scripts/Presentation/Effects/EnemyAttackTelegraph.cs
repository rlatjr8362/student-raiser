using UnityEngine;

namespace StudentRaiser
{
    public enum EnemyAttackTheme { Charge, Spell, Stone, Critical, Time, Rewind }

    /// <summary>One reusable ground surface. Dimensions come from the attack's damage geometry.</summary>
    [DisallowMultipleComponent]
    public sealed class EnemyAttackTelegraph : MonoBehaviour
    {
        private Mesh mesh;
        private MeshRenderer surface;
        private MaterialPropertyBlock properties;
        private float radius, length, emphasis;
        private EnemyAttackTheme theme;
        private static readonly int Shape = Shader.PropertyToID("_Shape");
        private static readonly int Extent = Shader.PropertyToID("_Extent");
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int State = Shader.PropertyToID("_State");
        public bool IsVisible => surface != null && surface.enabled && gameObject.activeInHierarchy;
        public float Radius => radius;
        public float Length => length;

        public static EnemyAttackTelegraph Create(Transform parent, string label)
        {
            var child = new GameObject(label);
            child.transform.SetParent(parent, false);
            return child.AddComponent<EnemyAttackTelegraph>();
        }

        public void Circle(Vector2 center, float damageRadius, EnemyAttackTheme style, bool boss = false)
            => Configure(center, center, damageRadius, style, boss);

        public void Lane(Vector2 start, Vector2 end, float damageRadius, EnemyAttackTheme style, bool boss = false)
            => Configure(start, end, damageRadius, style, boss);

        private void Configure(Vector2 start, Vector2 end, float damageRadius, EnemyAttackTheme style, bool boss)
        {
            EnsureReady();
            radius = Mathf.Max(.05f, damageRadius);
            length = Vector2.Distance(start, end);
            theme = style;
            emphasis = boss ? 1f : .35f;
            var direction = end - start;
            transform.position = (start + end) * .5f;
            transform.rotation = length > .001f
                ? Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg) : Quaternion.identity;
            // Parents are world-space effect roots, never scaled actor transforms.
            var margin = .22f;
            var width = length + (radius + margin) * 2f;
            var height = (radius + margin) * 2f;
            transform.localScale = new Vector3(width, height, 1f);
            properties.SetVector(Shape, new Vector4(radius, length * .5f, emphasis, (float)theme));
            properties.SetVector(Extent, new Vector4(width, height, 0f, 0f));
            properties.SetColor(Tint, ThemeColor(style));
            SetProgress(0f);
        }

        public void SetProgress(float progress, float opacity = 1f)
            => SetFrame(Mathf.Clamp01(progress), 0f, opacity);

        /// <summary>Visual impact only. The caller owns damage, timing and cancellation.</summary>
        public void SetImpact(float normalizedAge)
        {
            var t = Mathf.Clamp01(normalizedAge);
            if (t >= 1f) { Hide(); return; }
            SetFrame(t, 1f, 1f);
        }

        public void SetTravel(float progress) => SetFrame(Mathf.Clamp01(progress), 2f, .7f);

        private void SetFrame(float progress, float phase, float opacity)
        {
            if (surface == null) return;
            properties.SetVector(State, new Vector4(progress, phase, Mathf.Clamp01(opacity), 0f));
            surface.SetPropertyBlock(properties);
            surface.enabled = opacity > 0f;
        }

        public void Hide() { if (surface != null) surface.enabled = false; }

        public static Color ThemeColor(EnemyAttackTheme style)
        {
            switch (style)
            {
                case EnemyAttackTheme.Spell: return new Color(.92f, .38f, .62f);
                case EnemyAttackTheme.Stone: return new Color(1f, .65f, .24f);
                case EnemyAttackTheme.Critical: return new Color(1f, .36f, .14f);
                case EnemyAttackTheme.Time: return new Color(.24f, .87f, .87f);
                case EnemyAttackTheme.Rewind: return new Color(.73f, .43f, 1f);
                default: return new Color(1f, .49f, .19f);
            }
        }

        private void EnsureReady()
        {
            if (surface != null) return;
            mesh = new Mesh { name = "Enemy telegraph quad" };
            mesh.vertices = new[] { new Vector3(-.5f, -.5f, 0f), new Vector3(.5f, -.5f, 0f),
                new Vector3(.5f, .5f, 0f), new Vector3(-.5f, .5f, 0f) };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            surface = gameObject.AddComponent<MeshRenderer>();
            surface.sharedMaterial = Resources.Load<Material>("CombatEffects/EnemyTelegraph");
            surface.sortingOrder = -2;
            surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            surface.receiveShadows = false;
            surface.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            surface.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            properties = new MaterialPropertyBlock();
            surface.enabled = false;
        }

        private void OnDisable() => Hide();
        private void OnDestroy()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        }
    }
}
