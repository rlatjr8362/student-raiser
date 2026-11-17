using System;
using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private int dungeonTab, selectedTowerFloor;
        private DungeonMaterial dungeonMaterial;

        private void SelectDungeonTab(int tab)
        {
            if (dungeonTab == tab) return;
            dungeonTab = tab;
            selectedTowerFloor = 0;
            challengeAbandonConfirm = false;
        }

        private void OpenDungeonMenu(int tab)
        {
            SelectDungeonTab(tab);
            selectedTowerFloor = 0;
            OpenPage(Page.Challenges);
        }

        private void DrawTowerMenu(float top)
        {
            var highest = permanent.TowerHighest;
            var next = Math.Min(KnowledgeDungeonRules.MaximumFloor, highest + 1);
            if (selectedTowerFloor < 1 || selectedTowerFloor > next) selectedTowerFloor = next;
            var unlocked = permanent.TowerUnlocked;
            KnowledgeHudTheme.Frame(new Rect(26, top + 115, 398, 76), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            ui.Item(new Rect(37, top + 126, 47, 50), 5);
            ui.Text(new Rect(93, top + 122, 320, 27), "오답노트 보관탑", 18, bold: true);
            ui.Text(new Rect(94, top + 151, 316, 34), unlocked
                ? $"최고 돌파 {highest} / {KnowledgeDungeonRules.MaximumFloor}층 · 입장 무료\n3층 보관소 해금 · 10층 각성"
                : $"해금 조건 · 본시험에서 누적 {KnowledgeDungeonRules.ExamKillGate}마리 처치\n시험 종료 시 집계 · 현재 {permanent.DungeonExamKills}마리",
                11, KnowledgeHudTheme.Muted);
            for (var floor = 1; floor <= KnowledgeDungeonRules.MaximumFloor; floor++)
            {
                var i = floor - 1;
                var label = floor <= highest ? $"{floor} ✓" : floor % 10 == 0 ? $"{floor} ★" : $"{floor}";
                if (ui.Button(new Rect(26 + i % 6 * 67, top + 202 + i / 6 * 33, 63, 29), label,
                    selected: selectedTowerFloor == floor && unlocked, enabled: unlocked && floor <= next, size: 12))
                {
                    selectedTowerFloor = floor;
                    challengeAbandonConfirm = false;
                }
            }
            var run = DungeonRun.Tower(selectedTowerFloor);
            var practice = selectedTowerFloor <= highest;
            KnowledgeHudTheme.Frame(new Rect(26, top + 372, 398, 92), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            ui.Text(new Rect(38, top + 376, 371, 24), $"{run.Floor}층 · {(run.BossFloor ? "감독관 시험" : "오답 소탕")} · {run.TimeLimit}초", 14, bold: true);
            var objective = run.BossFloor ? "첫 무리를 정리하고 감독관을 쓰러뜨리세요."
                : run.Floor % 10 == 5 ? "푸른 방패의 옆이나 뒤로 돌아가세요."
                : run.Floor % 10 == 8 ? "돌진 예고를 피한 뒤 남은 적을 전부 처치하세요."
                : "두 무리를 모두 처치하세요. 첫 무리를 잡으면 강화 카드를 고릅니다.";
            ui.Text(new Rect(38, top + 403, 371, 23), objective, 10, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(38, top + 429, 371, 24), practice ? "연습 층 · 첫 돌파 보상 수령 완료"
                : $"첫 돌파 · {DungeonRewardText(KnowledgeDungeonRules.TowerReward(run.Floor))}", 11, KnowledgeHudTheme.Teal, bold: true);
            var title = practice ? $"{run.Floor}층 연습 시작" : $"{run.Floor}층 도전 시작";
            if (DungeonEntryButton(top + 474, title, permanent.CanEnterTower(run.Floor)))
                permanent.TryEnterTower(run.Floor, director.IsRunning);
            DrawDungeonEntryHint(top + 517, "층별 첫 돌파 보상 · AUTO 이동과 강화 카드 선택 지원");
        }

        private void DrawFarmMenu(float top)
        {
            var awakened = permanent.FarmAwakened;
            var unlocked = permanent.FarmUnlocked;
            var run = DungeonRun.Farm(dungeonMaterial, awakened);
            KnowledgeHudTheme.Frame(new Rect(26, top + 115, 398, 84), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            ui.Item(new Rect(37, top + 129, 47, 50), 2);
            ui.Text(new Rect(93, top + 123, 320, 28), run.Title, 18, bold: true);
            ui.Text(new Rect(94, top + 154, 316, 35), unlocked
                ? $"입장권 {permanent.FarmTickets} / {permanent.FarmTicketCapacity}장 · 한국 시간 자정에 1장 충전\n"
                    + (awakened ? "각성 완료 · 입장권 최대 3장 보관" : "보관탑 10층 첫 돌파 시 압수품 보관실로 각성")
                : $"보관탑 3층을 처음 돌파하면 열려요.\n현재 {permanent.TowerHighest}층 돌파 · 첫 입장권 1장 지급",
                11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(28, top + 210, 394, 24), "한 판에서 받을 재료를 선택하세요", 13, bold: true);
            for (var i = 0; i < 3; i++)
            {
                var material = (DungeonMaterial)i;
                if (ui.Button(new Rect(26 + i * 135, top + 239, 128, 36), KnowledgeDungeonRules.MaterialTitle(material),
                    enabled: unlocked, selected: dungeonMaterial == material, size: 11))
                {
                    dungeonMaterial = material;
                    challengeAbandonConfirm = false;
                }
            }
            run = DungeonRun.Farm(dungeonMaterial, awakened);
            KnowledgeHudTheme.Frame(new Rect(26, top + 287, 398, 178), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            ui.Text(new Rect(38, top + 296, 372, 26), $"{run.TimeLimit}초 · 분실물 30개와 관리자 처치", 15, bold: true);
            for (var i = 1; i <= 3; i++)
            {
                var y = top + 326 + (i - 1) * 24;
                var reward = KnowledgeDungeonRules.FarmReward(dungeonMaterial, awakened, i * 10, false);
                ui.Text(new Rect(40, y, 167, 23), $"{i * 10}개 처치", 11, KnowledgeHudTheme.Muted);
                ui.Text(new Rect(210, y, 200, 23), DungeonRewardText(reward), 11, KnowledgeHudTheme.Teal, TextAnchor.MiddleRight, true);
            }
            var manager = KnowledgeDungeonRules.FarmReward(dungeonMaterial, awakened, 0, true);
            ui.Text(new Rect(40, top + 398, 167, 23), "관리자 보너스", 11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(210, top + 398, 200, 23), DungeonRewardText(manager), 11, KnowledgeHudTheme.Teal, TextAnchor.MiddleRight, true);
            ui.Text(new Rect(38, top + 429, 372, 24), "시간 종료나 쓰러짐까지 달성한 구간으로 정산해요.", 10, KnowledgeHudTheme.Muted);
            if (DungeonEntryButton(top + 474, "입장권 1장으로 시작", permanent.CanEnterFarm))
                permanent.TryEnterFarm(dungeonMaterial, director.IsRunning);
            DrawDungeonEntryHint(top + 517, unlocked && permanent.FarmTickets == 0
                ? "다음 입장권은 한국 시간 자정에 충전돼요." : "입장할 때 고른 재료를 정산해요.");
        }

        private bool DungeonEntryButton(float y, string title, bool enabled)
        {
            var confirm = director.IsRunning && challengeAbandonConfirm;
            if (!ui.Button(new Rect(26, y, 398, 39), confirm ? "진행 중인 판을 종료하고 입장" : title,
                enabled: enabled, primary: true, size: 14)) return false;
            if (!director.IsRunning || confirm) return true;
            challengeAbandonConfirm = true;
            return false;
        }

        private void DrawDungeonEntryHint(float y, string text)
        {
            var confirm = director.IsRunning && challengeAbandonConfirm;
            ui.Text(new Rect(28, y, 394, 16), confirm ? "한 번 더 누르면 현재 판은 중도 종료돼요." : text, 10,
                confirm ? KnowledgeHudTheme.Red : KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
        }

        private void DrawDungeonStage()
        {
            if (director.Dungeon.IsSpecial) { DrawSpecialExamStage(); return; }
            var dungeon = director.Dungeon;
            var remaining = Mathf.Max(0, Mathf.CeilToInt((float)(dungeon.TimeLimit - director.Elapsed)));
            KnowledgeHudTheme.Fill(new Rect(8, BattleStageTop, 434, 39), new Color(0.10f, 0.18f, 0.14f, 0.92f));
            ui.Text(new Rect(13, BattleStageTop + 2, 424, 18), dungeon.Title, 12, KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter, true);
            var manager = dungeon.Kind == DungeonKind.LostProperty && director.DungeonManagerDefeated ? " · 관리자 처치" : "";
            var objective = dungeon.Kind switch
            {
                DungeonKind.Raid => "감독관 처치",
                DungeonKind.Monthly => director.CurrentBoss != null ? "감독관 처치" : $"처치 {director.Kills}/{director.MonthlyKillTarget}",
                _ => $"처치 {director.Kills}/{director.DungeonKillTarget}{manager}"
            };
            ui.Text(new Rect(13, BattleStageTop + 21, 424, 16), $"{ExamTime(remaining)} 남음 · {objective}",
                10, KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter);
            var boss = director.CurrentBoss;
            var farmBoss = director.DungeonManagerHealth;
            if (boss != null || farmBoss != null)
            {
                var enemy = boss != null ? boss : farmBoss;
                var title = boss != null ? $"감독관 · {director.CurrentBossName}" : "분실물 관리자";
                ui.Bar(new Rect(56, BattleStageTop + 47, 338, 23), (float)(enemy.ExactCurrentHealth / enemy.MaxHealth),
                    new Color32(159, 70, 62, 255), $"{title}  {enemy.ExactCurrentHealth:0.##} / {enemy.MaxHealth}");
                if (!progression.ManagementOpen && boss != null && !string.IsNullOrEmpty(director.CurrentSkill))
                {
                    KnowledgeHudTheme.Fill(new Rect(45, BattleStageTop + 76, 360, 25), new Color(0.12f, 0.16f, 0.13f, 0.82f));
                    ui.Text(new Rect(49, BattleStageTop + 76, 352, 25), director.CurrentSkill, 12, KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter);
                }
            }
        }

        private void DrawDungeonResult()
        {
            if (director.Dungeon.IsSpecial) { DrawSpecialExamResult(); return; }
            var dungeon = director.Dungeon;
            if (dungeon.Kind == DungeonKind.Raid) { DrawRaidResult(); return; }
            if (dungeon.Kind == DungeonKind.Monthly) { DrawMonthlyExamResult(); return; }
            var tower = dungeon.Kind == DungeonKind.Tower;
            var won = director.Phase == SurvivalPhase.Victory;
            var first = permanent.LastTowerFirstClear;
            var top = height - 635;
            Dim();
            ui.PaperPanel(new Rect(16, top, 418, 525));
            ui.Text(new Rect(35, top + 23, 380, 25), dungeon.Title, 14, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter, true);
            ui.Text(new Rect(35, top + 53, 380, 39), tower ? (won ? "층 돌파!" : "도전 종료") : (won ? "완전 클리어!" : "달성 보상 정산"),
                26, KnowledgeHudTheme.Ink, TextAnchor.MiddleCenter, true);
            var status = $"{director.Elapsed:0.0}초 · 처치 {director.Kills}/{director.DungeonKillTarget}";
            if (!tower) status += director.DungeonManagerDefeated ? " · 관리자 처치" : " · 관리자 미처치";
            ui.Text(new Rect(34, top + 101, 382, 25), status, 12, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            KnowledgeHudTheme.Frame(new Rect(34, top + 143, 382, 87), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            ui.Text(new Rect(46, top + 152, 358, 24), first ? "첫 돌파 보상" : "이번에 받은 보상", 14, bold: true);
            var reward = DungeonRewardText(permanent.LastDungeonReward);
            ui.Text(new Rect(46, top + 181, 358, 39), reward.Length == 0 ? (tower && won ? "이미 첫 돌파 보상을 받은 층이에요." : "이번 판에서 얻은 재료가 없어요.")
                : reward, 12, KnowledgeHudTheme.Teal, bold: true);
            KnowledgeHudTheme.Frame(new Rect(34, top + 244, 382, 100), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            var unlocked = first && dungeon.Floor == KnowledgeDungeonRules.UnlockFloor;
            var awakened = first && dungeon.Floor == KnowledgeDungeonRules.AwakeningFloor;
            var scoreUnlocked = first && dungeon.Floor == SpecialExamRules.ScoreUnlockFloor;
            var raidUnlocked = first && permanent.IsKnowledgeTestScene && dungeon.Floor == KnowledgeRaidRules.UnlockFloor;
            var monthlyUnlocked = first && permanent.IsKnowledgeTestScene && dungeon.Floor == MonthlyExamRules.UnlockFloor;
            var headline = unlocked ? "분실물 보관소가 열렸어요!" : awakened ? "압수품 보관실로 각성했어요!"
                : scoreUnlocked && raidUnlocked ? "모의 채점과 1인 레이드가 열렸어요!"
                : raidUnlocked ? "1인 레이드가 열렸어요!"
                : scoreUnlocked ? "60초 모의 채점이 열렸어요!"
                : tower ? $"최고 기록 · {permanent.TowerHighest}층 돌파" : $"남은 입장권 · {permanent.FarmTickets} / {permanent.FarmTicketCapacity}장";
            var detail = unlocked ? (monthlyUnlocked
                ? "보관소 첫 입장권 1장 지급\n특별시험에서 답안지 방어전과 월간 고사도 시작할 수 있어요."
                : "보관소 첫 입장권 1장 지급\n도전 → 특별시험에서 답안지 방어전도 시작할 수 있어요.")
                : awakened ? "60초 → 45초 · 입장권 보관 1장 → 3장\n완전 클리어 강화석 32→48 · 조각 12→20 · 각 소환권 5→8"
                : raidUnlocked ? "도전 → 특별시험에서 감독관을 잡고 공방 조각과 무기 상자를 받으세요."
                : scoreUnlocked ? "도전 → 특별시험에서 감독관에게 준 피해로 개인 기록에 도전해요."
                : tower ? (permanent.FarmAwakened ? "압수품 보관실 각성 완료"
                    : permanent.FarmUnlocked ? "보관탑 10층에서 보관소 각성" : "보관탑 3층에서 분실물 보관소 해금")
                : "입장권은 한국 시간 자정에 한 장씩 충전돼요.";
            ui.Text(new Rect(46, top + 254, 358, 29), headline, 16, KnowledgeHudTheme.Teal, bold: true);
            ui.Text(new Rect(46, top + 289, 358, 45), detail, 11, KnowledgeHudTheme.Muted);
            var next = Math.Min(KnowledgeDungeonRules.MaximumFloor, permanent.TowerHighest + 1);
            var floor = won && first ? next : dungeon.Floor;
            if (unlocked || awakened || !tower)
            {
                if (ui.Button(new Rect(34, top + 362, monthlyUnlocked ? 187 : 382, 43), permanent.FarmAwakened ? "압수품 보관실로" : "분실물 보관소로",
                    primary: true, size: 14)) OpenDungeonMenu(2);
                if (monthlyUnlocked && ui.Button(new Rect(229, top + 362, 187, 43), "월간 고사 보기", size: 13))
                    OpenDungeonMenu(6);
            }
            else if (scoreUnlocked || raidUnlocked)
            {
                var both = scoreUnlocked && raidUnlocked;
                if (scoreUnlocked && ui.Button(new Rect(34, top + 362, both ? 187 : 382, 43), "모의 채점 보기", size: 13))
                    OpenDungeonMenu(4);
                if (raidUnlocked && ui.Button(new Rect(both ? 229 : 34, top + 362, both ? 187 : 382, 43),
                    "1인 레이드 보기", primary: true, size: 13)) OpenDungeonMenu(5);
            }
            else if (first && dungeon.Floor == KnowledgeDungeonRules.MaximumFloor)
            {
                if (ui.Button(new Rect(34, top + 362, 382, 43), "보관탑 30층 완료 · 층 목록 보기", primary: true, size: 14))
                    OpenDungeonMenu(1);
            }
            else if (ui.Button(new Rect(34, top + 362, 382, 43), won && first ? $"{floor}층 도전" : $"{floor}층 다시 도전",
                primary: true, enabled: permanent.CanEnterTower(floor), size: 14)) permanent.TryEnterTower(floor, false);
            if (ui.Button(new Rect(34, top + 418, 187, 42), "보관탑 보기", size: 12)) OpenDungeonMenu(1);
            if (ui.Button(new Rect(229, top + 418, 187, 42), "메인 시험 메뉴", size: 12))
            {
                SelectDungeonTab(0);
                dailyTasks = false;
                selectedChallenge = 0;
                OpenPage(Page.Challenges);
            }
            ui.Text(new Rect(34, top + 475, 382, 32), "정산 완료 · 메뉴에서 다음 도전을 선택하세요.", 11, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
        }

        private static string DungeonRewardText(DungeonReward reward)
        {
            var text = "";
            if (reward.Stones > 0) text += $"강화석 +{reward.Stones}";
            if (reward.Pieces > 0) text += (text.Length > 0 ? " · " : "") + $"공방 조각 +{reward.Pieces}";
            if (reward.Chests > 0) text += (text.Length > 0 ? " · " : "") + $"무기 상자 +{reward.Chests}";
            if (reward.Research > 0) text += (text.Length > 0 ? " · " : "") + $"연구 결정 +{reward.Research}";
            if (reward.SpiritTickets > 0 || reward.WingTickets > 0)
                text += (text.Length > 0 ? " · " : "") + $"정령 {reward.SpiritTickets}장 · 날개 {reward.WingTickets}장";
            return text;
        }
    }
}
