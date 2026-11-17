using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    public sealed class MarbleEruptionEffect : MonoBehaviour
    {
        [SerializeField] private Sprite crackSprite;
        [SerializeField] private Sprite spikeSprite;
        [SerializeField] private Sprite shatterSprite;
        [SerializeField] private Sprite maskSprite;
        [SerializeField, Min(0.5f)] private float pillarHeight = 3.4f;
        [SerializeField] private bool showRangeOverlay = true;
                private readonly SpikeView[] views = new SpikeView[MarbleEruptionPattern.MaximumTargets];
        public bool HasAssets => crackSprite != null && spikeSprite != null && shatterSprite != null && maskSprite != null;
        public int VisibleCount { get; private set; }

        private sealed class SpikeView
        {
            public GameObject Root;
            public SpriteRenderer Crack, Spike, Shatter;
            public SpriteMask Mask;
            public EnemyAttackTelegraph Warning;
        }

        public void Show(MarbleEruptionPattern pattern, float radius)
        {
            Clear();
            if (!HasAssets) return;
            for (var i = 0; i < pattern.Count; i++)
            {
                var view = views[i] ?? (views[i] = CreateView(i));
                var target = pattern.Target(i);
                view.Root.transform.position = new Vector3(target.X, target.Y, 0f);
                view.Root.SetActive(true);
                view.Warning.Circle(view.Root.transform.position, radius, EnemyAttackTheme.Stone, true);
                SetWidth(view.Crack, radius * 2.4f);
                SetWidth(view.Shatter, radius * 3.5f);
                var height = Mathf.Max(0.5f, pillarHeight);
                view.Spike.transform.localScale = Vector3.one * (height / spikeSprite.bounds.size.y);
                var maskSize = maskSprite.bounds.size;
                view.Mask.transform.localPosition = Vector3.up * ((height + 0.1f) * 0.5f);
                view.Mask.transform.localScale = new Vector3((radius * 2f + 0.5f) / maskSize.x,
                    (height + 0.1f) / maskSize.y, 1f);
            }
            VisibleCount = pattern.Count;
        }

        public void Render(MarbleEruptionTimeline timeline, float radius)
        {
            for (var i = 0; i < VisibleCount; i++)
            {
                var view = views[i];
                var phase = timeline.Phase(i);
                var age = timeline.Age(i);
                if (showRangeOverlay && phase == MarbleSpikePhase.Warning)
                    view.Warning.SetProgress(timeline.Elapsed / (timeline.Warning + i * timeline.Interval));
                else if (showRangeOverlay && age >= 0f && age < .42f) view.Warning.SetImpact(age / .42f);
                else view.Warning.Hide();
                view.Crack.enabled = phase != MarbleSpikePhase.Finished;
                view.Spike.enabled = phase == MarbleSpikePhase.Rising || phase == MarbleSpikePhase.Holding;
                view.Mask.enabled = view.Spike.enabled;
                view.Shatter.enabled = phase == MarbleSpikePhase.Shattering;
                var pulse = .82f + .16f * Mathf.Clamp01(timeline.Elapsed / (timeline.Warning + i * timeline.Interval));
                view.Crack.color = phase == MarbleSpikePhase.Warning
                    ? new Color(1f, 0.8f, 0.7f, pulse) : Color.white;
                if (view.Spike.enabled)
                {
                    var progress = Mathf.Clamp01(age / timeline.Rise);
                    var eased = 1f - Mathf.Pow(1f - progress, 3f);
                    // Translate the one rigid sprite upward. The mask hides everything below the floor.
                    view.Spike.transform.localPosition = Vector3.down * (pillarHeight * (1f - eased));
                }
                if (view.Shatter.enabled)
                {
                    var progress = Mathf.Clamp01((age - timeline.Rise - timeline.Hold) / timeline.Shatter);
                    view.Shatter.color = new Color(1f, 1f, 1f, 1f - progress);
                    view.Shatter.transform.localPosition = Vector3.up * (progress * 0.25f);
                    SetWidth(view.Shatter, radius * Mathf.Lerp(2.8f, 3.8f, progress));
                    view.Crack.color = new Color(1f, 1f, 1f, 1f - progress);
                }
            }
        }

        public void Clear()
        {
            foreach (var view in views) if (view != null) view.Root.SetActive(false);
            VisibleCount = 0;
        }

        private SpikeView CreateView(int index)
        {
            var view = new SpikeView { Root = new GameObject("Marble Spike " + (index + 1)) };
            view.Root.transform.SetParent(transform, false);
            var order = 20 + index * 3;
            view.Crack = MakeSprite(view.Root.transform, "Fixed Ground Crack", crackSprite, 0);
            view.Spike = MakeSprite(view.Root.transform, "Rising Marble", spikeSprite, order);
            view.Spike.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            view.Shatter = MakeSprite(view.Root.transform, "Marble Shards and Dust", shatterSprite, order + 1);
            var maskObject = new GameObject("Ground Clipping Mask");
            maskObject.transform.SetParent(view.Root.transform, false);
            view.Mask = maskObject.AddComponent<SpriteMask>();
            view.Mask.sprite = maskSprite;
            view.Mask.isCustomRangeActive = true;
            view.Mask.frontSortingOrder = order + 1;
            view.Mask.backSortingOrder = order - 1;
            view.Warning = EnemyAttackTelegraph.Create(view.Root.transform, "Marble fracture countdown");
            return view;
        }

        private static SpriteRenderer MakeSprite(Transform parent, string name, Sprite sprite, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static void SetWidth(SpriteRenderer renderer, float width)
        {
            renderer.transform.localScale = Vector3.one * (width / renderer.sprite.bounds.size.x);
        }

        private void OnDisable() { Clear(); }
    }
}
