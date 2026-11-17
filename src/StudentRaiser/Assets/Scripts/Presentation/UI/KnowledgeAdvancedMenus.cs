using System;
using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private int studentGrowthTab, researchSize = 1, contractSize = 1, gearDetailTab, promotionCount = 1, skillMasteryIndex;
        private bool powerGuide, skillMastery, trainAllSkillPoints, dailyChallenge, dailyTasks;
        private Vector2 studentGrowthScroll;
        private WeaponFamily equipmentFilter;
        private static readonly string[] StudentTabs = { "능력치", "심화 훈련", "위인 계약", "내 정보" };
        private static readonly string[] GearTabs = { "강화", "각성", "승급", "보석" };
        private static readonly string[] EquipmentSections = { "무기", "책가방", "정령", "날개", "장신구" };
        private static readonly GrowthPurchaseSize[] GearGrowthSizes =
        {
            GrowthPurchaseSize.One, GrowthPurchaseSize.Ten, GrowthPurchaseSize.Hundred, GrowthPurchaseSize.Thousand, GrowthPurchaseSize.Maximum
        };
        private GrowthPurchaseSize gearGrowthSize = GrowthPurchaseSize.One;
        private static readonly string[] GemTitles = { "공격 보석", "체력 보석", "치명 보석" };
        private static readonly int[] ResearchQuantities = { 1, 10, 50, int.MaxValue }, ContractQuantities = { 1, 10, int.MaxValue };
        private static readonly RunUpgrade[] MasterySkills = RunBuildRules.Weapons;
        private int masteryPage;

        private void FourTabs(float y, string[] titles, ref int selected)
        {
            for (var i = 0; i < titles.Length; i++)
                if (ui.Button(new Rect(26 + i * 101, y, 95, 31), titles[i], selected: selected == i, size: 12)) selected = i;
        }

        private void DrawStudent(float top)
        {
            FourTabs(top + 70, StudentTabs, ref studentGrowthTab);
            if (studentGrowthTab == 3) { DrawStudentStats(top); return; }
            if (studentGrowthTab != 0) { DrawSideGrowth(top, studentGrowthTab == 2); return; }

            ui.Text(new Rect(28, top + 112, 208, 25), "학생 기본 능력치", 14, bold: true);
            ui.Text(new Rect(232, top + 112, 191, 25), $"보유 용돈  {Money(permanent.PocketMoney)}", 12,
                KnowledgeHudTheme.Teal, TextAnchor.MiddleRight, true);
            studentGrowthScroll = GUI.BeginScrollView(new Rect(26, top + 141, 398, 315), studentGrowthScroll,
                new Rect(0, 0, 377, SurvivalPermanentProgression.StudentStats.Length * 73));
            for (var i = 0; i < SurvivalPermanentProgression.StudentStats.Length; i++)
            {
                var stat = SurvivalPermanentProgression.StudentStats[i];
                var y = i * 73;
                var quote = permanent.QuoteTraining(stat, trainingPurchaseSize);
                var unlocked = permanent.StatUnlocked(stat);
                var flash = trainedStat == stat && Time.unscaledTime < growthFlashUntil;
                KnowledgeHudTheme.Frame(new Rect(0, y, 377, 65), flash ? KnowledgeHudTheme.Paper : KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                DrawStatArtwork(new Rect(5, y + 10, 43, 43), stat);
                ui.Text(new Rect(51, y + 3, 197, 23), $"{SurvivalPermanentProgression.StatTitle(stat)}  +{permanent.StudentLevelText(stat)}", 13, bold: true);
                var current = permanent.StatText(stat, permanent.StudentStatAt(stat));
                var next = permanent.StatText(stat, permanent.StudentStatAt(stat, quote.Ticks));
                ui.Text(new Rect(51, y + 30, 197, 25), quote.Ticks > 0 ? $"{current} → {next}" : current,
                    13, KnowledgeHudTheme.Teal);
                var label = unlocked ? GrowthPriceLabel("훈련", "용돈", quote, permanent.PocketMoney,
                    stat == StudentUpgrade.MoveSpeed ? .001m : .01m) : "본시험 2단계\n해금 필요";
                if (ui.Button(new Rect(252, y + 8, 115, 45), label, primary: true, enabled: quote.CanBuy, size: 11)
                    && permanent.TryTrain(stat, trainingPurchaseSize))
                {
                    trainedStat = stat;
                    growthFlashUntil = Time.unscaledTime + .8f;
                    ShowNotice($"{SurvivalPermanentProgression.StatTitle(stat)} +{permanent.StudentLevelText(stat)} · 다음 시험에 적용");
                }
            }
            GUI.EndScrollView();
            ui.Text(new Rect(28, top + 460, 395, 20), "기본 +0.01 · 이속 +0.001 (합산 최대 +20%) · 다음 시험 적용", 10, KnowledgeHudTheme.Muted);
            DrawGrowthQuantities(top + 486, GrowthPurchaseSizes, ref trainingPurchaseSize, 34);
        }

        private void DrawGrowthQuantities(float y, GrowthPurchaseSize[] options, ref GrowthPurchaseSize selected, float height)
        {
            for (var i = 0; i < options.Length; i++)
            {
                var size = options[i];
                if (ui.Button(new Rect(26 + i * 80, y, 78, height),
                    size == GrowthPurchaseSize.Maximum ? "MAX" : $"×{(int)size}", selected: selected == size, size: 12))
                    selected = size;
            }
        }

        private void DrawSideGrowth(float top, bool contract)
        {
            var bank = contract ? permanent.GoldMarks : permanent.ResearchCrystals;
            var currency = contract ? "금빛 표식" : "연구 결정";
            var select = contract ? contractSize : researchSize;
            ui.Text(new Rect(28, top + 113, 230, 25), contract ? "위인 계약" : $"심화 훈련 {Math.Min(10, permanent.ResearchStage)}단계", 16, bold: true);
            ui.Text(new Rect(253, top + 113, 170, 25), $"{currency} {Money(bank)}", 12, KnowledgeHudTheme.Teal, TextAnchor.MiddleRight);
            ui.Text(new Rect(28, top + 139, 395, 25), contract ? "미켈란젤로 보상 도전에서 금빛 표식 획득"
                : "다비드 보상 도전에서 결정 획득 · 세 능력치를 채우면 다음 단계", 10, KnowledgeHudTheme.Muted);
            for (var i = 0; i < (contract ? SurvivalPermanentProgression.ContractCount : SurvivalPermanentProgression.ResearchCount); i++)
            {
                var rank = contract ? permanent.ContractRank(i) : permanent.ResearchRank(i);
                var requested = select == int.MaxValue ? permanent.MaxSideGrowthPurchase(contract, i) : select;
                var count = permanent.SideGrowthCount(contract, i, requested);
                var cost = permanent.SideGrowthCost(contract, i, requested);
                var unit = contract ? .12 : .1;
                var y = top + 169 + i * 72;
                KnowledgeHudTheme.Frame(new Rect(26, y, 398, 64), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                ui.Item(new Rect(35, y + 10, 41, 41), 5);
                ui.Text(new Rect(84, y + 5, 191, 24), contract ? SurvivalPermanentProgression.ContractTitle(i)
                    : SurvivalPermanentProgression.ResearchTitle(i), 14, bold: true);
                ui.Text(new Rect(84, y + 30, 191, 24), $"{rank * unit:0.00}% → {(rank + count) * unit:0.00}%",
                    13, KnowledgeHudTheme.Teal);
                if (ui.Button(new Rect(286, y + 9, 127, 44), count == 0 ? "강화 가능 횟수 없음" : $"+{count}회\n{currency} {Money(cost)}",
                    enabled: count > 0 && bank >= cost, primary: true, size: 11) && permanent.TrySideGrowth(contract, i, requested))
                    ShowNotice("성장을 저장했어요 · 다음 시험에 적용");
            }
            var options = contract ? ContractQuantities : ResearchQuantities;
            for (var i = 0; i < options.Length; i++)
            {
                var count = options[i];
                var width = contract ? 135 : 101;
                if (!ui.Button(new Rect(26 + i * width, top + 465, width - 6, 33), count == int.MaxValue ? "MAX" : $"×{count}",
                    selected: select == count, size: 13)) continue;
                if (contract) contractSize = count; else researchSize = count;
            }
            if (ui.Button(new Rect(26, top + 505, 398, 24), "도전에서 재화 획득처 보기", size: 11))
            {
                selectedChallenge = contract ? 2 : 1;
                dungeonTab = 0;
                dailyTasks = false;
                dailyChallenge = true;
                OpenPage(Page.Challenges);
            }
        }

        private void DrawStudentStats(float top)
        {
            var builds = GetComponent<KnowledgeCombatBuild>();
            var power = permanent.NextTrialPower();
            KnowledgeHudTheme.Frame(new Rect(26, top + 115, 398, 96), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            ui.Text(new Rect(39, top + 120, 285, 23), "다음 시험 기준", 13, bold: true);
            if (ui.Button(new Rect(320, top + 121, 91, 24), powerGuide ? "수치 보기" : "계산 기준", size: 10)) powerGuide = !powerGuide;
            ui.Text(new Rect(39, top + 151, 173, 22), "기본 전투력", 11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(220, top + 151, 184, 22), "종합 전투력", 11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(39, top + 174, 173, 27), $"{power.Basic:N2}", 18, bold: true);
            ui.Text(new Rect(220, top + 174, 184, 27), $"{power.Total:N3}", 18, KnowledgeHudTheme.Teal, bold: true);

            if (powerGuide)
            {
                KnowledgeHudTheme.Frame(new Rect(26, top + 223, 398, 259), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                ui.Text(new Rect(39, top + 230, 370, 233),
                    "기본 = 연필 피해 × 평균 타격 배율\n\n평균 타격 배율은 치명타 확률·피해와 통찰타를 포함해요.\n\n종합 = 기본 + 배운 도구 중 상위 4개의 공격 기여 + 최대 HP × 0.02\n\n공격력은 기본 공격과 공격 도구에 함께 적용돼요. 전투력은 참고 수치이며 실제 생존에는 이동과 회피가 중요해요.",
                    14);
                return;
            }

            var pencil = permanent.NextTrialAttack(KnowledgeCombatBuild.PencilMultiplier(builds?.SelectedBuild ?? StudyBuild.Precision));
            var player = director.Player;
            StatsRow(top + 223, "연필 한 발 피해", $"{progression.Weapon.ExactDamage:0.##} → {pencil:0.##}");
            StatsRow(top + 260, "최대 체력", $"{player.ExactMaxHealth:0.##} → {permanent.NextTrialHealth:0.##}");
            StatsRow(top + 297, "무기 / 패시브", $"{1 + progression.ToolCount}/5 · {progression.PassiveCount}/6 · 진화 {progression.EvolutionCount}");
            StatsRow(top + 334, "치명타 확률 / 피해", $"{permanent.NextCriticalChance:0.##}% / {permanent.NextCriticalDamage:0.##}%");
            StatsRow(top + 371, "통찰타 확률 / 피해", $"{permanent.NextInsightChance:0.##}% / {permanent.NextInsightDamage:0.##}%");
            StatsRow(top + 408, "이동 속도",
                $"{(player.GetComponent<PlayerMovement>()?.MoveSpeed ?? 0):0.000} → {permanent.NextTrialMoveSpeed:0.000}");
            StatsRow(top + 445, "수집 반경", $"{progression.PickupRadius:0.##}");
            ui.Text(new Rect(33, top + 487, 382, 31), "화살표는 현재 시험 → 다음 시험 시작 수치예요.", 11, KnowledgeHudTheme.Muted);
        }

        private void StatsRow(float y, string title, string value)
        {
            KnowledgeHudTheme.Fill(new Rect(26, y, 398, 32), KnowledgeHudTheme.Card);
            ui.Text(new Rect(40, y, 178, 32), title, 13, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(224, y, 184, 32), value, 14, alignment: TextAnchor.MiddleRight, bold: true);
        }

        private static string GrowthPriceLabel(string action, string currency, SurvivalPermanentProgression.GrowthQuote quote, long balance,
            decimal tickSize = .01m)
        {
            if (quote.Ticks == 0 && quote.Cost == 0) return "강화 상한 도달";
            if (balance < quote.Cost) return $"{currency} {Money(quote.Cost)}\n{Money(quote.Cost - balance)} 부족";
            return $"{action} {Money(quote.Ticks)}회 · +{quote.Ticks * tickSize:0.00#}\n{currency} {Money(quote.Cost)}";
        }

        private void SelectEquipment(EquipmentId id)
        {
            selectedEquipmentId = id;
            promotionCount = 1;
        }

        private void DrawEquipment(float top)
        {
            for (var i = 0; i < EquipmentSections.Length; i++)
                if (ui.Button(new Rect(26 + i * 80, top + 70, 78, 35), EquipmentSections[i], selected: equipmentSection == i, size: 12))
                    equipmentSection = i;
            if (equipmentSection >= 2) { DrawSupportEquipment(top); return; }
            var equipmentBackpack = equipmentSection == 1;
            var slot = equipmentBackpack ? PermanentUpgrade.Backpack : PermanentUpgrade.Pencil;
            if (KnowledgeEquipmentCatalog.Get(selectedEquipmentId).Slot != slot) SelectEquipment(permanent.Equipped(slot));
            if (equipmentBackpack)
            {
                DrawEquipmentTile(new Rect(26, top + 145, 194, 56), EquipmentId.StarterBackpack);
                DrawEquipmentTile(new Rect(230, top + 145, 194, 56), EquipmentId.StudyBackpack);
            }
            else
            {
                for (var i = 0; i < 3; i++)
                {
                    var family = (WeaponFamily)i;
                    if (ui.Button(new Rect(26 + i * 135, top + 113, 128, 24), KnowledgeEquipmentCatalog.FamilyTitle(family),
                        selected: equipmentFilter == family, size: 10) && equipmentFilter != family)
                    {
                        equipmentFilter = family;
                        SelectEquipment(KnowledgeEquipmentCatalog.ForFamily(family)[0].Id);
                    }
                }
                if (KnowledgeEquipmentCatalog.Get(selectedEquipmentId).Family != equipmentFilter)
                    SelectEquipment(KnowledgeEquipmentCatalog.ForFamily(equipmentFilter)[0].Id);
                var pool = KnowledgeEquipmentCatalog.ForFamily(equipmentFilter);
                for (var i = 0; i < pool.Count; i++)
                    DrawEquipmentTile(new Rect(26 + i % 3 * 135, top + 145 + i / 3 * 61, 128, 55), pool[i].Id);
            }

            var id = selectedEquipmentId;
            var item = KnowledgeEquipmentCatalog.Get(id);
            var owned = permanent.IsOwned(id);
            var equipped = permanent.Equipped(slot) == id;
            var flash = enhancedEquipment == id && Time.unscaledTime < growthFlashUntil;
            ui.Text(new Rect(28, top + 269, 260, 19), $"장착 중 · {KnowledgeEquipmentCatalog.Get(permanent.Equipped(slot)).Title}",
                11, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(295, top + 268, 129, 20), "장착 장비 AUTO 설정", size: 10)) OpenPage(Page.Auto);
            FourTabs(top + 292, GearTabs, ref gearDetailTab);
            KnowledgeHudTheme.Frame(new Rect(26, top + 330, 398, 125), flash ? KnowledgeHudTheme.Paper : KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            ui.Text(new Rect(38, top + 334, 370, 25), owned ? $"{item.Title}  +{permanent.EquipmentLevel(id):0.00} · 재료 수량 {Money(permanent.Copies(id))}"
                : $"{item.Title} · {item.Rarity}", 14, bold: true);

            if (!owned)
            {
                ui.Text(new Rect(39, top + 371, 371, 39), item.Description, 11, KnowledgeHudTheme.Muted);
                ui.Text(new Rect(39, top + 411, 371, 26), $"장착 {item.EffectLabel} +{item.BaseBonus} · 획득 후 보유 효과 적용", 12, bold: true);
                if (ui.Button(new Rect(26, top + 464, 398, 43), "문방구에서 획득하기", primary: true, size: 14))
                {
                    stationeryTab = item.PurchaseCost > 0 ? 2 : 0;
                    if (item.IsWeapon) permanent.TrySelectWeaponFamily(item.Family);
                    OpenPage(Page.Stationery);
                }
                return;
            }

            switch (gearDetailTab)
            {
                case 1: DrawGearAwakening(top, id); break;
                case 2: DrawGearPromotion(top, id); break;
                case 3: DrawGearGems(top, id); break;
                default:
                    var quote = permanent.QuoteEquipment(id, gearGrowthSize);
                    DrawGearEffect(top + 363, "장착", item.EffectLabel, permanent.EquipmentBonus(id), permanent.NextEquipmentBonus(id, quote.Ticks), quote.Ticks > 0);
                    DrawGearEffect(top + 391, "보유", item.EffectLabel, permanent.EquipmentOwnedBonus(id), permanent.NextEquipmentOwnedBonus(id, quote.Ticks), quote.Ticks > 0);
                    ui.Text(new Rect(39, top + 422, 370, 23),
                        $"강화석 {Money(permanent.GearStones)} · 상한 {CapText(permanent.GearCap(id))} · 각성 +{permanent.GearAwakening(id)}",
                        10, KnowledgeHudTheme.Muted);
                    DrawGrowthQuantities(top + 451, GearGrowthSizes, ref gearGrowthSize, 25);
                    // Clicking a selector never acts on an earlier quantity from the same GUI event.
                    quote = permanent.QuoteEquipment(id, gearGrowthSize);
                    if (ui.Button(new Rect(26, top + 480, 112, 42), equipped ? "장착 중" : "장착하기", selected: equipped,
                        enabled: permanent.CanEquip(id), size: 13) && permanent.TryEquip(id))
                        ShowNotice($"{item.Title} 장착 선택 · 다음 시험에 적용");
                    if (ui.Button(new Rect(147, top + 480, 277, 42), GrowthPriceLabel("강화", "강화석", quote, permanent.GearStones),
                        primary: true, enabled: quote.CanBuy, size: 12) && permanent.TryEnhance(id, gearGrowthSize))
                        GearChanged(id, $"{item.Title} +{permanent.EquipmentLevel(id):0.00}");
                    break;
            }
        }

        private void GearChanged(EquipmentId id, string notice)
        {
            enhancedEquipment = id;
            growthFlashUntil = Time.unscaledTime + .8f;
            ShowNotice(notice);
        }

        private void DrawEquipmentTile(Rect rect, EquipmentId id)
        {
            var item = KnowledgeEquipmentCatalog.Get(id);
            var owned = permanent.IsOwned(id);
            var active = selectedEquipmentId == id;
            var equipped = permanent.Equipped(item.Slot) == id;
            var edge = item.Tier >= EquipmentRarity.Heroic ? (Color)new Color32(148, 102, 163, 255) : KnowledgeHudTheme.Line;
            KnowledgeHudTheme.Frame(rect, active ? KnowledgeHudTheme.Paper : KnowledgeHudTheme.Card,
                active ? KnowledgeHudTheme.Gold : edge, active ? 2 : 1);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) SelectEquipment(id);
            var previous = GUI.color;
            if (!owned) GUI.color = new Color(.65f, .65f, .65f, .50f);
            ui.Item(new Rect(rect.x + 3, rect.y + 6, 32, 32), item.ArtIndex);
            GUI.color = previous;
            ui.Text(new Rect(rect.x + 38, rect.y + 3, rect.width - 43, 24), item.Title, 10, bold: true);
            ui.Text(new Rect(rect.x + 38, rect.y + 26, rect.width - 43, 21), owned
                ? $"{(equipped ? "장착" : item.Rarity)} · {Money(permanent.Copies(id))}개" : $"{item.Rarity} · 미보유",
                9, equipped ? KnowledgeHudTheme.Teal : KnowledgeHudTheme.Muted);
            if (permanent.CanEnhance(id)) ui.Text(new Rect(rect.x + 4, rect.y + 37, 28, 14), "↑", 10,
                KnowledgeHudTheme.Teal, TextAnchor.MiddleCenter, true);
        }

        private void DrawGearEffect(float y, string kind, string stat, double current, double next, bool preview)
        {
            KnowledgeHudTheme.Fill(new Rect(37, y, 375, 25), KnowledgeHudTheme.Paper);
            ui.Text(new Rect(44, y, 55, 25), kind, 12, bold: true);
            ui.Text(new Rect(104, y, 123, 25), stat, 11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(225, y, 178, 25), preview ? $"+{current:0.00} → +{next:0.00}" : $"+{current:0.00}",
                13, KnowledgeHudTheme.Teal, TextAnchor.MiddleRight, true);
        }

        private static string CapText(int cap) => cap == int.MaxValue ? "제한 없음" : $"+{cap / 100m:0.00}";

        private void DrawGearAwakening(float top, EquipmentId id)
        {
            var stage = permanent.GearAwakening(id);
            var material = permanent.AwakeningMaterial(id);
            var cap = permanent.GearCap(id);
            var nextCap = stage + 1 >= SurvivalPermanentProgression.GearAwakeningLimit ? int.MaxValue : (int)Math.Min(int.MaxValue, cap + 50L);
            ui.Text(new Rect(39, top + 361, 372, 21), $"각성 +{stage} → +{Math.Min(stage + 1, 6)} · 강화 상한 {CapText(cap)} → {CapText(nextCap)}",
                11, KnowledgeHudTheme.Teal, bold: true);
            ui.Text(new Rect(39, top + 383, 372, 27), $"재료: {KnowledgeEquipmentCatalog.Get(material).Title} {permanent.Copies(material)} / 1 · 보유 체력 +0.70",
                10);
            ui.Text(new Rect(39, top + 415, 372, 23), $"잉크 {Money(permanent.AwakeningInk)} / {permanent.InkCost(id)} · 파편 {Money(permanent.AwakeningShards)} / {permanent.ShardCost(id)}",
                11, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(26, top + 464, 398, 42), stage >= 6 ? "최대 각성 달성" : "각성하기 · 본시험 2단계 / 장비 +0.25 필요",
                enabled: permanent.CanAwakenGear(id), primary: true, size: 12) && permanent.TryAwakenGear(id))
                GearChanged(id, $"각성 +{permanent.GearAwakening(id)} · 다음 시험에 적용");
        }

        private void DrawGearPromotion(float top, EquipmentId id)
        {
            var target = permanent.PromotionTarget(id);
            if (!target.HasValue)
            {
                ui.Text(new Rect(39, top + 365, 372, 72), "이 장비는 다음 등급으로 승급하지 않아요.\n강화, 각성, 보석으로 성장할 수 있어요.", 12);
                return;
            }
            var limit = permanent.PromotionMaximum(id);
            var count = Mathf.Clamp(promotionCount, 1, Math.Max(1, limit));
            ui.Text(new Rect(39, top + 361, 372, 27), $"같은 장비 {count * 4}개  →  {KnowledgeEquipmentCatalog.Get(target.Value).Title} {count}개",
                12, KnowledgeHudTheme.Teal, bold: true);
            ui.Text(new Rect(39, top + 390, 372, 25), $"최대 {Money(limit)}회 · 모아 둔 강화와 장착 상태는 보존돼요.", 10, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(39, top + 421, 47, 24), "−", enabled: count > 1, size: 12)) promotionCount = count - 1;
            ui.Text(new Rect(90, top + 421, 115, 24), $"{count}회", 13, alignment: TextAnchor.MiddleCenter);
            if (ui.Button(new Rect(210, top + 421, 47, 24), "+", enabled: count < limit, size: 12)) promotionCount = count + 1;
            if (ui.Button(new Rect(267, top + 421, 143, 24), "최대 수량", enabled: limit > 0, size: 11)) promotionCount = limit;
            if (ui.Button(new Rect(26, top + 464, 398, 42), limit == 0 ? "승급 재료 4개 필요" : $"{count}회 승급하기",
                enabled: limit > 0, primary: true, size: 13) && permanent.TryPromote(id, count))
                GearChanged(id, $"{KnowledgeEquipmentCatalog.Get(target.Value).Title} {count}개 획득 · 직접 장착");
        }

        private void DrawGearGems(float top, EquipmentId id)
        {
            var socket = permanent.GearSocket(id);
            var effect = SurvivalPermanentProgression.GemEffect(id) * 100d;
            ui.Text(new Rect(39, top + 361, 372, 24), socket == 0 ? "보석 슬롯 미개방" : socket == 1 ? "열린 슬롯 · 비어 있음"
                : $"장착: {GemTitles[socket - 2]} · 효과 +{effect:0.##}%", 12, KnowledgeHudTheme.Teal, bold: true);
            ui.Text(new Rect(39, top + 388, 372, 22), "무기나 책가방을 장착했을 때 보석 효과도 적용돼요.", 10, KnowledgeHudTheme.Muted);
            for (var i = 0; i < GemTitles.Length; i++)
                if (ui.Button(new Rect(38 + i * 125, top + 418, 119, 25), $"{GemTitles[i]}  {Money(permanent.Gems(i))}",
                    enabled: socket >= 1 && socket != i + 2 && permanent.Gems(i) > 0, selected: socket == i + 2, size: 10)
                    && permanent.TrySetGem(id, i)) GearChanged(id, $"{GemTitles[i]} 장착 · 다음 시험에 적용");
            if (socket == 0)
            {
                var cost = permanent.SlotPrice(id);
                if (ui.Button(new Rect(26, top + 464, 398, 42), $"슬롯 열기 · 강화석 {cost} / 보유 {Money(permanent.GearStones)}",
                    enabled: permanent.GearStones >= cost, primary: true, size: 12) && permanent.TryOpenSocket(id))
                    GearChanged(id, "보석 슬롯을 열었어요");
            }
            else if (ui.Button(new Rect(26, top + 464, 398, 42), socket > 1 ? "보석 빼기 · 재료함에 반환" : "위인 보상 도전에서 보석 획득",
                enabled: socket > 1, size: 12) && permanent.TrySetGem(id, -1)) GearChanged(id, "보석을 재료함에 돌려놓았어요");
        }

        private void DrawSkillMastery(float top)
        {
            ui.Text(new Rect(28, top + 113, 397, 25), $"영구 훈련 · 스킬 포인트 {Money(permanent.SkillPoints)}", 15, bold: true);
            var pages=(MasterySkills.Length+2)/3;
            if(ui.Button(new Rect(293,top+113,35,27),"<",enabled:masteryPage>0,size:11))masteryPage--;
            ui.Text(new Rect(333,top+113,40,27),$"{masteryPage+1}/{pages}",11);
            if(ui.Button(new Rect(382,top+113,35,27),">",enabled:masteryPage<pages-1,size:11))masteryPage++;
            for (var slot = 0; slot < 3; slot++)
            {
                var i=masteryPage*3+slot;if(i>=MasterySkills.Length)break;
                var x = 26 + slot * 135;
                if (ui.Button(new Rect(x, top + 150, 128, 49), $"{RunUpgradeCard.Get(MasterySkills[i]).Title}\n"
                    + (permanent.SkillDiscovered(i) ? $"Lv. {permanent.SkillRank(i)} / {permanent.SkillCap(i)}" : "첫 습득 필요"),
                    selected: skillMasteryIndex == i, size: 11)) skillMasteryIndex = i;
            }
            var index = skillMasteryIndex;
            var card = RunUpgradeCard.Get(MasterySkills[index]);
            var unlocked = permanent.SkillDiscovered(index);
            var training = permanent.SkillTrainCount(index, trainAllSkillPoints);
            var rank = permanent.SkillRank(index);
            var awake = permanent.SkillAwakening(index);
            var material = permanent.SkillMaterial(index);
            KnowledgeHudTheme.Frame(new Rect(26, top + 214, 398, 219), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            DrawRunArtwork(new Rect(38, top + 222, 59, 59), MasterySkills[index]);
            ui.Text(new Rect(109, top + 220, 301, 25), $"{card.Title} · 자동 발동",
                14, bold: true);
            ui.Text(new Rect(109, top + 248, 301, 38), card.Effect, 11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(40, top + 290, 370, 34), unlocked
                ? $"영구 추가 피해 +{SurvivalPermanentProgression.SkillBonus(rank, awake):0.00} → +{SurvivalPermanentProgression.SkillBonus(rank + training, awake):0.00}\n현재 각성 +{awake} · 스킬 상한 {permanent.SkillCap(index)}"
                : "본시험에서 이 스킬을 한 번 배우면 영구 훈련이 열려요. 매 시험에서 실제 발동하려면 해당 카드를 다시 골라야 해요.",
                11);
            ui.Text(new Rect(40, top + 327, 370, 32), $"각성 재료: {KnowledgeEquipmentCatalog.Get(material).Title} {permanent.Copies(material)} / 4\n"
                + (index == 0 ? "각성 효과: 샤프 관통 폭 증가" : index == 1 ? "각성 효과: 표식 대상 +1" : index==2 ? "각성 효과: 파동 피해 +2" : "각성 효과: 해당 도구 영구 보너스 증가")
                + " · 스킬 상한 +10", 10, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(40, top + 366, 171, 29), trainAllSkillPoints ? "포인트 모두 사용 ON" : "포인트 모두 사용 OFF",
                selected: trainAllSkillPoints, size: 10)) trainAllSkillPoints = !trainAllSkillPoints;
            if (ui.Button(new Rect(220, top + 363, 190, 34), $"영구 훈련 +{training}", primary: true, enabled: training > 0, size: 12)
                && permanent.TryTrainSkill(index, trainAllSkillPoints)) ShowNotice("스킬 훈련 완료 · 다음 시험부터 적용");
            if (ui.Button(new Rect(40, top + 397, 370, 26), awake >= 3 ? "최대 각성" : "중복 장비 4개로 각성",
                enabled: permanent.CanAwakenSkill(index), size: 11) && permanent.TryAwakenSkill(index))
                ShowNotice("스킬 각성 완료 · 다음 시험에 적용");
            ui.Text(new Rect(28, top + 445, 395, 47), "본시험 스테이지 최초 클리어 시 포인트 1개.\n모든 도구는 자원 소모 없이 고유 주기로 발동해요.",
                11, KnowledgeHudTheme.Muted);
        }

        private static readonly string[] TaskTitles = { "본시험에서 문제 60개 해결", "한 판에서 레벨 5 도달", "오늘 위인 보상 도전 통과" };
        private void DrawDailyTasks(float top)
        {
            ui.Text(new Rect(28, top + 114, 390, 23), "오늘의 과제 · 무료 상자 최대 100개", 16, bold: true);
            ui.Text(new Rect(28, top + 140, 390, 23), "시험이 끝나면 진행도를 기록해요. 매일 한국 시간 자정에 갱신돼요.", 10, KnowledgeHudTheme.Muted);
            var available = false;
            for (var i = 0; i < SurvivalPermanentProgression.TaskCount; i++)
            {
                var y = top + 177 + i * 85;
                var progress = permanent.TaskProgress(i);
                var goal = SurvivalPermanentProgression.TaskGoal(i);
                var boxes = SurvivalPermanentProgression.TaskBoxes(i);
                var claimed = permanent.TaskClaimed(i);
                var ready = permanent.CanClaimTask(i);
                available |= ready;
                KnowledgeHudTheme.Frame(new Rect(26, y, 398, 76), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                ui.Text(new Rect(39, y + 7, 262, 23), TaskTitles[i], 14, bold: true);
                ui.Bar(new Rect(39, y + 38, 230, 11), (float)progress / goal, KnowledgeHudTheme.Teal, $"{progress}/{goal}");
                ui.Text(new Rect(39, y + 54, 230, 17), $"무료 상자 {boxes}개", 11, KnowledgeHudTheme.Teal);
                if (ui.Button(new Rect(289, y + 18, 122, 42), claimed ? "받기 완료" : ready ? "받기" : "진행 중",
                    primary: ready, enabled: ready, size: 12))
                    ShowTaskReceipt(permanent.ClaimTasks(i));
            }
            if (ui.Button(new Rect(26, top + 447, 398, 41), "완료한 과제 보상 모두 받기", enabled: available, primary: true, size: 13))
                ShowTaskReceipt(permanent.ClaimTasks(-1));
            if (ui.Button(new Rect(26, top + 499, 398, 31), "문방구에서 상자 열기", size: 12))
            {
                stationeryTab = 0;
                OpenPage(Page.Stationery);
            }
        }

        private void ShowTaskReceipt(int count)
        {
            if (count > 0) ShowNotice($"오늘의 과제 · 무료 상자 +{count}");
        }
    }
}
