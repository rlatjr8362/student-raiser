using UnityEngine;

namespace StudentRaiser
{
    // Keep the existing browser SendMessage bridge pointed at the shared title/start flow.
    public sealed class WebTrialEntry : MonoBehaviour
    {
        public static bool WaitingForStart => GameTitleScreen.WaitingForStart;

#if UNITY_WEBGL && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => new GameObject("WebTrialEntry").AddComponent<WebTrialEntry>();

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }

        public void Begin()
        {
            GameTitleScreen.BeginGame();
            Destroy(gameObject);
        }
#endif
    }
}
