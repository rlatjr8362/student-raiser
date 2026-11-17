using System;
using UnityEngine;

namespace StudentRaiser
{
    internal static class KnowledgeUpgradeArtwork
    {
        private static Texture2D upgrades, stats;
        private static readonly RunUpgrade[] UpgradeFrames =
        {
            RunUpgrade.Power, RunUpgrade.Rapid, RunUpgrade.Range, RunUpgrade.ExtraPencil,
            RunUpgrade.SharpPower, RunUpgrade.HighlighterSpread, RunUpgrade.EraserPower,
            RunUpgrade.Pickup, RunUpgrade.MoveSpeed, RunUpgrade.GlobalPower, RunUpgrade.Area,
            RunUpgrade.Duration, RunUpgrade.Armor, RunUpgrade.Regeneration, RunUpgrade.Growth,
            RunUpgrade.Revival, RunUpgrade.Curse, RunUpgrade.MovingStudy, RunUpgrade.Concentration,
            RunUpgrade.Ricochet, RunUpgrade.HealingPulse, RunUpgrade.Recovery
        };

        // The caller owns each runtime sprite; imported textures remain shared Resources assets.
        internal static Sprite Load(RunUpgrade id)
        {
            var index = Array.IndexOf(UpgradeFrames, id);
            if (index < 0) return null;
            if (upgrades == null) upgrades = Resources.Load<Texture2D>("KnowledgeUI/UpgradeIconsV3");
            return Frame(upgrades, index, 6, 4, id.ToString());
        }

        internal static Sprite LoadStat(StudentUpgrade id)
        {
            if (id == StudentUpgrade.MoveSpeed) return Load(RunUpgrade.MoveSpeed);
            var index = id switch
            {
                StudentUpgrade.Focus => 0, StudentUpgrade.Stamina => 1,
                StudentUpgrade.CriticalChance => 3, StudentUpgrade.CriticalDamage => 4,
                StudentUpgrade.InsightChance => 5, StudentUpgrade.InsightDamage => 6, _ => -1
            };
            if (index < 0) return null;
            if (stats == null) stats = Resources.Load<Texture2D>("KnowledgeUI/StudentStatIconsV3");
            return Frame(stats, index, 4, 2, id.ToString());
        }

        private static Sprite Frame(Texture2D texture, int index, int columns, int rows, string name)
        {
            if (texture == null) return null;
            var cell = new Vector2(texture.width / (float)columns, texture.height / (float)rows);
            var rect = new Rect(index % columns * cell.x,
                texture.height - (index / columns + 1) * cell.y, cell.x, cell.y);
            var sprite = Sprite.Create(texture, rect, Vector2.one * .5f, cell.y / .6f, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }
    }
}
