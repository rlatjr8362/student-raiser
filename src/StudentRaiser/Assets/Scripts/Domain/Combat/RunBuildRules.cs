using System;
using System.Collections.Generic;

namespace StudentRaiser
{
    // Shared by runtime and statistical tests; no Unity engine dependencies.
    internal static class RunBuildRules
    {
        internal const int WeaponSlots=4, PassiveSlots=6;
        internal static readonly RunUpgrade[] Weapons={RunUpgrade.Sharp,RunUpgrade.Highlighter,RunUpgrade.Eraser,
            RunUpgrade.Compass,RunUpgrade.PaperPlane,RunUpgrade.Ink,RunUpgrade.Chalk,RunUpgrade.Static,
            RunUpgrade.Bell,RunUpgrade.Trail,RunUpgrade.Axis,RunUpgrade.Apple,RunUpgrade.Guard};
        internal static readonly RunUpgrade[] Catalysts={RunUpgrade.Rapid,RunUpgrade.Area,RunUpgrade.Armor,
            RunUpgrade.Duration,RunUpgrade.ExtraPencil,RunUpgrade.Area,RunUpgrade.Duration,RunUpgrade.ExtraPencil,
            RunUpgrade.Rapid,RunUpgrade.MoveSpeed,RunUpgrade.Area,RunUpgrade.GlobalPower,RunUpgrade.Armor};
        internal static int CountKind(int[] ranks,RunCardKind kind)
        {var count=0;for(var i=0;i<ranks.Length;i++)if(ranks[i]>0&&RunUpgradeCard.Get((RunUpgrade)i).Kind==kind)count++;return count;}
        internal static bool IsPassive(RunUpgrade id)
            => RunUpgradeCard.Get(id).Kind==RunCardKind.Support || RunUpgradeCard.Get(id).Kind==RunCardKind.Study;
        internal static int CountPassives(int[] ranks)
            => CountKind(ranks,RunCardKind.Support)+CountKind(ranks,RunCardKind.Study);
        // Dedicated upgrade cards (e.g. sharp refills) belong to the already acquired weapon.
        internal static int OwnedLevel(int[] ranks,RunUpgrade id)
        {
            var card=RunUpgradeCard.Get(id);
            if(card.Kind==RunCardKind.Weapon)return WeaponLevel(ranks,id);
            if((card.Kind==RunCardKind.WeaponUpgrade || card.Kind==RunCardKind.Evolution) && card.Requires.HasValue)
                return WeaponLevel(ranks,card.Requires.Value);
            return ranks[(int)id];
        }
        internal static int WeaponLevel(int[] r,RunUpgrade w)=>w==RunUpgrade.Sharp?r[(int)w]+r[(int)RunUpgrade.SharpPower]
            :w==RunUpgrade.Highlighter?r[(int)w]+r[(int)RunUpgrade.HighlighterSpread]
            :w==RunUpgrade.Eraser?r[(int)w]+r[(int)RunUpgrade.EraserPower]:r[(int)w];
        internal static bool Evolved(int[] r,RunUpgrade w)
        {var i=Array.IndexOf(Weapons,w);return i>=0&&r[(int)RunUpgrade.EvolvedSharp+i]>0;}
        internal static bool Eligible(int[] r,RunUpgrade id,int level,double seconds,bool expanded=true)
        {
            var c=RunUpgradeCard.Get(id);
            if(c.Kind==RunCardKind.Recovery||level<c.MinLevel||r[(int)id]>=c.MaxRank)return false;
            if(!expanded&&(int)id>=12)return false;
            if(c.Requires.HasValue&&r[(int)c.Requires.Value]==0)return false;
            if(c.Kind==RunCardKind.Evolution)
            {var i=(int)id-(int)RunUpgrade.EvolvedSharp;return seconds>=300&&WeaponLevel(r,Weapons[i])==5&&r[(int)Catalysts[i]]>=3;}
            if(r[(int)id]==0 && IsPassive(id) && CountPassives(r)>=PassiveSlots)return false;
            if(!expanded)return true;
            if(r[(int)id]==0)
            {
                if(c.Kind==RunCardKind.Weapon&&CountKind(r,RunCardKind.Weapon)>=WeaponSlots)return false;
            }
            if(id==RunUpgrade.Duration&&r[(int)RunUpgrade.Highlighter]+r[(int)RunUpgrade.Compass]+r[(int)RunUpgrade.Ink]+r[(int)RunUpgrade.Chalk]+r[(int)RunUpgrade.Bell]+r[(int)RunUpgrade.Trail]==0)return false;
            if(id==RunUpgrade.Area&&CountKind(r,RunCardKind.Weapon)==0)return false;
            if(id==RunUpgrade.Concentration&&CountKind(r,RunCardKind.Weapon)>=3)return false;
            return true;
        }
        internal static RunUpgrade TakeRandom(List<RunUpgrade> pool,double roll)
        {
            if(pool.Count==0)throw new InvalidOperationException("Empty upgrade pool.");
            var index=(int)(Math.Max(0d,Math.Min(.999999999999d,roll))*pool.Count);
            var id=pool[index];pool.RemoveAt(index);return id;
        }
        internal static void Draw(int[] r,int level,double seconds,Func<double> random,List<RunUpgrade> output,bool expanded=true)
        {
            output.Clear();var pool=new List<RunUpgrade>();
            for(var i=0;i<RunUpgradeCard.Count;i++)if(Eligible(r,(RunUpgrade)i,level,seconds,expanded))pool.Add((RunUpgrade)i);
            // All eligible cards have equal odds, sampled without replacement.
            while(output.Count<3&&pool.Count>0)output.Add(TakeRandom(pool,random()));
            if(output.Count==0)output.Add(RunUpgrade.Recovery);
        }
    }
}
