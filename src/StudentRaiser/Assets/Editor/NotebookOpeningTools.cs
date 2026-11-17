using UnityEditor;
using UnityEngine;

namespace StudentRaiser
{
    public static class NotebookOpeningTools
    {
        [MenuItem("Student Raiser/Opening/Show On Next Game Start")]
        public static void ResetSeen()
        {
            NotebookOpening.ShowOnNextStart();
            Debug.Log("다음 SurvivalKnowledgeTest 시작에 오프닝이 재생됩니다. 게임 진행 저장은 유지됩니다.");
        }

        [MenuItem("Student Raiser/Opening/Replay 13 Second Opening")]
        private static void Replay()
        {
            if (!EditorApplication.isPlaying) { Debug.Log("SurvivalKnowledgeTest를 Play한 뒤 이 메뉴를 실행하세요."); return; }
            NotebookOpening.Play();
        }

        [MenuItem("Student Raiser/Opening/Replay 13 Second Opening", true)]
        private static bool CanReplay() => EditorApplication.isPlaying && !NotebookOpening.IsPlaying;
    }
}
