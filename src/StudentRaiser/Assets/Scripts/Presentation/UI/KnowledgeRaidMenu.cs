using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private RaidDifficulty selectedRaid;

        private static string RaidBossName(RaidExam exam) => KnowledgeChallengeProgression.Title(exam.Boss).Split('·')[0].Trim();

        private void DrawRaidMenu(float top)
        {
            var unlocked = permanent.RaidUnlocked;
            if (!KnowledgeRaidRules.Valid(selectedRaid))
                selectedRaid = (RaidDifficulty)Mathf.Max(1, permanent.RaidHighestAvailable);
            for (var rank = 1; rank <= KnowledgeRaidRules.Count; rank++)
            {
                var difficulty = (RaidDifficulty)rank;
                var mark = rank <= permanent.RaidHighestClear ? " ✓" : rank > permanent.RaidHighestAvailable ? " · 잠김" : "";
                if (ui.Button(new Rect(26 + (rank - 1) * 101, top + 163, 95, 32), KnowledgeRaidRules.Get(difficulty).Title + mark,
                    selected: selectedRaid == difficulty, size: 12))
                {
                    selectedRaid = difficulty;
                    challengeAbandonConfirm = false;
                }
            }
            var exam = KnowledgeRaidRules.Get(selectedRaid);
            var boss = director.PracticeEnemy(exam.Boss);
            var name = RaidBossName(exam);
            var first = (int)selectedRaid > permanent.RaidHighestClear;
            KnowledgeHudTheme.Frame(new Rect(26, top + 207, 398, 116), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            var challenges = GetComponent<KnowledgeChallengeProgression>();
            if (challenges != null) ui.Sprite(new Rect(38, top + 214, 67, 101), challenges.Artwork(exam.Boss));
            ui.Text(new Rect(116, top + 215, 295, 25), $"{exam.Title} 감독관 · {name}", 17, bold: true);
            ui.Text(new Rect(116, top + 248, 294, 21), $"{exam.Seconds}초 안에 보스 처치 · HP {Mathf.CeilToInt(boss.BaseMaxHealth * exam.HealthMultiplier):N0}",
                11, KnowledgeHudTheme.Teal, bold: true);
            ui.Text(new Rect(116, top + 276, 295, 39), KnowledgeChallengeProgression.Advice(exam.Boss), 11, KnowledgeHudTheme.Muted);
            SpecialRewardRow(top + 336, "첫 처치 보상", DungeonRewardText(exam.FirstReward));
            SpecialRewardRow(top + 372, "반복 처치 보상", DungeonRewardText(exam.RepeatReward));
            var canEnter = (int)selectedRaid <= permanent.RaidHighestAvailable;
            var condition = !unlocked ? $"해금 조건 · 오답노트 보관탑 {KnowledgeRaidRules.UnlockFloor}층 첫 돌파"
                : canEnter ? (first ? "첫 처치 시 다음 난이도가 열려요." : "처치할 때마다 반복 보상을 받아요.")
                : $"이전 난이도 {KnowledgeRaidRules.Get((RaidDifficulty)((int)selectedRaid - 1)).Title} 처치 후 해금";
            ui.Text(new Rect(29, top + 414, 392, 41), condition + "\n공방 조각은 장비 → 장신구에서 제작에 사용해요.", 11,
                canEnter ? KnowledgeHudTheme.Muted : KnowledgeHudTheme.Teal, TextAnchor.MiddleCenter);
            if (DungeonEntryButton(top + 474, $"{exam.Title} 레이드 무료 입장", permanent.CanEnterRaid(selectedRaid)))
                permanent.TryEnterRaid(selectedRaid, director.IsRunning);
            DrawDungeonEntryHint(top + 517, "혼자 입장 · 20초와 45초에 강화 카드 선택");
        }

        private void DrawRaidResult()
        {
            var difficulty = director.Dungeon.RaidDifficulty;
            var exam = KnowledgeRaidRules.Get(difficulty);
            var won = director.Phase == SurvivalPhase.Victory;
            var first = permanent.LastRaidFirstClear;
            var nextOpen = first && (int)difficulty < KnowledgeRaidRules.Count;
            var next = (RaidDifficulty)(nextOpen ? (int)difficulty + 1 : (int)difficulty);
            var top = height - 630;
            Dim();
            ui.PaperPanel(new Rect(16, top, 418, 515));
            ui.Text(new Rect(35, top + 22, 380, 24), director.Dungeon.Title, 14, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter, true);
            ui.Text(new Rect(35, top + 51, 380, 37), won ? "감독관을 쓰러뜨렸어요!" : "레이드 도전 종료",
                25, KnowledgeHudTheme.Ink, TextAnchor.MiddleCenter, true);
            var outcome = won ? "처치" : director.Player.IsAlive ? "시간 초과" : "쓰러짐";
            ui.Text(new Rect(34, top + 96, 382, 27), $"{RaidBossName(exam)} · {director.Elapsed:0.0}초 · {outcome}",
                13, KnowledgeHudTheme.Teal, TextAnchor.MiddleCenter, true);
            KnowledgeHudTheme.Frame(new Rect(34, top + 139, 382, 88), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            ui.Text(new Rect(46, top + 149, 358, 24), first ? "첫 처치 보상" : "이번에 받은 보상", 14, bold: true);
            ui.Text(new Rect(46, top + 181, 358, 34), won ? DungeonRewardText(permanent.LastDungeonReward) : "감독관을 처치하면 보상을 받아요.",
                13, KnowledgeHudTheme.Teal, bold: true);
            KnowledgeHudTheme.Frame(new Rect(34, top + 241, 382, 74), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            var status = nextOpen ? $"{KnowledgeRaidRules.Get(next).Title} 난이도 해금!"
                : first ? "최종 난이도까지 모두 토벌했어요!" : "장비를 정비하고 다시 도전할 수 있어요.";
            ui.Text(new Rect(46, top + 251, 358, 30), status, 15, KnowledgeHudTheme.Teal, bold: true);
            ui.Text(new Rect(46, top + 281, 358, 24), $"보유 공방 조각 {Money(permanent.WorkshopPieces)} · 무기 상자 {Money(permanent.ChestCount)}",
                11, KnowledgeHudTheme.Muted);
            var replay = nextOpen ? $"{KnowledgeRaidRules.Get(next).Title} 난이도 도전" : $"{exam.Title} 다시 도전";
            if (ui.Button(new Rect(34, top + 333, 382, 43), replay, primary: true, enabled: permanent.CanEnterRaid(next), size: 14))
                permanent.TryEnterRaid(next, false);
            if (ui.Button(new Rect(34, top + 388, 187, 38), "장신구 제작", size: 12))
            {
                equipmentSection = 4;
                selectedSupport = -1;
                OpenPage(Page.Equipment);
            }
            if (ui.Button(new Rect(229, top + 388, 187, 38), "무기 상자 열기", size: 12))
            {
                stationeryTab = 0;
                OpenPage(Page.Stationery);
            }
            if (ui.Button(new Rect(34, top + 439, 382, 37), "레이드 난이도 목록", size: 13))
            {
                selectedRaid = next;
                OpenDungeonMenu(5);
            }
        }
    }
}
