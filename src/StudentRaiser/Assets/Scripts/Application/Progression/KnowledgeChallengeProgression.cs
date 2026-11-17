using System;
using UnityEngine;

namespace StudentRaiser
{
    public enum KnowledgeChallenge { MainExam, David, Michelangelo, Oppenheimer, Einstein }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalPermanentProgression))]
    public sealed class KnowledgeChallengeProgression : MonoBehaviour
    {
        private const string SaveKey = "StudentRaiser.Knowledge.Challenges";
        public const int Count = 5;
        private SurvivalWaveDirector director;
        private SurvivalRunProgression progression;
        private Records records;
        private bool recorded;

        [Serializable]
        private sealed class Records
        {
            public int selected;
            public bool rewarded;
            public int[] wins = new int[Count];
            public float[] bestSeconds = new float[Count];
        }

        public KnowledgeChallenge SelectedChallenge => (KnowledgeChallenge)records.selected;
        public bool SelectedRewarded => records.rewarded;
        public KnowledgeChallenge ActiveChallenge { get; private set; }
        public bool IsPractice => ActiveChallenge != KnowledgeChallenge.MainExam;
        public bool ActiveRewarded { get; private set; }

        private void OnEnable()
        {
            director = GetComponent<SurvivalWaveDirector>();
            progression = GetComponent<SurvivalRunProgression>();
            records = new Records();
            var json = GamePreferences.GetString(SaveKey);
            if (!string.IsNullOrEmpty(json))
            {
                try { records = JsonUtility.FromJson<Records>(json) ?? new Records(); }
                catch (ArgumentException) { Debug.LogWarning("시험 기록을 읽을 수 없어 기본 기록을 사용합니다.", this); }
            }
            if (records.wins == null || records.wins.Length != Count) records.wins = new int[Count];
            if (records.bestSeconds == null || records.bestSeconds.Length != Count) records.bestSeconds = new float[Count];
            records.selected = Mathf.Clamp(records.selected, 0, Count - 1);
            for (var i = 0; i < Count; i++)
            {
                records.wins[i] = Math.Max(0, records.wins[i]);
                if (float.IsNaN(records.bestSeconds[i]) || float.IsInfinity(records.bestSeconds[i]) || records.bestSeconds[i] < 0)
                    records.bestSeconds[i] = 0;
            }
            director.RunEnded += RecordResult;
        }

        private void OnDisable() { if (director != null) director.RunEnded -= RecordResult; }
        private static bool Valid(KnowledgeChallenge id) => (int)id >= 0 && (int)id < Count;
        public int Wins(KnowledgeChallenge id) => Valid(id) ? records.wins[(int)id] : 0;
        public float BestSeconds(KnowledgeChallenge id)
        {
            var seconds = Valid(id) ? records.bestSeconds[(int)id] : 0;
            return id == KnowledgeChallenge.MainExam && director.UsesTimedExam && seconds < SurvivalWaveRules.ExamDuration
                ? 0 : seconds;
        }

        public bool TrySelect(KnowledgeChallenge id, bool rewarded = false)
        {
            if (!isActiveAndEnabled || !Valid(id) || (!progression.ManagementOpen && director.IsRunning)
                || progression.CurrentOffer.Count > 0 || progression.EditingPriority) return false;
            if (rewarded && !GetComponent<SurvivalPermanentProgression>().CanEarnDaily(id)) return false;
            records.selected = (int)id;
            records.rewarded = rewarded;
            Save();
            return true;
        }

        public bool TryStartSelected(bool abandonCurrent = false)
        {
            if (!isActiveAndEnabled || progression.CurrentOffer.Count > 0 || progression.EditingPriority) return false;
            if (director.IsRunning && (!progression.ManagementOpen || !abandonCurrent)) return false;
            if (!director.IsRunning && !GetComponent<SurvivalPermanentProgression>().HasResult) return false;
            // Restart has no RunEnded event: voluntarily leaving never grants a finish reward.
            director.RestartRun();
            return true;
        }

        internal void BeginRunSelection()
        {
            ActiveChallenge = SelectedChallenge;
            ActiveRewarded = SelectedRewarded && GetComponent<SurvivalPermanentProgression>().CanEarnDaily(ActiveChallenge);
            recorded = false;
        }

        private void RecordResult()
        {
            if (recorded) return;
            recorded = true;
            if (director.IsDungeon || director.Phase != SurvivalPhase.Victory) return;
            var index = (int)ActiveChallenge;
            records.wins[index] = (int)Math.Min(int.MaxValue, (long)records.wins[index] + 1);
            var elapsed = Mathf.Max(.01f, (float)director.Elapsed);
            var best = BestSeconds(ActiveChallenge);
            if (best <= 0 || elapsed < best) records.bestSeconds[index] = elapsed;
            Save();
        }

        private void Save()
        {
            GamePreferences.SetString(SaveKey, JsonUtility.ToJson(records));
            GamePreferences.Save();
        }

        public Sprite Artwork(KnowledgeChallenge id)
        {
            var enemy = director.PracticeEnemy(id);
            return enemy != null ? enemy.GetComponent<SpriteRenderer>().sprite : null;
        }

        public static string Title(KnowledgeChallenge id) => id switch
        {
            KnowledgeChallenge.David => "다비드 · 철구 회피",
            KnowledgeChallenge.Michelangelo => "미켈란젤로 · 석재 분출",
            KnowledgeChallenge.Oppenheimer => "오펜하이머 · 임계 연쇄",
            KnowledgeChallenge.Einstein => "아인슈타인 · 시간차 탄환",
            _ => "역대 수석의 오답노트"
        };
        public static string Description(KnowledgeChallenge id) => id switch
        {
            KnowledgeChallenge.MainExam => "20분 동안 버티고 최종 보스 아인슈타인을 쓰러뜨리세요.",
            KnowledgeChallenge.David => "잡몹 없이 다비드 한 명과 싸우는 보스 연습이에요.",
            KnowledgeChallenge.Michelangelo => "잡몹 없이 미켈란젤로의 연속 공격을 연습해요.",
            KnowledgeChallenge.Oppenheimer => "잡몹 없이 오펜하이머의 위험 구역을 피하는 연습이에요.",
            _ => "잡몹 없이 아인슈타인의 시간차 공격을 연습해요."
        };
        public static string Advice(KnowledgeChallenge id) => id switch
        {
            KnowledgeChallenge.David => "철구의 착지 예고 밖으로 이동하고, 공격 뒤 빈틈을 노리세요.",
            KnowledgeChallenge.Michelangelo => "바닥의 분출 예고를 따라가지 말고, 연속 공격의 빈 공간을 찾으세요.",
            KnowledgeChallenge.Oppenheimer => "서로 이어지는 위험 구역을 살피고 안전한 쪽으로 빠져나오세요.",
            KnowledgeChallenge.Einstein => "시간차로 들어오는 공격을 끝까지 보고 회피하세요.",
            _ => "5·10·15분에 중간 보스가 나타나요. 예고가 겹치면 수동으로 피할 방향을 고르세요."
        };
        public static string RewardText(KnowledgeChallenge id) => id == KnowledgeChallenge.MainExam
            ? "완료 20 + 처치당 2 + 승리 40 용돈"
            : "연습 모드 · 용돈 보상 없음 · 승리 기록 저장";
    }
}
