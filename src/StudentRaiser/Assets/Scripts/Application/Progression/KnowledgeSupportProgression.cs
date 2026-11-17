using System;

namespace StudentRaiser
{
    internal enum SupportSlot { Spirit, Wing, Pendant, Ring, Earring, Seal }
    internal enum SupportStat { Damage, Health, CriticalDamage, Count }

    internal readonly struct SupportItem
    {
        public readonly int Id, Tier, Style;
        public readonly SupportSlot Slot;
        public readonly SupportStat Stat;
        public readonly string Title;
        public SupportItem(int id, SupportSlot slot, int style, int tier, SupportStat stat, string title)
        { Id = id; Slot = slot; Style = style; Tier = tier; Stat = stat; Title = title; }
    }

    internal static class KnowledgeSupportCatalog
    {
        internal const int SlotCount = 6, BranchCount = 3, TierCount = 3, PoolSize = 9, Count = 26;
        internal static readonly string[] SlotTitles = { "정령", "날개", "펜던트", "반지", "귀걸이", "인장" };
        internal static readonly string[] TierTitles = { "일반", "희귀", "영웅" };
        internal static readonly string[] StatTitles = { "공격력", "최대 HP", "치명타 피해" };
        private static readonly SupportItem[] Items = Create();
        internal static bool Valid(int id) => (uint)id < Count;
        internal static SupportItem Get(int id) => Items[id];
        internal static bool IsSummon(SupportSlot slot) => slot == SupportSlot.Spirit || slot == SupportSlot.Wing;
        internal static int First(SupportSlot slot) => IsSummon(slot) ? (int)slot * PoolSize : 2 * PoolSize + ((int)slot - 2) * 2;
        internal static int ForSlot(SupportSlot slot) => IsSummon(slot) ? PoolSize : 2;
        internal static int PromoteTo(int id) => Valid(id) && IsSummon(Get(id).Slot) && Get(id).Tier < TierCount - 1 ? id + 1 : -1;

        private static SupportItem[] Create()
        {
            var items = new SupportItem[Count];
            var titles = new[,] { { "분필콩", "잉크방울", "초록싹" }, { "종이접기 날개", "잉크결 날개", "새싹잎 날개" } };
            var stats = new[,] { { SupportStat.Damage, SupportStat.Damage, SupportStat.Health },
                { SupportStat.Health, SupportStat.Damage, SupportStat.CriticalDamage } };
            for (var slot = 0; slot < 2; slot++)
            for (var style = 0; style < BranchCount; style++)
            for (var tier = 0; tier < TierCount; tier++)
            {
                var id = slot * PoolSize + style * TierCount + tier;
                items[id] = new SupportItem(id, (SupportSlot)slot, style, tier, stats[slot, style],
                    tier == 0 ? titles[slot, style] : (tier == 1 ? "빛나는 " : "별빛 ") + titles[slot, style]);
            }
            var accessories = new[] { "연필깎이 펜던트", "황동 호루라기 펜던트", "고무링 반지", "나뭇잎 반지",
                "잉크방울 귀걸이", "자수정 귀걸이", "합격 인장", "도서부 인장" };
            var accessoryStats = new[] { SupportStat.Damage, SupportStat.Damage, SupportStat.Health, SupportStat.Health,
                SupportStat.Damage, SupportStat.Damage, SupportStat.Damage, SupportStat.CriticalDamage };
            for (var i = 0; i < accessories.Length; i++)
            {
                var id = 2 * PoolSize + i;
                items[id] = new SupportItem(id, (SupportSlot)(2 + i / 2), i / 2, i % 2, accessoryStats[i], accessories[i]);
            }
            return items;
        }
    }

    public sealed partial class SurvivalPermanentProgression
    {
        internal const int SupportGuarantee = 50;
        internal long WorkshopPieces => wallet.workshopPieces;
        internal long SpiritTickets => wallet.spiritTickets;
        internal long WingTickets => wallet.wingTickets;
        internal int SupportKillsTowardTicket => wallet.supportKillRemainder;
        internal (int Tickets, int Pieces) LastSupportReward { get; private set; }
        private readonly int[] appliedSupportEquipment = new int[KnowledgeSupportCatalog.SlotCount];
        private readonly double[] supportEffects = new double[(int)SupportStat.Count];

        internal int SupportCopies(int id) => KnowledgeSupportCatalog.Valid(id) ? wallet.supportCopies[id] : 0;
        internal int SupportTicks(int id) => KnowledgeSupportCatalog.Valid(id) ? wallet.supportTicks[id] : 0;
        internal int SupportAwakening(int id) => KnowledgeSupportCatalog.Valid(id) ? wallet.supportAwakening[id] : 0;
        internal int SupportEquipped(SupportSlot slot) => wallet.supportEquipped[(int)slot] - 1;
        internal int AppliedSupportEquipped(SupportSlot slot) => appliedSupportEquipment[(int)slot] - 1;
        internal int SupportMisses(SupportSlot slot) => KnowledgeSupportCatalog.IsSummon(slot) ? wallet.supportPity[(int)slot] : 0;
        internal int SupportAwakeningLimit(int id) => AwakeningLimit(KnowledgeSupportCatalog.Get(id).Slot);
        private static int AwakeningLimit(SupportSlot slot) => slot == SupportSlot.Spirit ? 3 : slot == SupportSlot.Wing ? 10 : 0;
        internal int SupportCap(int id) => SupportCap(KnowledgeSupportCatalog.Get(id), SupportAwakening(id));
        private static int SupportCap(SupportItem item, int awake) => item.Slot == SupportSlot.Wing ? 200 + 100 * awake
            : item.Slot == SupportSlot.Spirit ? 300 + 300 * awake : 1000;

