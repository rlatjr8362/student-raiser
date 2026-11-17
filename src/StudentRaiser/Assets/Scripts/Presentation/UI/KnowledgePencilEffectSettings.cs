using UnityEngine;

namespace StudentRaiser
{
    public sealed class KnowledgePencilEffectSettings : ScriptableObject
    {
        [SerializeField] private GameObject launchPrefab;
        [SerializeField, Min(.01f)] private float launchScale = .07f;
        [SerializeField] private GameObject hitPrefab;
        [SerializeField, Min(.01f)] private float hitScale = .28f;

        internal GameObject LaunchPrefab => launchPrefab;
        internal float LaunchScale => Mathf.Max(.01f, launchScale);
        internal GameObject HitPrefab => hitPrefab;
        internal float HitScale => Mathf.Max(.01f, hitScale);

        internal static KnowledgePencilEffectSettings Load()
            => KnowledgeEffectStyle.Load<KnowledgePencilEffectSettings>("PencilEffectSettings");
    }
}
