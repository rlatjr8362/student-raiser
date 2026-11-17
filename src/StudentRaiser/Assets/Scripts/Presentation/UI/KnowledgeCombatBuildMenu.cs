using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private bool skillBuilds = true;
        private StudyBuild selectedCombatBuild;

        private static string CombatBuildShortTitle(StudyBuild build) => build switch
        {
            StudyBuild.Highlighter => "형광펜",
            StudyBuild.Eraser => "지우개",
            _ => "연필·샤프"
        };

        private void DrawSkillTabs(float top)
        {
            if (ui.Button(new Rect(26, top + 70, 95, 35), "전투 조합", selected: !skillMastery && skillBuilds, size: 12))
            { skillMastery = false; skillBuilds = true; }
            if (ui.Button(new Rect(127, top + 70, 95, 35), "공격 스킬", selected: !skillMastery && !skillBuilds && !skillPassive, size: 12))
            { skillMastery = false; skillBuilds = false; skillPassive = false; skillScroll = Vector2.zero; }
            if (ui.Button(new Rect(228, top + 70, 95, 35), "보조 강화", selected: !skillMastery && !skillBuilds && skillPassive, size: 12))
            { skillMastery = false; skillBuilds = false; skillPassive = true; skillScroll = Vector2.zero; }
            if (ui.Button(new Rect(329, top + 70, 95, 35), "영구 훈련", selected: skillMastery, size: 12)) skillMastery = true;
        }

        private void DrawCombatBuilds(float top) => DrawStartingLoadout(top);

        private void DrawCombatBuildBattleLabel(float controlsTop)
        {
            var builds = GetComponent<KnowledgeCombatBuild>();
            if (builds == null) return;
            var pencilOnly = director.IsTimedMainExam && progression.GetRank(RunUpgrade.Sharp) == 0
                && progression.GetRank(RunUpgrade.Highlighter) == 0 && progression.GetRank(RunUpgrade.Eraser) == 0;
            var rect = new Rect(12, controlsTop - 29, 192, 23);
            KnowledgeHudTheme.Fill(rect, new Color(0.10f, 0.18f, 0.14f, .94f));
            var title = pencilOnly ? "현재 공격 · 연필" : $"특화 조합 · {CombatBuildShortTitle(builds.ActiveBuild)}";
            ui.Text(rect, title, 11,
                KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter, true);
            if (director.Player.Shield > 0)
                ui.Badge(new Rect(212, controlsTop - 29, 108, 23), $"보호막 {director.Player.Shield}", KnowledgeHudTheme.Teal);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                skillMastery = false;
                skillBuilds = true;
                OpenPage(Page.Skills);
            }
        }
    }
}
