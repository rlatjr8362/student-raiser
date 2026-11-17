using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PlayerMovement : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer arena;
        [SerializeField] private bool confineToArena = true;
        [SerializeField, Min(0.1f)] private float moveSpeed = 4f;
        [SerializeField, Min(0f)] private float edgePadding = 0.25f;

        private SpriteRenderer body;
        private Vector2 moveInput;
        internal float RunSpeedBonus { get; set; }
        internal int PermanentSpeedTicks { get; set; }

        public SpriteRenderer Arena => arena;
        public float BaseMoveSpeed => moveSpeed;
        public float MoveSpeed => (float)StudentMovementRules.Speed(moveSpeed, PermanentSpeedTicks, RunSpeedBonus);

        private void Start()
        {
            if (confineToArena && arena == null)
            {
                Debug.LogError("StudentRaiser: 이동할 전투장 참조가 없습니다.", this);
                enabled = false;
                return;
            }

            Move(Vector2.zero, 0f);
        }

        private void Update()
        {
            Move(moveInput, Time.deltaTime);
        }

        // Keyboard, touch, and AUTO share the same movement rules.
        public void SetMoveInput(Vector2 direction)
        {
            moveInput = Vector2.ClampMagnitude(direction, 1f);
        }

        public void Move(Vector2 direction, float deltaTime)
        {
            transform.position = PredictPosition(direction, deltaTime);
        }

        internal Vector3 PredictPosition(Vector2 direction, float deltaTime)
        {
            var position = transform.position;
            var step = Vector2.ClampMagnitude(direction, 1f) * (MoveSpeed * Mathf.Max(0f, deltaTime));
            if (!confineToArena) return SchoolStageMap.ResolveMovement(this, position,
                position + new Vector3(step.x, step.y, 0f), .32f);

            if (arena == null) return position;
            if (body == null) body = GetComponent<SpriteRenderer>();
            var bodyBounds = body.bounds;
            var centerOffset = bodyBounds.center - position;
            var floor = arena.bounds;

            var minX = floor.min.x + bodyBounds.extents.x + edgePadding - centerOffset.x;
            var maxX = floor.max.x - bodyBounds.extents.x - edgePadding - centerOffset.x;
            var minY = floor.min.y + bodyBounds.extents.y + edgePadding - centerOffset.y;
            var maxY = floor.max.y - bodyBounds.extents.y - edgePadding - centerOffset.y;

            position.x = ClampToRange(position.x + step.x, minX, maxX);
            position.y = ClampToRange(position.y + step.y, minY, maxY);
            return position;
        }

        private static float ClampToRange(float value, float min, float max)
        {
            return min <= max ? Mathf.Clamp(value, min, max) : (min + max) * 0.5f;
        }
    }
}
