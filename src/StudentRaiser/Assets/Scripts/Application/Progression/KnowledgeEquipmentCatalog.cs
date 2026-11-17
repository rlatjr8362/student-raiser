using System;
using System.Collections.Generic;

namespace StudentRaiser
{
    // Retain surviving IDs; retired IDs 2 and 3 are no longer valid upgrades.
    public enum StudentUpgrade { Focus = 0, Stamina = 1, CriticalChance = 4, CriticalDamage = 5, InsightChance = 6, InsightDamage = 7, MoveSpeed = 8 }
    // Existing saved IDs 0..3 must never move.
    public enum EquipmentId
    {
        StarterPencil, StudyPencil, StarterBackpack, StudyBackpack, MasterSharp,
        BasicHighlighter, StudyHighlighter, MasterHighlighter, BasicEraser, StudyEraser, MasterEraser,
        HonorPencil, LegendPencil, MythicPencil, HonorHighlighter, LegendHighlighter, MythicHighlighter,
        HonorEraser, LegendEraser, MythicEraser
    }
    public enum WeaponFamily { Precision, Highlighter, Eraser }
    public enum EquipmentRarity { Common, Fine, Rare, Heroic, Legendary, Mythic }

    public readonly struct KnowledgeEquipmentDefinition
    {
        public EquipmentId Id { get; }
        public PermanentUpgrade Slot { get; }
        public string Title { get; }
        public string Description { get; }
        public string Rarity => Tier switch
        {
            EquipmentRarity.Fine => "고급", EquipmentRarity.Rare => "희귀", EquipmentRarity.Heroic => "영웅",
            EquipmentRarity.Legendary => "전설", EquipmentRarity.Mythic => "신화", _ => "기본"
        };
        public int ArtIndex { get; }
        public int PurchaseCost { get; }
        public int BaseBonus { get; }
        public WeaponFamily Family { get; }
        public EquipmentRarity Tier { get; }
        public bool IsWeapon => Slot == PermanentUpgrade.Pencil;
        public string EffectLabel => !IsWeapon ? "최대 체력" : Family == WeaponFamily.Highlighter ? "표식 폭발 피해"
            : Family == WeaponFamily.Eraser ? "지우개 파동 피해" : "연필·샤프 피해";

        internal KnowledgeEquipmentDefinition(EquipmentId id, PermanentUpgrade slot, string title,
            string description, EquipmentRarity tier, int artIndex, int purchaseCost, int baseBonus,
            WeaponFamily family = WeaponFamily.Precision)
        {
            Id = id; Slot = slot; Title = title; Description = description; Tier = tier;
            ArtIndex = artIndex; PurchaseCost = purchaseCost; BaseBonus = baseBonus; Family = family;
        }
    }

