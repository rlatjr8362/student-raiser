using UnityEngine;

namespace StudentRaiser
{
    // The initial entry point. Gameplay systems are added in the first development task.
    public sealed class GameBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            Debug.Log("StudentRaiser: development scene is ready. Open docs/FIRST_TASK.md in Orca.", this);
        }
    }
}