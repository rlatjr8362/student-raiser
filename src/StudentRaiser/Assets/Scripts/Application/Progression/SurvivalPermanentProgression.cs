using System;
using UnityEngine;

namespace StudentRaiser
{
    public enum PermanentUpgrade { Pencil, Backpack }
    internal enum GrowthPurchaseSize { Maximum = 0, One = 1, Ten = 10, Hundred = 100, FiveHundred = 500, Thousand = 1000 }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalWaveDirector), typeof(SurvivalRunProgression))]
    public sealed partial class SurvivalPermanentProgression : MonoBehaviour
    {
        private const string SaveKey = "StudentRaiser.Knowledge.PermanentProgression";
        private const string AutoEnhanceKey = "StudentRaiser.Knowledge.AutoEnhance";
        private const int FractionalLevelSaveVersion = 4;
        private const int SaveVersion = 13;
        private const int TicksPerLevel = 100;
        private const int TicksPerPriceStep = 25;
        private const int LegacyMaximumLevel = 10;
        private const int MaxAutoEnhancementsPerRun = 100;
        private const double OwnedEffectRatio = .33;
        private const int StarterMask = (1 << (int)EquipmentId.StarterPencil) | (1 << (int)EquipmentId.StarterBackpack);
        public const int FinishReward = 20;
        public const int PencilDamagePerLevel = 3;
        public const int BackpackHealthPerLevel = 20;
        public const int StudentDamagePerLevel = 2;
        public const int StudentHealthPerLevel = 10;
        public const int SummonCost = 80;
        public const int SummonDuplicateRefund = 20;
        private SurvivalWaveDirector director;
        private SurvivalRunProgression progression;
        private PencilAutoAttack weapon;
        private Wallet wallet;
        private AutoEnhanceSettings autoEnhance;
        private bool autoEnhancementProcessed;

        public long PocketMoney => wallet.pocketMoney;
        public long GearStones => wallet.gearStones;
        public int LastGearStoneReward { get; private set; }
        public bool HasResult { get; private set; }
        public int CompletionReward { get; private set; }
        public long KillReward { get; private set; }
        public int VictoryReward { get; private set; }
        public long LastReward => HasResult ? CompletionReward + KillReward + VictoryReward : 0;
        public bool AutoEnhanceEnabled => autoEnhance.enabled;
        public PermanentUpgrade AutoEnhancePriority => autoEnhance.priority;
        public int LastAutoEnhancementCount { get; private set; }
        public long LastAutoEnhancementSpent { get; private set; }
        public double StudentDamageBonus => UpgradeBonus(wallet.studentFocusLevel, StudentDamagePerLevel) + wallet.retainedAttackBonus;
        public double StudentHealthBonus => UpgradeBonus(wallet.studentStaminaLevel, StudentHealthPerLevel);
        public double AppliedStudentDamageBonus { get; private set; }
        public double AppliedAttackMultiplier { get; private set; } = 1d;
        public double EquipmentDamageBonus => FamilyDamageBonus(KnowledgeEquipmentCatalog.Get(Equipped(PermanentUpgrade.Pencil)).Family);
        public double EquipmentHealthBonus
        {
            get
            {
                var bonus = EquipmentBonus(Equipped(PermanentUpgrade.Backpack));
                foreach (var item in KnowledgeEquipmentCatalog.All)
                {
                    if (!item.IsWeapon) bonus += EquipmentOwnedBonus(item.Id);
                    if (IsOwned(item.Id)) bonus += GearAwakening(item.Id) * .7d;
                }
                return bonus;
            }
        }
        public double AppliedPermanentDamage => weapon == null ? 0 : weapon.PermanentDamageBonus;
        public double AppliedPermanentHealth => director == null || director.Player == null ? 0 : director.Player.PermanentHealthBonus;
        public bool CanSummon => CanTransact && PocketMoney >= SummonCost;
        private bool CanTransact => isActiveAndEnabled && director != null && progression != null
            && !progression.EditingPriority && progression.CurrentOffer.Count == 0
            && ((HasResult && !director.IsRunning) || progression.ManagementOpen);

        [Serializable]
        private struct AutoEnhanceSettings
        {
            public bool enabled;
            public PermanentUpgrade priority;
        }

        internal readonly struct GrowthQuote
        {
            public readonly int Ticks;
            public readonly long Cost;
            public readonly bool CanBuy;
            public decimal LevelGain => (decimal)Ticks / TicksPerLevel;

            public GrowthQuote(int ticks, long cost, bool canBuy)
            {
                Ticks = ticks;
                Cost = cost;
                CanBuy = canBuy;
            }
        }

        [Serializable]
        private struct Wallet
        {
            // Save v4+ stores levels in hundredths. v5 adds a separate equipment balance.
            public long pocketMoney;
            public long gearStones;
            public int pencilLevel;
            public int backpackLevel;
            public int saveVersion;
            public int studentFocusLevel;
            public int studentStaminaLevel;
            // Movement alone grows in absolute speed increments of 0.001 per tick.
            public int studentMoveSpeedTicks;
            // Only used when converted training exceeds the integer training-level limit.
            public double retainedAttackBonus;
            public int studyPencilLevel;
            public int studyBackpackLevel;
            public int ownedEquipmentMask;
            public EquipmentId equippedPencil;
            public EquipmentId equippedBackpack;
            public int[] extraEquipmentLevels;
            public long chestCount;
            public long chestXP;
            public long stamps;
            public WeaponFamily selectedWeaponFamily;
            public bool[] claimedStageChestRewards;
            public int[] extraStudentTicks, equipmentCopies, equipmentAwakening, equipmentSockets, gearCapFloor, gems;
            public int[] researchRanks, contractRanks, skillRanks, skillAwakenings, chestMisses, dailyClaims;
            public int discoveredSkills, chestAwakening;
            public int taskDate, taskKills, taskBestLevel, taskBossWins, taskClaims;
            public long skillPoints, researchCrystals, goldMarks, awakeningInk, awakeningShards;
            public int[] supportCopies, supportTicks, supportAwakening, supportEquipped, supportPity;
            public long spiritTickets, wingTickets, workshopPieces;
            public int supportKillRemainder;
            public int dungeonExamKills, dungeonTowerHighest, dungeonFarmTickets, dungeonFarmDay;
            public int defenseBestWave, defensePaidWave, defenseRewardDay, bossPaidTier, bossRewardDay;
            public long bossBestPoints;
            public int raidHighestClear;
            public int monthlyExamPeriod, monthlyExamHighest;
        }

        private void OnEnable()
        {
            director = GetComponent<SurvivalWaveDirector>();
            progression = GetComponent<SurvivalRunProgression>();
            weapon = progression.Weapon;
            if (director.Player == null || weapon == null)
            {
                Debug.LogError("영구 강화에 학생과 연필 공격 참조가 필요합니다.", this);
                enabled = false;
                return;
            }
            LoadWallet();
            LoadAutoEnhanceSettings();
            director.RunStarting += ApplySavedEquipment;
            director.RunEnded += AwardPocketMoney;
        }

        private void OnDisable()
        {
            if (director == null) return;
            director.RunStarting -= ApplySavedEquipment;
            director.RunEnded -= AwardPocketMoney;
        }

        public decimal StudentLevel(StudentUpgrade upgrade) => (decimal)StatTicks(upgrade)
            / (upgrade == StudentUpgrade.MoveSpeed ? 1000 : TicksPerLevel);
        public long StudentNextCost(StudentUpgrade upgrade) => TrainingPriceMultiplier(upgrade) * (1L + StatTicks(upgrade) / TicksPerPriceStep);
        public bool CanTrain(StudentUpgrade upgrade) => QuoteTraining(upgrade, GrowthPurchaseSize.One).CanBuy;
        public bool TryTrain(StudentUpgrade upgrade) => TryTrain(upgrade, GrowthPurchaseSize.One);

        internal GrowthQuote QuoteTraining(StudentUpgrade upgrade, GrowthPurchaseSize size)
        {
            if (!IsStudentUpgrade(upgrade)) return default;
            var current = StatTicks(upgrade);
            return QuoteGrowth(current, StatCapTicks(upgrade), PocketMoney, size, TrainingPriceMultiplier(upgrade), 1,
                CanTransact && StatUnlocked(upgrade));
        }

        internal bool TryTrain(StudentUpgrade upgrade, GrowthPurchaseSize size)
        {
            var quote = QuoteTraining(upgrade, size);
            if (!quote.CanBuy) return false;
            var next = wallet;
            next.pocketMoney -= quote.Cost;
            SetStatTicks(ref next, upgrade, StatTicks(upgrade) + quote.Ticks);
            SaveWallet(next);
            return true;
        }

        public bool IsOwned(EquipmentId id) => IsOwned(wallet, id);
        public EquipmentId Equipped(PermanentUpgrade slot) => Equipped(wallet, slot);
        public decimal EquipmentLevel(EquipmentId id) => (decimal)EquipmentTicks(wallet, id) / TicksPerLevel;
        public long EquipmentNextCost(EquipmentId id) => GearStoneCost(EquipmentTicks(wallet, id));
        public double EquipmentBonus(EquipmentId id)
        {
            if (!KnowledgeEquipmentCatalog.IsValid(id)) return 0;
            return EquipmentBonusAt(id, EquipmentTicks(wallet, id));
        }

        public double EquipmentOwnedBonus(EquipmentId id) => IsOwned(id) ? EquipmentBonus(id) * OwnedEffectRatio : 0;

        internal double NextEquipmentBonus(EquipmentId id, int count = 1)
        {
            if (!IsOwned(id)) return 0;
            var ticks = EquipmentTicks(wallet, id);
            return EquipmentBonusAt(id, (int)Math.Min(GearCap(id), ticks + (long)count));
        }

        internal double NextEquipmentOwnedBonus(EquipmentId id, int count = 1) => NextEquipmentBonus(id, count) * OwnedEffectRatio;

        private static double EquipmentBonusAt(EquipmentId id, int ticks)
        {
            var item = KnowledgeEquipmentCatalog.Get(id);
            return item.BaseBonus + UpgradeBonus(ticks,
                item.Slot == PermanentUpgrade.Pencil ? PencilDamagePerLevel : BackpackHealthPerLevel);
        }

        public bool CanEquip(EquipmentId id) => CanTransact && IsOwned(id)
            && Equipped(KnowledgeEquipmentCatalog.Get(id).Slot) != id;
        public bool TryEquip(EquipmentId id)
        {
            if (!CanEquip(id)) return false;
            var next = wallet;
            if (KnowledgeEquipmentCatalog.Get(id).Slot == PermanentUpgrade.Pencil) next.equippedPencil = id;
            else next.equippedBackpack = id;
            SaveWallet(next);
            return true;
        }

        public bool CanEnhance(EquipmentId id) => QuoteEquipment(id).CanBuy;
        internal GrowthQuote QuoteEquipment(EquipmentId id, GrowthPurchaseSize size = GrowthPurchaseSize.One)
        {
            if (!IsOwned(id)) return default;
            return QuoteGrowth(EquipmentTicks(wallet, id), GearCap(id), GearStones, size, 1, 2, CanTransact);
        }

        public bool TryEnhance(EquipmentId id) => TryEnhance(id, GrowthPurchaseSize.One);
        internal bool TryEnhance(EquipmentId id, GrowthPurchaseSize size)
        {
            var quote = QuoteEquipment(id, size);
            if (!quote.CanBuy) return false;
            var next = wallet;
            next.gearStones -= quote.Cost;
            SetEquipmentTicks(ref next, id, EquipmentTicks(wallet, id) + quote.Ticks);
            SaveWallet(next);
            return true;
        }

        public bool CanPurchase(EquipmentId id)
        {
            if (!CanTransact || !KnowledgeEquipmentCatalog.IsValid(id) || Copies(id) == int.MaxValue
                || (IsOwned(id) && id != EquipmentId.StudyBackpack)) return false;
            var cost = KnowledgeEquipmentCatalog.Get(id).PurchaseCost;
            return cost > 0 && PocketMoney >= cost;
        }
        public bool TryPurchase(EquipmentId id)
        {
            if (!CanPurchase(id)) return false;
            var next = wallet;
            next.pocketMoney -= KnowledgeEquipmentCatalog.Get(id).PurchaseCost;
            next.equipmentCopies = (int[])next.equipmentCopies.Clone();
            AddEquipmentCopy(ref next, id);
            SaveWallet(next);
            return true;
        }

        // Compatibility for the original four-item local-currency draw: 25% each.
        // Acquisition deliberately never changes either equipped slot.
        public bool TrySummon(out EquipmentId item, out bool duplicate, out int refund)
        {
            item = EquipmentId.StarterPencil;
            duplicate = false;
            refund = 0;
            if (!CanSummon) return false;
            item = (EquipmentId)UnityEngine.Random.Range(0, 4);
            duplicate = IsOwned(item);
            refund = duplicate ? SummonDuplicateRefund : 0;
            var next = wallet;
            next.pocketMoney = next.pocketMoney - SummonCost + refund;
            next.equipmentCopies = (int[])next.equipmentCopies.Clone();
            AddEquipmentCopy(ref next, item);
            SaveWallet(next);
            return true;
        }

        // Compatibility: the old result-screen API still enhances the selected slot only between runs.
        public decimal Level(PermanentUpgrade upgrade) => EquipmentLevel(Equipped(upgrade));
        public long NextCost(PermanentUpgrade upgrade) => EquipmentNextCost(Equipped(upgrade));
        public bool CanBuy(PermanentUpgrade upgrade) => IsSlot(upgrade) && isActiveAndEnabled
            && HasResult && !director.IsRunning && CanEnhance(Equipped(upgrade));
        public bool TryBuy(PermanentUpgrade upgrade) => CanBuy(upgrade) && TryEnhance(Equipped(upgrade));

        public void SetAutoEnhance(bool active)
        {
            if (autoEnhance.enabled == active) return;
            autoEnhance.enabled = active;
            SaveAutoEnhanceSettings();
        }
        public void SetAutoEnhancePriority(PermanentUpgrade upgrade)
        {
            if (!IsSlot(upgrade) || autoEnhance.priority == upgrade) return;
            autoEnhance.priority = upgrade;
            SaveAutoEnhanceSettings();
        }

        // Automatic retry enhances equipped items only; student training, purchases,
        // summoning and equipment changes remain explicit manual actions.
        internal void EnhanceBeforeAutomaticRestart()
        {
            var autoMove = GetComponent<SurvivalAutoMove>();
            if (!isActiveAndEnabled || !HasResult || director.IsRunning || autoEnhancementProcessed
                || autoMove == null || !autoMove.isActiveAndEnabled || !autoMove.AutoHuntEnabled) return;
            autoEnhancementProcessed = true;
            LastAutoEnhancementCount = 0;
            LastAutoEnhancementSpent = 0;
            if (!AutoEnhanceEnabled) return;
            var next = wallet;
            var first = Equipped(next, AutoEnhancePriority);
            var second = Equipped(next, AutoEnhancePriority == PermanentUpgrade.Pencil
                ? PermanentUpgrade.Backpack : PermanentUpgrade.Pencil);
            var count = 0;
            while (count < MaxAutoEnhancementsPerRun && TryEnhanceItem(ref next, first)) count++;
            while (count < MaxAutoEnhancementsPerRun && TryEnhanceItem(ref next, second)) count++;
            var spent = wallet.gearStones - next.gearStones;
            if (count > 0) SaveWallet(next);
            LastAutoEnhancementCount = count;
            LastAutoEnhancementSpent = spent;
        }

        private void ApplySavedEquipment()
        {
            HasResult = false;
            CompletionReward = 0;
            KillReward = 0;
            VictoryReward = 0;
            LastGearStoneReward = 0;
            LastSkillPointReward = 0;
            LastDailyReward = null;
            LastSupportReward = default;
            LastDungeonReward = default;
            LastTowerFirstClear = false;
            LastSpecialPersonalBest = false;
            LastRaidFirstClear = false;
            LastMonthlyFirstClear = false;
            ResetChestResult();
            // Paused-menu changes apply together only at the next run boundary.
            AppliedStudentDamageBonus = StudentDamageBonus;
            AppliedAttackMultiplier = DamageMultiplier;
            SnapshotWeaponEquipment();
            SnapshotAdvancedStats();
            Array.Copy(wallet.supportEquipped, appliedSupportEquipment, appliedSupportEquipment.Length);
            weapon.PermanentDamageBonus = StudentDamageBonus + AppliedFamilyDamageBonus(WeaponFamily.Precision);
            weapon.PermanentDamageMultiplier = AppliedAttackMultiplier;
            weapon.DamageRoll = RollOutgoingDamage;
            director.Player.PermanentHealthBonus = NextTrialHealth - director.Player.BaseMaxHealth;
        }
        private void AwardPocketMoney()
        {
            if (HasResult) return;
            if (director.IsDungeon) { SettleDungeon(); return; }
            var challenge = GetComponent<KnowledgeChallengeProgression>();
            var practice = challenge != null && challenge.IsPractice;
            CompletionReward = practice ? 0 : FinishReward;
            KillReward = practice ? 0 : 2L * director.Kills;
            var cleared = !practice && director.Phase == SurvivalPhase.Victory;
            VictoryReward = cleared ? 40 : 0;
            LastGearStoneReward = practice ? 0 : director.Kills / 2 + (cleared ? 20 : 0);
            var reward = CompletionReward + KillReward + VictoryReward;
            var next = wallet;
            next.pocketMoney = Math.Min(long.MaxValue - reward, wallet.pocketMoney) + reward;
            next.gearStones = AddSaturated(wallet.gearStones, LastGearStoneReward);
            AwardStageChests(ref next, cleared);
            AwardSupport(ref next, !practice, cleared);
            if (!practice) RecordDungeonExamKills(ref next);
            AwardAdvanced(ref next, !practice, director.Phase == SurvivalPhase.Victory, challenge);
            SaveWallet(next);
            autoEnhancementProcessed = false;
            HasResult = true;
        }

        private static bool IsStudentUpgrade(StudentUpgrade upgrade)
            => Array.IndexOf(StudentStats, upgrade) >= 0;
        private static bool IsSlot(PermanentUpgrade slot)
            => slot == PermanentUpgrade.Pencil || slot == PermanentUpgrade.Backpack;
        private static bool IsOwned(Wallet value, EquipmentId id) => KnowledgeEquipmentCatalog.IsValid(id)
            && (value.ownedEquipmentMask & (1 << (int)id)) != 0;
        private static EquipmentId Equipped(Wallet value, PermanentUpgrade slot)
            => slot == PermanentUpgrade.Backpack ? value.equippedBackpack : value.equippedPencil;
        // Gear uses odd-number price bands (1, 3, 5, …); 25 small upgrades make one band.
        private static long GearStoneCost(int ticks) => 1L + 2L * (ticks / TicksPerPriceStep);

        private static long CostThrough(long ticks)
        {
            // Each complete price band has 25 purchases at one price, then the price increases by one.
            var bands = ticks / TicksPerPriceStep;
            var remainder = ticks % TicksPerPriceStep;
            return TicksPerPriceStep * bands * (bands + 1) / 2 + remainder * (bands + 1);
        }

        private static GrowthQuote QuoteGrowth(int current, int cap, long bank, GrowthPurchaseSize size, int unit, int step, bool canTransact)
        {
            if (current >= cap || size is not (GrowthPurchaseSize.Maximum or GrowthPurchaseSize.One or GrowthPurchaseSize.Ten
                or GrowthPurchaseSize.Hundred or GrowthPurchaseSize.FiveHundred or GrowthPurchaseSize.Thousand)) return default;
            long Cost(int count) => unit * (step * (CostThrough(current + (long)count) - CostThrough(current))
                - (step - 1L) * count);
            var remaining = cap - current;
            if (size != GrowthPurchaseSize.Maximum)
            {
                var count = Math.Min((int)size, remaining);
                var price = Cost(count);
                return new GrowthQuote(count, price, canTransact && bank >= price);
            }
            var lo = 0;
            var hi = remaining;
            while (lo < hi)
            {
                var middle = lo + (int)((hi - (long)lo + 1) / 2);
                if (Cost(middle) <= bank) lo = middle;
                else hi = middle - 1;
            }
            return lo > 0 ? new GrowthQuote(lo, Cost(lo), canTransact) : new GrowthQuote(0, Cost(1), false);
        }

        private static double UpgradeBonus(int ticks, int bonusPerLevel) => (double)ticks * bonusPerLevel / TicksPerLevel;

        private static int NormalizeUpgradeTicks(int value, int saveVersion) => saveVersion < FractionalLevelSaveVersion
            ? Mathf.Clamp(value, 0, LegacyMaximumLevel) * TicksPerLevel : Math.Max(0, value);

        private static int EquipmentTicks(Wallet value, EquipmentId id)
        {
            switch (id)
            {
                case EquipmentId.StarterPencil: return value.pencilLevel;
                case EquipmentId.StudyPencil: return value.studyPencilLevel;
                case EquipmentId.StarterBackpack: return value.backpackLevel;
                case EquipmentId.StudyBackpack: return value.studyBackpackLevel;
                default:
                    var index = (int)id - 4;
                    return index >= 0 && value.extraEquipmentLevels != null && index < value.extraEquipmentLevels.Length
                        ? value.extraEquipmentLevels[index] : 0;
            }
        }
        private static bool CanAffordEnhancement(Wallet value, EquipmentId id)
        {
            if (!IsOwned(value, id)) return false;
            var ticks = EquipmentTicks(value, id);
            return ticks < GearCap(value, id) && value.gearStones >= GearStoneCost(ticks);
        }

        private static bool TryEnhanceItem(ref Wallet value, EquipmentId id)
        {
            if (!CanAffordEnhancement(value, id)) return false;
            var ticks = EquipmentTicks(value, id);
            value.gearStones -= GearStoneCost(ticks);
            SetEquipmentTicks(ref value, id, ticks + 1);
            return true;
        }

        private static void SetEquipmentTicks(ref Wallet value, EquipmentId id, int ticks)
        {
            switch (id)
            {
                case EquipmentId.StarterPencil: value.pencilLevel = ticks; break;
                case EquipmentId.StudyPencil: value.studyPencilLevel = ticks; break;
                case EquipmentId.StarterBackpack: value.backpackLevel = ticks; break;
                case EquipmentId.StudyBackpack: value.studyBackpackLevel = ticks; break;
                default:
                    var index = (int)id - 4;
                    if (index < 0 || index >= KnowledgeEquipmentCatalog.Count - 4) break;
                    // Clone before mutation: a Wallet copy must not alter the source transaction.
                    value.extraEquipmentLevels = value.extraEquipmentLevels == null
                        ? new int[KnowledgeEquipmentCatalog.Count - 4] : (int[])value.extraEquipmentLevels.Clone();
                    value.extraEquipmentLevels[index] = ticks;
                    break;
            }
        }

        private void LoadAutoEnhanceSettings()
        {
            autoEnhance = default;
            var json = GamePreferences.GetString(AutoEnhanceKey);
            if (string.IsNullOrEmpty(json)) return;
            try { autoEnhance = JsonUtility.FromJson<AutoEnhanceSettings>(json); }
            catch (ArgumentException)
            {
                Debug.LogWarning("자동 영구 강화 설정을 읽을 수 없어 기본값을 사용합니다.", this);
            }
            if (!IsSlot(autoEnhance.priority)) autoEnhance.priority = PermanentUpgrade.Pencil;
        }
        private void SaveAutoEnhanceSettings()
        {
            GamePreferences.SetString(AutoEnhanceKey, JsonUtility.ToJson(autoEnhance));
            GamePreferences.Save();
        }
        private void LoadWallet()
        {
            var json = GamePreferences.GetString(SaveKey);
            wallet = default;
            if (!string.IsNullOrEmpty(json))
            {
                try { wallet = JsonUtility.FromJson<Wallet>(json); }
                catch (ArgumentException)
                {
                    Debug.LogWarning("지식 조각 테스트의 용돈 저장을 읽을 수 없어 기본값을 사용합니다.", this);
                }
            }
            wallet.pocketMoney = Math.Max(0, wallet.pocketMoney);
            wallet.gearStones = Math.Max(0, wallet.gearStones);
            if (wallet.saveVersion < 2)
            {
                wallet.studentFocusLevel = wallet.studentStaminaLevel = 0;
                wallet.studyPencilLevel = wallet.studyBackpackLevel = 0;
                wallet.ownedEquipmentMask = StarterMask;
                wallet.equippedPencil = EquipmentId.StarterPencil;
                wallet.equippedBackpack = EquipmentId.StarterBackpack;
            }
            wallet.pencilLevel = NormalizeUpgradeTicks(wallet.pencilLevel, wallet.saveVersion);
            wallet.backpackLevel = NormalizeUpgradeTicks(wallet.backpackLevel, wallet.saveVersion);
            wallet.studentFocusLevel = NormalizeUpgradeTicks(wallet.studentFocusLevel, wallet.saveVersion);
            wallet.studentStaminaLevel = NormalizeUpgradeTicks(wallet.studentStaminaLevel, wallet.saveVersion);
            wallet.studyPencilLevel = NormalizeUpgradeTicks(wallet.studyPencilLevel, wallet.saveVersion);
            wallet.studyBackpackLevel = NormalizeUpgradeTicks(wallet.studyBackpackLevel, wallet.saveVersion);
            NormalizeChestWallet(ref wallet);
            wallet.ownedEquipmentMask = (wallet.ownedEquipmentMask & ((1 << KnowledgeEquipmentCatalog.Count) - 1)) | StarterMask;
            NormalizeAdvancedWallet(ref wallet);
            wallet.studentMoveSpeedTicks = Math.Min(wallet.studentMoveSpeedTicks, StatCapTicks(StudentUpgrade.MoveSpeed));
            NormalizeSupportWallet(ref wallet);
            NormalizeDungeonWallet(ref wallet);
            if (!IsOwned(wallet, wallet.equippedPencil)
                || KnowledgeEquipmentCatalog.Get(wallet.equippedPencil).Slot != PermanentUpgrade.Pencil)
                wallet.equippedPencil = EquipmentId.StarterPencil;
            if (!IsOwned(wallet, wallet.equippedBackpack)
                || KnowledgeEquipmentCatalog.Get(wallet.equippedBackpack).Slot != PermanentUpgrade.Backpack)
                wallet.equippedBackpack = EquipmentId.StarterBackpack;
            wallet.saveVersion = SaveVersion;
            // Loading is side-effect free; a real transaction persists the normalized/migrated document.
        }
        private void SaveWallet(Wallet next)
        {
            next.saveVersion = SaveVersion;
            GamePreferences.SetString(SaveKey, JsonUtility.ToJson(next));
            GamePreferences.Save();
            wallet = next;
            RecalculateSupportEffects();
        }
    }
}

