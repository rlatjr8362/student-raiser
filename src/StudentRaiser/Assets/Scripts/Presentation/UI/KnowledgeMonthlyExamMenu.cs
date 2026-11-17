using System;
using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private int selectedMonthlyStage, selectedMonthlyPeriod;

        private void DrawMonthlyExamMenu(float top)
        {
            var period = permanent.MonthlyPeriod;
            var highest = permanent.MonthlyHighest;
            var available = permanent.MonthlyHighestAvailable;
            if (selectedMonthlyPeriod != period || selectedMonthlyStage == 0)
            {
                selectedMonthlyPeriod = period;
                selectedMonthlyStage = Math.Max(1, available);
                challengeAbandonConfirm = false;
            }

            KnowledgeHudTheme.Frame(new Rect(26, top + 161, 398, 78), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            ui.Text(new Rect(39, top + 168, 372, 25), $"{MonthlyExamRules.PeriodLabel(period)} 모의고사", 17, bold: true);
            ui.Text(new Rect(39, top + 200, 372, 24), permanent.MonthlyExamUnlocked
                ? $"이번 달 {highest}/{MonthlyExamRules.StageCount}단계 통과 · 매월 1일 00시(KST)에 새로 시작"
                : $"해금 조건 · 오답노트 보관탑 {MonthlyExamRules.UnlockFloor}층 첫 돌파",
                11, KnowledgeHudTheme.Teal, bold: true);
            for (var index = 0; index < MonthlyExamRules.StageCount; index++)
            {
                var stage = index + 1;
                var mark = stage <= highest ? " ✓" : stage > available ? " · 잠김" : "";
                if (ui.Button(new Rect(26 + index % 5 * 80, top + 252 + index / 5 * 37, 78, 32),
                    $"{stage}단계{mark}", selected: selectedMonthlyStage == stage, size: 11))
                {
                    selectedMonthlyStage = stage;
                    challengeAbandonConfirm = false;
                }
            }

            var chosen = selectedMonthlyStage;
            var boss = MonthlyExamRules.Boss(chosen);
            var goal = boss == KnowledgeChallenge.MainExam ? "두 무리를 모두 처치하세요."
                : $"첫 무리를 정리하고 {KnowledgeChallengeProgression.Title(boss).Split('·')[0].Trim()} 감독관을 잡으세요.";
            KnowledgeHudTheme.Frame(new Rect(26, top + 337, 398, 107), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            ui.Text(new Rect(39, top + 345, 371, 23), $"{chosen}단계 · {MonthlyExamRules.Seconds(chosen)}초", 14, bold: true);
            ui.Text(new Rect(39, top + 372, 371, 22), goal, 11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(39, top + 400, 371, 24), chosen <= highest ? "이번 달 첫 통과 보상 수령 완료 · 연습 가능"
                : $"이번 달 첫 통과 · 무료 무기 상자 +{MonthlyExamRules.Chests(chosen)}개", 11, KnowledgeHudTheme.Teal, bold: true);
            var caption = chosen <= highest ? $"{chosen}단계 다시 도전" : $"{chosen}단계 무료 입장";
            if (DungeonEntryButton(top + 474, caption, permanent.CanEnterMonthlyExam(chosen)))
                permanent.TryEnterMonthlyExam(chosen, director.IsRunning);
            DrawDungeonEntryHint(top + 517, chosen > available && permanent.MonthlyExamUnlocked
                ? "앞 단계부터 순서대로 통과하세요." : "무료 무기 상자는 문방구에서 열 수 있어요.");
        }

        private void DrawMonthlyExamResult()
        {
            var dungeon = director.Dungeon;
            var stage = dungeon.MonthlyStage;
            var won = director.Phase == SurvivalPhase.Victory;
            var first = permanent.LastMonthlyFirstClear;
            var newPeriod = dungeon.MonthlyPeriod != permanent.MonthlyPeriod;
            var full = first && stage == MonthlyExamRules.StageCount;
            var top = height - 620;
            Dim();
            ui.PaperPanel(new Rect(16, top, 418, 502));
            ui.Text(new Rect(35, top + 22, 380, 24), $"{MonthlyExamRules.PeriodLabel(dungeon.MonthlyPeriod)} 모의고사 · {stage}단계",
                14, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter, true);
            ui.Text(new Rect(35, top + 51, 380, 37), won ? (full ? "이달의 모의고사 완료!" : "단계 통과!") : "모의고사 도전 종료",
                25, KnowledgeHudTheme.Ink, TextAnchor.MiddleCenter, true);
            ui.Text(new Rect(34, top + 96, 382, 24),
                $"{director.Elapsed:0.0}초 · {(won ? "통과" : director.Player.IsAlive ? "시간 초과" : "쓰러짐")}",
                12, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            KnowledgeHudTheme.Frame(new Rect(34, top + 141, 382, 85), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            ui.Text(new Rect(46, top + 151, 358, 23), first ? "이달의 첫 통과 보상" : "이번에 받은 보상", 14, bold: true);
            ui.Text(new Rect(46, top + 180, 358, 34), first ? $"무료 무기 상자 +{permanent.LastDungeonReward.Chests}개"
                : won ? "이번 달에 이미 첫 통과 보상을 받은 단계예요." : "단계를 처음 통과하면 무료 상자를 받아요.",
                12, KnowledgeHudTheme.Teal, bold: true);
            KnowledgeHudTheme.Frame(new Rect(34, top + 239, 382, 74), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            var status = newPeriod ? "새 달의 모의고사가 열렸어요." : full ? "이번 달 10단계를 모두 통과했어요."
                : first ? $"{stage + 1}단계 해금!" : $"이번 달 진행 · {permanent.MonthlyHighest}/{MonthlyExamRules.StageCount}단계";
            ui.Text(new Rect(46, top + 250, 358, 25), status, 14, KnowledgeHudTheme.Teal, bold: true);
            ui.Text(new Rect(46, top + 280, 358, 22), "매월 1일 한국 시간 00시에 단계와 첫 통과 보상이 갱신돼요.", 10, KnowledgeHudTheme.Muted);
            var next = first ? Math.Min(stage + 1, MonthlyExamRules.StageCount) : stage;
            if (newPeriod || full)
            {
                if (ui.Button(new Rect(34, top + 333, 382, 43), newPeriod ? "새 달 시험 보기" : "월간 고사 목록", primary: true, size: 13))
                {
                    selectedMonthlyStage = 0;
                    OpenDungeonMenu(6);
                }
            }
            else if (ui.Button(new Rect(34, top + 333, 382, 43), first ? $"{next}단계 도전" : $"{next}단계 다시 도전",
                primary: true, enabled: permanent.CanEnterMonthlyExam(next), size: 14))
                permanent.TryEnterMonthlyExam(next, false);
            var listIsPrimary = newPeriod || full;
            if (!listIsPrimary && ui.Button(new Rect(34, top + 390, 187, 40), "월간 고사 목록", size: 12))
            {
                selectedMonthlyStage = 0;
                OpenDungeonMenu(6);
            }
            if (ui.Button(new Rect(listIsPrimary ? 34 : 229, top + 390, listIsPrimary ? 382 : 187, 40), "무기 상자 열기", size: 12))
            {
                stationeryTab = 0;
                OpenPage(Page.Stationery);
            }
        }
    }
}
