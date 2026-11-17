using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private int stationeryTab;
        private ChestOpenResult chestReceipt;
        private EquipmentId? exchangeReceiptItem;
        private int exchangeReceiptCost;
        private bool chestReceiptOpen;
        private Vector2 chestReceiptScroll, stampExchangeScroll;
        private static readonly string[] StationeryTabs = { "무기 뽑기", "도장 교환", "장비 구매", "정령·날개" };
        private int[] chestReceiptCounts, chestReceiptDuplicates, chestReceiptGuaranteed;

        private void DrawStationery(float top)
        {
            for (var index = 0; index < StationeryTabs.Length; index++)
                if (ui.Button(new Rect(26 + index * 101, top + 70, 95, 35), StationeryTabs[index],
                    selected: stationeryTab == index, size: 12)) stationeryTab = index;
            if (stationeryTab == 2) { DrawEquipmentShop(top); return; }
            if (stationeryTab == 3) { DrawSupportShop(top); return; }
            DrawChestStatus(top);
            DrawWeaponFamilySelection(top);
            if (stationeryTab == 1) DrawStampExchange(top);
            else DrawChestOpening(top);
        }

        private void DrawChestStatus(float top)
        {
            KnowledgeHudTheme.Frame(new Rect(26, top + 116, 398, 74), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            var level = permanent.ChestLevel;
            var awake = permanent.ChestAwakening;
            ui.Text(new Rect(38, top + 121, 215, 25), $"상자 Lv. {level} · 각성 +{awake}", 16, bold: true);
            ui.Text(new Rect(244, top + 123, 167, 23), $"상자 {Money(permanent.ChestCount)} · 도장 {Money(permanent.Stamps)}",
                11, KnowledgeHudTheme.Teal, TextAnchor.MiddleRight, true);
            var maxLevel = level == KnowledgeChestRules.MaximumLevel;
            var next = maxLevel ? permanent.NextChestAwakeningXP : permanent.NextChestLevelXP;
            var start = KnowledgeChestRules.LevelStartXP(level) + (maxLevel ? 300L * awake : 0L);
            var progress = next == 0 ? 1f : Mathf.Clamp01((permanent.ChestXP - start) / (float)(next - start));
            ui.Bar(new Rect(38, top + 149, 373, 8), progress, KnowledgeHudTheme.Teal);
            ui.Text(new Rect(38, top + 163, 245, 19), next == 0 ? "최고 각성 달성"
                : $"누적 경험치 {permanent.ChestXP:N0} / {next:N0} · {(maxLevel ? "각성" : "다음 레벨")}", 10, KnowledgeHudTheme.Muted);
            if (maxLevel && ui.Button(new Rect(296, top + 161, 115, 22), "상자 각성", enabled: permanent.CanAwakenChest, size: 10)
                && permanent.TryAwakenChest()) ShowNotice($"상자 각성 +{permanent.ChestAwakening} · 높은 등급 확률 증가");
        }
        private void DrawWeaponFamilySelection(float top)
        {
            for (var index = 0; index < 3; index++)
            {
                var family = (WeaponFamily)index;
                if (ui.Button(new Rect(26 + index * 135, top + 201, 128, 31),
                    KnowledgeEquipmentCatalog.FamilyTitle(family), selected: permanent.SelectedWeaponFamily == family,
                    size: 12) && permanent.TrySelectWeaponFamily(family))
                    ShowNotice($"{KnowledgeEquipmentCatalog.FamilyTitle(family)} 계열 선택 · 장착은 그대로");
            }
        }

        private void DrawChestOpening(float top)
        {
            ui.Text(new Rect(28, top + 236, 394, 20), "선택 계열의 기본 확률 · 천장 발동 시 희귀 이상", 10, KnowledgeHudTheme.Muted);
            var pool = KnowledgeEquipmentCatalog.ForFamily(permanent.SelectedWeaponFamily);
            for (var i = 0; i < pool.Count; i++)
            {
                var item = pool[i];
                var y = top + 258 + i * 23;
                KnowledgeHudTheme.Fill(new Rect(26, y, 398, 21), KnowledgeHudTheme.Card);
                ui.Item(new Rect(33, y + 1, 22, 20), item.ArtIndex);
                ui.Text(new Rect(62, y, 238, 21), $"{item.Title} · {item.Rarity}", 11, bold: i >= 3);
                ui.Text(new Rect(278, y, 59, 21), permanent.IsOwned(item.Id) ? $"{Money(permanent.Copies(item.Id))}개" : "—", 9,
                    KnowledgeHudTheme.Muted, TextAnchor.MiddleRight);
                ui.Text(new Rect(346, y, 66, 21), $"{permanent.ChancePercent(item.Tier):0.##}%", 12,
                    KnowledgeHudTheme.Teal, TextAnchor.MiddleRight, true);
            }
            var unlocked = permanent.ChestLevel >= 3;
            var misses = permanent.ChestMisses;
            ui.Text(new Rect(28, top + 400, 395, 20), unlocked
                ? $"선택 계열 천장 · 희귀 미획득 {misses} / {KnowledgeChestRules.GuaranteeCount}"
                : "상자 Lv. 3부터 계열별 희귀 확정 천장이 열려요.", 11, KnowledgeHudTheme.Teal, bold: true);
            if (unlocked) ui.Bar(new Rect(28, top + 423, 395, 6), (float)misses / KnowledgeChestRules.GuaranteeCount, KnowledgeHudTheme.Teal);
            for (var i = 0; i < OpenSizes.Length; i++)
            {
                var count = OpenSizes[i];
                if (ui.Button(new Rect(26 + i * 80, top + 441, 78, 37), $"{count:N0}회", primary: true,
                    enabled: permanent.CanOpenChests(count), size: 12)) OpenChestBatch(count);
            }
            ui.Text(new Rect(28, top + 486, 395, 37),
                "개봉당 경험치 1 · 도장 1 (중복이면 3) · 중복은 승급 재료\n시험 첫 통과 100개 · 반복 통과 10개 · 직접 개봉·장착",
                10, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
        }

        private static readonly int[] OpenSizes = { 1, 10, 30, 100, 1000 };
        private void OpenChestBatch(int count)
        {
            if (!permanent.TryOpenChests(count, out var result)) return;
            chestReceipt = result;
            exchangeReceiptItem = null;
            chestReceiptScroll = Vector2.zero;
            // Prefer the most recent new item for inspection, without changing equipment.
            EquipmentId? latestNew = null;
            chestReceiptCounts = new int[KnowledgeEquipmentCatalog.Count];
            chestReceiptDuplicates = new int[KnowledgeEquipmentCatalog.Count];
            chestReceiptGuaranteed = new int[KnowledgeEquipmentCatalog.Count];
            foreach (var entry in result.Entries)
            {
                chestReceiptCounts[(int)entry.Item]++;
                if (entry.Duplicate) chestReceiptDuplicates[(int)entry.Item]++;
                if (entry.Guaranteed) chestReceiptGuaranteed[(int)entry.Item]++;
                if (!entry.Duplicate) latestNew = entry.Item;
            }
            receivedEquipment = latestNew ?? result.Entries[result.Entries.Count - 1].Item;
            shopReceipt = $"상자 {result.Count}개 개봉 · 도장 +{result.StampsEarned}";
            chestReceiptOpen = true;
        }

        private void DrawStampExchange(float top)
        {
            var pool = KnowledgeEquipmentCatalog.ForFamily(permanent.SelectedWeaponFamily);
            stampExchangeScroll = GUI.BeginScrollView(new Rect(26, top + 241, 398, 244), stampExchangeScroll,
                new Rect(0, 0, 377, pool.Count * 64));
            for (var i = 0; i < pool.Count; i++)
            {
                var item = pool[i];
                var cost = permanent.ExchangeCost(item.Id);
                var y = i * 64;
                KnowledgeHudTheme.Frame(new Rect(0, y, 377, 56), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                ui.Item(new Rect(8, y + 8, 40, 40), item.ArtIndex);
                ui.Text(new Rect(56, y + 3, 190, 22), item.Title, 14, bold: true);
                ui.Text(new Rect(56, y + 26, 190, 22), $"{item.Rarity} · 보유 수량 {Money(permanent.Copies(item.Id))}개",
                    10, KnowledgeHudTheme.Muted);
                if (ui.Button(new Rect(255, y + 8, 111, 40), permanent.Stamps < cost ? $"도장 {Money(cost - permanent.Stamps)} 부족"
                    : $"확정 교환\n도장 {cost}", primary: true, enabled: permanent.CanExchange(item.Id), size: 11))
                    ExchangeChestItem(item.Id);
            }
            GUI.EndScrollView();
            ui.Text(new Rect(30, top + 492, 390, 32), "원하는 장비나 승급용 중복을 확정 교환할 수 있어요.\n새 장비는 직접 장착합니다.",
                10, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
        }
        private void ExchangeChestItem(EquipmentId id)
        {
            var cost = permanent.ExchangeCost(id);
            if (!permanent.TryExchange(id)) return;
            chestReceipt = null;
            exchangeReceiptItem = id;
            exchangeReceiptCost = cost;
            chestReceiptScroll = Vector2.zero;
            receivedEquipment = id;
            shopReceipt = $"{KnowledgeEquipmentCatalog.Get(id).Title} 확정 교환 · 도장 {cost} 사용";
            chestReceiptOpen = true;
        }

        private void DrawChestReceipt()
        {
            Dim();
            var top = (height - 630) * .5f;
            ui.PaperPanel(new Rect(15, top, 420, 630));
            var exchange = exchangeReceiptItem.HasValue;
            ui.Text(new Rect(34, top + 20, 382, 32), exchange ? "원하는 학용품을 얻었어요!" : "학용품 상자를 열었어요!",
                23, KnowledgeHudTheme.Ink, TextAnchor.MiddleCenter, true);
            ui.Text(new Rect(34, top + 61, 382, 36), exchange
                ? $"도장 {exchangeReceiptCost} 사용 · 남은 도장 {Money(permanent.Stamps)}"
                : $"{KnowledgeEquipmentCatalog.FamilyTitle(chestReceipt.Family)} {chestReceipt.Count}개 · 도장 +{chestReceipt.StampsEarned}\n"
                    + $"상자 Lv. {chestReceipt.LevelBefore} → {chestReceipt.LevelAfter} · 남은 상자 {Money(permanent.ChestCount)}",
                12, KnowledgeHudTheme.Teal, TextAnchor.MiddleCenter, true);
            var single = !exchange && chestReceipt.Count == 1;
            if (exchange || single)
            {
                var entry = single ? chestReceipt.Entries[0] : default;
                var item = KnowledgeEquipmentCatalog.Get(exchange ? exchangeReceiptItem.Value : entry.Item);
                KnowledgeHudTheme.Frame(new Rect(34, top + 118, 382, 342), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                ui.Item(new Rect(139, top + 146, 172, 173), item.ArtIndex);
                ui.Text(new Rect(48, top + 334, 354, 31), item.Title, 23,
                    KnowledgeHudTheme.Ink, TextAnchor.MiddleCenter, true);
                ui.Text(new Rect(48, top + 375, 354, 30), $"{item.Rarity} · {item.EffectLabel} +{item.BaseBonus}", 13,
                    KnowledgeHudTheme.Teal, TextAnchor.MiddleCenter);
                ui.Text(new Rect(48, top + 413, 354, 30), exchange ? "장비 메뉴에서 직접 장착할 수 있어요"
                    : $"{(entry.Duplicate ? "중복 획득" : "새 장비")} · 도장 +{entry.StampsEarned} · 상자 Lv. {entry.ChestLevel}{(entry.Guaranteed ? " · 천장" : "")}", 12,
                    KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            }
            else
            {
                var viewport = new Rect(34, top + 116, 382, 346);
                chestReceiptScroll = GUI.BeginScrollView(viewport, chestReceiptScroll,
                    new Rect(0, 0, 359, 346), false, false);
                var row = 0;
                var pool = KnowledgeEquipmentCatalog.ForFamily(chestReceipt.Family);
                for (var index = pool.Count - 1; index >= 0; index--)
                {
                    var item = pool[index];
                    var count = chestReceiptCounts[(int)item.Id];
                    if (count == 0) continue;
                    var duplicate = chestReceiptDuplicates[(int)item.Id];
                    var guaranteed = chestReceiptGuaranteed[(int)item.Id];
                    var rect = new Rect(0, row++ * 54, 359, 49);
                    KnowledgeHudTheme.Frame(rect, KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                    ui.Item(new Rect(9, rect.y + 6, 37, 37), item.ArtIndex);
                    ui.Text(new Rect(57, rect.y + 4, 195, 22), item.Title, 13, bold: true);
                    ui.Text(new Rect(57, rect.y + 26, 195, 17),
                        $"{item.Rarity} · 중복 {duplicate:N0}{(guaranteed > 0 ? $" · 천장 {guaranteed}" : "")}", 10, KnowledgeHudTheme.Muted);
                    ui.Text(new Rect(254, rect.y + 4, 94, 39),
                        $"{count:N0}개{(count > duplicate ? "\n새 장비" : "")}", 11,
                        count == duplicate ? KnowledgeHudTheme.Muted : KnowledgeHudTheme.Teal, TextAnchor.MiddleRight, true);
                }
                GUI.EndScrollView();
            }
            ui.Text(new Rect(34, top + 475, 382, 33),
                "장착한 장비와 전투 조합은 그대로입니다.\n새 장비는 직접 장착하고 다음 시험부터 사용하세요.", 11,
                KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            if (ui.Button(new Rect(34, top + 522, 382, 42), "장비에서 직접 장착하기", primary: true, size: 14))
            {
                chestReceiptOpen = false;
                InspectEquipment(receivedEquipment ?? permanent.Equipped(PermanentUpgrade.Pencil));
            }
            if (ui.Button(new Rect(34, top + 576, 382, 31), "문방구로 돌아가기", size: 12)) chestReceiptOpen = false;
        }
    }
}

