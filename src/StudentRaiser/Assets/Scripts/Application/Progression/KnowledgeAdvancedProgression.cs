using System;
using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class SurvivalPermanentProgression
    {
        internal static readonly StudentUpgrade[] StudentStats =
        {
            StudentUpgrade.Focus, StudentUpgrade.Stamina, StudentUpgrade.CriticalChance,
            StudentUpgrade.CriticalDamage, StudentUpgrade.InsightChance, StudentUpgrade.InsightDamage, StudentUpgrade.MoveSpeed
        };
        internal const int GearAwakeningLimit = 6;
        internal const int PromotionCopies = 4;
        internal const int ResearchCount = 3, ContractCount = 3;
        private const int ResearchBand = 50;
        private const int MaxResearch = 500;
        private static int ContractCap(int index) => index == 0 ? 1000 : 500;
        private const int SkillCount = 13, SkillAwakeningLimit = 3;

        public long SkillPoints => wallet.skillPoints;
        public long ResearchCrystals => wallet.researchCrystals;
        public long GoldMarks => wallet.goldMarks;
        public long AwakeningInk => wallet.awakeningInk;
        public long AwakeningShards => wallet.awakeningShards;
        public int LastSkillPointReward { get; private set; }
        public string LastDailyReward { get; private set; }
        private double appliedCrit, appliedCritDamage = 1.5d, appliedInsight, appliedInsightDamage = 1.5d;
        private readonly int[] appliedSkillRanks = new int[SkillCount];
        private readonly int[] appliedSkillAwakenings = new int[SkillCount];

        internal static string StatTitle(StudentUpgrade stat) => stat switch
        {
            StudentUpgrade.Stamina => "최대 체력", StudentUpgrade.CriticalChance => "치명타 확률",
            StudentUpgrade.CriticalDamage => "치명타 피해", StudentUpgrade.InsightChance => "통찰타 확률",
            StudentUpgrade.InsightDamage => "통찰타 피해", StudentUpgrade.MoveSpeed => "이동 속도", _ => "기본 공격력"
        };

        private static bool PercentStat(StudentUpgrade stat) => stat >= StudentUpgrade.CriticalChance && stat <= StudentUpgrade.InsightDamage;
        internal string StatText(StudentUpgrade stat, double value) => stat == StudentUpgrade.MoveSpeed
            ? $"{value:0.000}" : PercentStat(stat) ? $"{value:0.00}%" : $"{value:0.00}";
        internal string StudentLevelText(StudentUpgrade stat)
            => StudentLevel(stat).ToString(stat == StudentUpgrade.MoveSpeed ? "0.000" : "0.00");
        private float BaseStudentMoveSpeed => director.Player.GetComponent<PlayerMovement>()?.BaseMoveSpeed ?? 0f;
        internal double NextTrialMoveSpeed => StudentStatAt(StudentUpgrade.MoveSpeed);
        private int HighestStage => GetComponent<KnowledgeDifficultyProgression>()?.HighestStage ?? 1;
        internal bool StatUnlocked(StudentUpgrade stat) => IsStudentUpgrade(stat)
            && (stat != StudentUpgrade.InsightChance && stat != StudentUpgrade.InsightDamage || HighestStage >= 2);
        internal bool CanEarnDaily(KnowledgeChallenge id) => (int)id > 0 && (int)id <= HighestStage && !DailyClaimed(id);
        internal bool DailyClaimed(KnowledgeChallenge id) => (int)id > 0 && (int)id < KnowledgeChallengeProgression.Count
            && wallet.dailyClaims[(int)id] >= DailyKey;
        private static int DailyKey => (int)(DateTime.UtcNow.AddHours(9).Date - new DateTime(2020, 1, 1)).TotalDays;

        private int StatTicks(StudentUpgrade stat) => stat switch
        {
            StudentUpgrade.Focus => wallet.studentFocusLevel, StudentUpgrade.Stamina => wallet.studentStaminaLevel,
            StudentUpgrade.MoveSpeed => Math.Min(wallet.studentMoveSpeedTicks, StatCapTicks(stat)),
            _ => stat >= StudentUpgrade.CriticalChance && stat <= StudentUpgrade.InsightDamage ? wallet.extraStudentTicks[(int)stat - 4] : 0
        };

        private static void SetStatTicks(ref Wallet target, StudentUpgrade stat, int ticks)
        {
            if (stat == StudentUpgrade.Focus) target.studentFocusLevel = ticks;
            else if (stat == StudentUpgrade.Stamina) target.studentStaminaLevel = ticks;
            else if (stat == StudentUpgrade.MoveSpeed) target.studentMoveSpeedTicks = ticks;
            else
            {
                target.extraStudentTicks = (int[])target.extraStudentTicks.Clone();
                target.extraStudentTicks[(int)stat - 4] = ticks;
            }
        }

        private int StatCapTicks(StudentUpgrade stat) => stat switch
        {
            StudentUpgrade.CriticalChance => 750, StudentUpgrade.InsightChance => 250,
            StudentUpgrade.MoveSpeed => StudentMovementRules.MaximumTrainingTicks(BaseStudentMoveSpeed),
            _ => int.MaxValue
        };

        internal double StudentStatAt(StudentUpgrade stat, int additionalTicks = 0)
        {
            var ticks = (long)StatTicks(stat) + additionalTicks;
            return stat switch
            {
                StudentUpgrade.Focus => weapon.CalculateDamage(1f, ticks * StudentDamagePerLevel / 100d + wallet.retainedAttackBonus, 0),
                StudentUpgrade.Stamina => director.Player.BaseMaxHealth + ticks * StudentHealthPerLevel / 100d,
                StudentUpgrade.CriticalChance => Math.Min(30d, ticks * .04d),
                StudentUpgrade.CriticalDamage => 150d + ticks * .10d,
                StudentUpgrade.InsightChance => Math.Min(20d, ticks * .08d),
                StudentUpgrade.InsightDamage => 150d + ticks * .20d,
                StudentUpgrade.MoveSpeed => StudentMovementRules.Speed(BaseStudentMoveSpeed, ticks),
                _ => 0d
            };
        }

        private static int TrainingPriceMultiplier(StudentUpgrade stat) => stat switch
        {
            StudentUpgrade.Stamina => 4, StudentUpgrade.CriticalChance => 14,
            StudentUpgrade.CriticalDamage => 8, StudentUpgrade.InsightChance => 25, StudentUpgrade.InsightDamage => 18, _ => 1
        };

        internal int Copies(EquipmentId id) => KnowledgeEquipmentCatalog.IsValid(id) ? wallet.equipmentCopies[(int)id] : 0;
        internal int GearAwakening(EquipmentId id) => wallet.equipmentAwakening[(int)id];
        internal int GearSocket(EquipmentId id) => wallet.equipmentSockets[(int)id]; // 0 locked, 1 empty, 2..4 gem
        internal int Gems(int type) => type >= 0 && type < 3 ? wallet.gems[type] : 0;
        internal int SlotPrice(EquipmentId id) => 12 + (int)KnowledgeEquipmentCatalog.Get(id).Tier * 4;
        internal static double GemEffect(EquipmentId id) => .025d + (int)KnowledgeEquipmentCatalog.Get(id).Tier * .005d;

        private static int GearCap(Wallet value, EquipmentId id)
        {
            var index = (int)id;
            if (value.equipmentAwakening[index] >= GearAwakeningLimit) return int.MaxValue;
            return (int)Math.Min(int.MaxValue, (long)value.gearCapFloor[index] + value.equipmentAwakening[index] * 50L);
        }
        internal int GearCap(EquipmentId id) => GearCap(wallet, id);
        internal EquipmentId? PromotionTarget(EquipmentId id)
        {
            var item = KnowledgeEquipmentCatalog.Get(id);
            var next = (int)item.Tier + 1;
            var pool = KnowledgeEquipmentCatalog.ForFamily(item.Family);
            return item.IsWeapon && next < pool.Count ? pool[next].Id : (EquipmentId?)null;
        }
        internal int PromotionMaximum(EquipmentId id) => PromotionTarget(id).HasValue ? Copies(id) / PromotionCopies : 0;
        internal bool TryPromote(EquipmentId id, int times)
        {
            if (!CanTransact || !IsOwned(id) || times <= 0 || times > PromotionMaximum(id)) return false;
            var destination = PromotionTarget(id).Value;
            if (Copies(destination) > int.MaxValue - times) return false;
            var next = wallet;
            next.equipmentCopies = (int[])next.equipmentCopies.Clone();
            next.equipmentCopies[(int)id] -= times * PromotionCopies;
            AddEquipmentCopy(ref next, destination, times);
            SaveWallet(next);
            return true;
        }
        internal EquipmentId AwakeningMaterial(EquipmentId id)
        {
            var item = KnowledgeEquipmentCatalog.Get(id);
            if (!item.IsWeapon) return EquipmentId.StudyBackpack;
            var pool = KnowledgeEquipmentCatalog.ForFamily(item.Family);
            return pool[Math.Min(pool.Count - 1, Math.Max((int)EquipmentRarity.Rare, (int)item.Tier + 1))].Id;
        }
        internal int InkCost(EquipmentId id) => 4 * (1 + GearAwakening(id));
        internal int ShardCost(EquipmentId id) => 3 * (1 + GearAwakening(id));
        internal bool CanAwakenGear(EquipmentId id) => CanTransact && IsOwned(id) && HighestStage >= 2
            && GearAwakening(id) < GearAwakeningLimit && EquipmentTicks(wallet, id) >= 25
            && Copies(AwakeningMaterial(id)) > (AwakeningMaterial(id) == id ? 1 : 0)
            && AwakeningInk >= InkCost(id) && AwakeningShards >= ShardCost(id);
        internal bool TryAwakenGear(EquipmentId id)
        {
            if (!CanAwakenGear(id)) return false;
            var next = wallet;
            next.equipmentCopies = (int[])next.equipmentCopies.Clone();
            next.equipmentAwakening = (int[])next.equipmentAwakening.Clone();
            next.equipmentCopies[(int)AwakeningMaterial(id)]--;
            next.equipmentAwakening[(int)id]++;
            next.awakeningInk -= InkCost(id);
            next.awakeningShards -= ShardCost(id);
            SaveWallet(next);
            return true;
        }
        internal bool TryOpenSocket(EquipmentId id)
        {
            if (!CanTransact || !IsOwned(id) || GearSocket(id) != 0 || GearStones < SlotPrice(id)) return false;
            var next = wallet;
            next.gearStones -= SlotPrice(id);
            next.equipmentSockets = (int[])next.equipmentSockets.Clone();
            next.equipmentSockets[(int)id] = 1;
            SaveWallet(next);
            return true;
        }
        internal bool TrySetGem(EquipmentId id, int type)
        {
            if (!CanTransact || !IsOwned(id) || GearSocket(id) == 0 || type < -1 || type >= 3) return false;
            var target = type + 2;
            var before = GearSocket(id);
            if (before == target || (type >= 0 && Gems(type) == 0)) return false;
            var next = wallet;
            next.gems = (int[])next.gems.Clone();
            next.equipmentSockets = (int[])next.equipmentSockets.Clone();
            if (type >= 0) next.gems[type]--;
            if (before >= 2 && next.gems[before - 2] < int.MaxValue) next.gems[before - 2]++;
            next.equipmentSockets[(int)id] = target;
            SaveWallet(next);
            return true;
        }
        private double EquippedGemBonus(int type)
        {
            var weaponId = Equipped(PermanentUpgrade.Pencil);
            var bagId = Equipped(PermanentUpgrade.Backpack);
            return (GearSocket(weaponId) == type + 2 ? GemEffect(weaponId) : 0)
                + (GearSocket(bagId) == type + 2 ? GemEffect(bagId) : 0);
        }

        internal int ResearchStage => Math.Min(wallet.researchRanks[0], Math.Min(wallet.researchRanks[1], wallet.researchRanks[2])) / ResearchBand + 1;
        internal int ResearchRank(int index) => wallet.researchRanks[index];
        internal int ContractRank(int index) => wallet.contractRanks[index];
        internal static string ResearchTitle(int index) => index switch { 0 => "공격력", 1 => "최대 체력", _ => "치명타 피해" };
        internal static string ContractTitle(int index) => index switch { 0 => "공격력", 1 => "최대 체력", _ => "치명타 피해" };
        internal int SideGrowthCount(bool contract, int index, int request)
        {
            var rank = contract ? ContractRank(index) : ResearchRank(index);
            var cap = contract ? ContractCap(index) : Math.Min(MaxResearch, ResearchStage * ResearchBand);
            return Mathf.Clamp(request, 0, Math.Max(0, cap - rank));
        }
        internal long SideGrowthCost(bool contract, int index, int request)
        {
            var count = SideGrowthCount(contract, index, request);
            var rank = contract ? ContractRank(index) : ResearchRank(index);
            return count * (contract ? 2L : 1L) + SideCostThrough(rank + count) - SideCostThrough(rank);
        }
        private static long SideCostThrough(int ticks) => 5L * (ticks / 5) * (ticks / 5 - 1) / 2L + (ticks % 5) * (ticks / 5);
        internal bool TrySideGrowth(bool contract, int index, int requested)
        {
            if (!CanTransact || index < 0 || index >= (contract ? ContractCount : ResearchCount) || requested <= 0) return false;
            var count = SideGrowthCount(contract, index, requested);
            var cost = SideGrowthCost(contract, index, requested);
            if (count == 0 || (contract ? GoldMarks : ResearchCrystals) < cost) return false;
            var next = wallet;
            if (contract)
            {
                next.goldMarks -= cost;
                next.contractRanks = (int[])next.contractRanks.Clone();
                next.contractRanks[index] += count;
            }
            else
            {
                next.researchCrystals -= cost;
                next.researchRanks = (int[])next.researchRanks.Clone();
                next.researchRanks[index] += count;
            }
            SaveWallet(next);
            return true;
        }
        internal int MaxSideGrowthPurchase(bool contract, int index)
        {
            var low = 0;
            var high = SideGrowthCount(contract, index, int.MaxValue);
            var bank = contract ? GoldMarks : ResearchCrystals;
            while (low < high)
            {
                var middle = (low + high + 1) / 2;
                if (SideGrowthCost(contract, index, middle) <= bank) low = middle;
                else high = middle - 1;
            }
            return low;
        }

        internal static int SkillIndex(RunUpgrade skill) => Array.IndexOf(RunBuildRules.Weapons,skill);
        internal bool SkillDiscovered(int index) => (wallet.discoveredSkills & (1 << index)) != 0;
        internal int SkillRank(int index) => wallet.skillRanks[index];
        internal int SkillAwakening(int index) => wallet.skillAwakenings[index];
        internal int SkillCap(int index) => 10 + SkillAwakening(index) * 10;
        internal static double SkillBonus(int rank, int awakening) => rank * .5d + awakening * 2d;
        internal double AppliedSkillBonus(int index) => SkillBonus(appliedSkillRanks[index], appliedSkillAwakenings[index]);
        internal int AppliedSkillAwakening(int index) => appliedSkillAwakenings[index];
        internal void RecordSkillDiscovery(RunUpgrade skill)
        {
            var index = SkillIndex(skill);
            if (index < 0 || SkillDiscovered(index)) return;
            var next = wallet;
            next.discoveredSkills |= 1 << index;
            SaveWallet(next);
        }
        internal int SkillTrainCount(int index, bool all)
        {
            if (!SkillDiscovered(index)) return 0;
            return (int)Math.Min(all ? SkillCap(index) - SkillRank(index) : Math.Min(1, SkillCap(index) - SkillRank(index)), SkillPoints);
        }
        internal bool TryTrainSkill(int index, bool all)
        {
            if (!CanTransact || index < 0 || index >= SkillCount) return false;
            var count = SkillTrainCount(index, all);
            if (count <= 0) return false;
            var next = wallet;
            next.skillRanks = (int[])next.skillRanks.Clone();
            next.skillRanks[index] += count;
            next.skillPoints -= count;
            SaveWallet(next);
            return true;
        }
        internal EquipmentId SkillMaterial(int index)
            => KnowledgeEquipmentCatalog.ForFamily(index<3?(WeaponFamily)index:
                RunBuildRules.Weapons[index]==RunUpgrade.Ink||RunBuildRules.Weapons[index]==RunUpgrade.Static||RunBuildRules.Weapons[index]==RunUpgrade.Trail?WeaponFamily.Highlighter:
                RunBuildRules.Weapons[index]==RunUpgrade.Bell||RunBuildRules.Weapons[index]==RunUpgrade.Guard?WeaponFamily.Eraser:WeaponFamily.Precision)[Math.Min(2,SkillAwakening(index))].Id;
        internal bool CanAwakenSkill(int index) => CanTransact && SkillDiscovered(index)
            && SkillAwakening(index) < SkillAwakeningLimit && Copies(SkillMaterial(index)) >= PromotionCopies;
        internal bool TryAwakenSkill(int index)
        {
            if (index < 0 || index >= SkillCount || !CanAwakenSkill(index)) return false;
            var next = wallet;
            next.skillAwakenings = (int[])next.skillAwakenings.Clone();
            next.equipmentCopies = (int[])next.equipmentCopies.Clone();
            next.equipmentCopies[(int)SkillMaterial(index)] -= PromotionCopies;
            next.skillAwakenings[index]++;
            SaveWallet(next);
            return true;
        }
        internal double RollOutgoingDamage(double raw)
        {
            if (appliedCrit <= 0 || UnityEngine.Random.value >= appliedCrit) return raw;
            var result = raw * appliedCritDamage;
            return appliedInsight > 0 && UnityEngine.Random.value < appliedInsight ? result * appliedInsightDamage : result;
        }
        internal static double HitExpectation(double crit, double critMultiplier, double insight, double insightMultiplier)
            => 1d + crit * (critMultiplier * (1d + insight * (insightMultiplier - 1d)) - 1d);

        private double DamageMultiplier => 1d + ResearchRank(0) * .001d + ContractRank(0) * .0012d + EquippedGemBonus(0) + SupportBonus(SupportStat.Damage);
        private double HealthMultiplier => 1d + ResearchRank(1) * .001d + ContractRank(1) * .0012d + EquippedGemBonus(1) + SupportBonus(SupportStat.Health);
        private double CriticalMultiplier => StudentStatAt(StudentUpgrade.CriticalDamage) / 100d + ResearchRank(2) * .001d
            + ContractRank(2) * .0012d + EquippedGemBonus(2) + SupportBonus(SupportStat.CriticalDamage);
        private double ExtraMultiplier => StudentStatAt(StudentUpgrade.InsightDamage) / 100d;
        private double CriticalProbability => StudentStatAt(StudentUpgrade.CriticalChance) / 100d;
        private double ExtraProbability => StatUnlocked(StudentUpgrade.InsightChance) ? StudentStatAt(StudentUpgrade.InsightChance) / 100d : 0d;
        internal double NextCriticalChance => CriticalProbability * 100d;
        internal double NextCriticalDamage => CriticalMultiplier * 100d;
        internal double NextInsightChance => ExtraProbability * 100d;
        internal double NextInsightDamage => ExtraMultiplier * 100d;
        internal double NextTrialHealth => (StudentStatAt(StudentUpgrade.Stamina) + EquipmentHealthBonus) * HealthMultiplier;
        internal double NextTrialAttack(float buildMultiplier) => weapon.CalculateDamage(buildMultiplier, StudentDamageBonus
            + FamilyDamageBonus(WeaponFamily.Precision), 0) * DamageMultiplier;

        internal (double Basic, double Total) NextTrialPower()
        {
            var build = GetComponent<KnowledgeCombatBuild>()?.SelectedBuild ?? StudyBuild.Precision;
            var expectation = HitExpectation(CriticalProbability, CriticalMultiplier, ExtraProbability, ExtraMultiplier);
            var basic = NextTrialAttack(KnowledgeCombatBuild.PencilMultiplier(build)) * expectation;
            var contributions = new System.Collections.Generic.List<double>();
            for (var i = 0; i < SkillCount; i++)
            {
                if (!SkillDiscovered(i)) continue;
                if (i >= 3)
                {
                    var id = RunBuildRules.Weapons[i];
                    var profile = RunWeaponBalance.Get(id);
                    var family = id == RunUpgrade.Ink || id == RunUpgrade.Static || id == RunUpgrade.Trail
                        ? WeaponFamily.Highlighter : WeaponFamily.Precision;
                    var bonus = StudentDamageBonus + .35d * FamilyDamageBonus(family);
                    contributions.Add(profile.Damage <= 0d ? 0d : (profile.Damage + .45d * bonus
                        + .5d * SkillBonus(SkillRank(i), SkillAwakening(i))) * DamageMultiplier / profile.Interval * expectation);
                    continue;
                }
                var specialized = i == (int)build;
                var student = StudentDamageBonus + SkillBonus(SkillRank(i), SkillAwakening(i));
                var gear = FamilyDamageBonus((WeaponFamily)i);
                var damage = i == 0 ? SurvivalStudyAttacks.SharpDamage(specialized, 0, student, gear, false)
                    : i == 1 ? SurvivalStudyAttacks.HighlighterDamage(specialized, 0, student, gear)
                    : SurvivalStudyAttacks.EraserDamage(specialized, 0, student, gear);
                var interval = i == 0 ? SurvivalStudyAttacks.SharpInterval(specialized)
                    : i == 1 ? SurvivalStudyAttacks.HighlighterInterval(specialized)
                    : SurvivalStudyAttacks.EraserInterval(specialized);
                contributions.Add((damage / interval + SkillAwakening(i)) * DamageMultiplier * expectation);
            }
            // Our utility weights are visible in the stat guide, separate from the reference's base formula.
            contributions.Sort((a,b)=>b.CompareTo(a));var skills=0d;
            for(var i=0;i<Math.Min(4,contributions.Count);i++)skills+=contributions[i];
            return (basic, basic + skills + NextTrialHealth * .02d);
        }

        private void SnapshotAdvancedStats()
        {
            var movement = director.Player.GetComponent<PlayerMovement>();
            if (movement != null) movement.PermanentSpeedTicks = StatTicks(StudentUpgrade.MoveSpeed);
            appliedCrit = CriticalProbability;
            appliedCritDamage = CriticalMultiplier;
            appliedInsight = ExtraProbability;
            appliedInsightDamage = ExtraMultiplier;
            Array.Copy(wallet.skillRanks, appliedSkillRanks, SkillCount);
            Array.Copy(wallet.skillAwakenings, appliedSkillAwakenings, SkillCount);
        }

        private static void AddEquipmentCopy(ref Wallet target, EquipmentId id, int count = 1)
        {
            target.ownedEquipmentMask |= 1 << (int)id;
            var index = (int)id;
            target.equipmentCopies[index] += Math.Min(count, int.MaxValue - target.equipmentCopies[index]);
        }

        private void AwardAdvanced(ref Wallet next, bool main, bool won, KnowledgeChallengeProgression challenge)
        {
            LastSkillPointReward = 0;
            LastDailyReward = null;
            if (main)
            {
                if (OpenDailyTasks(ref next))
                {
                    next.taskKills = (int)Math.Min(60L, (long)next.taskKills + director.Kills);
                    next.taskBestLevel = Math.Max(next.taskBestLevel, Math.Min(5, progression.Level));
                }
                LastSkillPointReward = won && LastRunFirstClear ? 1 : 0;
                next.skillPoints = AddSaturated(next.skillPoints, LastSkillPointReward);
                if (!won) return;
                next.awakeningInk = AddSaturated(next.awakeningInk, 4);
                next.awakeningShards = AddSaturated(next.awakeningShards, 3);
                return;
            }
            if (!won || challenge == null || !challenge.ActiveRewarded || !CanEarnDaily(challenge.ActiveChallenge)) return;
            if (OpenDailyTasks(ref next)) next.taskBossWins = 1;
            var index = (int)challenge.ActiveChallenge;
            next.dailyClaims = (int[])next.dailyClaims.Clone();
            next.dailyClaims[index] = DailyKey;
            next.gems = (int[])next.gems.Clone();
            switch (challenge.ActiveChallenge)
            {
                case KnowledgeChallenge.David:
                    next.researchCrystals = AddSaturated(next.researchCrystals, 20);
                    next.gearStones = AddSaturated(next.gearStones, 15);
                    LastDailyReward = "연구 결정 +20 · 강화석 +15";
                    break;
                case KnowledgeChallenge.Michelangelo:
                    next.goldMarks = AddSaturated(next.goldMarks, 20);
                    AddGem(ref next, 1);
                    LastDailyReward = "금빛 표식 +20 · 체력 보석 +1";
                    break;
                case KnowledgeChallenge.Oppenheimer:
                    next.awakeningInk = AddSaturated(next.awakeningInk, 12);
                    AddGem(ref next, 0);
                    LastDailyReward = "각성 잉크 +12 · 공격 보석 +1";
                    break;
                case KnowledgeChallenge.Einstein:
                    next.awakeningShards = AddSaturated(next.awakeningShards, 12);
                    AddGem(ref next, 2);
                    LastDailyReward = "각성 파편 +12 · 치명 보석 +1";
                    break;
            }
        }
        private static void AddGem(ref Wallet next, int index) { if (next.gems[index] < int.MaxValue) next.gems[index]++; }
        internal static string DailyReward(KnowledgeChallenge id) => id switch
        {
            KnowledgeChallenge.David => "연구 결정 20 · 강화석 15",
            KnowledgeChallenge.Michelangelo => "금빛 표식 20 · 체력 보석",
            KnowledgeChallenge.Oppenheimer => "각성 잉크 12 · 공격 보석",
            _ => "각성 파편 12 · 치명 보석"
        };

        internal const int TaskCount = 3;
        internal static int TaskGoal(int index) => index == 0 ? 60 : index == 1 ? 5 : 1;
        internal static int TaskBoxes(int index) => index == 2 ? 40 : 30;
        internal int TaskProgress(int index) => wallet.taskDate != DailyKey ? 0 : TaskProgress(wallet, index);
        private static int TaskProgress(Wallet target, int index)
            => index == 0 ? target.taskKills : index == 1 ? target.taskBestLevel : target.taskBossWins;
        internal bool TaskClaimed(int index) => wallet.taskDate == DailyKey && (wallet.taskClaims & (1 << index)) != 0;
        internal bool CanClaimTask(int index) => CanTransact && !TaskClaimed(index) && TaskProgress(index) >= TaskGoal(index);
        private static bool OpenDailyTasks(ref Wallet target)
        {
            var today = DailyKey;
            if (target.taskDate > today) return false;
            if (target.taskDate != today)
            {
                target.taskDate = today;
                target.taskKills = target.taskBestLevel = target.taskBossWins = target.taskClaims = 0;
            }
            return true;
        }
        // A negative index means all currently completed tasks.
        internal int ClaimTasks(int index)
        {
            if (!CanTransact || index >= TaskCount) return 0;
            var next = wallet;
            if (!OpenDailyTasks(ref next)) return 0;
            var total = 0;
            for (var i = 0; i < TaskCount; i++)
            {
                if ((index >= 0 && index != i) || (next.taskClaims & (1 << i)) != 0 || TaskProgress(next, i) < TaskGoal(i))
                    continue;
                var reward = (int)Math.Min((long)TaskBoxes(i), long.MaxValue - next.chestCount);
                if (reward < TaskBoxes(i)) continue;
                next.taskClaims |= 1 << i;
                next.chestCount += reward;
                total += reward;
            }
            if (total > 0) SaveWallet(next);
            return total;
        }

        private static int[] NormalizeArray(int[] old, int size, int maximum = int.MaxValue)
        {
            var result = new int[size];
            if (old != null)
                for (var i = 0; i < Math.Min(old.Length, size); i++) result[i] = Math.Max(0, Math.Min(maximum, old[i]));
            return result;
        }

        private static void NormalizeAdvancedWallet(ref Wallet value)
        {
            var size = KnowledgeEquipmentCatalog.Count;
            if (value.saveVersion < 12) MigrateAttackGrowth(ref value);
            value.studentMoveSpeedTicks = Math.Max(0, value.studentMoveSpeedTicks);
            value.retainedAttackBonus = double.IsNaN(value.retainedAttackBonus) || double.IsInfinity(value.retainedAttackBonus)
                ? 0d : Math.Max(0d, value.retainedAttackBonus);
            value.extraStudentTicks = NormalizeArray(value.extraStudentTicks, 4);
            value.equipmentCopies = NormalizeArray(value.equipmentCopies, size);
            value.equipmentAwakening = NormalizeArray(value.equipmentAwakening, size, GearAwakeningLimit);
            value.gearCapFloor = NormalizeArray(value.gearCapFloor, size);
            value.equipmentSockets = NormalizeArray(value.equipmentSockets, size, 4);
            value.gems = NormalizeArray(value.gems, 3);
            value.skillRanks = NormalizeArray(value.skillRanks, SkillCount, 40);
            value.skillAwakenings = NormalizeArray(value.skillAwakenings, SkillCount, SkillAwakeningLimit);
            value.researchRanks = NormalizeArray(value.researchRanks, ResearchCount, MaxResearch);
            value.contractRanks = NormalizeArray(value.contractRanks, ContractCount);
            for (var i = 0; i < ContractCount; i++) value.contractRanks[i] = Math.Min(ContractCap(i), value.contractRanks[i]);
            value.dailyClaims = NormalizeArray(value.dailyClaims, KnowledgeChallengeProgression.Count);
            value.discoveredSkills &= (1 << SkillCount) - 1;
            value.taskKills = Mathf.Clamp(value.taskKills, 0, 60);
            value.taskBestLevel = Mathf.Clamp(value.taskBestLevel, 0, 5);
            value.taskBossWins = Mathf.Clamp(value.taskBossWins, 0, 1);
            value.taskClaims &= (1 << TaskCount) - 1;
            value.chestMisses = NormalizeArray(value.chestMisses, 3, KnowledgeChestRules.GuaranteeCount - 1);
            value.chestAwakening = Mathf.Clamp(value.chestAwakening, 0, KnowledgeChestRules.MaximumAwakening);
            value.skillPoints = Math.Max(0, value.skillPoints);
            value.researchCrystals = Math.Max(0, value.researchCrystals);
            value.goldMarks = Math.Max(0, value.goldMarks);
            value.awakeningInk = Math.Max(0, value.awakeningInk);
            value.awakeningShards = Math.Max(0, value.awakeningShards);
            for (var i = 0; i < size; i++)
            {
                var ticks = EquipmentTicks(value, (EquipmentId)i);
                if (value.saveVersion < 6 && IsOwned(value, (EquipmentId)i))
                {
                    value.equipmentCopies[i] = Math.Max(1, value.equipmentCopies[i]);
                    value.gearCapFloor[i] = (int)Math.Min(int.MaxValue, ((long)ticks / 50 + 1) * 50);
                }
                value.gearCapFloor[i] = Math.Max(200, value.gearCapFloor[i]);
            }
        }

        private static void MigrateAttackGrowth(ref Wallet value)
        {
            // v11 extra slots 0/1 contributed 0.04/0.12 damage per tick; attack training contributes 0.02.
            // Collapse those retired investments into the single attack training track once on load.
            var previous = NormalizeArray(value.extraStudentTicks, 6);
            var total = (long)value.studentFocusLevel + previous[0] * 2L + previous[1] * 6L;
            value.studentFocusLevel = (int)Math.Min(int.MaxValue, total);
            value.retainedAttackBonus = Math.Max(0L, total - int.MaxValue) * StudentDamagePerLevel / 100d;
            value.extraStudentTicks = new[] { previous[2], previous[3], previous[4], previous[5] };
            var contracts = NormalizeArray(value.contractRanks, 4, 500);
            value.contractRanks = new[] { contracts[0] + contracts[1], contracts[2], contracts[3] };
        }
    }
}
