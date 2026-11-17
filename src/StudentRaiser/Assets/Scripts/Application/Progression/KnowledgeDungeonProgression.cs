using System;

namespace StudentRaiser
{
    internal enum DungeonKind { None, Tower, LostProperty, Defense, ScoreBoss, Raid, Monthly }
    internal enum DungeonMaterial { Stones, Pieces, Tickets }

    internal readonly struct DungeonRun
    {
        internal readonly DungeonKind Kind;
        internal readonly int Floor;
        internal readonly DungeonMaterial Material;
        internal readonly bool Awakened;
        internal readonly RaidDifficulty RaidDifficulty;
        internal readonly int MonthlyStage, MonthlyPeriod;

        private DungeonRun(DungeonKind kind, int floor, DungeonMaterial material, bool awakened,
            RaidDifficulty raidDifficulty = default, int monthlyStage = 0, int monthlyPeriod = 0)
        {
            Kind = kind;
            Floor = floor;
            Material = material;
            Awakened = awakened;
            RaidDifficulty = raidDifficulty;
            MonthlyStage = monthlyStage;
            MonthlyPeriod = monthlyPeriod;
        }

        internal static DungeonRun Tower(int floor) => new DungeonRun(DungeonKind.Tower, floor, default, false);
        internal static DungeonRun Farm(DungeonMaterial material, bool awakened)
            => new DungeonRun(DungeonKind.LostProperty, 0, material, awakened);
        internal static DungeonRun Special(DungeonKind kind) => new DungeonRun(kind, 0, default, false);
        internal static DungeonRun SoloRaid(RaidDifficulty difficulty) => new DungeonRun(DungeonKind.Raid, 0, default, false, difficulty);
        internal static DungeonRun Monthly(int stage, int period)
            => new DungeonRun(DungeonKind.Monthly, 0, default, false, monthlyStage: stage, monthlyPeriod: period);
        internal bool BossFloor => Kind == DungeonKind.Tower && Floor % 10 == 0;
        internal bool IsSpecial => Kind == DungeonKind.Defense || Kind == DungeonKind.ScoreBoss;
        internal int TimeLimit => Kind switch
        {
            DungeonKind.Raid => KnowledgeRaidRules.Get(RaidDifficulty).Seconds,
            DungeonKind.Monthly => MonthlyExamRules.Seconds(MonthlyStage),
            _ => BossFloor ? 90 : Awakened ? 45 : 60
        };
        internal string Title => Kind switch
        {
            DungeonKind.Tower => $"오답노트 보관탑 · {Floor}층",
            DungeonKind.Defense => "답안지 방어전",
            DungeonKind.ScoreBoss => "60초 모의 채점",
            DungeonKind.Raid => $"감독관 레이드 · {KnowledgeRaidRules.Get(RaidDifficulty).Title}",
            DungeonKind.Monthly => $"월간 모의고사 · {MonthlyStage}단계",
            _ => FarmTitle(Awakened)
        };
        internal static string FarmTitle(bool awakened) => awakened ? "압수품 보관실" : "분실물 보관소";
    }

    internal readonly struct DungeonReward
    {
        internal readonly int Stones, Pieces, SpiritTickets, WingTickets, Chests, Research;
        internal DungeonReward(int stones, int pieces, int spirits, int wings, int chests, int research = 0)
        {
            Stones = stones;
            Pieces = pieces;
            SpiritTickets = spirits;
            WingTickets = wings;
            Chests = chests;
            Research = research;
        }
    }

    internal static class KnowledgeDungeonRules
    {
        internal const int ExamKillGate = 15;
        internal const int UnlockFloor = 3;
        internal const int AwakeningFloor = 10;
        internal const int MaximumFloor = 30;
        internal const int FarmKills = 30;
        internal const int FarmPackSize = 5;

        internal static DungeonReward TowerReward(int floor) => floor switch
        {
            10 => new DungeonReward(40, 15, 0, 0, 30),
            20 => new DungeonReward(50, 20, 0, 0, 50),
            30 => new DungeonReward(60, 25, 0, 0, 70),
            _ => new DungeonReward(12 + 4 * (floor / 10), 4 + floor / 10, 0, 0, 0)
        };