    public static class KnowledgeEquipmentCatalog
    {
        private static readonly KnowledgeEquipmentDefinition[] Items =
        {
            new KnowledgeEquipmentDefinition(EquipmentId.StarterPencil, PermanentUpgrade.Pencil,
                "몽당연필", "처음부터 함께한 연필. 강화로 연필과 샤프 피해를 높입니다.", EquipmentRarity.Common, 1, 0, 0),
            new KnowledgeEquipmentDefinition(EquipmentId.StudyPencil, PermanentUpgrade.Pencil,
                "모범생 연필", "연필·샤프 피해 +6. 이 연필의 강화는 따로 저장됩니다.", EquipmentRarity.Fine, 1, 120, 6),
            new KnowledgeEquipmentDefinition(EquipmentId.StarterBackpack, PermanentUpgrade.Backpack,
                "책가방", "처음부터 함께한 책가방. 강화로 최대 체력을 높입니다.", EquipmentRarity.Common, 2, 0, 0),
            new KnowledgeEquipmentDefinition(EquipmentId.StudyBackpack, PermanentUpgrade.Backpack,
                "튼튼한 책가방", "기본 체력 +40. 강화 단계는 이 가방에 따로 저장됩니다.", EquipmentRarity.Fine, 2, 160, 40),
            new KnowledgeEquipmentDefinition(EquipmentId.MasterSharp, PermanentUpgrade.Pencil,
                "수석 샤프", "연필·샤프 피해 +12. 관통 공격과 집중 공격을 돕습니다.", EquipmentRarity.Rare, 3, 0, 12),
            new KnowledgeEquipmentDefinition(EquipmentId.BasicHighlighter, PermanentUpgrade.Pencil,
                "노랑 형광펜", "표식 폭발 피해 +3. 형광펜 스킬을 사용할 때 적용됩니다.", EquipmentRarity.Common, 4, 0, 3, WeaponFamily.Highlighter),
            new KnowledgeEquipmentDefinition(EquipmentId.StudyHighlighter, PermanentUpgrade.Pencil,
                "핵심 형광펜", "표식 폭발 피해 +6. 표식 연쇄의 피해도 함께 높입니다.", EquipmentRarity.Fine, 4, 0, 6, WeaponFamily.Highlighter),
            new KnowledgeEquipmentDefinition(EquipmentId.MasterHighlighter, PermanentUpgrade.Pencil,
                "수석 형광펜", "표식 폭발 피해 +12. 혼자 남은 보스에게도 적용됩니다.", EquipmentRarity.Rare, 4, 0, 12, WeaponFamily.Highlighter),
            new KnowledgeEquipmentDefinition(EquipmentId.BasicEraser, PermanentUpgrade.Pencil,
                "말랑 지우개", "지우개 파동 피해 +3. 지우개 스킬을 사용할 때 적용됩니다.", EquipmentRarity.Common, 6, 0, 3, WeaponFamily.Eraser),
            new KnowledgeEquipmentDefinition(EquipmentId.StudyEraser, PermanentUpgrade.Pencil,
                "깔끔 지우개", "지우개 파동 피해 +6. 근거리 파동의 피해를 높입니다.", EquipmentRarity.Fine, 6, 0, 6, WeaponFamily.Eraser),
            new KnowledgeEquipmentDefinition(EquipmentId.MasterEraser, PermanentUpgrade.Pencil,
                "수석 지우개", "지우개 파동 피해 +12. 주기적으로 나가는 근접 파동의 피해를 높입니다.", EquipmentRarity.Rare, 6, 0, 12, WeaponFamily.Eraser),
            Tiered(EquipmentId.HonorPencil, "명예의 제도 샤프", EquipmentRarity.Heroic, 3, 18, WeaponFamily.Precision),
            Tiered(EquipmentId.LegendPencil, "별빛 제도 샤프", EquipmentRarity.Legendary, 3, 27, WeaponFamily.Precision),
            Tiered(EquipmentId.MythicPencil, "최종 답안 연필", EquipmentRarity.Mythic, 1, 40, WeaponFamily.Precision),
            Tiered(EquipmentId.HonorHighlighter, "보랏빛 형광펜", EquipmentRarity.Heroic, 4, 18, WeaponFamily.Highlighter),
            Tiered(EquipmentId.LegendHighlighter, "별빛 형광펜", EquipmentRarity.Legendary, 4, 27, WeaponFamily.Highlighter),
            Tiered(EquipmentId.MythicHighlighter, "최종 답안 형광펜", EquipmentRarity.Mythic, 4, 40, WeaponFamily.Highlighter),
            Tiered(EquipmentId.HonorEraser, "유리 가루 지우개", EquipmentRarity.Heroic, 6, 18, WeaponFamily.Eraser),
            Tiered(EquipmentId.LegendEraser, "별빛 지우개", EquipmentRarity.Legendary, 6, 27, WeaponFamily.Eraser),
            Tiered(EquipmentId.MythicEraser, "최종 답안 지우개", EquipmentRarity.Mythic, 6, 40, WeaponFamily.Eraser)
        };
        private static KnowledgeEquipmentDefinition Tiered(EquipmentId id, string name, EquipmentRarity tier, int art,
            int bonus, WeaponFamily family) => new KnowledgeEquipmentDefinition(id, PermanentUpgrade.Pencil, name,
                "계열 상자 또는 같은 계열의 하위 장비 승급으로 획득합니다.", tier, art, 0, bonus, family);
        private static readonly IReadOnlyList<KnowledgeEquipmentDefinition> ReadOnlyItems = Array.AsReadOnly(Items);
        private static readonly IReadOnlyList<KnowledgeEquipmentDefinition>[] FamilyItems =
        {
            Array.AsReadOnly(new[] { Items[0], Items[1], Items[4], Items[11], Items[12], Items[13] }),
            Array.AsReadOnly(new[] { Items[5], Items[6], Items[7], Items[14], Items[15], Items[16] }),
            Array.AsReadOnly(new[] { Items[8], Items[9], Items[10], Items[17], Items[18], Items[19] })
        };
        public static int Count => Items.Length;
        public static IReadOnlyList<KnowledgeEquipmentDefinition> All => ReadOnlyItems;
        public static bool IsValid(EquipmentId id) => (int)id >= 0 && (int)id < Items.Length;
        public static bool IsValidFamily(WeaponFamily family) => (int)family >= 0 && (int)family < FamilyItems.Length;
        public static KnowledgeEquipmentDefinition Get(EquipmentId id)
        {
            if (!IsValid(id)) throw new ArgumentOutOfRangeException(nameof(id));
            return Items[(int)id];
        }
        public static IReadOnlyList<KnowledgeEquipmentDefinition> ForFamily(WeaponFamily family)
            => IsValidFamily(family) ? FamilyItems[(int)family] : Array.Empty<KnowledgeEquipmentDefinition>();
        public static string FamilyTitle(WeaponFamily family) => family == WeaponFamily.Highlighter ? "형광펜"
            : family == WeaponFamily.Eraser ? "지우개" : "연필·샤프";
    }
}
