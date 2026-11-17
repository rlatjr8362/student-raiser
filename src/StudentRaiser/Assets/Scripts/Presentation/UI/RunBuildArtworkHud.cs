using UnityEngine;
namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private readonly System.Collections.Generic.Dictionary<RunUpgrade,Sprite> runArtwork=new System.Collections.Generic.Dictionary<RunUpgrade,Sprite>();
        private readonly System.Collections.Generic.Dictionary<StudentUpgrade,Sprite> statArtwork=new System.Collections.Generic.Dictionary<StudentUpgrade,Sprite>();
        private static readonly string[] ToolShortNames={"샤프","형광펜","지우개","컴퍼스","비행기","잉크병","분필","정전기","종","낙서","좌표축","사과","가드"};
        private void DrawBattlePassives(float top)
        {
            KnowledgeHudTheme.Fill(new Rect(9,top+101,432,1),KnowledgeHudTheme.Black(.09f));
            ui.Text(new Rect(10,top+103,280,15),"패시브 · 보조 강화 / 공부법",10,KnowledgeHudTheme.Muted);
            ui.Text(new Rect(359,top+103,79,15),$"{progression.PassiveCount} / {RunBuildRules.PassiveSlots}",10,
                KnowledgeHudTheme.Gold,TextAnchor.MiddleRight,true);
            var loadout=progression.PassiveLoadout;
            for(var slot=0;slot<RunBuildRules.PassiveSlots;slot++)
            {
                var rect=new Rect(9+slot*73,top+122,66,44);
                var acquired=slot<loadout.Count;
                var id=acquired?loadout[slot]:(RunUpgrade?)null;
                KnowledgeHudTheme.Frame(rect,acquired?Color.white:KnowledgeHudTheme.Black(.025f),
                    KnowledgeHudTheme.Black(acquired ? .20f : .08f));
                if(id.HasValue)
                {
                    DrawRunArtwork(new Rect(rect.x+3,rect.y+2,32,28),id.Value);
                    ui.Text(new Rect(rect.x+34,rect.y+2,29,26),$"Lv.{progression.GetRank(id.Value)}",9,
                        KnowledgeHudTheme.Gold,TextAnchor.MiddleCenter,true);
                    ui.Text(new Rect(rect.x+2,rect.y+29,62,13),PassiveShortName(id.Value),9,
                        KnowledgeHudTheme.Ink,TextAnchor.MiddleCenter);
                }
                else ui.Text(rect,"빈칸",10,KnowledgeHudTheme.Black(.30f),TextAnchor.MiddleCenter);
                if(GUI.Button(rect,GUIContent.none,GUIStyle.none))
                {
                    skillMastery=false;skillBuilds=false;skillPassive=true;
                    if(id.HasValue)selectedSkill=id.Value;
                    OpenPage(Page.Skills);
                }
            }
        }
        private static string PassiveShortName(RunUpgrade id) => id switch
        {
            RunUpgrade.ExtraPencil => "추가 연필", RunUpgrade.Pickup => "회수 노트",
            RunUpgrade.MoveSpeed => "실내화", RunUpgrade.GlobalPower => "진한 필기",
            RunUpgrade.Area => "넓은 공책", RunUpgrade.Duration => "책갈피",
            RunUpgrade.Armor => "책표지", RunUpgrade.Regeneration => "보건 밴드",
            RunUpgrade.Growth => "예습 노트", RunUpgrade.Revival => "수험표",
            RunUpgrade.Curse => "심화 문제집", RunUpgrade.Concentration => "과목 집중",
            RunUpgrade.Ricochet => "튕김 답안", RunUpgrade.HealingPulse => "보건 반격",
            _ => RunUpgradeCard.Get(id).Title
        };
        private void BattleToolSlot(Rect rect,RunUpgrade? id)
        {
            KnowledgeHudTheme.Frame(new Rect(rect.x,rect.y,rect.width,56),id.HasValue?Color.white:KnowledgeHudTheme.Black(.025f),KnowledgeHudTheme.Line);
            if(id.HasValue)DrawRunArtwork(new Rect(rect.x+5,rect.y+5,rect.width-10,44),id.Value);
            ui.Text(new Rect(rect.x,rect.y+57,rect.width,16),id.HasValue?ToolShortNames[System.Array.IndexOf(RunBuildRules.Weapons,id.Value)]:"빈칸",10,KnowledgeHudTheme.Ink,TextAnchor.MiddleCenter,true);
            ui.Text(new Rect(rect.x,rect.y+73,rect.width,13),id.HasValue?(progression.IsEvolved(id.Value)?"진화":$"Lv.{RunBuildRules.WeaponLevel(progression.BuildRanks,id.Value)}"):"도구",9,KnowledgeHudTheme.Gold,TextAnchor.MiddleCenter);
            if(GUI.Button(rect,GUIContent.none,GUIStyle.none)){skillBuilds=false;skillPassive=false;if(id.HasValue)selectedSkill=id.Value;OpenPage(Page.Skills);}
        }
        private void DrawRunArtwork(Rect rect,RunUpgrade id)
        {
            var card=RunUpgradeCard.Get(id);
            if(card.Kind==RunCardKind.Evolution&&card.Requires.HasValue)id=card.Requires.Value;
            if(!runArtwork.TryGetValue(id,out var sprite)||sprite==null)
            {
                sprite=id>=RunUpgrade.Compass&&id<=RunUpgrade.Guard
                    ?RunWeaponArtwork.Load(id):KnowledgeUpgradeArtwork.Load(id);
                if(sprite!=null)runArtwork[id]=sprite;
            }
            if(sprite!=null)
            {
                var previous=GUI.color;GUI.color=Color.white;
                ui.Sprite(rect,sprite);GUI.color=previous;return;
            }
            ui.Item(rect,UpgradeArt(id));
        }

        private void DrawStatArtwork(Rect rect,StudentUpgrade id)
        {
            if(!statArtwork.TryGetValue(id,out var sprite)||sprite==null)
            {sprite=KnowledgeUpgradeArtwork.LoadStat(id);if(sprite!=null)statArtwork[id]=sprite;}
            if(sprite!=null)ui.Sprite(rect,sprite);
        }
    }
}
