using UnityEngine;

namespace StudentRaiser
{
    public enum StudyBuild { Precision, Highlighter, Eraser }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalPermanentProgression))]
    public sealed class KnowledgeCombatBuild : MonoBehaviour
    {
        internal const string SaveKey = "StudentRaiser.Knowledge.CombatBuild";
        public const int Count = 3;
        private SurvivalWaveDirector director;
        private SurvivalRunProgression progression;
        public StudyBuild SelectedBuild { get; private set; }
        public StudyBuild ActiveBuild { get; private set; }
        public float DesiredCombatRange => ActiveBuild == StudyBuild.Eraser ? 2.4f
            : ActiveBuild == StudyBuild.Highlighter ? 4.2f : 5f;
        internal float PencilDamageMultiplier => PencilMultiplier(ActiveBuild);
        internal static float PencilMultiplier(StudyBuild build) => build == StudyBuild.Precision ? 1.1f : .7f;
        internal static RunUpgrade StartingSkill(StudyBuild build) => build switch
        {
            StudyBuild.Highlighter => RunUpgrade.Highlighter,
            StudyBuild.Eraser => RunUpgrade.Eraser,
            _ => RunUpgrade.Sharp
        };

        private void OnEnable()
        {
            director = GetComponent<SurvivalWaveDirector>();
            progression = GetComponent<SurvivalRunProgression>();
            SelectedBuild = (StudyBuild)Mathf.Clamp(GamePreferences.GetInt(SaveKey), 0, Count - 1);
            director.RunStarting += BeginRun;
        }
        private void OnDisable() { if (director != null) director.RunStarting -= BeginRun; }
        private void BeginRun() { ActiveBuild = SelectedBuild; }
        public bool TrySelect(StudyBuild build)
        {
            if (!isActiveAndEnabled || (int)build < 0 || (int)build >= Count
                || progression.EditingPriority || progression.CurrentOffer.Count > 0
                || (!progression.ManagementOpen && !(GetComponent<SurvivalPermanentProgression>().HasResult && !director.IsRunning)))
                return false;
            SelectedBuild = build;
            GamePreferences.SetInt(SaveKey, (int)build);
            GamePreferences.Save();
            return true;
        }

        public static string Title(StudyBuild build) => build == StudyBuild.Highlighter ? "형광펜 · 표식 연쇄"
            : build == StudyBuild.Eraser ? "지우개 · 밀쳐내기" : "연필·샤프 · 집중 관통";
        public static string Description(StudyBuild build) => build == StudyBuild.Highlighter ? "두 번 맞힌 표식이 터져 주변 적에게 전파"
            : build == StudyBuild.Eraser ? "일정 간격의 근접 파동으로 주변 잡몹을 밀쳐냄" : "긴 직선 관통과 보스 집중 공격";
        public static string Advice(StudyBuild build) => build == StudyBuild.Highlighter ? "형광펜으로 표시한 뒤 두 번 공격하세요. 혼자 남은 보스에게도 폭발 피해를 줍니다."
            : build == StudyBuild.Eraser ? "반복되는 파동에 적이 닿도록 이동하세요. 파동은 주변 적에게 피해를 주고 살아남은 잡몹을 밀어냅니다."
            : "멀리서 샤프로 적을 꿰뚫고 보스에게 집중하세요. 몰린 적의 직선을 노리면 효율이 좋아요.";
        public static int ArtIndex(StudyBuild build) => build == StudyBuild.Highlighter ? 4 : build == StudyBuild.Eraser ? 6 : 3;
    }
}
