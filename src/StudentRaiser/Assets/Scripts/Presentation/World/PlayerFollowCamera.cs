using UnityEngine;

namespace StudentRaiser
{
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class PlayerFollowCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 offset = new Vector2(0f, 1.5f);
        [SerializeField, Min(0.1f)] private float halfHeight = 8.2f;
        [SerializeField, Min(0.1f)] private float minimumHalfWidth = 4.6f;

        private Camera followingCamera;
        private float shakeRemaining;
        private float shakeDuration;
        private float shakeStrength;

        private void LateUpdate()
        {
            shakeRemaining = Mathf.Max(0f, shakeRemaining - Time.unscaledDeltaTime);
            RefreshView();
        }

        public void Shake(float strength, float duration)
        {
            shakeStrength = Mathf.Max(0f, strength);
            shakeDuration = Mathf.Max(0.01f, duration);
            shakeRemaining = shakeDuration;
        }

        public void ClearShake()
        {
            shakeRemaining = 0f;
        }

        public void Follow(Transform newTarget)
        {
            target = newTarget;
        }

        public void RefreshView()
        {
            if (target == null) return;
            if (followingCamera == null) followingCamera = GetComponent<Camera>();
            var elapsed = shakeDuration - shakeRemaining;
            var strength = shakeRemaining > 0f ? shakeStrength * shakeRemaining / shakeDuration : 0f;
            var framing = ResponsiveScreenLayout.Current.CameraHeightFactor;
            transform.position = new Vector3(target.position.x + offset.x + Mathf.Sin(elapsed * 137f) * strength,
                target.position.y + offset.y * framing + Mathf.Sin(elapsed * 173f) * strength * 0.7f, transform.position.z);
            followingCamera.orthographic = true;
            followingCamera.orthographicSize = Mathf.Max(halfHeight * framing,
                minimumHalfWidth / Mathf.Max(0.01f, followingCamera.aspect));
        }
    }
}
