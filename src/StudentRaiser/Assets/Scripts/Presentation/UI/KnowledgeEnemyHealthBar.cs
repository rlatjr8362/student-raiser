using System;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(3000)]
    [RequireComponent(typeof(SurvivalMob))]
    public sealed class KnowledgeEnemyHealthBar : MonoBehaviour
    {
        private static Sprite barSprite;
        private SurvivalMob mob;
        private EnemyHealth health;
        private SpriteRenderer body, background, fill;
        private KnowledgeActorWalk walk;
        private Transform bar;

        private void Awake()
        {
            mob = GetComponent<SurvivalMob>();
            health = GetComponent<EnemyHealth>();
            body = GetComponent<SpriteRenderer>();
            if (barSprite == null)
                barSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f, 1f);
            var root = new GameObject("Monster health bar");
            bar = root.transform;
            bar.SetParent(transform, false);
            background = MakePart("Frame", new Color32(38, 46, 42, 220), 12);
            fill = MakePart("Health", new Color32(103, 213, 159, 255), 13);
            root.SetActive(false);
        }

        private SpriteRenderer MakePart(string label, Color color, int order)
        {
            var part = new GameObject(label);
            part.transform.SetParent(bar, false);
            var renderer = part.AddComponent<SpriteRenderer>();
            renderer.sprite = barSprite;
            renderer.color = color;
            renderer.sortingLayerID = body.sortingLayerID;
            renderer.sortingOrder = body.sortingOrder + order;
            return renderer;
        }

        private void LateUpdate()
        {
            var visible = KnowledgeVisualPreferences.ShowMonsterHealthBars
                && mob.IsSpawned && health.IsAlive;
            if (bar.gameObject.activeSelf != visible) bar.gameObject.SetActive(visible);
            if (!visible) return;
            if (walk == null) walk = GetComponent<KnowledgeActorWalk>();
            var renderer = walk != null && walk.IsShowing ? walk.WalkingRenderer : body;
            var bounds = renderer.bounds;
            var width = Mathf.Clamp(bounds.size.x * .65f, .4f, .72f);
            var parentScale = transform.lossyScale;
            bar.localScale = new Vector3(1f / Mathf.Max(.001f, Mathf.Abs(parentScale.x)),
                1f / Mathf.Max(.001f, Mathf.Abs(parentScale.y)), 1f);
            bar.rotation = Quaternion.identity;
            bar.position = new Vector3(bounds.center.x, bounds.max.y + .10f, transform.position.z);
            background.transform.localScale = new Vector3(width, .067f, 1f);
            // Avoid the integer MaxHealth projection for large late-game values.
            var maximum = Math.Ceiling((double)health.BaseMaxHealth * health.HealthMultiplier);
            var ratio = Mathf.Clamp01((float)(health.ExactCurrentHealth / Math.Max(1d, maximum)));
            var fillWidth = (width - .025f) * ratio;
            fill.transform.localScale = new Vector3(fillWidth, .039f, 1f);
            fill.transform.localPosition = new Vector3(-(width - .025f - fillWidth) * .5f, 0f, 0f);
            fill.color = ratio <= .25f ? new Color32(244, 125, 105, 255) : new Color32(103, 213, 159, 255);
        }

        private void OnDisable()
        {
            if (bar != null) bar.gameObject.SetActive(false);
        }
    }
}
