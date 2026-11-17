using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class SurvivalRunProgression
    {
        internal void DropExplorationKnowledge(Vector2 position)
        {
            // Use ordinary world pickups so the existing XP bar, sound and upgrade flow remain authoritative.
            for (var i = 0; i < 6; i++)
            {
                var angle = i * Mathf.PI / 3f;
                DropFragment(position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * .42f, 1);
            }
        }
    }
}
