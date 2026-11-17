using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser
{
    public sealed partial class GameAccountService
    {
        private IEnumerator RestoreCloud()
        {
            var scene = SceneManager.GetActiveScene();
            var scenePath = scene.path;
            if (string.IsNullOrEmpty(scenePath) || !Application.CanStreamedLevelBeLoaded(scenePath))
            { Message = "게임 장면을 준비하지 못했어요. 잠시 후 다시 연결해 주세요."; yield break; }
            if (!SaveArchiveStore.Restore(remote.archive, out var error))
            { Message = error; yield break; }

            ApplyingSave = true;
            linked = NeedsChoice = dirty = false;
            Message = "계정 기록을 적용하고 있어요.";
            SaveArchiveStore.SetMetadata("Owner", session.accountId);
            SaveArchiveStore.SetMetadata("Revision", remote.revision.ToString());
            SaveArchiveStore.SetMetadata("Dirty", "0");
            Time.timeScale = 0f;
            AudioListener.pause = true;

            // Keep the account session alive, but destroy every gameplay object holding the
            // old wallet. Writes stay blocked until teardown completes, including OnDisable.
            var transition = SceneManager.CreateScene("Applying account save");
            SceneManager.SetActiveScene(transition);
            yield return SceneManager.UnloadSceneAsync(scene);
            AccountSavePanel.FinishSceneRestore();
            GameFrameRate.ResetCache();
            JoystickPreferences.ResetCache();
            GameMusicPreferences.ResetCache();
            CombatAudioPreferences.ResetCache();
            KnowledgeVisualPreferences.ResetCache();
            KnowledgeEffectStyle.ResetCache();
            GameTitleScreen.PrepareAfterRestore();
            lastLocalArchive = SaveArchiveStore.Capture();
            SaveArchiveStore.CompleteRuntimeRestore();
            GameFrameRate.Apply();
            GameMusic.RefreshVolume();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            yield return SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
            // The title screen now owns the pause. Its normal start button remains available.
            linked = true;
            revision = remote.revision;
            nextUpload = Time.realtimeSinceStartup + 5;
            ApplyingSave = false;
            Message = "계정 기록을 불러왔어요. 바로 이어서 플레이할 수 있어요.";
        }
    }
}
