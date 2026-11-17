using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser
{
    // Effects stay in world space when the boss or following camera moves.
    internal sealed class ScienceBossVisuals
    {
        public GameObject Root { get; }
        private Material material;
        public Material SharedMaterial
        {
            get
            {
                if (material == null) material = new Material(Shader.Find("Sprites/Default")) { name = "Science attack trails" };
                return material;
            }
        }

        public ScienceBossVisuals(MonoBehaviour owner, string name)
        {
            Root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(Root, owner.gameObject.scene);
        }

        public SpriteRenderer Sprite(string name, Sprite sprite, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(Root.transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        public LineRenderer Line(string name, bool circle)
        {
            var child = new GameObject(name);
            child.transform.SetParent(Root.transform, false);
            var line = child.AddComponent<LineRenderer>();
            line.sharedMaterial = SharedMaterial;
            line.useWorldSpace = true;
            line.loop = circle;
            line.widthMultiplier = .045f;
            line.sortingOrder = 1;
            line.positionCount = circle ? 64 : 2;
            return line;
        }

        public static void Circle(LineRenderer line, Vector2 center, float radius)
        {
            for (var i = 0; i < line.positionCount; i++)
            {
                var angle = i * Mathf.PI * 2f / line.positionCount;
                line.SetPosition(i, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }

        public static void Width(SpriteRenderer renderer, float width)
        { renderer.transform.localScale = Vector3.one * (width / Mathf.Max(.01f, renderer.sprite.bounds.size.x)); }

        public void Clear() { if (Root != null) Root.SetActive(false); }
        public void Show() { if (Root != null) Root.SetActive(true); }
        public void Dispose()
        {
            if (Application.isPlaying) { if (Root != null) Object.Destroy(Root); if (material != null) Object.Destroy(material); }
            else { if (Root != null) Object.DestroyImmediate(Root); if (material != null) Object.DestroyImmediate(material); }
        }
    }
}
