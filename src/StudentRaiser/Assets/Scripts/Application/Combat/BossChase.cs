using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth))]
    public sealed class BossChase : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField, Min(0f)] private float moveSpeed = 3f;
        [SerializeField, Min(0f)] private float stoppingDistance = 1.65f;
        [SerializeField, Min(0.1f)] private float catchUpDistance = 6f;
        [SerializeField, Min(0f)] private float catchUpSpeed = 4.6f;
        [SerializeField] private Vector2 restartOffset = new Vector2(0f, 4.1f);
        [SerializeField] private Vector2 targetOffset;
        [SerializeField] private bool updateFacing = true;

        private EnemyHealth health;
        private SpriteRenderer body;
        private bool pursuitPaused;

        public Transform Target => target;
        public float StoppingDistance => stoppingDistance;
        public Vector3 PursuitPoint => target == null ? transform.position
            : new Vector3(target.position.x + targetOffset.x, target.position.y + targetOffset.y, transform.position.z);

        public void PausePursuit(bool paused)
        {
            pursuitPaused = paused;
        }

        public void SetTargetOffset(Vector2 offset)
        {
            targetOffset = offset;
        }

        private void Update()
        {
            Advance(Time.deltaTime);
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }

        public void Advance(float deltaTime)
        {
            if (target == null || pursuitPaused) return;
            if (health == null) health = GetComponent<EnemyHealth>();
            if (!health.IsAlive) return;

            var position = transform.position;
            var destination = PursuitPoint;
            var distance = Vector3.Distance(position, destination);
            var remaining = Mathf.Max(0f, distance - Mathf.Max(0f, stoppingDistance));
            var threshold = Mathf.Max(0.1f, catchUpDistance);
            var catchUp = Mathf.InverseLerp(threshold, threshold * 1.65f, distance);
            var speed = Mathf.Lerp(Mathf.Max(0f, moveSpeed), Mathf.Max(moveSpeed, catchUpSpeed), catchUp);
            transform.position = SchoolStageMap.Chase(this, position, destination,
                Mathf.Min(remaining, speed * health.RunMoveFactor * Mathf.Max(0f, deltaTime)), .55f);

            if (body == null) body = GetComponent<SpriteRenderer>();
            var horizontal = destination.x - position.x;
            if (updateFacing && body != null && Mathf.Abs(horizontal) > 0.1f) body.flipX = horizontal < 0f;
        }

        public void RestartPursuit()
        {
            if (target == null) return;
            pursuitPaused = false;
            transform.position = new Vector3(target.position.x + restartOffset.x,
                target.position.y + restartOffset.y, transform.position.z);
        }
    }
}
