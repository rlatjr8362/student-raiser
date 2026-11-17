using System;
using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private int accessoryTab, spiritBranch, wingBranch, supportDetailTab, selectedSupport = -1;
        private GrowthPurchaseSize supportGrowthSize = GrowthPurchaseSize.One;
        private bool wingShop;
        private int supportReceiptSize;
        private (int[] Counts, int New, int Guaranteed) supportReceipt;
        private static readonly string[] SupportDetailTabs = { "성장", "각성", "승급" };
        private static readonly int[] SupportOpenSizes = { 1, 10, 100, 1000 };

        private void DrawSupportEquipment(float top)
        {
            var summon = equipmentSection != 4;
            var slot = (SupportSlot)(equipmentSection - 2);
            var branch = 0;
            if (summon)
            {
                ref var pick = ref (slot == SupportSlot.Spirit ? ref spiritBranch : ref wingBranch);
                for (var i = 0; i < KnowledgeSupportCatalog.BranchCount; i++)
                {
                    var item = KnowledgeSupportCatalog.Get(KnowledgeSupportCatalog.First(slot) + i * KnowledgeSupportCatalog.TierCount);
                    if (ui.Button(new Rect(26 + i * 135, top + 113, 128, 27), item.Title, selected: i == pick, size: 11)) pick = i;
                }
                branch = pick;
            }
            else
            {
                for (var i = 0; i < 4; i++)
                    if (ui.Button(new Rect(26 + i * 101, top + 113, 95, 27), KnowledgeSupportCatalog.SlotTitles[i + 2],
                        selected: accessoryTab == i, size: 11)) accessoryTab = i;
                slot = (SupportSlot)(accessoryTab + 2);
            }
            var first = KnowledgeSupportCatalog.First(slot) + branch * KnowledgeSupportCatalog.TierCount;
            var count = summon ? KnowledgeSupportCatalog.TierCount : KnowledgeSupportCatalog.ForSlot(slot);
            if (selectedSupport < first || selectedSupport >= first + count)
                selectedSupport = permanent.SupportEquipped(slot) >= first && permanent.SupportEquipped(slot) < first + count
                    ? permanent.SupportEquipped(slot) : first;
            for (var i = 0; i < count; i++) DrawSupportTile(new Rect(26, top + 147 + 44 * i, 398, 40), first + i);

            var id = selectedSupport;
            var itemSelected = KnowledgeSupportCatalog.Get(id);
            var equipped = permanent.SupportEquipped(slot);
            ui.Text(new Rect(29, top + 281, 389, 21),
                equipped < 0 ? "장착 중인 아이템 없음" : $"장착 중 · {KnowledgeSupportCatalog.Get(equipped).Title}", 11, KnowledgeHudTheme.Muted);
            if (summon)
                for (var i = 0; i < SupportDetailTabs.Length; i++)
                    if (ui.Button(new Rect(26 + i * 135, top + 307, 128, 28), SupportDetailTabs[i], selected: supportDetailTab == i, size: 12))
                        supportDetailTab = i;

            var owned = permanent.SupportCopies(id) > 0;
            var boxY = top + (summon ? 342 : 308);
            KnowledgeHudTheme.Frame(new Rect(26, boxY, 398, top + 449 - boxY), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            if (!owned)
            {
                var effect = permanent.SupportEffect(id);
                ui.Text(new Rect(38, boxY + 10, 374, 25), $"{itemSelected.Title} · {SupportStatText(itemSelected, effect)}", 14, bold: true);
                ui.Text(new Rect(38, boxY + 40, 374, 33), summon
                    ? $"보유 효과 {SupportStatText(itemSelected, effect * SurvivalPermanentProgression.SupportOwnedRatio)} · 문방구에서 무료 소환"
                    : $"공방 조각으로 확정 제작 · 보유 {Money(permanent.WorkshopPieces)}개\n본시험에서 누적 5마리마다 조각 1개, 통과하면 30개 추가", 11, KnowledgeHudTheme.Muted);
                if (summon)
                {
                    if (ui.Button(new Rect(26, top + 475, 398, 43), "문방구에서 소환하기", primary: true, size: 13))
                        OpenSupportShop(slot);
                }
                else if (ui.Button(new Rect(26, top + 475, 398, 43), $"제작하기 · 공방 조각 {permanent.SupportCraftCost(id)}개",
                    primary: true, enabled: permanent.CanCraftSupport(id), size: 13) && permanent.TryCraftSupport(id))
                    ShowNotice($"{itemSelected.Title} 제작 완료 · 직접 장착하세요");
                return;
            }
            if (summon && supportDetailTab == 1) { DrawSupportAwakening(top, boxY, id); return; }
            if (summon && supportDetailTab == 2) { DrawSupportPromotion(top, boxY, id); return; }
            DrawGrowthQuantities(top + 454, GearGrowthSizes, ref supportGrowthSize, 28);
            var quote = permanent.QuoteSupport(id, supportGrowthSize);
            var current = permanent.SupportEffect(id);
            var projected = permanent.SupportEffect(id, quote.Ticks);
            SupportEffectRow(boxY + 8, "장착 효과", itemSelected, current, projected);
            if (summon)
                SupportEffectRow(boxY + 36, "보유 효과", itemSelected, current * SurvivalPermanentProgression.SupportOwnedRatio,
                    projected * SurvivalPermanentProgression.SupportOwnedRatio);
            ui.Text(new Rect(38, boxY + (summon ? 67 : 42), 374, 26),
                $"공방 조각 {Money(permanent.WorkshopPieces)} · 강화 상한 {CapText(permanent.SupportCap(id))}"
                + (summon ? $" · 각성 +{permanent.SupportAwakening(id)}" : ""), 11, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(26, top + 488, 113, 43), equipped == id ? "해제하기" : "장착하기",
                selected: equipped == id, size: 12) && permanent.TryToggleSupport(id))
                ShowNotice(equipped == id ? "해제 예약 · 다음 시험에 적용" : "장착 예약 · 다음 시험에 적용");
            if (ui.Button(new Rect(147, top + 488, 277, 43), GrowthPriceLabel("강화", "공방 조각", quote, permanent.WorkshopPieces),
                primary: true, enabled: quote.CanBuy, size: 12) && permanent.TryEnhanceSupport(id, supportGrowthSize))
                ShowNotice($"{itemSelected.Title} +{permanent.SupportTicks(id) / 100m:0.00} · 다음 시험에 적용");
        }

        private void DrawSupportTile(Rect rect, int id)
        {
            var item = KnowledgeSupportCatalog.Get(id);
            var selected = id == selectedSupport;
            var count = permanent.SupportCopies(id);
            var equipped = permanent.SupportEquipped(item.Slot) == id;
            KnowledgeHudTheme.Frame(rect, selected ? KnowledgeHudTheme.Paper : KnowledgeHudTheme.Card,
                selected ? KnowledgeHudTheme.Gold : KnowledgeHudTheme.Line, selected ? 2 : 1);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) selectedSupport = id;
            KnowledgeSupportIcons.Draw(new Rect(rect.x + 8, rect.y + 3, 34, 34), id, count > 0);
            ui.Text(new Rect(rect.x + 51, rect.y, 224, 40), $"{item.Title}{(count > 0 ? $" +{permanent.SupportTicks(id) / 100m:0.00}" : "")}",
                12, bold: true);
            ui.Text(new Rect(rect.x + 261, rect.y, 126, 40), count == 0 ? "미보유"
                : $"{(equipped ? "장착" : KnowledgeSupportCatalog.TierTitles[item.Tier])}{(KnowledgeSupportCatalog.IsSummon(item.Slot) ? $" · 중복 {Money(count - 1)}" : "")}",
                10, equipped ? KnowledgeHudTheme.Teal : KnowledgeHudTheme.Muted, TextAnchor.MiddleRight);
        }

        private static string SupportStatText(SupportItem item, double value)
            => $"{KnowledgeSupportCatalog.StatTitles[(int)item.Stat]} +{value * 100d:0.###}{(item.Stat == SupportStat.CriticalDamage ? "%p" : "%")}";
        private void SupportEffectRow(float y, string label, SupportItem item, double before, double after)
        {
            KnowledgeHudTheme.Fill(new Rect(37, y, 375, 24), KnowledgeHudTheme.Paper);
            ui.Text(new Rect(44, y, 125, 24), label, 11, bold: true);
            ui.Text(new Rect(143, y, 261, 24), $"{SupportStatText(item, before)}{(after > before ? $" → +{after * 100d:0.###}{(item.Stat == SupportStat.CriticalDamage ? "%p" : "%")}" : "")}",
                12, KnowledgeHudTheme.Teal, TextAnchor.MiddleRight, true);
        }

        private void DrawSupportAwakening(float top, float boxY, int id)
        {
            var current = permanent.SupportAwakening(id);
            var max = permanent.SupportAwakeningLimit(id);
            var item = KnowledgeSupportCatalog.Get(id);
            var nextCap = permanent.SupportCap(id) + (current == max ? 0 : item.Slot == SupportSlot.Spirit ? 300 : 100);
            ui.Text(new Rect(38, boxY + 9, 374, 24), $"각성 +{current} → +{Math.Min(max, current + 1)} · 최대 {max}단계", 14, bold: true);
            ui.Text(new Rect(38, boxY + 40, 374, 24), $"강화 상한 {CapText(permanent.SupportCap(id))} → {CapText(nextCap)}", 12, KnowledgeHudTheme.Teal);
            ui.Text(new Rect(38, boxY + 70, 374, 24), $"같은 아이템 중복 {Money(permanent.SupportCopies(id) - 1)} / {SurvivalPermanentProgression.SupportAwakenCopies}", 11);
            if (ui.Button(new Rect(26, top + 475, 398, 43), current == max ? "최대 각성 달성" : "중복 4개로 각성하기",
                primary: true, enabled: permanent.CanAwakenSupport(id), size: 13) && permanent.TryAwakenSupport(id))
                ShowNotice($"{item.Title} 각성 +{current + 1} · 강화 상한 증가");
        }

        private void DrawSupportPromotion(float top, float boxY, int id)
        {
            var target = KnowledgeSupportCatalog.PromoteTo(id);
            var max = permanent.MaxSupportPromotion(id);
            ui.Text(new Rect(38, boxY + 10, 374, 26), target < 0 ? "최고 등급이에요" : $"다음 등급 · {KnowledgeSupportCatalog.Get(target).Title}", 14, bold: true);
            if (target < 0) return;
            ui.Text(new Rect(38, boxY + 42, 374, 23), $"중복 {permanent.SupportPromotionCost(id)}개당 다음 등급 1개 · 최대 {Money(max)}개 제작",
                11, KnowledgeHudTheme.Teal);
            ui.Text(new Rect(38, boxY + 68, 374, 23), "보유한 원본, 기존 강화와 장착은 유지돼요.", 11, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(26, top + 475, 194, 43), "1개 승급", primary: true, enabled: permanent.CanPromoteSupport(id, 1), size: 13)
                && permanent.TryPromoteSupport(id, 1))
                ShowNotice("다음 등급 1개 획득 · 직접 장착하세요");
            if (ui.Button(new Rect(230, top + 475, 194, 43), $"MAX · {Money(max)}개", enabled: permanent.CanPromoteSupport(id, max), size: 13)
                && permanent.TryPromoteSupport(id, max))
                ShowNotice($"다음 등급 {Money(max)}개 획득 · 직접 장착하세요");
        }

        private void OpenSupportShop(SupportSlot slot)
        {
            SetSupportShopSlot(slot == SupportSlot.Wing);
            stationeryTab = 3;
            OpenPage(Page.Stationery);
        }
        private void SetSupportShopSlot(bool wing)
        {
            if (wingShop == wing) return;
            wingShop = wing;
            supportReceipt = default;
        }

        private void DrawSupportShop(float top)
        {
            if (ui.Button(new Rect(26, top + 117, 195, 31), "정령 알", selected: !wingShop, size: 12)) SetSupportShopSlot(false);
            if (ui.Button(new Rect(229, top + 117, 195, 31), "날개 조각", selected: wingShop, size: 12)) SetSupportShopSlot(true);
            var slot = wingShop ? SupportSlot.Wing : SupportSlot.Spirit;
            KnowledgeHudTheme.Frame(new Rect(26, top + 160, 398, 78), KnowledgeHudTheme.Paper, KnowledgeHudTheme.Line);
            ui.Text(new Rect(39, top + 164, 365, 24), $"{(wingShop ? "날개" : "정령")} 소환권 {Money(wingShop ? permanent.WingTickets : permanent.SpiritTickets)}장",
                16, KnowledgeHudTheme.Teal, bold: true);
            ui.Text(new Rect(39, top + 189, 365, 23), "기본 확률 · 일반 82% / 희귀 17% / 영웅 1%", 11);
            ui.Text(new Rect(39, top + 211, 365, 22), $"희귀 이상 확정까지 · {permanent.SupportMisses(slot)} / {SurvivalPermanentProgression.SupportGuarantee}회",
                11, KnowledgeHudTheme.Muted);
            var first = KnowledgeSupportCatalog.First(slot);
            ui.Text(new Rect(27, top + 248, 397, 23), supportReceipt.Counts != null
                ? $"{supportReceiptSize:N0}회 결과 · 신규 {supportReceipt.New}종 · 중복 {supportReceiptSize - supportReceipt.New:N0}개 · 천장 {supportReceipt.Guaranteed}회"
                : "소환 목록 · 같은 등급 안에서 3종의 확률은 같아요", 12, bold: true);
            for (var i = 0; i < KnowledgeSupportCatalog.PoolSize; i++)
            {
                var item = KnowledgeSupportCatalog.Get(first + i);
                var x = 26 + i % 3 * 135;
                var y = top + 278 + i / 3 * 41;
                KnowledgeHudTheme.Frame(new Rect(x, y, 128, 38), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                KnowledgeSupportIcons.Draw(new Rect(x + 4, y + 4, 28, 28), item.Id, true);
                ui.Text(new Rect(x + 35, y, 90, 19), item.Title, 9, bold: true);
                ui.Text(new Rect(x + 35, y + 18, 90, 17), supportReceipt.Counts == null ? KnowledgeSupportCatalog.TierTitles[item.Tier]
                    : $"{supportReceipt.Counts[i]:N0}개 획득", 9, KnowledgeHudTheme.Teal);
            }
            for (var i = 0; i < SupportOpenSizes.Length; i++)
            {
                var quantity = SupportOpenSizes[i];
                if (ui.Button(new Rect(26 + i * 101, top + 410, 95, 36), $"{quantity:N0}회", primary: true,
                    enabled: permanent.CanDrawSupport(slot, quantity), size: 13)
                    && permanent.TryDrawSupport(slot, quantity, out supportReceipt))
                    supportReceiptSize = quantity;
            }
            ui.Text(new Rect(26, top + 450, 398, 37),
                $"본시험 누적 처치 {permanent.SupportKillsTowardTicket}/15 · 15마리마다 각 소환권 1장\n첫 통과 각 100장 · 반복 통과 각 10장 · 직접 장착",
                10, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            if (ui.Button(new Rect(26, top + 491, 398, 35), $"{KnowledgeSupportCatalog.SlotTitles[(int)slot]} 장비 보기", size: 12))
            {
                equipmentSection = wingShop ? 3 : 2;
                supportDetailTab = 0;
                selectedSupport = -1;
                if (supportReceipt.Counts != null)
                {
                    for (var i = 0; i < supportReceipt.Counts.Length; i++)
                    {
                        if (supportReceipt.Counts[i] == 0 || (selectedSupport >= 0
                            && KnowledgeSupportCatalog.Get(selectedSupport).Tier >= KnowledgeSupportCatalog.Get(first + i).Tier)) continue;
                        selectedSupport = first + i;
                    }
                    if (selectedSupport >= 0)
                    {
                        var style = KnowledgeSupportCatalog.Get(selectedSupport).Style;
                        if (wingShop) wingBranch = style; else spiritBranch = style;
                    }
                }
                OpenPage(Page.Equipment);
            }
        }
    }
}
