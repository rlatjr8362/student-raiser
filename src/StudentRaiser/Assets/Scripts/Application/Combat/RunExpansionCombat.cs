using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace StudentRaiser
{
    // Bounded effects and hit windows keep quantity/area builds from multiplying overlapping damage.
    internal sealed class RunExpansionCombat
    {
        private readonly SurvivalWaveDirector director;
        private readonly SurvivalRunProgression run;
        private readonly GameObject root;
        private readonly Dictionary<RunUpgrade,Sprite> artwork=new Dictionary<RunUpgrade,Sprite>();
        private readonly List<EnemyHealth> targets=new List<EnemyHealth>(160);
        private readonly List<EnemyHealth> nearby=new List<EnemyHealth>(160);
        private readonly List<Shot> shots=new List<Shot>(24);
        private readonly List<Zone> zones=new List<Zone>(24);
        private readonly List<Visual> visuals=new List<Visual>(64);
        private readonly Dictionary<EnemyHealth,HitWindow> windows=new Dictionary<EnemyHealth,HitWindow>();
        private readonly float[] cooldowns=new float[10];
        private readonly float[] castIntervals=new float[10];
        private readonly SpriteRenderer[] orbitSprites=new SpriteRenderer[4];
        private Material material;
        private Vector3 lastPosition,lastTrail;
        private float time,orbitRemaining,orbitCooldown,orbitCycleDuration,healingTimer,pulseCooldown;
        private SurvivalPermanentProgression permanent;
        internal bool IsMoving {get;private set;}
        internal readonly int[] CastCounts=new int[10];
        internal readonly double[] DamageTotals=new double[10];
        internal int PeakShots {get;private set;}
        internal int PeakZones {get;private set;}

        private sealed class Visual
        {
            internal SpriteRenderer Sprite;
            internal LineRenderer Line;
            internal float Remaining,Duration,Radius;
            internal Vector3 Center;
            internal Color Color;
            internal bool Expanding;
        }
        private sealed class HitWindow {internal uint Life;internal float Orbit,Ink,Trail;}
        private sealed class Shot
        {
            internal RunUpgrade Kind;internal Vector3 Position,Direction;internal float Remaining,Travel;
            internal bool Returning;internal double Damage;internal EnemyHealth Target;internal uint TargetLife;
            internal int Bounces;internal Visual View;
            internal readonly Dictionary<EnemyHealth,uint> Hit=new Dictionary<EnemyHealth,uint>();
        }
        private sealed class Zone
        {
            internal RunUpgrade Kind;internal Vector3 Position;internal float Remaining,Delay,InitialDelay,Tick,Radius;
            internal double Damage;internal bool Impact;internal Visual View;
        }
        internal RunExpansionCombat(SurvivalWaveDirector director,SurvivalRunProgression run)
        {
            this.director=director;this.run=run;
            root=new GameObject("전투 도구 · 크기 정규화");root.transform.SetParent(director.transform,false);
            director.Player.ReviveOnDefeat=run.TryRunRevival;
            run.Weapon.DetailedProjectileHit+=OnPencilHit;
            Reset();
        }
        private int Rank(RunUpgrade id)=>run.GetRank(id);
        private bool Evolved(RunUpgrade id)=>run.IsEvolved(id);
        internal float GetCastProgress(RunUpgrade id)
        {
            var index=(int)id-(int)RunUpgrade.Compass;
            if(index<0||index>=cooldowns.Length)return 0f;
            // Compass recasts only after both its active orbit and recharge finish.
            return index==0
                ?WeaponCastTiming.Progress(Mathf.Max(0f,orbitRemaining)+Mathf.Max(0f,orbitCooldown),orbitCycleDuration+castIntervals[0])
                :WeaponCastTiming.Progress(cooldowns[index],castIntervals[index]);
        }
        internal void RefreshCastIntervals()
        {
            var scale=run.CooldownScale;
            WeaponCastTiming.SetInterval(ref orbitCooldown,ref castIntervals[0],RunWeaponBalance.Interval(RunUpgrade.Compass,Rank(RunUpgrade.Compass))*scale);
            for(var index=1;index<cooldowns.Length;index++)
            {
                var id=(RunUpgrade)((int)RunUpgrade.Compass+index);
                WeaponCastTiming.SetInterval(ref cooldowns[index],ref castIntervals[index],
                    RunWeaponBalance.Interval(id,Rank(id))*scale*(id==RunUpgrade.Guard&&Evolved(id)?.85f:1f));
            }
        }
        private Sprite Art(RunUpgrade id)
        {if(!artwork.TryGetValue(id,out var sprite)){sprite=RunWeaponArtwork.Load(id);artwork[id]=sprite;}return sprite;}
        internal void Tick(float dt)
        {
            if(!run.ExpandedCombat)return;
            time+=dt;permanent=director.GetComponent<SurvivalPermanentProgression>();
            var position=director.Player.transform.position;
            IsMoving=(position-lastPosition).sqrMagnitude>.000001f;lastPosition=position;
            RefreshCastIntervals();
            run.Weapon.RunDamageMultiplier=run.DamageScale;run.Weapon.RunIntervalMultiplier=run.CooldownScale;
            TickVisuals(dt);TickShots(dt);TickZones(dt);TickHealing(dt);TickCompass(dt);
            for(var index=1;index<10;index++)
            {
                var id=(RunUpgrade)((int)RunUpgrade.Compass+index);var rank=Rank(id);
                if(rank==0)continue;
                cooldowns[index]-=dt;if(cooldowns[index]>0f)continue;
                if(Cast(id,rank))
                {CastCounts[index]++;cooldowns[index]=castIntervals[index];}
                else cooldowns[index]=0f;
            }
            PeakShots=Math.Max(PeakShots,shots.Count);PeakZones=Math.Max(PeakZones,zones.Count);
        }
        private double Damage(RunUpgrade id)
        {
            var p=RunWeaponBalance.Get(id);var rank=Rank(id);
            var family=id==RunUpgrade.Ink||id==RunUpgrade.Static||id==RunUpgrade.Trail?WeaponFamily.Highlighter:WeaponFamily.Precision;
            var permanentBonus=(permanent?.AppliedStudentDamageBonus??0d)+.35d*(permanent?.AppliedFamilyDamageBonus(family)??0d);
            var evolution=Evolved(id)?id==RunUpgrade.Compass||id==RunUpgrade.Apple?1.25d
                :id==RunUpgrade.PaperPlane||id==RunUpgrade.Ink||id==RunUpgrade.Static||id==RunUpgrade.Trail?1.2d:1d:1d;
            var mastery=permanent?.AppliedSkillBonus(SurvivalPermanentProgression.SkillIndex(id))??0d;
            return (p.Damage+p.Growth*Math.Max(0,rank-1)+permanentBonus*.45d+mastery*.5d)
                *(permanent?.AppliedAttackMultiplier??1d)*run.DamageScale*evolution;
        }
        private void Deal(EnemyHealth enemy,double damage,RunUpgrade id,RunUpgrade? reportSource=null)
        {
            if(enemy==null||!enemy.IsAlive)return;
            var point=enemy.AimPoint;
            var applied=enemy.ApplyDamage(permanent?.RollOutgoingDamage(damage)??damage,director,reportSource??id);
            var index=(int)id-(int)RunUpgrade.Compass;
            if(index>=0&&index<10)DamageTotals[index]+=applied;
            if(applied>0d)
            {
                var cue=id switch
                {
                    RunUpgrade.Compass=>SkillEffectCue.CompassHit,
                    RunUpgrade.PaperPlane=>SkillEffectCue.PlaneHit,
                    RunUpgrade.Ink=>SkillEffectCue.InkHit,
                    RunUpgrade.Chalk=>SkillEffectCue.ChalkHit,
                    RunUpgrade.Static=>SkillEffectCue.StaticHit,
                    RunUpgrade.Trail=>SkillEffectCue.ChalkHit,
                    RunUpgrade.Axis=>SkillEffectCue.AxisHit,
                    _=>SkillEffectCue.HealingPulseHit
                };
                if(id!=RunUpgrade.Apple)KnowledgeSharpHitEffects.PlayCue(director,cue,point,.4f);
            }
        }
        private void Collect(Vector3 origin,float radius,List<EnemyHealth> result)
            =>director.CollectTargets(origin,radius,director.ActiveCount+8,result);
        private HitWindow Window(EnemyHealth enemy)
        {
            if(!windows.TryGetValue(enemy,out var w)){w=new HitWindow();windows[enemy]=w;}
            if(w.Life!=enemy.LifeVersion){w.Life=enemy.LifeVersion;w.Orbit=w.Ink=w.Trail=0f;}return w;
        }
        private bool Cast(RunUpgrade id,int rank)
        {
            var origin=director.Player.transform.position;var p=RunWeaponBalance.Get(id);
            if(id==RunUpgrade.Guard)
            {
                director.Player.GrantShield(Math.Min(30,8+rank*2+(int)((permanent?.AppliedSkillBonus(12)??0d)*.2d)),Math.Min(2f,p.Duration+.1f*(rank-1)));
                KnowledgeSharpHitEffects.PlayCue(director,SkillEffectCue.GuardPulse,origin,1.3f,director.Player.ShieldSecondsRemaining);
                Icon(id,origin+Vector3.left*.4f,.35f);Ring(origin,.6f,new Color(.3f,.8f,.8f,.3f),.3f);return true;
            }
            if(id==RunUpgrade.Trail)
            {
                if(!IsMoving||(origin-lastTrail).sqrMagnitude<.45f*.45f)return false;
                lastTrail=origin;
                AddZone(id,origin,p.Radius*run.AreaScale,p.Duration*run.DurationScale*(Evolved(id)?1.2f:1f)+.2f*(rank-1),0f);
                return true;
            }
            Collect(origin,8f,targets);if(targets.Count==0)return false;
            if(id==RunUpgrade.PaperPlane)
            {
                if(shots.Count>=24)return false;
                var direction=(targets[0].AimPoint-origin).normalized;if(direction==Vector3.zero)direction=Vector3.up;
                for(var i=0;i<1+run.ExtraTools&&shots.Count<24;i++)
                {
                    var dir=Quaternion.Euler(0,0,i==0?0:14)*direction;
                    shots.Add(new Shot{Kind=id,Position=origin,Direction=dir,Remaining=p.Duration+(Evolved(id)?.35f:0f),Damage=Damage(id),View=Icon(id,origin,4f)});
                }
                KnowledgeSharpHitEffects.PlayCue(director,SkillEffectCue.PlaneCast,origin,.65f);
            }
            else if(id==RunUpgrade.Chalk)
            {
                if(shots.Count>=24)return false;
                shots.Add(new Shot{Kind=id,Position=origin,Remaining=p.Duration*run.DurationScale,Damage=Damage(id),Target=targets[0],TargetLife=targets[0].LifeVersion,
                    Bounces=3+(rank-1)/2+run.ExtraTools+(Evolved(id)?2:0),View=Icon(id,origin,4f)});
                KnowledgeSharpHitEffects.PlayCue(director,SkillEffectCue.ChalkCast,origin,.4f);
            }
            else if(id==RunUpgrade.Ink)
            {
                for(var i=0;i<Math.Min(targets.Count,1+run.ExtraTools);i++)
                    AddZone(id,targets[i].AimPoint,(p.Radius+.07f*(rank-1))*run.AreaScale,
                        (p.Duration+.2f*(rank-1))*run.DurationScale*(Evolved(id)?1.2f:1f),0f);
            }
            else if(id==RunUpgrade.Apple)
            {
                var priority=director.CurrentBoss;
                if(priority==null||!priority.IsAlive||Vector3.Distance(priority.AimPoint,origin)>9f)priority=targets[0];
                for(var i=0;i<1+run.ExtraTools;i++)
                    AddZone(id,i==0?priority.AimPoint:targets[Math.Min(i,targets.Count-1)].AimPoint,
                        (p.Radius+.08f*(rank-1))*run.AreaScale*(Evolved(id)?1.2f:1f),.65f,p.Duration);
            }
            else if(id==RunUpgrade.Static)
            {
                var hit=new HashSet<EnemyHealth>();var from=origin;var hops=3+(rank-1)/2+run.ExtraTools+(Evolved(id)?1:0);
                for(var i=0;i<hops;i++)
                {
                    Collect(from,i==0?8f:p.Radius,nearby);var enemy=nearby.Find(e=>!hit.Contains(e));if(enemy==null)break;
                    hit.Add(enemy);var to=enemy.AimPoint;Deal(enemy,Damage(id)*Math.Pow(.85d,i),id);
                    Line(from,to,new Color(.8f,.85f,1f,.65f),.14f,true);from=to;
                }
                Icon(id,origin+Vector3.up*.35f,.2f);
            }
            else if(id==RunUpgrade.Bell)
            {
                var radius=(p.Radius+Math.Min(.25f,(float)(permanent?.AppliedSkillBonus(8)??0d)*.01f))*run.AreaScale*(Evolved(id)?1.25f:1f);
                Collect(origin,radius+1f,nearby);
                foreach(var enemy in nearby)
                    if((enemy.HitBounds.ClosestPoint(origin)-origin).sqrMagnitude<=radius*radius)
                        enemy.ApplyRunSlow(enemy.GetComponent<SurvivalMob>()!=null?.55f:.9f,
                            enemy.GetComponent<SurvivalMob>()!=null?Math.Min(1.7f,(p.Duration+.15f*(rank-1))*(1f+.05f*Rank(RunUpgrade.Duration))):.35f);
                Ring(origin,radius,new Color(.35f,.85f,.8f,.35f),.3f);Icon(id,origin+Vector3.up*.45f,.3f);
                KnowledgeSharpHitEffects.PlayCue(director,SkillEffectCue.BellWave,origin,radius*2f);
            }
            else if(id==RunUpgrade.Axis)
            {
                var width=(p.Radius+.03f*(rank-1))*run.AreaScale;var from=origin-Vector3.up*6f;var to=origin+Vector3.up*6f;
                foreach(var enemy in targets)
                    if(PencilProjectile.HitsTarget(enemy.HitBounds,from,to,width)
                        ||Evolved(id)&&PencilProjectile.HitsTarget(enemy.HitBounds,origin-Vector3.right*6f,origin+Vector3.right*6f,width))Deal(enemy,Damage(id),id);
                Line(from,to,new Color(.3f,.8f,.7f,.25f),.22f,false,width*2f);
                if(Evolved(id))Line(origin-Vector3.right*6f,origin+Vector3.right*6f,new Color(.3f,.8f,.7f,.25f),.22f,false,width*2f);
                Icon(id,origin+Vector3.up*.35f,.22f);
                KnowledgeSharpHitEffects.PlayCue(director,SkillEffectCue.AxisCast,origin,.7f);
            }
            return true;
        }
        private void TickCompass(float dt)
        {
            var rank=Rank(RunUpgrade.Compass);if(rank==0)return;
            orbitRemaining-=dt;
            if(orbitRemaining<=0f)
            {
                orbitCooldown-=dt;
                if(orbitCooldown<=0f)
                {
                    orbitRemaining=orbitCycleDuration=(2f+.15f*(rank-1))*run.DurationScale;
                    orbitCooldown=castIntervals[0];
                    CastCounts[0]++;
                    // Orbit sprites already carry rainbow trails; omit the central orange cast arc.
                    CombatAudio.Play(director,CombatSound.CompassCast,director.Player.transform.position);
                }
            }
            var origin=director.Player.transform.position;var count=Math.Min(4,2+run.ExtraTools+(Evolved(RunUpgrade.Compass)?1:0));
            Collect(origin,3.8f,targets);
            for(var i=0;i<4;i++)
            {
                if(orbitSprites[i]==null)
                {
                    orbitSprites[i]=NewSprite("컴퍼스 회전 촉");orbitSprites[i].sprite=Art(RunUpgrade.Compass);
                    material??=new Material(Shader.Find("Sprites/Default"));
                    KnowledgeAttackTrail.Configure(orbitSprites[i],AttackTrailStyle.Prism,material);
                }
                var active=i<count&&orbitRemaining>0f;orbitSprites[i].gameObject.SetActive(active);if(!active)continue;
                orbitSprites[i].transform.localScale=Vector3.one*Mathf.Min(1f,CombatArtScale*1.25f);
                var angle=time*3.2f+i*Mathf.PI*2f/count;var point=origin+new Vector3(Mathf.Cos(angle),Mathf.Sin(angle))*2f*run.AreaScale;
                orbitSprites[i].transform.position=point;orbitSprites[i].transform.rotation=Quaternion.Euler(0,0,angle*Mathf.Rad2Deg);
                foreach(var enemy in targets)
                {
                    if((enemy.HitBounds.ClosestPoint(point)-point).sqrMagnitude>.32f*.32f)continue;
                    var w=Window(enemy);if(w.Orbit>time)continue;w.Orbit=time+.75f;Deal(enemy,Damage(RunUpgrade.Compass),RunUpgrade.Compass);
                }
            }
        }
        private static bool AlreadyHit(Shot shot,EnemyHealth enemy)=>shot.Hit.TryGetValue(enemy,out var life)&&life==enemy.LifeVersion;
        private void TickShots(float dt)
        {
            for(var i=shots.Count-1;i>=0;i--)
            {
                var shot=shots[i];shot.Remaining-=dt;var old=shot.Position;
                if(shot.Kind==RunUpgrade.PaperPlane)
                {
                    shot.Travel+=dt*6f;
                    if(!shot.Returning&&shot.Travel>5.2f*(Evolved(shot.Kind)?1.2f:1f)){shot.Returning=true;shot.Hit.Clear();}
                    var next=shot.Returning?Vector3.MoveTowards(old,director.Player.transform.position,8f*dt):old+shot.Direction*6f*dt;
                    Collect((old+next)*.5f,Vector3.Distance(old,next)+1.5f,targets);
                    foreach(var enemy in targets)if(!AlreadyHit(shot,enemy)&&PencilProjectile.HitsTarget(enemy.HitBounds,old,next,.14f*run.AreaScale))
                    {shot.Hit[enemy]=enemy.LifeVersion;Deal(enemy,shot.Damage,shot.Kind);}
                    shot.Position=next;
                    if(shot.Returning&&(next-director.Player.transform.position).sqrMagnitude<.1f*.1f)shot.Remaining=0f;
                }
                else
                {
                    var target=shot.Target;
                    if(target==null||!target.isActiveAndEnabled||!target.IsAlive||target.LifeVersion!=shot.TargetLife)shot.Target=NextBounce(shot);
                    target=shot.Target;
                    if(target==null)shot.Remaining=0f;
                    else
                    {
                        shot.Position=Vector3.MoveTowards(old,target.AimPoint,11f*dt);
                        if(PencilProjectile.HitsTarget(target.HitBounds,old,shot.Position,.14f))
                        {
                            shot.Hit[target]=target.LifeVersion;Deal(target,shot.Damage,shot.Kind);shot.Bounces--;
                            if(shot.Bounces<=0)shot.Remaining=0f;else shot.Target=NextBounce(shot);
                        }
                    }
                }
                if(shot.View?.Sprite!=null)
                {shot.View.Sprite.transform.position=shot.Position;var direction=shot.Position-old;if(direction.sqrMagnitude>.00001f)shot.View.Sprite.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg-40f);}
                if(shot.Remaining<=0f){if(shot.View!=null)shot.View.Remaining=0f;shots.RemoveAt(i);}
            }
        }
        private EnemyHealth NextBounce(Shot shot)
        {
            Collect(shot.Position,3.5f,nearby);var next=nearby.Find(e=>!AlreadyHit(shot,e));
            if(next!=null)shot.TargetLife=next.LifeVersion;return next;
        }
        private void AddZone(RunUpgrade id,Vector3 position,float radius,float duration,float delay)
        {
            if(zones.Count>=24)return;
            var landingDelay=id==RunUpgrade.Ink?.18f:delay;
            var zone=new Zone{Kind=id,Position=position,Radius=radius,Remaining=duration+landingDelay,
                Delay=landingDelay,InitialDelay=landingDelay,Damage=Damage(id),View=id==RunUpgrade.Trail?null:Icon(id,position,duration+landingDelay)};
            zones.Add(zone);
            if(id==RunUpgrade.Apple)Ring(position,radius,new Color(.7f,.65f,.25f,.22f),landingDelay);
            if(id==RunUpgrade.Trail)KnowledgeSharpHitEffects.PlayCue(director,SkillEffectCue.TrailPaint,position,radius*2f,duration);
            if(landingDelay>0f&&zone.View?.Sprite!=null)
                zone.View.Sprite.transform.position=position+Vector3.up*(id==RunUpgrade.Ink?1.2f:2.8f);
        }
        private void TickZones(float dt)
        {
            for(var i=zones.Count-1;i>=0;i--)
            {
                var z=zones[i];z.Remaining-=dt;z.Delay-=dt;z.Tick-=dt;
                if(z.Delay>0f&&z.View?.Sprite!=null)
                {
                    var height=z.Kind==RunUpgrade.Ink?1.2f:2.8f;
                    var progress=1f-Mathf.Clamp01(z.Delay/z.InitialDelay);
                    z.View.Sprite.transform.position=z.Position+Vector3.up*height*(1f-progress*progress);
                    z.View.Sprite.transform.rotation=Quaternion.Euler(0,0,z.Kind==RunUpgrade.Ink?Mathf.Lerp(-25f,10f,1f-z.Delay/z.InitialDelay):0f);
                }
                if(z.Delay<=0f&&z.Tick<=0f&&(!z.Impact||z.Kind!=RunUpgrade.Apple))
                {
                    if(!z.Impact&&(z.Kind==RunUpgrade.Ink||z.Kind==RunUpgrade.Apple))
                    {
                        if(z.View?.Sprite!=null)
                        {
                            z.View.Remaining=0f;
                            z.View.Sprite.gameObject.SetActive(false);
                            z.View=null;
                        }
                        KnowledgeSharpHitEffects.PlayCue(director,z.Kind==RunUpgrade.Ink?SkillEffectCue.InkImpact:SkillEffectCue.AppleImpact,
                            z.Position,z.Radius*2f,z.Kind==RunUpgrade.Ink?z.Remaining:0f);
                        if(z.Kind==RunUpgrade.Ink)Ring(z.Position,z.Radius,new Color(.59f,.4f,.84f,.22f),z.Remaining);
                    }
                    Collect(z.Position,z.Radius+1.5f,targets);
                    foreach(var enemy in targets)
                    {
                        if((enemy.HitBounds.ClosestPoint(z.Position)-z.Position).sqrMagnitude>z.Radius*z.Radius)continue;
                        var w=Window(enemy);
                        if(z.Kind==RunUpgrade.Ink){if(w.Ink>time)continue;w.Ink=time+.6f;}
                        if(z.Kind==RunUpgrade.Trail){if(w.Trail>time)continue;w.Trail=time+.6f;}
                        Deal(enemy,z.Damage,z.Kind);
                    }
                    z.Impact=true;z.Tick=.6f;
                    if(z.Kind==RunUpgrade.Apple)Ring(z.Position,z.Radius,new Color(1f,.83f,.48f,.65f),.38f,true);
                }
                if(z.Remaining<=0f){if(z.View!=null)z.View.Remaining=0f;zones.RemoveAt(i);}
            }
        }
        private void TickHealing(float dt)
        {
            pulseCooldown=Mathf.Max(0,pulseCooldown-dt);healingTimer+=dt;
            if(healingTimer<.5f)return;var elapsed=healingTimer;healingTimer=0f;
            var healed=director.Player.Heal(elapsed*.04d*Rank(RunUpgrade.Regeneration));
            if(healed<=0d||Rank(RunUpgrade.HealingPulse)==0||pulseCooldown>0f)return;
            pulseCooldown=1f;var origin=director.Player.transform.position;
            Collect(origin,2.4f,targets);foreach(var enemy in targets)Deal(enemy,Math.Min(6d,4d+healed*2d)*run.DamageScale,RunUpgrade.Guard,RunUpgrade.HealingPulse);
            Ring(origin,2.4f,new Color(.3f,.85f,.5f,.3f),.25f);
            KnowledgeSharpHitEffects.PlayCue(director,SkillEffectCue.HealingPulse,origin,4.8f);
        }
        private void OnPencilHit(EnemyHealth original,Vector3 position)
        {
            if(!run.RunActive||Rank(RunUpgrade.Ricochet)==0)return;
            Collect(position,3f,nearby);var enemy=nearby.Find(e=>e!=original);if(enemy==null)return;
            var point=enemy.AimPoint;
            Deal(enemy,run.Weapon.ExactDamage*.6d,RunUpgrade.Chalk,RunUpgrade.Ricochet);
            Line(position,point,new Color(.8f,.7f,.35f,.35f),.12f);
            KnowledgeSharpHitEffects.PlayCue(director,SkillEffectCue.RicochetHit,point,.4f);
        }
        private SpriteRenderer NewSprite(string name)
        {var go=new GameObject(name);go.transform.SetParent(root.transform,false);go.transform.localScale=Vector3.one*CombatArtScale;var sprite=go.AddComponent<SpriteRenderer>();sprite.sortingOrder=7;return sprite;}
        private float CombatArtScale
        {
            get
            {
                var pencil=run.Weapon.ProjectileArtwork;if(pencil==null)return 1f;
                var visible=Mathf.Max(pencil.bounds.size.x,pencil.bounds.size.y)*(run.Weapon.ProjectileVisualScale?.Invoke()??.8f)*RunWeaponArtwork.ReferencePencilAlphaFraction;
                return Mathf.Clamp(visible/.36f,.4f,1f);
            }
        }
        private Visual Icon(RunUpgrade id,Vector3 position,float seconds)
        {
            var view=visuals.Find(v=>v.Sprite!=null&&v.Remaining<=0f);
            if(view==null){if(visuals.Count>=80)return null;view=new Visual{Sprite=NewSprite("도구 "+id)};visuals.Add(view);}
            view.Remaining=seconds;view.Sprite.sprite=Art(id);view.Sprite.color=Color.white;view.Sprite.transform.position=position;
            view.Sprite.transform.localScale=Vector3.one*CombatArtScale;
            view.Sprite.transform.rotation=Quaternion.identity;
            var trailStyle=id==RunUpgrade.PaperPlane?AttackTrailStyle.Wind:id==RunUpgrade.Chalk?AttackTrailStyle.Chalk
                :id==RunUpgrade.Apple||id==RunUpgrade.Ink?AttackTrailStyle.Falling:AttackTrailStyle.None;
            material??=new Material(Shader.Find("Sprites/Default"));
            KnowledgeAttackTrail.Configure(view.Sprite,trailStyle,material);
            view.Sprite.gameObject.SetActive(true);return view;
        }
        private Visual Stroke(Color color,float seconds)
        {
            var view=visuals.Find(v=>v.Line!=null&&v.Remaining<=0f);
            if(view==null)
            {
                if(visuals.Count>=80)return null;
                var go=new GameObject("전투 도구 범위");go.transform.SetParent(root.transform,false);
                var line=go.AddComponent<LineRenderer>();material??=new Material(Shader.Find("Sprites/Default"));
                line.sharedMaterial=material;line.useWorldSpace=true;line.startWidth=line.endWidth=.035f;line.sortingOrder=-6;
                view=new Visual{Line=line};visuals.Add(view);
            }
            view.Duration=view.Remaining=seconds;view.Color=color;view.Expanding=false;
            view.Line.startColor=view.Line.endColor=color;view.Line.gameObject.SetActive(true);return view;
        }
        private void Line(Vector3 from,Vector3 to,Color color,float seconds,bool lightning=false,float width=.035f)
        {
            var v=Stroke(color,seconds);if(v==null)return;
            v.Line.startWidth=v.Line.endWidth=width;
            v.Line.loop=false;v.Line.positionCount=lightning?7:2;
            var perpendicular=Vector3.Cross((to-from).normalized,Vector3.forward);
            for(var i=0;i<v.Line.positionCount;i++)
            {
                var progress=(float)i/(v.Line.positionCount-1);
                var offset=lightning?Mathf.Sin(progress*Mathf.PI)*.12f*(i%2==0?1f:-1f):0f;
                v.Line.SetPosition(i,Vector3.Lerp(from,to,progress)+perpendicular*offset);
            }
        }
        private void Ring(Vector3 center,float radius,Color color,float seconds,bool expanding=false)
        {
            var v=Stroke(color,seconds);if(v==null)return;v.Line.loop=true;v.Line.positionCount=32;
            v.Line.startWidth=v.Line.endWidth=.035f;
            v.Center=center;v.Radius=radius;v.Expanding=expanding;
            SetRingPoints(v,expanding?radius*.15f:radius);
        }
        private static void SetRingPoints(Visual view,float radius)
        {
            for(var i=0;i<32;i++)
            {
                var angle=i*Mathf.PI*2f/32;
                view.Line.SetPosition(i,view.Center+new Vector3(Mathf.Cos(angle),Mathf.Sin(angle))*radius);
            }
        }
        private void TickVisuals(float dt)
        {
            foreach(var v in visuals)
            {
                if(v.Remaining<=0f)continue;
                v.Remaining=Mathf.Max(0f,v.Remaining-dt);
                if(v.Line!=null)
                {
                    var progress=1f-v.Remaining/v.Duration;
                    var color=v.Color;color.a*=1f-progress;
                    v.Line.startColor=v.Line.endColor=color;
                    if(v.Expanding)SetRingPoints(v,Mathf.Lerp(v.Radius*.15f,v.Radius,progress));
                }
                if(v.Remaining<=0f)
                {
                    if(v.Sprite!=null)v.Sprite.gameObject.SetActive(false);
                    if(v.Line!=null)v.Line.gameObject.SetActive(false);
                }
            }
        }
        internal void Reset()
        {
            shots.Clear();zones.Clear();windows.Clear();Array.Clear(cooldowns,0,10);Array.Clear(CastCounts,0,10);Array.Clear(DamageTotals,0,10);
            Array.Clear(castIntervals,0,castIntervals.Length);
            time=orbitRemaining=orbitCooldown=orbitCycleDuration=healingTimer=pulseCooldown=0;IsMoving=false;PeakShots=PeakZones=0;
            lastPosition=lastTrail=director!=null&&director.Player!=null?director.Player.transform.position:Vector3.zero;
            foreach(var v in visuals){v.Remaining=0;if(v.Sprite!=null)v.Sprite.gameObject.SetActive(false);if(v.Line!=null)v.Line.gameObject.SetActive(false);}
            foreach(var s in orbitSprites)if(s!=null)s.gameObject.SetActive(false);
        }
        internal void Dispose()
        {
            if(run!=null&&run.Weapon!=null)run.Weapon.DetailedProjectileHit-=OnPencilHit;
            if(director!=null&&director.Player!=null)director.Player.ReviveOnDefeat=null;
            foreach(var pair in artwork)if(pair.Value!=null)Object.Destroy(pair.Value);
            if(material!=null)Object.Destroy(material);if(root!=null)Object.Destroy(root);
        }
    }
}
