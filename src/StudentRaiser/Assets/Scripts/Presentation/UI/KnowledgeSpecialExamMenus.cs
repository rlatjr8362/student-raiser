using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private static readonly string[] SpecialExamTabs = { "답안지 방어전", "60초 모의 채점", "1인 레이드", "월간 고사" };

        private void DrawSpecialExamMenu(float top)
        {
            var full = permanent.IsKnowledgeTestScene;
            var count = full ? SpecialExamTabs.Length : 2;
            var tabWidth = full ? 95 : 195;
            var stride = full ? 101 : 203;
            for (var i = 0; i < count; i++)
                if (ui.Button(new Rect(26 + i * stride, top + 116, tabWidth, 33), SpecialExamTabs[i], selected: dungeonTab == i + 3, size: 11))
                    SelectDungeonTab(i + 3);
            if (full && dungeonTab == 5) { DrawRaidMenu(top); return; }
            if (full && dungeonTab == 6) { DrawMonthlyExamMenu(top); return; }
            var defense = dungeonTab == 3;
            var kind = defense ? DungeonKind.Defense : DungeonKind.ScoreBoss;
            var unlocked = permanent.SpecialExamUnlocked(kind);
            var floor = SpecialExamRules.UnlockFloor(kind);
            var paid = defense ? permanent.DefensePaidToday : permanent.BossPaidToday;
            var total = defense ? SpecialExamRules.DefenseWaves : SpecialExamRules.ScoreTierCount;
            KnowledgeHudTheme.Frame(new Rect(26, top + 160, 398, 101), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            ui.Text(new Rect(39, top + 169, 370, 25), defense ? "답안지를 지켜라" : "시간의 감독관 · 아인슈타인", 17, bold: true);
            ui.Text(new Rect(39, top + 196, 370, 33), defense
                ? "답안지 상자와 학생이 버티는 동안 6웨이브를 모두 막으세요.\n웨이브당 25초 · 1·3·5웨이브 뒤 강화 카드 선택"
                : "60초 동안 감독관에게 준 피해 1당 점수 1.\n감독관의 공격을 피하면서 기록에 도전하세요.",
                11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(39, top + 232, 370, 20), unlocked
                ? defense ? $"내 최고 {permanent.BestDefenseWave}웨이브 · 오늘 지급 {paid}/{total}"
                    : $"내 최고 {permanent.BestBossPoints:N0}점 · 오늘 지급 {paid}/{total}구간"
                : $"해금 조건 · 보관탑 {floor}층 첫 돌파", 12, KnowledgeHudTheme.Teal, bold: true);
            if (defense)
            {
                SpecialRewardRow(top + 277, "웨이브 1개 돌파", "강화석 +5 · 공방 조각 +2");
                SpecialRewardRow(top + 317, "6웨이브 모두 방어", "무기 상자 +20 추가");
                ui.Text(new Rect(29, top + 366, 392, 53), "상자가 부서지거나 시간이 지나면 종료돼요.\n그때까지 막은 웨이브는 정산에 포함돼요.",
                    11, KnowledgeHudTheme.Muted);
            }
            else
            {
                for (var tier = 1; tier <= total; tier++)
                {
                    var reward = DungeonRewardText(SpecialExamRules.ScoreReward(tier, 0));
                    SpecialRewardRow(top + 275 + (tier - 1) * 35, $"{SpecialExamRules.ScoreGoal(tier):N0}점 · {tier}구간", reward);
                }
            }
            ui.Text(new Rect(29, top + 421, 392, 37), "무료 재도전 · 같은 날에는 더 높이 오른 만큼 추가 지급\n보상 기준은 한국 시간 자정에 초기화돼요.", 11,
                KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            if (DungeonEntryButton(top + 474, "무료로 시험 시작", permanent.CanEnterSpecialExam(kind)))
                permanent.TryEnterSpecialExam(kind, director.IsRunning);
            DrawDungeonEntryHint(top + 517, unlocked ? "개인 최고 기록은 이 기기에 저장돼요." : $"보관탑 {floor}층에서 이 시험을 열 수 있어요.");
        }

        private void SpecialRewardRow(float y, string title, string reward)
        {
            KnowledgeHudTheme.Frame(new Rect(26, y, 398, 31), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            ui.Text(new Rect(37, y, 148, 31), title, 11, bold: true);
            ui.Text(new Rect(183, y, 228, 31), reward, 11, KnowledgeHudTheme.Teal, TextAnchor.MiddleRight, true);
        }

        private void DrawSpecialExamStage()
        {
            var defense = director.Dungeon.Kind == DungeonKind.Defense;
            var seconds = Mathf.CeilToInt((float)(defense ? director.DefensePhaseRemaining : director.Dungeon.TimeLimit - director.Elapsed));
            KnowledgeHudTheme.Fill(new Rect(8, BattleStageTop, 434, 43), new Color(0.10f, 0.18f, 0.14f, .92f));
            ui.Text(new Rect(13, BattleStageTop + 2, 424, 18), director.Dungeon.Title, 13, KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter, true);
            var state = defense ? (director.DefenseIntermission
                ? $"다음 웨이브까지 {seconds}초 · 돌파 {director.DefenseWavesCleared}/{SpecialExamRules.DefenseWaves}"
                : $"웨이브 {director.DefenseWave}/{SpecialExamRules.DefenseWaves} · {seconds}초 · 남은 적 {director.ActiveCount}")
                : $"{ExamTime(seconds)} 남음 · {director.ScoreBossPoints:N0}점";
            ui.Text(new Rect(13, BattleStageTop + 21, 424, 19), state, 11, KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter, true);
            if (defense)
            {
                var health = director.AnswerBoxHealth;
                ui.Bar(new Rect(60, BattleStageTop + 49, 330, 22), (float)health / SpecialExamRules.AnswerBoxMaxHealth,
                    health <= 30 ? KnowledgeHudTheme.Red : KnowledgeHudTheme.Teal, $"답안지 상자   {health} / {SpecialExamRules.AnswerBoxMaxHealth}");
                return;
            }

            var tier = SpecialExamRules.ScoreTier(director.ScoreBossPoints);
            var target = SpecialExamRules.ScoreGoal(Mathf.Min(tier + 1, SpecialExamRules.ScoreTierCount));
            ui.Bar(new Rect(60, BattleStageTop + 49, 330, 22), Mathf.Clamp01((float)director.ScoreBossPoints / target), KnowledgeHudTheme.Teal,
                tier == SpecialExamRules.ScoreTierCount ? "최고 보상 구간 도달" : $"다음 보상   {target:N0}점");
            if (director.CurrentBoss != null && !progression.ManagementOpen)
            {
                KnowledgeHudTheme.Fill(new Rect(60, BattleStageTop + 77, 330, 25), new Color(.12f, .16f, .13f, .82f));
                ui.Text(new Rect(65, BattleStageTop + 78, 320, 22), director.CurrentSkill, 12, KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter);
            }
        }

        private void DrawSpecialExamResult()
        {
            var kind = director.Dungeon.Kind;
            var defense = kind == DungeonKind.Defense;
            var won = director.Phase == SurvivalPhase.Victory;
            var top = height - 615;
            Dim();
            ui.PaperPanel(new Rect(16, top, 418, 495));
            ui.Text(new Rect(35, top + 22, 380, 24), director.Dungeon.Title, 14, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter, true);
            ui.Text(new Rect(35, top + 51, 380, 37), defense ? (won ? "답안지를 지켰어요!" : "방어전 종료")
                : (won ? "모의 채점 완료!" : "모의 채점 종료"), 25, KnowledgeHudTheme.Ink, TextAnchor.MiddleCenter, true);
            var details = defense ? $"{director.DefenseWavesCleared}/{SpecialExamRules.DefenseWaves}웨이브 방어 · 상자 HP {director.AnswerBoxHealth}"
                : $"{director.ScoreBossPoints:N0}점 · {director.Elapsed:0.0}초 전투";
            ui.Text(new Rect(34, top + 97, 382, 28), details, 15, KnowledgeHudTheme.Teal, TextAnchor.MiddleCenter, true);
            KnowledgeHudTheme.Frame(new Rect(34, top + 141, 382, 87), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            ui.Text(new Rect(46, top + 150, 358, 23), "이번에 받은 보상", 14, bold: true);
            var reward = DungeonRewardText(permanent.LastDungeonReward);
            ui.Text(new Rect(46, top + 181, 358, 34), reward.Length > 0 ? reward : "오늘 추가로 받은 보상 없음", 12, KnowledgeHudTheme.Teal, bold: true);
            KnowledgeHudTheme.Frame(new Rect(34, top + 242, 382, 91), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            var best = defense ? $"{permanent.BestDefenseWave}웨이브" : $"{permanent.BestBossPoints:N0}점";
            var paid = defense ? $"{permanent.DefensePaidToday}/{SpecialExamRules.DefenseWaves}웨이브"
                : $"{permanent.BossPaidToday}/{SpecialExamRules.ScoreTierCount}구간";
            ui.Text(new Rect(46, top + 252, 358, 24), $"{(permanent.LastSpecialPersonalBest ? "신기록!" : "개인 최고")} · {best}",
                15, KnowledgeHudTheme.Teal, bold: true);
            ui.Text(new Rect(46, top + 286, 358, 23), $"오늘 보상 지급 기록 · {paid}", 11, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(34, top + 353, 382, 43), "무료로 다시 도전", primary: true,
                enabled: permanent.CanEnterSpecialExam(kind), size: 14))
                permanent.TryEnterSpecialExam(kind, false);
            if (ui.Button(new Rect(34, top + 411, 382, 40), "특별시험 메뉴", size: 13)) OpenDungeonMenu(defense ? 3 : 4);
        }
    }
}
