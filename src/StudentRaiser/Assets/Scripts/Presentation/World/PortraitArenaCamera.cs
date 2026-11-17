using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class PortraitArenaCamera : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer arena;
        [SerializeField, Min(0f)] private float margin = 0.8f;
        private Camera arenaCamera;

        private void LateUpdate()
        {
            FitToArena();
        }

        public void FitToArena()
        {
            if (arena == null) return;
            if (arenaCamera == null) arenaCamera = GetComponent<Camera>();
            var floor = arena.bounds;
            var position = transform.position;
            position.x = floor.center.x;
            position.y = floor.center.y;
            transform.position = position;
            arenaCamera.orthographic = true;
            arenaCamera.orthographicSize = Mathf.Max(
                floor.extents.y + margin,
                (floor.extents.x + margin) / Mathf.Max(0.01f, arenaCamera.aspect));
        }
    }
}
