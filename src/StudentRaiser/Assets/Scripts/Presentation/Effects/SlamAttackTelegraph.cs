using UnityEngine;

namespace StudentRaiser
{
    // Keeps the existing slam timing API; uses the common, antialiased ground treatment.
    [DisallowMultipleComponent]
    public sealed class SlamAttackTelegraph : MonoBehaviour
    {
        private EnemyAttackTelegraph surface;
        public bool IsVisible => surface != null && surface.IsVisible;
        internal void Show(float radius, Material material)
        {
            if (surface == null) surface = EnemyAttackTelegraph.Create(transform, "Stone impact countdown");
            surface.Circle(transform.position, radius, EnemyAttackTheme.Stone, true);
        }
        internal void SetProgress(float progress) { if (surface != null) surface.SetProgress(progress); }
        internal void Hide() { if (surface != null) surface.Hide(); }
        private void OnDisable() => Hide();
    }
}
