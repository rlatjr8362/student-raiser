using System;
using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class SurvivalRunProgression
    {
        private bool revivalUsed;
        private double experienceRemainder;
        internal bool ExpandedCombat => GetComponent<KnowledgeCombatBuild>() is KnowledgeCombatBuild build && build.isActiveAndEnabled;
        internal int[] BuildRanks => ranks;
        public int ToolCount => RunBuildRules.CountKind(ranks,RunCardKind.Weapon);
        public int SupportCount => RunBuildRules.CountKind(ranks,RunCardKind.Support);
        public int StudyCount => RunBuildRules.CountKind(ranks,RunCardKind.Study);
        public int PassiveCount => RunBuildRules.CountPassives(ranks);
        private readonly System.Collections.Generic.List<RunUpgrade> passiveLoadout = new System.Collections.Generic.List<RunUpgrade>(RunBuildRules.PassiveSlots);
        public System.Collections.Generic.IReadOnlyList<RunUpgrade> PassiveLoadout => passiveLoadout;
        public int GetOwnedLevel(RunUpgrade upgrade) => RunBuildRules.OwnedLevel(ranks,upgrade);
        private void RefreshPassiveLoadout()
        {
            passiveLoadout.RemoveAll(id=>GetRank(id)==0);
            for(var i=0;i<ranks.Length && passiveLoadout.Count<RunBuildRules.PassiveSlots;i++)
                if(ranks[i]>0 && RunBuildRules.IsPassive((RunUpgrade)i) && !passiveLoadout.Contains((RunUpgrade)i))
                    passiveLoadout.Add((RunUpgrade)i);
        }
        public int EvolutionCount => RunBuildRules.CountKind(ranks,RunCardKind.Evolution);
        internal bool IsEvolved(RunUpgrade weaponId) => RunBuildRules.Evolved(ranks,weaponId);
        private int EmptyConcentrationSlots => GetRank(RunUpgrade.Concentration)>0 ? Mathf.Clamp(4-ToolCount,0,3) : 0;
        internal float DamageScale => ExpandedCombat ? 1f+.08f*GetRank(RunUpgrade.GlobalPower)+.06f*EmptyConcentrationSlots : 1f;
        internal float AreaScale => 1f+.08f*GetRank(RunUpgrade.Area);
        internal float DurationScale => 1f+.1f*GetRank(RunUpgrade.Duration);
        internal int ExtraTools => GetRank(RunUpgrade.ExtraPencil)/2;
        internal float CooldownScale => !ExpandedCombat ? 1f : Mathf.Max(.55f,1f-.05f*GetRank(RunUpgrade.Rapid)
            -.03f*EmptyConcentrationSlots-(GetRank(RunUpgrade.MovingStudy)>0 && expandedAttacks != null && expandedAttacks.IsMoving ? .1f : 0f));
        internal float SpawnIntervalScale => 1f-.04f*GetRank(RunUpgrade.Curse);
        internal bool TryRunRevival()
        {
            if(!RunActive && director != null && director.IsRunning && !revivalUsed && GetRank(RunUpgrade.Revival)>0)
            {revivalUsed=true;return director.Player.Revive(.3f,1.2f);}
            return false;
        }
        internal int ModifyExperience(int value)
        {
            experienceRemainder += value*(1d+.06d*GetRank(RunUpgrade.Growth));
            var whole=(int)Math.Floor(experienceRemainder+1e-8d);experienceRemainder-=whole;return whole;
        }
        internal string RecipeText(RunUpgrade weaponId)
        {
            var i=Array.IndexOf(RunBuildRules.Weapons,weaponId);
            if(i<0)return "";
            var catalyst=RunBuildRules.Catalysts[i];
            return IsEvolved(weaponId)?"진화 완료":$"진화: 도구 {RunBuildRules.WeaponLevel(ranks,weaponId)}/5 + {RunUpgradeCard.Get(catalyst).Title} {GetRank(catalyst)}/3 · 5분 이후";
        }
        private RunUpgrade ChooseAutoUpgrade()
        {
            // User order breaks ties; milestones avoid an endless sequence of pencil-only choices.
            var best=offer[0];var bestScore=int.MinValue;
            foreach(var id in offer)
            {var score=AutoScore(id);if(score>bestScore){best=id;bestScore=score;}}
            return best;
        }
        private int AutoScore(RunUpgrade id)
        {
            if(!ExpandedCombat)return -priority.IndexOf(id);
            var c=RunUpgradeCard.Get(id);var rank=GetRank(id);var score=30;
            if(c.Kind==RunCardKind.Evolution)return 1000;
            if(id==RunUpgrade.Recovery)return 0;
            if(id==RunUpgrade.Curse)return -100;
            if(id==RunUpgrade.MoveSpeed&&rank==0 && ToolCount>0)return 160;
            if(c.Kind==RunCardKind.Weapon)score=rank>0?95:ToolCount<2?110:65;
            if(c.Kind==RunCardKind.WeaponUpgrade)score=95;
            if(id==RunUpgrade.Power&&rank<2)return 150;
            if(id==RunUpgrade.Power)score=45;
            if(c.Kind==RunCardKind.Support)score=rank<3?65:40;
            if(c.Kind==RunCardKind.Study)score=70;
            if(id==RunUpgrade.Revival && director.Player.ExactCurrentHealth/director.Player.ExactMaxHealth<.4d)score=130;
            var build=GetComponent<KnowledgeCombatBuild>().ActiveBuild;
            var family=build==StudyBuild.Precision?new[]{RunUpgrade.Sharp,RunUpgrade.PaperPlane,RunUpgrade.Chalk,RunUpgrade.Apple}
                :build==StudyBuild.Highlighter?new[]{RunUpgrade.Highlighter,RunUpgrade.Ink,RunUpgrade.Static,RunUpgrade.Axis}
                :new[]{RunUpgrade.Eraser,RunUpgrade.Compass,RunUpgrade.Bell,RunUpgrade.Guard};
            var weaponId=c.Kind==RunCardKind.WeaponUpgrade?c.Requires.Value:id;
            if(Array.IndexOf(family,weaponId)>=0)score+=20;
            else if(c.Kind==RunCardKind.Weapon&&rank==0&&ToolCount>0)score=25;
            for(var i=0;i<RunBuildRules.Weapons.Length;i++)
                if(id==RunBuildRules.Catalysts[i]&&RunBuildRules.WeaponLevel(ranks,RunBuildRules.Weapons[i])>=3&&rank<3)score=Math.Max(score,145);
            return score;
        }
    }
}
