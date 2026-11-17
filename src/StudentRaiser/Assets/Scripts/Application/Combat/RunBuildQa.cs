#if UNITY_EDITOR || DEVELOPMENT_BUILD || RUN_BUILD_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace StudentRaiser
{
    // Explicit diagnostic CLI only. GamePreferences gives every case its own save-key namespace.
    internal sealed partial class RunBuildQa : MonoBehaviour
    {
        [Serializable] private sealed class Sample
        {public double seconds,health,bossHealth,pencil;public int level,kills,tools,supports,evolutions;}
        [Serializable] private sealed class Fixture
        {public string weapon;public int casts;public double damage;public int peakShield;public float slow;public bool passed;}
        [Serializable] private sealed class Report
        {
            public string scenario,caseId,status;public int seed,build;public double seconds,startingHealth,permanentDamage,firstEvolutionSeconds;
            public int level,kills,evolutions,peakShots,peakZones;public bool firstBossDefeated,revivalOnce,regenWorks;
            public List<Sample> samples=new List<Sample>();public List<Fixture> fixtures=new List<Fixture>();public string[] cards;
        }
        private static string Arg(string key,string fallback="")
        {var a=Environment.GetCommandLineArgs();var i=Array.IndexOf(a,key);return i>=0&&i+1<a.Length?a[i+1]:fallback;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Prepare()
        {
            if(Arg("-run-build-qa")=="")return;
            GamePreferences.SetInt("StudentRaiser.Knowledge.CombatBuild",int.Parse(Arg("-qa-build","0")));
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartQa()
        {if(Arg("-run-build-qa")!="")new GameObject("Explicit run build QA").AddComponent<RunBuildQa>();}
        private IEnumerator Start()
        {
            yield return null;
            if (Arg("-qa-scenario") == "title-motion")
            { yield return TitleMotionChecks(Arg("-qa-output")); yield break; }
            if (Arg("-qa-scenario") == "account-login")
            { yield return AccountLoginChecks(Arg("-qa-output")); yield break; }
            QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;Application.runInBackground=true;Time.captureDeltaTime=1f/60f;
            var director=FindAnyObjectByType<SurvivalWaveDirector>();
            if(director==null){Debug.LogError("RUN_BUILD_QA: missing scene");Application.Quit(12);yield break;}
            var run=director.GetComponent<SurvivalRunProgression>();var auto=director.GetComponent<SurvivalAutoMove>();
            var permanent=director.GetComponent<SurvivalPermanentProgression>();
            var output=Arg("-qa-output");Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report=new Report{caseId=Arg("-run-build-qa"),scenario=Arg("-qa-scenario","auto"),
                seed=int.Parse(Arg("-qa-seed","917")),build=int.Parse(Arg("-qa-build","0"))};
            permanent.SetAutoEnhance(false);director.RestartRun();UnityEngine.Random.InitState(report.seed);
            if(report.scenario=="auto-grown"||report.scenario=="auto-middle"||report.scenario=="auto-progressed"||report.scenario=="auto-endgame")
            {
                var field=typeof(SurvivalPermanentProgression).GetField("wallet",BindingFlags.Instance|BindingFlags.NonPublic);
                var wallet=field.GetValue(permanent);var type=wallet.GetType();
                type.GetField("studentFocusLevel").SetValue(wallet,report.scenario=="auto-endgame"?30000:report.scenario=="auto-progressed"?4000:report.scenario=="auto-grown"?1000:300);
                type.GetField("studentStaminaLevel").SetValue(wallet,report.scenario=="auto-endgame"?10000:report.scenario=="auto-progressed"?2000:report.scenario=="auto-grown"?500:300);
                field.SetValue(permanent,wallet);director.RestartRun();
            }
            report.startingHealth=director.Player.ExactMaxHealth;report.permanentDamage=permanent.AppliedPermanentDamage;
            if(report.scenario=="skill-gauges")
            {yield return SkillGauges(director,run,auto,output);yield break;}
            if(report.scenario=="starting-loadout")
            {yield return StartingLoadoutChecks(director,run,auto,output);yield break;}
            if(report.scenario=="attack-growth")
            {yield return AttackGrowth(director,run,auto,report,output);yield break;}
            if(report.scenario=="fixtures")yield return Fixtures(director,run,auto,report,output);
            else if(report.scenario=="gallery")yield return Gallery(director,run,auto,report,output);
            else
            {
                auto.SetAutoHunt(true);run.SetAutoUpgrade(true);
                var david=director.PracticeEnemy(KnowledgeChallenge.David);var next=0d;var capture=false;
                while(director.IsRunning && director.Elapsed<1220d)
                {
                    if(report.firstEvolutionSeconds==0d&&run.EvolutionCount>0)report.firstEvolutionSeconds=director.Elapsed;
                    if(director.Elapsed>=next)
                    {
                        report.samples.Add(new Sample{seconds=director.Elapsed,health=director.Player.ExactCurrentHealth,
                            bossHealth=director.CurrentBoss!=null?director.CurrentBoss.ExactCurrentHealth:0,
                            pencil=run.Weapon.ExactDamage,level=run.Level,kills=director.Kills,tools=run.ToolCount,supports=run.SupportCount,evolutions=run.EvolutionCount});
                        File.WriteAllText(output+".progress.json",JsonUtility.ToJson(report,true));next+=30d;
                    }
                    if(!capture&&director.Elapsed>180d){ScreenCapture.CaptureScreenshot(output+".combat.png");capture=true;}
                    yield return null;
                }
                report.firstBossDefeated=david!=null&&!david.IsAlive;
                report.status=director.IsRunning?"time-limit":director.Phase.ToString();
                report.seconds=director.Elapsed;report.level=run.Level;report.kills=director.Kills;report.evolutions=run.EvolutionCount;
                var cards=new List<string>();foreach(RunUpgrade id in Enum.GetValues(typeof(RunUpgrade)))if(run.GetRank(id)>0)cards.Add(id+":"+run.GetRank(id));report.cards=cards.ToArray();
                ScreenCapture.CaptureScreenshot(output+".result.png");yield return null;yield return null;
            }
            File.WriteAllText(output,JsonUtility.ToJson(report,true));
            Debug.Log("RUN_BUILD_QA_PASS "+output);Application.Quit(0);
        }
        private static object Invoke(object target,string name,params object[] args)
            =>target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,args);
        private IEnumerator Gallery(SurvivalWaveDirector director,SurvivalRunProgression run,SurvivalAutoMove auto,Report report,string output)
        {
            Time.captureDeltaTime=0;Application.targetFrameRate=60;Time.timeScale=1f;
            run.BuildRanks[(int)RunUpgrade.Compass]=4;run.BuildRanks[(int)RunUpgrade.PaperPlane]=4;run.BuildRanks[(int)RunUpgrade.Ink]=4;
            run.BuildRanks[(int)RunUpgrade.Area]=3;run.BuildRanks[(int)RunUpgrade.Duration]=3;run.BuildRanks[(int)RunUpgrade.ExtraPencil]=2;
            Invoke(run,"ApplyRanks");auto.SetAutoHunt(true);run.SetAutoUpgrade(true);
            var start=Time.realtimeSinceStartup;var saved=false;var laterSaved=false;var catalogSaved=false;
            while(Time.realtimeSinceStartup-start<60f)
            {
                if(!saved&&Time.realtimeSinceStartup-start>15f){ScreenCapture.CaptureScreenshot(output+".combat.png");saved=true;}
                if(!laterSaved&&Time.realtimeSinceStartup-start>35f){ScreenCapture.CaptureScreenshot(output+".combat-later.png");laterSaved=true;}
                if(!catalogSaved&&Time.realtimeSinceStartup-start>50f)
                {
                    var hud=director.GetComponent<KnowledgeTestHud>();
                    if(hud!=null)
                    {
                        var pageType=typeof(KnowledgeTestHud).GetNestedType("Page",BindingFlags.NonPublic);
                        Invoke(hud,"OpenPage",Enum.Parse(pageType,"Skills"));
                        typeof(KnowledgeTestHud).GetField("skillBuilds",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(hud,false);
                    }
                    catalogSaved=true;
                }
                if(catalogSaved&&Time.realtimeSinceStartup-start>52f)
                {ScreenCapture.CaptureScreenshot(output+".catalog.png");yield return null;yield return null;break;}
                yield return null;
            }
            report.status="gallery-preview";
        }
        private static RunExpansionCombat Expansion(SurvivalRunProgression run)
            =>(RunExpansionCombat)typeof(SurvivalRunProgression).GetField("expandedAttacks",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(run);
        private static SurvivalMob SpawnFixture(SurvivalWaveDirector director,Vector3 position)
        {
            var method=typeof(SurvivalWaveDirector).GetMethod("SpawnMob",BindingFlags.Instance|BindingFlags.NonPublic);
            var parameters=method.GetParameters();var args=new object[parameters.Length];
            for(var i=0;i<args.Length;i++)args[i]=parameters[i].DefaultValue;
            for(var i=0;i<parameters.Length;i++)
            {
                if(parameters[i].Name=="examRank")args[i]=1;
                if(parameters[i].Name=="position")args[i]=(Vector3?)position;
                if(parameters[i].Name=="dungeonProfile")args[i]=(SurvivalMobProfile?)new SurvivalMobProfile(ExamMobRole.Swarm,100000,0,0f,.8f);
            }
            return (SurvivalMob)method.Invoke(director,args);
        }
        private IEnumerator Fixtures(SurvivalWaveDirector director,SurvivalRunProgression run,SurvivalAutoMove auto,Report report,string output)
        {
            for(var index=0;index<10;index++)
            {
                director.RestartRun();auto.SetAutoHunt(false);run.SetAutoUpgrade(false);Time.timeScale=1f;
                var id=(RunUpgrade)((int)RunUpgrade.Compass+index);run.BuildRanks[(int)id]=5;
                run.BuildRanks[(int)RunUpgrade.Area]=3;run.BuildRanks[(int)RunUpgrade.Duration]=3;
                run.BuildRanks[(int)RunUpgrade.ExtraPencil]=2;Invoke(run,"ApplyRanks");
                var origin=director.Player.transform.position;var mobs=new List<SurvivalMob>();
                for(var i=0;i<4;i++)mobs.Add(SpawnFixture(director,origin+(id==RunUpgrade.Axis?new Vector3(.1f,1f+i*.7f,0):new Vector3(1f+i*.7f,.1f,0))));
                var start=director.Elapsed;var peak=0;var slow=1f;
                while(director.Elapsed-start<5d&&director.IsRunning)
                {
                    if(id==RunUpgrade.Trail)director.Player.transform.position+=Vector3.right*.025f;
                    peak=Math.Max(peak,director.Player.Shield);foreach(var mob in mobs)slow=Math.Min(slow,mob.Health.RunMoveFactor);
                    yield return null;
                }
                var expansion=Expansion(run);var fixture=new Fixture{weapon=id.ToString(),casts=expansion.CastCounts[index],damage=expansion.DamageTotals[index],peakShield=peak,slow=slow};
                fixture.passed=id==RunUpgrade.Guard?peak>0:id==RunUpgrade.Bell?slow<1f:fixture.damage>0d;
                report.fixtures.Add(fixture);report.peakShots=Math.Max(report.peakShots,expansion.PeakShots);report.peakZones=Math.Max(report.peakZones,expansion.PeakZones);
                if(!fixture.passed){Debug.LogError("Fixture failed: "+id);report.status="fixture-failed";}
                if(id==RunUpgrade.Compass||id==RunUpgrade.Ink){ScreenCapture.CaptureScreenshot(output+"."+id+".png");yield return null;}
            }
            director.RestartRun();auto.SetAutoHunt(false);run.SetAutoUpgrade(false);Time.timeScale=1f;
            run.BuildRanks[(int)RunUpgrade.Regeneration]=5;run.BuildRanks[(int)RunUpgrade.Revival]=1;Invoke(run,"ApplyRanks");
            director.Player.ApplyDamage(20);var hp=director.Player.ExactCurrentHealth;var begin=director.Elapsed;
            while(director.Elapsed-begin<2d)yield return null;
            report.regenWorks=director.Player.ExactCurrentHealth>hp;
            director.Player.ApplyDamage(100000);var revived=director.Player.IsAlive;begin=director.Elapsed;
            while(director.Elapsed-begin<1.4d&&director.IsRunning)yield return null;
            director.Player.ApplyDamage(100000);report.revivalOnce=revived&&!director.Player.IsAlive;
            var hud=director.GetComponent<KnowledgeTestHud>();
            if(hud!=null)
            {
                var pageType=typeof(KnowledgeTestHud).GetNestedType("Page",BindingFlags.NonPublic);
                Invoke(hud,"OpenPage",Enum.Parse(pageType,"Skills"));
                typeof(KnowledgeTestHud).GetField("skillBuilds",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(hud,false);
                ScreenCapture.CaptureScreenshot(output+".catalog.png");yield return null;yield return null;
            }
            if(report.status!="fixture-failed")report.status=report.regenWorks&&report.revivalOnce?"fixtures-pass":"support-failed";
        }
    }
}
#endif