        internal bool CanEquipSupport(int id) => CanTransact && SupportCopies(id) > 0;
        internal bool TryToggleSupport(int id)
        {
            if (!CanEquipSupport(id)) return false;
            var slot = KnowledgeSupportCatalog.Get(id).Slot;
            var next = wallet;
            next.supportEquipped = WithSupportValue(next.supportEquipped, (int)slot, SupportEquipped(slot) == id ? 0 : id + 1);
            SaveWallet(next);
            return true;
        }

        internal GrowthQuote QuoteSupport(int id, GrowthPurchaseSize size)
        {
            if (SupportCopies(id) == 0) return default;
            var item = KnowledgeSupportCatalog.Get(id);
            return QuoteGrowth(SupportTicks(id), SupportCap(id), WorkshopPieces, size, item.Tier + 1, 1, CanTransact);
        }
        internal bool TryEnhanceSupport(int id, GrowthPurchaseSize size)
        {
            var quote = QuoteSupport(id, size);
            if (!quote.CanBuy) return false;
            var next = wallet;
            next.workshopPieces -= quote.Cost;
            next.supportTicks = WithSupportValue(next.supportTicks, id, SupportTicks(id) + quote.Ticks);
            SaveWallet(next);
            return true;
        }
        internal double SupportEffect(int id, int additionalTicks = 0)
        {
            var item = KnowledgeSupportCatalog.Get(id);
            return (item.Tier + 1) * .015d + .0001d * (SupportTicks(id) + additionalTicks) + .003d * SupportAwakening(id);
        }
        internal const double SupportOwnedRatio = .25d;

        private double SupportBonus(SupportStat stat) => supportEffects[(int)stat];
        private void RecalculateSupportEffects()
        {
            Array.Clear(supportEffects, 0, supportEffects.Length);
            for (var id = 0; id < KnowledgeSupportCatalog.Count; id++)
            {
                if (SupportCopies(id) == 0) continue;
                var item = KnowledgeSupportCatalog.Get(id);
                var weight = SupportEquipped(item.Slot) == id ? 1d : 0d;
                if (KnowledgeSupportCatalog.IsSummon(item.Slot)) weight += SupportOwnedRatio;
                supportEffects[(int)item.Stat] += SupportEffect(id) * weight;
            }
        }

        internal const int SupportAwakenCopies = 4;
        internal bool CanAwakenSupport(int id) => CanTransact && SupportCopies(id) > SupportAwakenCopies
            && SupportAwakening(id) < SupportAwakeningLimit(id);
        internal bool TryAwakenSupport(int id)
        {
            if (!CanAwakenSupport(id)) return false;
            var next = wallet;
            next.supportCopies = WithSupportValue(next.supportCopies, id, SupportCopies(id) - SupportAwakenCopies);
            next.supportAwakening = WithSupportValue(next.supportAwakening, id, SupportAwakening(id) + 1);
            SaveWallet(next);
            return true;
        }
        internal int SupportPromotionCost(int id) => KnowledgeSupportCatalog.Get(id).Tier == 0 ? 4 : 2;
        internal int MaxSupportPromotion(int id)
        {
            var target = KnowledgeSupportCatalog.PromoteTo(id);
            return target < 0 ? 0 : Math.Min(Math.Max(0, SupportCopies(id) - 1) / SupportPromotionCost(id), int.MaxValue - SupportCopies(target));
        }
        internal bool CanPromoteSupport(int id, int count) => CanTransact && count > 0 && count <= MaxSupportPromotion(id);
        internal bool TryPromoteSupport(int id, int count)
        {
            if (!CanPromoteSupport(id, count)) return false;
            var target = KnowledgeSupportCatalog.PromoteTo(id);
            var next = wallet;
            next.supportCopies = WithSupportValue(next.supportCopies, id, SupportCopies(id) - SupportPromotionCost(id) * count);
            next.supportCopies[target] += count;
            SaveWallet(next);
            return true;
        }

