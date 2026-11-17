using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser
{
    internal static class SchoolStageInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        private static void Install(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "SurvivalKnowledgeTest") return;
            foreach (var root in scene.GetRootGameObjects())
            {
                var director = root.GetComponentInChildren<SurvivalWaveDirector>(true);
                if (director == null || director.GetComponent<SchoolStageMap>() != null) continue;
                director.gameObject.AddComponent<SchoolStageMap>();
                director.gameObject.AddComponent<SchoolStageMapView>();
                director.gameObject.AddComponent<SchoolStageMapHud>();
                break;
            }
        }
    }
}
