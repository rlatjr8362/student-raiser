using System;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalPermanentProgression), typeof(KnowledgeChallengeProgression))]
    public sealed class KnowledgeDifficultyProgression : MonoBehaviour
    {
        internal const string SaveKey = "StudentRaiser.Knowledge.Difficulty";
        // Keep the old reward/save-array capacity; playable content is limited independently.
        public const int MaximumStage = NotebookPageProgress.LegacySaveCapacity;
        public const int AvailablePageCount = NotebookPageProgress.AvailablePages;
        private SurvivalWaveDirector director;
        private KnowledgeChallengeProgression challenges;
        private SurvivalRunProgression progression;
        private bool settled;
        private NotebookPageProgress pages = new NotebookPageProgress();
        public int Stage => pages.Selected;
        public int SelectedPage => Stage;
        public int ActivePage => ActiveStage;
        public int HighestStage => pages.HighestUnlocked;
        public int HighestClearedPage => pages.HighestCleared;
        public bool FirstBossSetComplete => pages.FirstSetComplete;
        public int ActiveStage { get; private set; } = 1;
        public static float HealthMultiplier(int stage) => 6f * (1f + .25f * (Mathf.Clamp(stage, 1, MaximumStage) - 1));
        public static float DamageMultiplier(int stage) => 1f + .08f * (Mathf.Clamp(stage, 1, MaximumStage) - 1);

        [Serializable]
        private sealed class SavedDifficulty
        {
            public int selected = 1;
            public int highest = 1;
            public int cleared;
        }

        private void OnEnable()
        {
            director = GetComponent<SurvivalWaveDirector>();
            challenges = GetComponent<KnowledgeChallengeProgression>();
            progression = GetComponent<SurvivalRunProgression>();
            var saved = new SavedDifficulty();
            var json = GamePreferences.GetString(SaveKey);
            if (!string.IsNullOrEmpty(json))
            {
                try { saved = JsonUtility.FromJson<SavedDifficulty>(json) ?? saved; }
                catch (ArgumentException) { Debug.LogWarning("오답노트 기록을 읽을 수 없어 1페이지로 시작합니다.", this); }
            }
            pages = new NotebookPageProgress(saved.selected, saved.highest, saved.cleared);
            ActiveStage = Stage;
            director.RunStarting += BeginRun;
            director.RunEnded += CompleteRun;
        }

        public bool TrySelectStage(int stage)
        {
            if (!isActiveAndEnabled || stage < 1 || stage > HighestStage || progression.EditingPriority
                || progression.CurrentOffer.Count > 0 || (!progression.ManagementOpen
                    && !(GetComponent<SurvivalPermanentProgression>().HasResult && !director.IsRunning))) return false;
            if (Stage == stage) return true;
            pages.Select(stage);
            Save();
            return true;
        }

        private void Save()
        {
            GamePreferences.SetString(SaveKey, JsonUtility.ToJson(new SavedDifficulty
                { selected = Stage, highest = pages.StoredHighest, cleared = pages.StoredCleared }));
            GamePreferences.Save();
        }

        private void BeginRun()
        {
            ActiveStage = Stage;
            settled = false;
            for (var index = 1; index < KnowledgeChallengeProgression.Count; index++)
            {
                var boss = director.PracticeEnemy((KnowledgeChallenge)index);
                if (boss != null) boss.SetDifficultyMultipliers(HealthMultiplier(ActiveStage), DamageMultiplier(ActiveStage));
            }
        }

        private void CompleteRun()
        {
            if (settled) return;
            settled = true;
            if (director.IsDungeon || director.Phase != SurvivalPhase.Victory || challenges.IsPractice) return;
            pages.Complete(ActiveStage);
            Save();
        }

        private void OnDisable()
        {
            if (director == null) return;
            director.RunStarting -= BeginRun;
            director.RunEnded -= CompleteRun;
            for (var index = 1; index < KnowledgeChallengeProgression.Count; index++)
            {
                var boss = director.PracticeEnemy((KnowledgeChallenge)index);
                if (boss != null) boss.SetDifficultyMultipliers(1f, 1f, true);
            }
        }
    }
}
