using System;
using UnityEngine;

namespace StudentRaiser
{
    public enum SkillEffectCue
    {
        SharpCast, HighlighterMark, HighlighterBurst, EraserWave,
        CompassCast, CompassHit, PlaneCast, PlaneHit, InkImpact, InkHit,
        ChalkCast, ChalkHit, StaticHit, BellWave, TrailPaint, AxisCast, AxisHit,
        AppleImpact, GuardPulse, HealingPulse, Heal, RicochetHit, Revive,
        DavidImpact, MarbleImpact, NuclearImpact, TimeCast, TimeRewind, TimeHit, PlayerHit,
        MobCharge, MobShotImpact, MobDefeat, HealingPulseHit
    }

    [Serializable]
    public sealed class SkillEffectDefinition
    {
        public SkillEffectCue Cue;
        public GameObject Prefab;
        public GameObject EvolvedPrefab;
        public bool UsesEvolution;
        public RunUpgrade Weapon;
        [Min(.01f)] public float Scale = 1f;
        [Min(.01f)] public float Duration = .3f;
        [Range(1, 24)] public int MaximumConcurrent = 6;
        [Min(0f)] public float MinimumInterval = .04f;
        public int SortingOrderOffset = 4;
    }

    [CreateAssetMenu(menuName = "Student Raiser/Combat Effects/Skill Effects")]
    public sealed class KnowledgeSkillEffectSettings : ScriptableObject
    {
        public SkillEffectDefinition[] Effects = Array.Empty<SkillEffectDefinition>();

        internal static KnowledgeSkillEffectSettings Load()
            => KnowledgeEffectStyle.Load<KnowledgeSkillEffectSettings>("SkillEffectSettings");

        internal SkillEffectDefinition Find(SkillEffectCue cue)
        {
            foreach (var effect in Effects)
                if (effect.Cue == cue) return effect;
            return null;
        }
    }
}