        internal static string MaterialTitle(DungeonMaterial material) => material switch
        {
            DungeonMaterial.Stones => "강화석",
            DungeonMaterial.Pieces => "공방 조각",
            _ => "정령·날개 소환권"
        };

        internal static DungeonReward FarmReward(DungeonMaterial material, bool awakened, int kills, bool managerDefeated)
        {
            var bands = Math.Clamp(kills / 10, 0, 3);
            var boss = managerDefeated ? 1 : 0;
            return material switch
            {
                DungeonMaterial.Stones => new DungeonReward((bands + boss) * (awakened ? 12 : 8), 0, 0, 0, 0),
                DungeonMaterial.Pieces => new DungeonReward(0, (bands + boss) * (awakened ? 5 : 3), 0, 0, 0),
                DungeonMaterial.Tickets => new DungeonReward(0, 0, bands * (awakened ? 2 : 1) + boss * 2,
                    bands * (awakened ? 2 : 1) + boss * 2, 0),
                _ => default
            };
        }

        internal static KnowledgeChallenge FloorBoss(int floor) => floor switch
        {
            10 => KnowledgeChallenge.David,
            20 => KnowledgeChallenge.Michelangelo,
            _ => KnowledgeChallenge.Oppenheimer
        };
    }

    public sealed partial class SurvivalPermanentProgression
    {
        internal bool DungeonsAvailable => director.UsesTimedExam;
        internal bool IsKnowledgeTestScene => DungeonsAvailable && gameObject.scene.path == "Assets/Scenes/SurvivalKnowledgeTest.unity";
        internal int DungeonExamKills => wallet.dungeonExamKills;
        internal bool TowerUnlocked => DungeonsAvailable && DungeonExamKills >= KnowledgeDungeonRules.ExamKillGate;
        internal int TowerHighest => wallet.dungeonTowerHighest;
        internal bool FarmUnlocked => TowerUnlocked && TowerHighest >= KnowledgeDungeonRules.UnlockFloor;
        internal bool FarmAwakened => FarmUnlocked && TowerHighest >= KnowledgeDungeonRules.AwakeningFloor;
        internal int FarmTicketCapacity => FarmAwakened ? 3 : 1;
        internal int FarmTickets => FarmUnlocked ? TicketBalance(wallet, DailyKey, FarmTicketCapacity) : 0;
        internal DungeonReward LastDungeonReward { get; private set; }
        internal bool LastTowerFirstClear { get; private set; }

        internal bool CanEnterTower(int floor) => CanTransact && TowerUnlocked && floor >= 1
            && floor <= Math.Min(KnowledgeDungeonRules.MaximumFloor, TowerHighest + 1);

        internal bool TryEnterTower(int floor, bool abandon)
        {
            if (!CanEnterTower(floor) || (director.IsRunning && !abandon)) return false;
            director.StartDungeon(DungeonRun.Tower(floor));
            return true;
        }

        internal bool CanEnterFarm => CanTransact && FarmTickets > 0;

        internal bool TryEnterFarm(DungeonMaterial material, bool abandon)
        {
            if (!CanEnterFarm || (uint)material > (uint)DungeonMaterial.Tickets || (director.IsRunning && !abandon)) return false;
            var today = DailyKey;
            var tickets = TicketBalance(wallet, today, FarmTicketCapacity);
            if (tickets <= 0) return false;
            var next = wallet;
            next.dungeonFarmTickets = tickets - 1;
            next.dungeonFarmDay = Math.Max(next.dungeonFarmDay, today);
            SaveWallet(next);
            director.StartDungeon(DungeonRun.Farm(material, FarmAwakened));
            return true;
        }

        private static int TicketBalance(Wallet value, int today, int capacity)
        {
            var days = Math.Max(0L, (long)today - value.dungeonFarmDay);
            return (int)Math.Min(capacity, value.dungeonFarmTickets + days);
        }

        private void RecordDungeonExamKills(ref Wallet next)
        {
            if (!DungeonsAvailable) return;
            next.dungeonExamKills = (int)Math.Min(KnowledgeDungeonRules.ExamKillGate, (long)next.dungeonExamKills + director.Kills);
        }

