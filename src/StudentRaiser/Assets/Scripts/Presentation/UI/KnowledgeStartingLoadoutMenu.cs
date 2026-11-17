using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private Vector2 startingLoadoutScroll;

        private bool StartingWeaponSelected(RunUpgrade id)
        {
            foreach (var selected in progression.StartingLoadout) if (selected == id) return true;
            return false;
        }

        private void DrawStartingLoadout(float top)
        {
            var builds = GetComponent<KnowledgeCombatBuild>();
            if (builds == null) return;
            var loadout = progression.StartingLoadout;
            ui.Text(new Rect(28, top + 112, 394, 22),
                $"시작 장비 · 기본 연필 + 선택 {loadout.Count}/{SurvivalRunProgression.StartingWeaponSlots}", 14, bold: true);
            for (var i = 0; i < SurvivalRunProgression.StartingWeaponSlots; i++)
            {
                var rect = new Rect(26 + i * 102, top + 141, 92, 60);
                var owned = i < loadout.Count;
                KnowledgeHudTheme.Frame(rect, KnowledgeHudTheme.Card, owned ? KnowledgeHudTheme.Teal : KnowledgeHudTheme.Line);
                if (owned)
                {
                    var id = loadout[i];
                    DrawRunArtwork(new Rect(rect.center.x - 15, rect.y + 2, 30, 30), id);
                    ui.Text(new Rect(rect.x + 3, rect.y + 33, 86, 24), RunUpgradeCard.Get(id).Title,
                        9, KnowledgeHudTheme.Ink, TextAnchor.MiddleCenter);
                    if (GUI.Button(rect, GUIContent.none, GUIStyle.none) && progression.TryToggleStartingWeapon(id))
                    { challengeAbandonConfirm = false; ShowNotice("시작 장비에서 뺐어요 · 조합 저장됨"); }
                }
                else ui.Text(rect, "빈 칸", 12, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            }
            ui.Text(new Rect(28, top + 207, 394, 19), "해금한 장비를 눌러 편성 · 선택한 장비를 다시 누르면 해제", 10, KnowledgeHudTheme.Muted);
            var viewport = new Rect(26, top + 233, 398, 174);
            startingLoadoutScroll = GUI.BeginScrollView(viewport, startingLoadoutScroll,
                new Rect(0, 0, 375, RunBuildRules.Weapons.Length * 63), false, false);
            for (var i = 0; i < RunBuildRules.Weapons.Length; i++)
            {
                var id = RunBuildRules.Weapons[i];
                var card = RunUpgradeCard.Get(id);
                var unlocked = progression.StartingWeaponUnlocked(id);
                var selected = StartingWeaponSelected(id);
                var rect = new Rect(0, i * 63, 375, 58);
                KnowledgeHudTheme.Frame(rect, KnowledgeHudTheme.Card, selected ? KnowledgeHudTheme.Teal : KnowledgeHudTheme.Line, selected ? 2 : 1);
                DrawRunArtwork(new Rect(7, rect.y + 6, 44, 44), id);
                ui.Text(new Rect(61, rect.y + 3, 240, 25), card.Title, 13, bold: true);
                ui.Text(new Rect(61, rect.y + 30, 302, 23), unlocked ? "시작 Lv.1 · 영구 강화·훈련 적용" : "전투에서 한 번 습득하면 해금", 10, KnowledgeHudTheme.Muted);
                ui.Text(new Rect(303, rect.y + 4, 61, 24), selected ? "선택됨" : unlocked ? "해금" : "잠김", 10,
                    selected ? KnowledgeHudTheme.Teal : KnowledgeHudTheme.Muted, TextAnchor.MiddleRight, true);
                if (unlocked && GUI.Button(rect, GUIContent.none, GUIStyle.none))
                {
                    if (progression.TryToggleStartingWeapon(id))
                    { challengeAbandonConfirm = false; ShowNotice("시작 조합을 저장했어요 · 다음 시험부터 적용"); }
                    else ShowNotice("시작 장비는 최대 4개예요 · 선택한 장비를 먼저 빼세요");
                }
            }
            GUI.EndScrollView();
            for (var i = 0; i < KnowledgeCombatBuild.Count; i++)
            {
                var build = (StudyBuild)i;
                if (ui.Button(new Rect(26 + i * 136, top + 418, 126, 31), CombatBuildShortTitle(build) + " 특화",
                    selected: builds.SelectedBuild == build, size: 11) && builds.TrySelect(build))
                { selectedCombatBuild = build; challengeAbandonConfirm = false; ShowNotice("다음 시험 특화를 저장했어요"); }
            }
            ui.Text(new Rect(28, top + 454, 394, 30),
                $"다음 시작 · 연필 피해 {permanent.NextTrialAttack(KnowledgeCombatBuild.PencilMultiplier(builds.SelectedBuild)):0.##}"
                + $" · 체력 {permanent.NextTrialHealth:0.##}", 11, KnowledgeHudTheme.Teal, TextAnchor.MiddleCenter, true);
            var challenges = GetComponent<KnowledgeChallengeProgression>();
            if (ui.Button(new Rect(26, top + 480, 398, 32),
                challengeAbandonConfirm ? "현재 시험을 포기하고 조합으로 시작" : "이 조합으로 새 시험 시작",
                primary: true, enabled: challenges != null && !director.IsDungeon, size: 13))
            {
                if (director.IsRunning && !challengeAbandonConfirm) challengeAbandonConfirm = true;
                else
                {
                    progression.SaveStartingLoadout();
                    if (challenges.TryStartSelected(director.IsRunning)) challengeAbandonConfirm = false;
                }
            }
            ui.Text(new Rect(28, top + 518, 394, 16), challengeAbandonConfirm
                ? "현재 시험 보상·이번 판 강화는 사라져요 · 한 번 더 눌러 시작"
                : "자동 저장 · 다음 시험·연습·던전 시작부터 Lv.1로 적용", 9,
                challengeAbandonConfirm ? KnowledgeHudTheme.Red : KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
        }
    }
}
