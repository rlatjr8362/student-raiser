using System;
namespace StudentRaiser
{
    internal readonly struct RunWeaponProfile
    {
        internal readonly double Damage,Growth;
        internal readonly float Interval,Duration,Radius;
        internal RunWeaponProfile(double damage,double growth,float interval,float duration,float radius)
        {Damage=damage;Growth=growth;Interval=interval;Duration=duration;Radius=radius;}
    }
    internal static class RunWeaponBalance
    {
        internal static RunWeaponProfile Get(RunUpgrade id)=>id switch
        {
            RunUpgrade.Compass=>new RunWeaponProfile(8,2,1.1f,2f,2f),
            RunUpgrade.PaperPlane=>new RunWeaponProfile(6,2,3.2f,2.6f,.14f),
            RunUpgrade.Ink=>new RunWeaponProfile(3,1.5,4f,2.4f,1.15f),
            RunUpgrade.Chalk=>new RunWeaponProfile(7,2.5,3f,2.5f,.14f),
            RunUpgrade.Static=>new RunWeaponProfile(10,3,3.6f,.2f,3.2f),
            RunUpgrade.Bell=>new RunWeaponProfile(0,0,8f,.8f,3f),
            RunUpgrade.Trail=>new RunWeaponProfile(3,1,.6f,2.2f,.7f),
            RunUpgrade.Axis=>new RunWeaponProfile(8,2.5,3f,.2f,.25f),
            RunUpgrade.Apple=>new RunWeaponProfile(18,6,5f,.55f,1f),
            RunUpgrade.Guard=>new RunWeaponProfile(0,0,14f,1.6f,1f),
            _=>throw new ArgumentOutOfRangeException(nameof(id))
        };
        internal static float Interval(RunUpgrade id,int rank)
        {var p=Get(id);return Math.Max(.4f,p.Interval-(id==RunUpgrade.Bell?.3f:id==RunUpgrade.Guard?.6f:0f)*Math.Max(0,rank-1));}
    }
}
