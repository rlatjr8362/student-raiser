using UnityEngine;

namespace StudentRaiser
{
    [CreateAssetMenu(menuName = "Student Raiser/Effects/Sharp Hit Settings")]
    public sealed class KnowledgeSharpHitSettings : ScriptableObject
    {
        public const string ResourcePath = "CombatEffects/SharpHitEffectSettings";

        [SerializeField] private GameObject prefab;
        [SerializeField, Range(.01f, 2f)] private float worldScale = .25f;
        [SerializeField, Range(1, 24)] private int maximumConcurrent = 12;
        [SerializeField] private int sortingOrderOffset = 5;

        public GameObject Prefab => prefab;
        public float WorldScale => Mathf.Clamp(worldScale, .01f, 2f);
        public int MaximumConcurrent => Mathf.Clamp(maximumConcurrent, 1, 24);
        public int SortingOrderOffset => sortingOrderOffset;
        public static KnowledgeSharpHitSettings Load() => KnowledgeEffectStyle.Load<KnowledgeSharpHitSettings>("SharpHitEffectSettings");
    }
}