        internal int SupportCraftCost(int id) => KnowledgeSupportCatalog.Get(id).Tier == 0 ? 12 : 45;
        internal bool CanCraftSupport(int id) => CanTransact && KnowledgeSupportCatalog.Valid(id)
            && !KnowledgeSupportCatalog.IsSummon(KnowledgeSupportCatalog.Get(id).Slot) && SupportCopies(id) == 0
            && WorkshopPieces >= SupportCraftCost(id);
        internal bool TryCraftSupport(int id)
        {
            if (!CanCraftSupport(id)) return false;
            var next = wallet;
            next.workshopPieces -= SupportCraftCost(id);
            next.supportCopies = WithSupportValue(next.supportCopies, id, 1);
            SaveWallet(next);
            return true;
        }

        internal bool CanDrawSupport(SupportSlot slot, int count) => CanTransact && KnowledgeSupportCatalog.IsSummon(slot)
            && (count == 1 || count == 10 || count == 100 || count == 1000) && (slot == SupportSlot.Spirit ? SpiritTickets : WingTickets) >= count;
        internal bool TryDrawSupport(SupportSlot slot, int count, out (int[] Counts, int New, int Guaranteed) receipt)
        {
            receipt = default;
            if (!CanDrawSupport(slot, count)) return false;
            var next = wallet;
            next.supportCopies = (int[])next.supportCopies.Clone();
            next.supportPity = (int[])next.supportPity.Clone();
            if (slot == SupportSlot.Spirit) next.spiritTickets -= count;
            else next.wingTickets -= count;
            var counts = new int[KnowledgeSupportCatalog.PoolSize];
            var first = KnowledgeSupportCatalog.First(slot);
            var discovered = 0;
            var guarantees = 0;
            for (var i = 0; i < count; i++)
            {
                var roll = UnityEngine.Random.Range(0, 1000);
                var tier = roll < 820 ? 0 : roll < 990 ? 1 : 2;
                if (next.supportPity[(int)slot] == SupportGuarantee - 1 && tier == 0)
                {
                    tier = 1;
                    guarantees++;
                }
                next.supportPity[(int)slot] = tier > 0 ? 0 : next.supportPity[(int)slot] + 1;
                var index = UnityEngine.Random.Range(0, KnowledgeSupportCatalog.BranchCount) * KnowledgeSupportCatalog.TierCount + tier;
                var id = first + index;
                if (next.supportCopies[id] == 0) discovered++;
                if (next.supportCopies[id] < int.MaxValue) next.supportCopies[id]++;
                counts[index]++;
            }
            SaveWallet(next);
            receipt = (counts, discovered, guarantees);
            return true;
        }

        private void AwardSupport(ref Wallet next, bool main, bool cleared)
        {
            if (!main) return;
            var carried = next.supportKillRemainder;
            var kills = carried + (long)director.Kills;
            var tickets = (int)(kills / 15) + (cleared ? LastRunFirstClear ? 100 : 10 : 0);
            var pieces = (int)(kills / 5 - carried / 5) + (cleared ? 30 : 0);
            next.supportKillRemainder = (int)(kills % 15);
            LastSupportReward = (tickets, pieces);
            next.spiritTickets = AddSaturated(next.spiritTickets, tickets);
            next.wingTickets = AddSaturated(next.wingTickets, tickets);
            next.workshopPieces = AddSaturated(next.workshopPieces, pieces);
        }

        private static int[] WithSupportValue(int[] source, int index, int value)
        {
            var copy = (int[])source.Clone();
            copy[index] = value;
            return copy;
        }
        private void NormalizeSupportWallet(ref Wallet value)
        {
            value.supportCopies = NormalizeArray(value.supportCopies, KnowledgeSupportCatalog.Count);
            value.supportTicks = NormalizeArray(value.supportTicks, KnowledgeSupportCatalog.Count);
            value.supportAwakening = NormalizeArray(value.supportAwakening, KnowledgeSupportCatalog.Count);
            value.supportEquipped = NormalizeArray(value.supportEquipped, KnowledgeSupportCatalog.SlotCount);
            value.supportPity = NormalizeArray(value.supportPity, 2, SupportGuarantee - 1);
            value.workshopPieces = Math.Max(0, value.workshopPieces);
            value.spiritTickets = Math.Max(0, value.spiritTickets);
            value.wingTickets = Math.Max(0, value.wingTickets);
            value.supportKillRemainder = Math.Clamp(value.supportKillRemainder, 0, 14);
            for (var id = 0; id < KnowledgeSupportCatalog.Count; id++)
            {
                var item = KnowledgeSupportCatalog.Get(id);
                value.supportAwakening[id] = value.supportCopies[id] == 0 ? 0 : Math.Min(value.supportAwakening[id], AwakeningLimit(item.Slot));
                value.supportTicks[id] = value.supportCopies[id] == 0 ? 0 : Math.Min(value.supportTicks[id], SupportCap(item, value.supportAwakening[id]));
            }
            for (var slot = 0; slot < value.supportEquipped.Length; slot++)
            {
                var id = value.supportEquipped[slot] - 1;
                if (!KnowledgeSupportCatalog.Valid(id) || value.supportCopies[id] == 0 || (int)KnowledgeSupportCatalog.Get(id).Slot != slot)
                    value.supportEquipped[slot] = 0;
            }
            RecalculateSupportEffects();
        }
    }
}
