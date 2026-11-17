using System;
using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    public static class KnowledgeChestRules
    {
        public const int MaximumLevel = 5;
        public const int MaximumAwakening = 20;
        public const int GuaranteeCount = 60;
        public const int FirstClearChests = 100;
        public const int RepeatClearChests = 10;
        public const int FirstClearXP = 20;
        public const int RepeatClearXP = 5;
        private static readonly int[] Thresholds = { 0, 50, 150, 350, 700 };
        private static readonly int[,] Chances =
        {
            { 7500, 2300, 180, 18, 2, 0 }, { 6500, 3000, 440, 52, 7, 1 },
            { 5500, 3500, 865, 115, 17, 3 }, { 4500, 4000, 1250, 210, 34, 6 },
            { 3500, 4500, 1500, 395, 85, 20 }
        };
        private static readonly int[] AwakeningBias = { -35, 0, 20, 10, 4, 1 };

        public static int LevelForXP(long xp)
        {
            for (var index = Thresholds.Length - 1; index > 0; index--)
                if (xp >= Thresholds[index]) return index + 1;
            return 1;
        }
        public static long LevelStartXP(int level) => Thresholds[Mathf.Clamp(level, 1, MaximumLevel) - 1];
        // Zero indicates the highest level; XP itself remains cumulative.
        public static long NextLevelXP(int level) => level >= MaximumLevel ? 0 : Thresholds[Mathf.Clamp(level, 1, MaximumLevel - 1)];
        public static int ChanceBasisPoints(int level, EquipmentRarity rarity, int awakening = 0)
        {
            if ((int)rarity < 0 || (int)rarity >= Chances.GetLength(1)) return 0;
            level = Mathf.Clamp(level, 1, MaximumLevel);
            return Chances[level - 1, (int)rarity] + (level == MaximumLevel
                ? Mathf.Clamp(awakening, 0, MaximumAwakening) * AwakeningBias[(int)rarity] : 0);
        }
        public static EquipmentRarity RollTier(int level, int ticket, int awakening = 0)
        {
            if (ticket < 0 || ticket >= 10000) throw new ArgumentOutOfRangeException(nameof(ticket));
            for (var index = 0; index < Chances.GetLength(1); index++)
            {
                ticket -= ChanceBasisPoints(level, (EquipmentRarity)index, awakening);
                if (ticket < 0) return (EquipmentRarity)index;
            }
            throw new InvalidOperationException("Chest odds do not sum to 10000.");
        }
        public static int ExchangeCost(EquipmentRarity rarity) => rarity switch
        {
            EquipmentRarity.Common => 5, EquipmentRarity.Fine => 20, EquipmentRarity.Rare => 60,
            EquipmentRarity.Heroic => 160, EquipmentRarity.Legendary => 400, EquipmentRarity.Mythic => 1000, _ => 0
        };
    }

    public readonly struct ChestOpenEntry
    {
        public EquipmentId Item { get; }
        public bool Duplicate { get; }
        public int StampsEarned { get; }
        public int ChestLevel { get; }
        public bool Guaranteed { get; }
        internal ChestOpenEntry(EquipmentId item, bool duplicate, int stampsEarned, int chestLevel, bool guaranteed)
        { Item = item; Duplicate = duplicate; StampsEarned = stampsEarned; ChestLevel = chestLevel; Guaranteed = guaranteed; }
    }

    public sealed class ChestOpenResult
    {
        public IReadOnlyList<ChestOpenEntry> Entries { get; }
        public int Count => Entries.Count;
        public int LevelBefore { get; }
        public int LevelAfter { get; }
        public int StampsEarned { get; }
        public WeaponFamily Family { get; }
        internal ChestOpenResult(ChestOpenEntry[] entries, int before, int after, int stamps, WeaponFamily family)
        { Entries = Array.AsReadOnly(entries); LevelBefore = before; LevelAfter = after; StampsEarned = stamps; Family = family; }
    }

    // Shares the existing wallet document: rewards, ownership and currency commit together.
    public sealed partial class SurvivalPermanentProgression
    {
        private readonly double[] appliedWeaponDamage = new double[3];
        public long ChestCount => wallet.chestCount;
        public long ChestXP => wallet.chestXP;
        public int ChestLevel => KnowledgeChestRules.LevelForXP(ChestXP);
        public long Stamps => wallet.stamps;
        public WeaponFamily SelectedWeaponFamily => wallet.selectedWeaponFamily;
        public long NextChestLevelXP => KnowledgeChestRules.NextLevelXP(ChestLevel);
        public int LastRunChestReward { get; private set; }
        public int LastRunChestXP { get; private set; }
        public bool LastRunFirstClear { get; private set; }
        public bool ChestSystemAvailable
        {
            get
            {
                var builds = GetComponent<KnowledgeCombatBuild>();
                var difficulty = GetComponent<KnowledgeDifficultyProgression>();
                return builds != null && builds.isActiveAndEnabled && difficulty != null && difficulty.isActiveAndEnabled;
            }
        }
        public double ChancePercent(EquipmentRarity rarity) => KnowledgeChestRules.ChanceBasisPoints(ChestLevel, rarity, ChestAwakening) / 100d;
        public int ChestAwakening => wallet.chestAwakening;
        public long NextChestAwakeningXP => ChestAwakening >= KnowledgeChestRules.MaximumAwakening ? 0L
            : KnowledgeChestRules.LevelStartXP(KnowledgeChestRules.MaximumLevel) + 300L * (ChestAwakening + 1);
        public int ChestMisses => wallet.chestMisses[(int)SelectedWeaponFamily];
        public bool CanAwakenChest => CanTransact && ChestSystemAvailable && ChestLevel == KnowledgeChestRules.MaximumLevel
            && NextChestAwakeningXP > 0 && ChestXP >= NextChestAwakeningXP;
        public bool TryAwakenChest()
        {
            if (!CanAwakenChest) return false;
            var next = wallet;
            next.chestAwakening++;
            SaveWallet(next);
            return true;
        }
        public double AppliedFamilyDamageBonus(WeaponFamily family)
            => KnowledgeEquipmentCatalog.IsValidFamily(family) ? appliedWeaponDamage[(int)family] : 0;

        public double FamilyDamageBonus(WeaponFamily family)
        {
            var equipped = Equipped(PermanentUpgrade.Pencil);
            var bonus = KnowledgeEquipmentCatalog.Get(equipped).Family == family ? EquipmentBonus(equipped) : 0;
            foreach (var item in KnowledgeEquipmentCatalog.ForFamily(family))
                bonus += EquipmentOwnedBonus(item.Id);
            return bonus;
        }

        public bool TrySelectWeaponFamily(WeaponFamily family)
        {
            if (!CanTransact || !ChestSystemAvailable || !KnowledgeEquipmentCatalog.IsValidFamily(family)) return false;
            if (SelectedWeaponFamily == family) return true;
            var next = wallet;
            next.selectedWeaponFamily = family;
            SaveWallet(next);
            return true;
        }

        public bool CanOpenChests(int count) => CanTransact && ChestSystemAvailable
            && (count == 1 || count == 10 || count == 30 || count == 100 || count == 1000) && ChestCount >= count;

        public bool TryOpenChests(int count, out ChestOpenResult result)
        {
            result = null;
            if (!CanOpenChests(count)) return false;
            var next = wallet;
            next.equipmentCopies = (int[])next.equipmentCopies.Clone();
            next.chestMisses = (int[])next.chestMisses.Clone();
            var family = next.selectedWeaponFamily;
            var familyIndex = (int)family;
            var pool = KnowledgeEquipmentCatalog.ForFamily(family);
            var levelBefore = KnowledgeChestRules.LevelForXP(next.chestXP);
            var entries = new ChestOpenEntry[count];
            var stampsEarned = 0;
            for (var index = 0; index < count; index++)
            {
                // The level at each opening determines its odds, even inside a manual ten-box batch.
                var drawLevel = KnowledgeChestRules.LevelForXP(next.chestXP);
                var guaranteed = drawLevel >= 3 && next.chestMisses[familyIndex] >= KnowledgeChestRules.GuaranteeCount - 1;
                var tier = KnowledgeChestRules.RollTier(drawLevel, UnityEngine.Random.Range(0, 10000), next.chestAwakening);
                if (guaranteed && tier < EquipmentRarity.Rare) tier = EquipmentRarity.Rare;
                if (drawLevel >= 3)
                    next.chestMisses[familyIndex] = tier >= EquipmentRarity.Rare ? 0 : next.chestMisses[familyIndex] + 1;
                var item = pool[(int)tier].Id;
                var duplicate = IsOwned(next, item);
                var stampGrant = (int)Math.Min(duplicate ? 3L : 1L, long.MaxValue - next.stamps);
                next.stamps += stampGrant;
                next.chestXP = AddSaturated(next.chestXP, 1);
                AddEquipmentCopy(ref next, item);
                entries[index] = new ChestOpenEntry(item, duplicate, stampGrant, drawLevel, guaranteed);
                stampsEarned += stampGrant;
            }
            next.chestCount -= count;
            // Neither equipped slot nor the chosen combat build changes on acquisition.
            SaveWallet(next);
            result = new ChestOpenResult(entries, levelBefore, ChestLevel, stampsEarned, family);
            return true;
        }

        public int ExchangeCost(EquipmentId id) => KnowledgeEquipmentCatalog.IsValid(id)
            && KnowledgeEquipmentCatalog.Get(id).IsWeapon
            ? KnowledgeChestRules.ExchangeCost(KnowledgeEquipmentCatalog.Get(id).Tier) : 0;

        public bool CanExchange(EquipmentId id)
        {
            if (!CanTransact || !ChestSystemAvailable || !KnowledgeEquipmentCatalog.IsValid(id) || Copies(id) == int.MaxValue) return false;
            var item = KnowledgeEquipmentCatalog.Get(id);
            return item.IsWeapon && item.Family == SelectedWeaponFamily && Stamps >= ExchangeCost(id);
        }

        public bool TryExchange(EquipmentId id)
        {
            if (!CanExchange(id)) return false;
            var next = wallet;
            next.stamps -= ExchangeCost(id);
            next.equipmentCopies = (int[])next.equipmentCopies.Clone();
            AddEquipmentCopy(ref next, id);
            SaveWallet(next);
            return true;
        }

        public bool HasClaimedStageChestReward(int stage) => stage >= 1 && stage <= KnowledgeDifficultyProgression.MaximumStage
            && wallet.claimedStageChestRewards != null && wallet.claimedStageChestRewards.Length >= stage
            && wallet.claimedStageChestRewards[stage - 1];

        private static long AddSaturated(long current, int amount) => current + Math.Min((long)amount, long.MaxValue - current);

        private void ResetChestResult()
        {
            LastRunChestReward = LastRunChestXP = 0;
            LastRunFirstClear = false;
        }

        private void SnapshotWeaponEquipment()
        {
            for (var index = 0; index < appliedWeaponDamage.Length; index++)
                appliedWeaponDamage[index] = FamilyDamageBonus((WeaponFamily)index);
        }

        private void AwardStageChests(ref Wallet next, bool mainVictory)
        {
            // AwardPocketMoney already guards duplicate RunEnded callbacks with HasResult.
            if (!mainVictory || !ChestSystemAvailable) return;
            var stage = GetComponent<KnowledgeDifficultyProgression>().ActiveStage;
            if (stage < 1 || stage > KnowledgeDifficultyProgression.MaximumStage) return;
            LastRunFirstClear = !HasClaimedStageChestReward(stage);
            var chestGrant = LastRunFirstClear ? KnowledgeChestRules.FirstClearChests : KnowledgeChestRules.RepeatClearChests;
            var xpGrant = LastRunFirstClear ? KnowledgeChestRules.FirstClearXP : KnowledgeChestRules.RepeatClearXP;
            LastRunChestReward = (int)Math.Min(chestGrant, long.MaxValue - next.chestCount);
            LastRunChestXP = (int)Math.Min(xpGrant, long.MaxValue - next.chestXP);
            next.chestCount += LastRunChestReward;
            next.chestXP += LastRunChestXP;
            if (!LastRunFirstClear) return;
            next.claimedStageChestRewards = (bool[])next.claimedStageChestRewards.Clone();
            next.claimedStageChestRewards[stage - 1] = true;
        }

        private static void NormalizeChestWallet(ref Wallet value)
        {
            var oldLevels = value.extraEquipmentLevels;
            value.extraEquipmentLevels = new int[KnowledgeEquipmentCatalog.Count - 4];
            if (oldLevels != null)
                for (var index = 0; index < Math.Min(oldLevels.Length, value.extraEquipmentLevels.Length); index++)
                    value.extraEquipmentLevels[index] = NormalizeUpgradeTicks(oldLevels[index], value.saveVersion);
            value.chestCount = Math.Max(0, value.chestCount);
            value.chestXP = Math.Max(0, value.chestXP);
            value.stamps = Math.Max(0, value.stamps);
            if (!KnowledgeEquipmentCatalog.IsValidFamily(value.selectedWeaponFamily)) value.selectedWeaponFamily = WeaponFamily.Precision;
            var oldClaims = value.claimedStageChestRewards;
            value.claimedStageChestRewards = new bool[KnowledgeDifficultyProgression.MaximumStage];
            if (oldClaims != null)
                Array.Copy(oldClaims, value.claimedStageChestRewards, Math.Min(oldClaims.Length, value.claimedStageChestRewards.Length));
        }
    }
}
