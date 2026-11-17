using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser
{
    public sealed class PencilProjectile : MonoBehaviour
    {
        private const float HitRadius = 0.08f;
        private EnemyHealth target;
        private Vector3 velocity;
        private double damage;
        private float lifetime;
        private uint targetLifeVersion;
        private Action<Vector3> onHit;
        private Action<EnemyHealth,Vector3> detailedHit;
        private SurvivalWaveDirector damageDirector;

        public bool IsFinished { get; private set; }

        public static PencilProjectile Spawn(SpriteRenderer pencil, EnemyHealth enemy, int damage, float speed, float lifetime,
            Sprite artwork = null)
            => Spawn(pencil, enemy, (double)damage, speed, lifetime, artwork);

        internal static PencilProjectile Spawn(SpriteRenderer pencil, EnemyHealth enemy, double damage, float speed, float lifetime,
            Sprite artwork = null, Vector3? launchPosition = null, float artworkScale = .8f, Action<Vector3> onHit = null,
            Action<EnemyHealth,Vector3> detailedHit = null, SurvivalWaveDirector damageDirector = null)
        {
            var shot = new GameObject("Pencil Shot");
            SceneManager.MoveGameObjectToScene(shot, enemy.gameObject.scene);
            shot.transform.position = launchPosition ?? pencil.transform.position;
            var direction = (enemy.AimPoint - shot.transform.position).normalized;
            shot.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg
                - (artwork != null ? 45f : 90f));
            shot.transform.localScale = artwork != null ? Vector3.one * Mathf.Max(.01f, artworkScale) : new Vector3(0.12f, 0.45f, 1f);

            var body = shot.AddComponent<SpriteRenderer>();
            body.sprite = artwork != null ? artwork : pencil.sprite;
            body.color = artwork != null ? Color.white : pencil.color;
            body.sortingOrder = pencil.sortingOrder + 1;

            if (artwork == null)
            {
                var tip = new GameObject("Graphite Tip");
                tip.transform.SetParent(shot.transform, false);
                tip.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                tip.transform.localScale = new Vector3(1f, 0.2f, 1f);
                var tipBody = tip.AddComponent<SpriteRenderer>();
                tipBody.sprite = pencil.sprite;
                tipBody.color = new Color(0.2f, 0.2f, 0.18f);
                tipBody.sortingOrder = body.sortingOrder;
            }

            var projectile = shot.AddComponent<PencilProjectile>();
            projectile.target = enemy;
            projectile.targetLifeVersion = enemy.LifeVersion;
            projectile.damage = Math.Max(1d, damage);
            projectile.velocity = direction * Mathf.Max(0.1f, speed);
            projectile.lifetime = Mathf.Max(0.1f, lifetime);
            projectile.onHit = onHit;
            projectile.detailedHit = detailedHit;
            projectile.damageDirector = damageDirector;
            return projectile;
        }

        private void Update()
        {
            if (Time.deltaTime > 0f) Advance(Time.deltaTime);
        }

        public void Advance(float deltaTime)
        {
            if (IsFinished) return;
            if (target == null || !target.isActiveAndEnabled || !target.IsAlive || target.LifeVersion != targetLifeVersion)
            {
                Despawn();
                return;
            }

            var elapsed = Mathf.Min(Mathf.Max(0f, deltaTime), lifetime);
            var from = transform.position;
            var to = from + velocity * elapsed;
            // Test the full travelled segment so a slow frame cannot skip through the statue.
            if (TryGetHitPoint(target.HitBounds, from, to, HitRadius, out var point))
            {
                var appliedDamage = target.ApplyDamage(damage, damageDirector, RunUpgrade.Power);
                Despawn();
                if (appliedDamage > 0d) { onHit?.Invoke(point); detailedHit?.Invoke(target,point); }
                return;
            }

            transform.position = to;
            lifetime -= elapsed;
            if (lifetime <= 0f) Despawn();
        }

        public static bool HitsTarget(Bounds bounds, Vector3 from, Vector3 to, float radius)
            => TryGetHitPoint(bounds, from, to, radius, out _);

        private static bool TryGetHitPoint(Bounds bounds, Vector3 from, Vector3 to, float radius, out Vector3 point)
        {
            var expanded = bounds;
            expanded.Expand(Mathf.Max(0f, radius) * 2f);
            if (expanded.Contains(from))
            {
                point = bounds.ClosestPoint(from);
                return true;
            }
            var step = to - from;
            var distance = step.magnitude;
            if (distance > 0f && expanded.IntersectRay(new Ray(from, step / distance), out var hitDistance)
                && hitDistance <= distance)
            {
                point = bounds.ClosestPoint(from + step * (hitDistance / distance));
                return true;
            }
            point = default;
            return false;
        }

        public void Despawn()
        {
            if (IsFinished) return;
            IsFinished = true;
            gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }
    }
}
