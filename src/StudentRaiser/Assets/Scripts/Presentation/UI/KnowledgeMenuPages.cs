using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private bool skillPassive;
        private int equipmentSection;
        private EquipmentId selectedEquipmentId = EquipmentId.StarterPencil;
        private RunUpgrade selectedSkill = RunUpgrade.Sharp;
        private int selectedChallenge;
        private bool challengeAbandonConfirm;
        private Vector2 skillScroll;
        private string shopReceipt;
        private EquipmentId? receivedEquipment;
        private StudentUpgrade? trainedStat;
        private EquipmentId? enhancedEquipment;
        private float growthFlashUntil;
        private GrowthPurchaseSize trainingPurchaseSize = GrowthPurchaseSize.One;
        private static readonly GrowthPurchaseSize[] GrowthPurchaseSizes =
        {
            GrowthPurchaseSize.One, GrowthPurchaseSize.Hundred, GrowthPurchaseSize.FiveHundred, GrowthPurchaseSize.Thousand, GrowthPurchaseSize.Maximum
        };

        private static bool IsActiveSkill(RunUpgrade skill) => RunUpgradeCard.Get(skill).Kind==RunCardKind.Weapon;

        private void DrawSkills(float top)
        {
            DrawSkillTabs(top);
            if (skillMastery) { DrawSkillMastery(top); return; }
            if (skillBuilds) { DrawCombatBuilds(top); return; }
            if (IsActiveSkill(selectedSkill) == skillPassive)
                selectedSkill = skillPassive ? RunUpgrade.Power : RunUpgrade.Sharp;
            ui.Text(new Rect(28, top + 112, 394, 22), $"무기 {1 + progression.ToolCount}/5 · 패시브 {progression.PassiveCount}/6 (보조·공부법 합산)", 11, KnowledgeHudTheme.Muted);
            var count = 0;
            for (var index = 0; index < RunUpgradeCard.Count; index++)
                if (IsActiveSkill((RunUpgrade)index) != skillPassive) count++;
            var viewport = new Rect(26, top + 140, 398, 205);
            skillScroll = GUI.BeginScrollView(viewport, skillScroll, new Rect(0, 0, 375, Mathf.Max(205, count * 96)), false, false);
            var rowIndex = 0;
            for (var index = 0; index < RunUpgradeCard.Count; index++)
            {
                var skill = (RunUpgrade)index;
                if (IsActiveSkill(skill) == skillPassive) continue;
                var card = RunUpgradeCard.Get(skill);
                var row = new Rect(0, rowIndex * 96, 375, 90);
                var selected = selectedSkill == skill;
                KnowledgeHudTheme.Frame(row, selected ? new Color32(255, 246, 216, 255) : KnowledgeHudTheme.Card,
                    selected ? KnowledgeHudTheme.Gold : KnowledgeHudTheme.Line, selected ? 2 : 1);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none)) selectedSkill = skill;
                DrawRunArtwork(new Rect(8, row.y + 15, 54, 54), skill);
                ui.Text(new Rect(73, row.y + 5, 225, 24), card.Title, 13, bold: true);
                var locked = card.Requires.HasValue && progression.GetRank(card.Requires.Value) == 0;
                ui.Text(new Rect(73, row.y + 30, 289, 39), card.Effect, 11, KnowledgeHudTheme.Muted);
                ui.Text(new Rect(73, row.y + 71, 289, 14), locked
                    ? $"선행: {RunUpgradeCard.Get(card.Requires.Value).Title} · 아직 미습득" : UpgradeKindLabel(card.Kind),
                    9, locked ? KnowledgeHudTheme.Red : KnowledgeHudTheme.Teal);
                var ownedLevel = progression.GetOwnedLevel(skill);
                ui.Text(new Rect(301, row.y + 5, 61, 24), $"Lv. {ownedLevel}", 12,
                    ownedLevel > 0 ? KnowledgeHudTheme.Teal : KnowledgeHudTheme.Muted, TextAnchor.MiddleRight, true);
                rowIndex++;
            }
            GUI.EndScrollView();
            var chosen = RunUpgradeCard.Get(selectedSkill);
            KnowledgeHudTheme.Frame(new Rect(26, top + 358, 398, 105), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            DrawRunArtwork(new Rect(38, top + 367, 58, 58), selectedSkill);
            ui.Text(new Rect(108, top + 364, 300, 25), chosen.Title, 17, bold: true);
            ui.Text(new Rect(108, top + 390, 300, 37), chosen.Effect, 11);
            var prerequisite = chosen.Requires.HasValue
                ? $"선행: {RunUpgradeCard.Get(chosen.Requires.Value).Title} · {(progression.GetRank(chosen.Requires.Value) > 0 ? "충족" : "아직 미습득")}"
                : "선행 조건 없이 강화 선택에 등장해요";
            var cap = chosen.MaxRank == int.MaxValue ? "제한 없음" : chosen.MaxRank.ToString();
            ui.Text(new Rect(39, top + 429, 369, 27), IsActiveSkill(selectedSkill)
                ? progression.RecipeText(selectedSkill)
                : $"{prerequisite}\n최대 단계 {cap} · 현재 {progression.GetRank(selectedSkill)}", 10, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(26, top + 477, 250, 42), "자동 선택 우선순위 편집", primary: true, size: 13))
                progression.SetEditingPriority(true);
            if (ui.Button(new Rect(286, top + 477, 138, 42), "자동 선택 설정", size: 12)) OpenPage(Page.Auto);
        }

        private static string UpgradeKindLabel(RunCardKind kind) => kind switch
        {
            RunCardKind.Weapon => "자동으로 발동하는 전투 도구",
            RunCardKind.WeaponUpgrade => "배운 전투 도구 강화",
            RunCardKind.Support => "이번 시험의 능력치 강화",
            RunCardKind.Study => "조건에 따라 적용되는 공부법",
            RunCardKind.Evolution => "재료를 갖추면 선택할 수 있는 진화",
            RunCardKind.Recovery => "즉시 체력 회복",
            _ => "기본 연필 공격 강화"
        };

        private void DrawEquipmentShop(float top)
        {
            ui.Text(new Rect(28, top + 113, 394, 24), "가격을 확인하고 구매하세요 · 구매 후 직접 장착", 11, KnowledgeHudTheme.Muted);
            var row = 0;
            foreach (var item in KnowledgeEquipmentCatalog.All)
            {
                if (item.PurchaseCost <= 0) continue;
                var rect = new Rect(26, top + 148 + row * 117, 398, 104);
                KnowledgeHudTheme.Frame(rect, KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                ui.Item(new Rect(rect.x + 9, rect.y + 14, 65, 69), item.ArtIndex);
                ui.Text(new Rect(rect.x + 83, rect.y + 9, 177, 24), item.Title, 15, bold: true);
                ui.Text(new Rect(rect.x + 83, rect.y + 35, 177, 21), item.Rarity, 10, KnowledgeHudTheme.Muted);
                ui.Text(new Rect(rect.x + 83, rect.y + 61, 177, 28),
                    $"{(item.Slot == PermanentUpgrade.Pencil ? "피해" : "체력")} +{item.BaseBonus}", 18, bold: true);
                var owned = permanent.IsOwned(item.Id);
                var duplicateBag = owned && item.Id == EquipmentId.StudyBackpack;
                if (ui.Button(new Rect(rect.xMax - 117, rect.y + 19, 105, 63),
                    duplicateBag ? $"각성용 구매\n{item.PurchaseCost:N0} 용돈" : owned ? "보유 중\n장비 보기" : $"구매하기\n{item.PurchaseCost:N0} 용돈",
                    primary: !owned || duplicateBag, enabled: (owned && !duplicateBag) || permanent.CanPurchase(item.Id), size: 12))
                {
                    if (owned && !duplicateBag) InspectEquipment(item.Id);
                    else if (permanent.TryPurchase(item.Id))
                    {
                        receivedEquipment = item.Id;
                        shopReceipt = $"{item.Title} 구매 완료 · 장비 메뉴에서 직접 장착하세요";
                        ShowNotice(shopReceipt);
                    }
                }
                row++;
            }
            KnowledgeHudTheme.Frame(new Rect(26, top + 394, 398, 65), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            ui.Text(new Rect(40, top + 402, 370, 22), "기본 몽당연필과 책가방은 이미 가지고 있어요", 12, bold: true);
            ui.Text(new Rect(40, top + 428, 370, 21), "구매해도 자동으로 교체되지 않아요. 강화 단계도 각각 보존돼요.", 10, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(26, top + 477, 398, 42), receivedEquipment.HasValue ? "방금 얻은 장비 확인" : "나의 장비 확인", size: 13))
                InspectEquipment(receivedEquipment ?? permanent.Equipped(PermanentUpgrade.Pencil));
        }

        private void InspectEquipment(EquipmentId id)
        {
            SelectEquipment(id);
            gearDetailTab = 0;
            equipmentSection = KnowledgeEquipmentCatalog.Get(id).Slot == PermanentUpgrade.Backpack ? 1 : 0;
            if (equipmentSection == 0) equipmentFilter = KnowledgeEquipmentCatalog.Get(id).Family;
            OpenPage(Page.Equipment);
        }

        private void DrawChallenges(float top)
        {
            var challenges = GetComponent<KnowledgeChallengeProgression>();
            if (challenges == null) return;
            var difficulty = GetComponent<KnowledgeDifficultyProgression>();
            var nextStage = difficulty != null ? difficulty.Stage : 1;
            if (ui.Button(new Rect(26, top + 70, 64, 35), "메인 시험", selected: dungeonTab == 0 && !dailyTasks && selectedChallenge == 0, size: 11))
            { dungeonTab = 0; dailyTasks = false; selectedChallenge = 0; challengeAbandonConfirm = false; dailyChallenge = false; }
            if (ui.Button(new Rect(93, top + 70, 64, 35), "위인 도전", selected: dungeonTab == 0 && !dailyTasks && selectedChallenge != 0, size: 11))
            { dungeonTab = 0; dailyTasks = false; if (selectedChallenge == 0) selectedChallenge = 1; challengeAbandonConfirm = false; }
            if (ui.Button(new Rect(160, top + 70, 64, 35), "일일과제", selected: dungeonTab == 0 && dailyTasks, size: 11))
            { dungeonTab = 0; dailyTasks = true; challengeAbandonConfirm = false; }
            if (ui.Button(new Rect(227, top + 70, 64, 35), "보관탑", selected: dungeonTab == 1, size: 11))
                SelectDungeonTab(1);
            if (ui.Button(new Rect(294, top + 70, 64, 35), permanent.FarmAwakened ? "압수품" : "분실물", selected: dungeonTab == 2, size: 11))
                SelectDungeonTab(2);
            if (ui.Button(new Rect(361, top + 70, 63, 35), "특별시험", selected: dungeonTab >= 3, size: 11) && dungeonTab < 3)
                SelectDungeonTab(3);
            if (dungeonTab == 1) { DrawTowerMenu(top); return; }
            if (dungeonTab == 2) { DrawFarmMenu(top); return; }
            if (dungeonTab >= 3) { DrawSpecialExamMenu(top); return; }
            if (dailyTasks) { DrawDailyTasks(top); return; }
            var bossTab = selectedChallenge != 0;
            if (bossTab)
            {
                for (var index = 1; index <= 4; index++)
                {
                    var rect = new Rect(26 + ((index - 1) % 2) * 204, top + 120 + ((index - 1) / 2) * 39, 194, 33);
                    if (ui.Button(rect, "", selected: selectedChallenge == index, size: 12))
                    { selectedChallenge = index; challengeAbandonConfirm = false; }
                    ui.Sprite(new Rect(rect.x + 7, rect.y + 3, 29, 27), challenges.Artwork((KnowledgeChallenge)index));
                    ui.Text(new Rect(rect.x + 42, rect.y, rect.width - 49, rect.height),
                        KnowledgeChallengeProgression.Title((KnowledgeChallenge)index).Split('·')[0].Trim(), 12,
                        selectedChallenge == index ? KnowledgeHudTheme.Paper : KnowledgeHudTheme.Ink, TextAnchor.MiddleCenter, true);
                }
            }
            else
            {
                KnowledgeHudTheme.Frame(new Rect(26, top + 120, 398, 72), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                ui.Item(new Rect(38, top + 127, 55, 55), 5);
                ui.Text(new Rect(105, top + 127, 302, 25), $"오답노트 {nextStage}페이지", 17, bold: true);
                ui.Text(new Rect(105, top + 157, 167, 24), $"최고 돌파 {difficulty?.HighestClearedPage ?? 0}페이지", 11, KnowledgeHudTheme.Muted);
                if (ui.Button(new Rect(283, top + 155, 59, 29), "−", enabled: difficulty != null && nextStage > 1, size: 18)
                    && difficulty.TrySelectStage(nextStage - 1)) ShowNotice($"{difficulty.Stage}페이지 선택 · 이전 페이지 복습 가능");
                if (ui.Button(new Rect(354, top + 155, 59, 29), "+", enabled: difficulty != null && nextStage < difficulty.HighestStage, size: 18)
                    && difficulty.TrySelectStage(nextStage + 1)) ShowNotice($"{difficulty.Stage}페이지로 선택");
            }
            var chosen = (KnowledgeChallenge)selectedChallenge;
            var eligible = bossTab && permanent.CanEarnDaily(chosen);
            if (!eligible) dailyChallenge = false;
            KnowledgeHudTheme.Frame(new Rect(26, top + 207, 398, 151), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            var textX = bossTab ? 119 : 40;
            var textWidth = bossTab ? 290 : 370;
            if (bossTab) ui.Sprite(new Rect(35, top + 222, 73, 115), challenges.Artwork(chosen));
            ui.Text(new Rect(textX, top + 214, textWidth, 25),
                $"{KnowledgeChallengeProgression.Title(chosen).Split('·')[0].Trim()} · {nextStage}페이지", 18, bold: true);
            ui.Text(new Rect(textX, top + 244, textWidth, 37), dailyChallenge ? "잡몹 없이 위인과 싸워 오늘의 성장 재료를 얻으세요."
                : KnowledgeChallengeProgression.Description(chosen), 11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(textX, top + 285, textWidth, 31), KnowledgeChallengeProgression.Advice(chosen), 11);
            var firstClear = !permanent.HasClaimedStageChestReward(nextStage);
            var rewardText = bossTab ? dailyChallenge ? "오늘 보상 · " + SurvivalPermanentProgression.DailyReward(chosen)
                : permanent.DailyClaimed(chosen) ? "오늘 보상 수령 완료 · 연습은 무제한"
                : !eligible ? $"오답노트 {(int)chosen}페이지 해금 시 보상 도전 가능"
                : "연습은 보상 없음 · 아래에서 오늘 보상 도전 선택"
                : KnowledgeChallengeProgression.RewardText(chosen) + "\n"
                    + $"{(firstClear ? "페이지 첫 통과" : "복습 통과")} · 상자 {(firstClear ? KnowledgeChestRules.FirstClearChests : KnowledgeChestRules.RepeatClearChests)}개"
                    + $" + 상자 경험치 {(firstClear ? KnowledgeChestRules.FirstClearXP : KnowledgeChestRules.RepeatClearXP)}";
            ui.Text(new Rect(textX, top + 319, textWidth, 34), rewardText, 10, KnowledgeHudTheme.Teal, bold: true);
            var best = challenges.BestSeconds(chosen);
            ui.Text(new Rect(30, top + 361, 390, 34),
                $"보스 체력 ×{KnowledgeDifficultyProgression.HealthMultiplier(nextStage):0.##} · 공격 ×{KnowledgeDifficultyProgression.DamageMultiplier(nextStage):0.##}\n"
                + $"누적 통과 {challenges.Wins(chosen)}회 · 종합 최고 {(best > 0 ? best.ToString("0.0") + "초" : "없음")}",
                10, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            if (bossTab)
            {
                if (ui.Button(new Rect(26, top + 398, 193, 36), "위인 연습", selected: !dailyChallenge, size: 12))
                { dailyChallenge = false; challengeAbandonConfirm = false; }
                if (ui.Button(new Rect(231, top + 398, 193, 36), "오늘 보상 도전", selected: dailyChallenge, enabled: eligible, size: 12))
                { dailyChallenge = true; challengeAbandonConfirm = false; }
            }
            else if (ui.Button(new Rect(26, top + 398, 398, 36), "다음 시험으로 선택", enabled: challenges.SelectedChallenge != chosen,
                size: 13) && challenges.TrySelect(chosen)) ShowNotice("다음 시험으로 선택했어요");
            var startText = director.IsRunning
                ? challengeAbandonConfirm ? "현재 시험을 포기하고 시작" : "지금 이 시험 시작하기"
                : "선택한 시험 시작";
            if (ui.Button(new Rect(26, top + 451, 398, 43), startText, primary: true, size: 14))
            {
                if (director.IsRunning && !challengeAbandonConfirm) challengeAbandonConfirm = true;
                else if (challenges.TrySelect(chosen, dailyChallenge) && challenges.TryStartSelected(director.IsRunning))
                    challengeAbandonConfirm = false;
            }
            ui.Text(new Rect(28, top + 499, 394, 30), challengeAbandonConfirm
                ? "진행 중인 시험 보상·이번 판 강화는 사라집니다. 한 번 더 눌러 시작해요."
                : $"현재: {KnowledgeChallengeProgression.Title(challenges.ActiveChallenge)} · 선택은 다음 시험에 적용",
                10, challengeAbandonConfirm ? KnowledgeHudTheme.Red : KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
        }

        private void ResultGrowthLink(Rect rect, bool student)
        {
            KnowledgeHudTheme.Frame(rect, KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            if (student) ui.Portrait(new Rect(rect.x + 9, rect.y + 12, 60, 63));
            else ui.Item(new Rect(rect.x + 9, rect.y + 12, 60, 63), 1);
            ui.Text(new Rect(rect.x + 77, rect.y + 11, 180, 24), student ? "학생 훈련" : "장비 강화", 16, bold: true);
            ui.Text(new Rect(rect.x + 77, rect.y + 40, 179, 35), student
                ? $"집중력 {permanent.StudentLevel(StudentUpgrade.Focus):0.00} · 체력 {permanent.StudentLevel(StudentUpgrade.Stamina):0.00}\n학생에게 계속 남는 능력"
                : $"무기 +{permanent.Level(PermanentUpgrade.Pencil):0.00} · 가방 +{permanent.Level(PermanentUpgrade.Backpack):0.00}\n보유 강화석 {Money(permanent.GearStones)}", 11, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(rect.xMax - 111, rect.y + 17, 99, 55), student ? "훈련하기" : "장비 보기", primary: true, size: 13))
                OpenPage(student ? Page.Student : Page.Equipment);
        }
    }
}