        private void SettleDungeon()
        {
            var run = director.Dungeon;
            var next = wallet;
            var reward = default(DungeonReward);
            var specialRecordUpdated = false;
            if (run.Kind == DungeonKind.Tower && director.Phase == SurvivalPhase.Victory && run.Floor == next.dungeonTowerHighest + 1)
            {
                LastTowerFirstClear = true;
                if (run.Floor == KnowledgeDungeonRules.UnlockFloor)
                {
                    next.dungeonFarmTickets = 1;
                    next.dungeonFarmDay = DailyKey;
                }
                else if (run.Floor == KnowledgeDungeonRules.AwakeningFloor)
                {
                    // Apply elapsed days at the original capacity before unlocking storage for future days.
                    var today = DailyKey;
                    next.dungeonFarmTickets = TicketBalance(next, today, FarmTicketCapacity);
                    next.dungeonFarmDay = Math.Max(next.dungeonFarmDay, today);
                }
                next.dungeonTowerHighest = run.Floor;
                reward = KnowledgeDungeonRules.TowerReward(run.Floor);
            }
            else if (run.Kind == DungeonKind.LostProperty)
                reward = KnowledgeDungeonRules.FarmReward(run.Material, run.Awakened, director.Kills, director.DungeonManagerDefeated);
            else if (run.IsSpecial)
                reward = SettleSpecialExam(ref next, run.Kind, out specialRecordUpdated);
            else if (run.Kind == DungeonKind.Raid && director.Phase == SurvivalPhase.Victory)
                reward = SettleRaid(ref next, run.RaidDifficulty);
            else if (run.Kind == DungeonKind.Monthly && director.Phase == SurvivalPhase.Victory)
                reward = SettleMonthlyExam(ref next, run);

            var stones = CreditDungeonReward(ref next.gearStones, reward.Stones);
            var pieces = CreditDungeonReward(ref next.workshopPieces, reward.Pieces);
            var spirits = CreditDungeonReward(ref next.spiritTickets, reward.SpiritTickets);
            var wings = CreditDungeonReward(ref next.wingTickets, reward.WingTickets);
            var chests = CreditDungeonReward(ref next.chestCount, reward.Chests);
            var research = CreditDungeonReward(ref next.researchCrystals, reward.Research);
            LastDungeonReward = new DungeonReward(stones, pieces, spirits, wings, chests, research);
            if (LastTowerFirstClear || LastRaidFirstClear || LastMonthlyFirstClear || specialRecordUpdated
                || stones > 0 || pieces > 0 || spirits > 0 || wings > 0
                || chests > 0 || research > 0) SaveWallet(next);
            HasResult = true;
        }

        private static int CreditDungeonReward(ref long balance, int reward)
        {
            var received = (int)Math.Min(long.MaxValue - balance, reward);
            balance += received;
            return received;
        }

        private static void NormalizeDungeonWallet(ref Wallet value)
        {
            value.dungeonExamKills = Math.Clamp(value.dungeonExamKills, 0, KnowledgeDungeonRules.ExamKillGate);
            if (value.saveVersion < 8)
            {
                // A recorded stage clear or a qualifying daily task already proves eligibility.
                if (Array.IndexOf(value.claimedStageChestRewards, true) >= 0 || value.taskKills >= KnowledgeDungeonRules.ExamKillGate)
                    value.dungeonExamKills = KnowledgeDungeonRules.ExamKillGate;
                else value.dungeonExamKills = Math.Max(value.dungeonExamKills, Math.Max(value.taskKills, value.supportKillRemainder));
            }
            value.dungeonTowerHighest = Math.Clamp(value.dungeonTowerHighest, 0, KnowledgeDungeonRules.MaximumFloor);
            value.dungeonFarmTickets = Math.Clamp(value.dungeonFarmTickets, 0, value.dungeonTowerHighest >= KnowledgeDungeonRules.AwakeningFloor ? 3 : 1);
            if (value.dungeonFarmDay <= 0) value.dungeonFarmDay = DailyKey;
            NormalizeSpecialExamWallet(ref value);
            value.raidHighestClear = Math.Clamp(value.raidHighestClear, 0, KnowledgeRaidRules.Count);
            NormalizeMonthlyExamWallet(ref value);
        }
    }
}
