using UnityEngine;

namespace StudentRaiser
{
    // Presentation only. Keep gameplay and menu actions in their existing controllers.
    public sealed partial class KnowledgeTestHud
    {
        private const float HudEdge = 8f;
        private const float HudWidth = 450f - HudEdge * 2f;
        private const float StudentInfoRight = 300f;

        private void DrawMonochromeHeader()
        {
            var live=!progression.ManagementOpen;
            if(!live&&!responsiveBackdropActive)KnowledgeHudTheme.Fill(new Rect(0,0,canvasWidth,100),KnowledgeHudTheme.Black(.16f));
            KnowledgeHudTheme.Rounded(new Rect(HudEdge,8,StudentInfoRight-HudEdge,64),KnowledgeHudTheme.Black(.42f),12);
            KnowledgeHudTheme.Rounded(new Rect(14,14,44,52),KnowledgeHudTheme.White(.12f),8);
            ui.Portrait(new Rect(16,16,40,48));
            ui.Text(new Rect(66,14,150,22),"수험생",16,Color.white,bold:true);
            ui.Text(new Rect(226,14,64,22),$"Lv.{progression.Level}",12,Color.white,TextAnchor.MiddleRight,true);
            var player=director.Player;
            ui.Text(new Rect(66,38,224,16),$"HP {player.ExactCurrentHealth:0.##} / {player.ExactMaxHealth:0.##}",10,KnowledgeHudTheme.White(.86f));
            KnowledgeHudTheme.Rounded(new Rect(66,58,224,4),KnowledgeHudTheme.White(.16f),2);
            KnowledgeHudTheme.Rounded(new Rect(66,58,224*Mathf.Clamp01((float)(player.ExactCurrentHealth/player.ExactMaxHealth)),4),KnowledgeHudTheme.White(.88f),2);
            KnowledgeHudTheme.Rounded(new Rect(66,66,224*Mathf.Clamp01((float)progression.Experience/progression.ExperienceRequired),2),KnowledgeHudTheme.White(.45f),1);
            var wallet=new Rect(WalletLeft,8,134,64);
            KnowledgeHudTheme.Rounded(wallet,KnowledgeHudTheme.Black(.34f),10);
            DrawWalletRow(12,"용돈",permanent.PocketMoney);
            DrawWalletRow(40,"강화석",permanent.GearStones);
            if(!chestReceiptOpen&&!progression.EditingPriority&&progression.CurrentOffer.Count==0&&GUI.Button(wallet,GUIContent.none,GUIStyle.none))OpenPage(Page.Stationery);
        }

        private void DrawWalletRow(float y,string title,long amount)
        {
            ui.Text(new Rect(WalletLeft+10,y,42,24),title,9,KnowledgeHudTheme.White(.65f));
            ui.FittedText(new Rect(WalletLeft+52,y,72,24),Money(amount),16,10,Color.white);
        }

        private void DrawMonochromeNavigation()
        {
            var management=progression.ManagementOpen;
            var navHeight=management?72f:44f;
            var top=height-navHeight;
            KnowledgeHudTheme.Rounded(new Rect(NavigationOffset+HudEdge,top+2,HudWidth,navHeight-10),KnowledgeHudTheme.Black(management?.78f:.48f),10);
            for(var index=0;index<NavTitles.Length;index++)
            {
                var target=(Page)(index+1);var selected=page==target;
                var rect=new Rect(NavigationOffset+12+index*86,top+4,82,navHeight-14);
                if(selected)KnowledgeHudTheme.Rounded(rect,KnowledgeHudTheme.White(.84f),8);
                var color=selected?KnowledgeHudTheme.Black(.94f):KnowledgeHudTheme.White(.88f);
                var iconSize=management?25f:18f;
                KnowledgeHudIcons.Draw(new Rect(rect.center.x-iconSize*.5f,rect.y+(management?5:0),iconSize,iconSize),index,color);
                ui.Text(new Rect(rect.x,rect.y+(management?36:18),rect.width,management?14:12),NavTitles[index],management?11:9,color,TextAnchor.MiddleCenter,true);
                if(GUI.Button(rect,GUIContent.none,GUIStyle.none))OpenPage(selected?Page.Battle:target);
            }
        }

        private void DrawMonochromeSheet(float top,string title,string subtitle,int art)
        {
            var headerBottom=BattleStageTop+43f;
            if(!responsiveBackdropActive)KnowledgeHudTheme.Fill(new Rect(0,headerBottom,450,Mathf.Max(0,top-headerBottom)),KnowledgeHudTheme.Black(.16f));
            ui.PaperPanel(new Rect(HudEdge,top,HudWidth,height-72-top));
            ui.Item(new Rect(26,top+14,34,34),art);
            ui.Text(new Rect(73,top+10,300,28),title,22,KnowledgeHudTheme.Ink,bold:true);
            ui.Text(new Rect(73,top+40,305,18),subtitle,10,KnowledgeHudTheme.Muted);
            var close=new Rect(393,top+16,31,31);
            if(ui.CloseButton(close))OpenPage(Page.Battle);
        }

        private void DrawMonochromeBattleControls()
        {
            var top=height-BattleBottomInset;
            if(canvasWidth>600f)
            {
                KnowledgeHudTheme.Rounded(new Rect(HudEdge,top+2,224,84),KnowledgeHudTheme.Black(.28f),11);
                KnowledgeHudTheme.Rounded(new Rect(canvasWidth-170f,top+2,162,84),KnowledgeHudTheme.Black(.28f),11);
            }
            else KnowledgeHudTheme.Rounded(new Rect(HudEdge,top+2,canvasWidth-HudEdge*2,84),KnowledgeHudTheme.Black(.28f),11);
            const float slotsLeft=16f, slotsWidth=200f;
            const float weaponSize=36f, passiveSize=30f;
            var weaponStride=(slotsWidth-weaponSize)/4f;
            var passiveStride=(slotsWidth-passiveSize)/5f;
            var slot=0;
            DrawCompactWeapon(new Rect(slotsLeft,top+8,weaponSize,weaponSize),null,true);slot++;
            foreach(var id in RunBuildRules.Weapons)
                if(progression.GetRank(id)>0&&slot<5){DrawCompactWeapon(new Rect(slotsLeft+slot*weaponStride,top+8,weaponSize,weaponSize),id,false);slot++;}
            while(slot<5){DrawCompactWeapon(new Rect(slotsLeft+slot*weaponStride,top+8,weaponSize,weaponSize),null,false);slot++;}
            var autoRect=new Rect(AutoLeft,top+8,92,36);
            KnowledgeHudTheme.Rounded(autoRect,KnowledgeHudTheme.Black(Hunting?.68f:.43f),8);
            ui.Text(autoRect,Hunting?"AUTO ON":"AUTO OFF",12,Color.white,TextAnchor.MiddleCenter,true);
            if(CanHunt&&GUI.Button(autoRect,GUIContent.none,GUIStyle.none))ToggleHunt();
            var settings=new Rect(SettingsLeft,top+8,36,36);
            KnowledgeHudTheme.Rounded(settings,KnowledgeHudTheme.Black(.27f),8);
            ui.Text(settings,"설정",10,Color.white,TextAnchor.MiddleCenter);
            if(GUI.Button(settings,GUIContent.none,GUIStyle.none))OpenPage(Page.Auto);
            var loadout=progression.PassiveLoadout;
            for(var i=0;i<6;i++)
            {
                var rect=new Rect(slotsLeft+i*passiveStride,top+50,passiveSize,passiveSize);
                KnowledgeHudTheme.Rounded(rect,KnowledgeHudTheme.White(i<loadout.Count?.13f:.045f),6);
                if(i<loadout.Count)
                {
                    DrawRunArtwork(new Rect(rect.x+3,rect.y+2,24,24),loadout[i]);
                    KnowledgeHudTheme.Rounded(new Rect(rect.xMax-12,rect.yMax-11,12,11),KnowledgeHudTheme.Black(.65f),3);
                    ui.Text(new Rect(rect.xMax-12,rect.yMax-11,12,11),progression.GetRank(loadout[i]).ToString(),8,Color.white,TextAnchor.MiddleCenter,true);
                }
                if(GUI.Button(rect,GUIContent.none,GUIStyle.none))
                {
                    skillMastery=false;skillBuilds=false;skillPassive=true;
                    if(i<loadout.Count)selectedSkill=loadout[i];OpenPage(Page.Skills);
                }
            }
            ui.Text(new Rect(canvasWidth>600f?canvasWidth-164f:canvasWidth-218f,top+53,canvasWidth>600f?156:202,24),$"패시브  {progression.PassiveCount} / 6",10,KnowledgeHudTheme.White(.72f),TextAnchor.MiddleRight);
        }

        private void DrawCompactWeapon(Rect rect,RunUpgrade? id,bool pencil)
        {
            var owned=pencil||id.HasValue;
            KnowledgeHudTheme.Rounded(rect,KnowledgeHudTheme.White(owned?.17f:.05f),7);
            if(pencil)ui.Item(new Rect(rect.x+3,rect.y+2,30,28),1);
            else if(id.HasValue)DrawRunArtwork(new Rect(rect.x+3,rect.y+2,30,28),id.Value);
            if(owned)
            {
                var level=pencil?$"{progression.Weapon.MaximumTargets}발":progression.IsEvolved(id.Value)?"진화":$"Lv.{progression.GetOwnedLevel(id.Value)}";
                KnowledgeHudTheme.Rounded(new Rect(rect.x,rect.yMax-11,36,11),KnowledgeHudTheme.Black(.50f),3);
                ui.Text(new Rect(rect.x,rect.yMax-11,36,11),level,8,Color.white,TextAnchor.MiddleCenter,true);
                var progress=pencil?progression.Weapon.AttackCycleProgress:progression.GetWeaponCastProgress(id.Value);
                var gauge=new Rect(rect.x+3,rect.yMax-16,rect.width-6,3);
                KnowledgeHudTheme.Rounded(gauge,KnowledgeHudTheme.Black(.65f),1.5f);
                if(progress>0f)
                {
                    gauge.width*=progress;
                    KnowledgeHudTheme.Rounded(gauge,KnowledgeHudTheme.White(.96f),1.5f);
                }
            }
            if(GUI.Button(rect,GUIContent.none,GUIStyle.none))
            {
                skillMastery=false;skillBuilds=false;skillPassive=pencil;
                if(pencil)selectedSkill=RunUpgrade.Power;else if(id.HasValue)selectedSkill=id.Value;
                OpenPage(Page.Skills);
            }
        }

        private void DrawMonochromeChoices()
        {
            Dim();
            var top=(height-560)*.5f;
            ui.PaperPanel(new Rect(15,top,420,560));
            ui.Text(new Rect(35,top+20,380,19),$"지식의 조각  /  LEVEL {progression.Level}",10,KnowledgeHudTheme.Muted,TextAnchor.MiddleCenter);
            ui.Text(new Rect(35,top+49,380,38),"새로운 깨달음",26,KnowledgeHudTheme.Ink,TextAnchor.MiddleCenter,true);
            ui.Text(new Rect(35,top+96,380,24),progression.AutoUpgradeEnabled
                ?"무작위로 뽑힌 카드 중 AUTO가 선택해요":"이번 시험에서 사용할 강화를 하나 고르세요",11,KnowledgeHudTheme.Muted,TextAnchor.MiddleCenter);
            var offer=progression.CurrentOffer;
            for(var slot=0;slot<offer.Count;slot++)
            {
                var id=offer[slot];var card=RunUpgradeCard.Get(id);
                var rect=new Rect(31,top+141+slot*100,388,90);
                var first=slot==0&&progression.AutoUpgradeEnabled;
                KnowledgeHudTheme.Frame(rect,Color.white,first?KnowledgeHudTheme.Black(.90f):KnowledgeHudTheme.Black(.13f),first?2:1);
                if(!progression.AutoUpgradeEnabled&&GUI.Button(rect,GUIContent.none,GUIStyle.none))
                {if(progression.TryChooseUpgrade(id))ShowNotice($"{card.Title} 강화!");return;}
                KnowledgeHudTheme.Rounded(new Rect(rect.x+10,rect.y+13,62,64),KnowledgeHudTheme.Black(.035f),10);
                DrawRunArtwork(new Rect(rect.x+15,rect.y+19,52,52),id);
                ui.Text(new Rect(rect.x+84,rect.y+11,216,27),$"{card.Title}  +{progression.GetRank(id)+1}",14,KnowledgeHudTheme.Ink,bold:true);
                var level=progression.GetOwnedLevel(id);
                if(card.Kind!=RunCardKind.Recovery)
                {
                    var badge=new Rect(rect.xMax-77,rect.y+12,65,24);
                    KnowledgeHudTheme.Rounded(badge,level>0?KnowledgeHudTheme.Black(.91f):KnowledgeHudTheme.Black(.06f),6);
                    ui.Text(badge,level>0?$"Lv.{level}":"신규",12,level>0?Color.white:KnowledgeHudTheme.Black(.52f),TextAnchor.MiddleCenter,true);
                }
                ui.Text(new Rect(rect.x+84,rect.y+42,286,36),card.Effect,11,KnowledgeHudTheme.Muted);
                ui.Text(new Rect(rect.x+3,rect.y+1,19,15),(slot+1).ToString("00"),8,KnowledgeHudTheme.Black(.32f),TextAnchor.MiddleCenter);
            }
            if(ui.Button(new Rect(31,top+450,388,34),$"무료 다시 뽑기 · {progression.RerollsRemaining}회 남음",
                primary:true,enabled:progression.RerollsRemaining>0,size:12)&&progression.TryRerollOffer())ShowNotice("세 장을 다시 뽑았어요 · 내 우선순위로 정렬");
            if(ui.Button(new Rect(31,top+495,188,35),"카드 순서 편집",size:12))progression.SetEditingPriority(true);
            if(ui.Button(new Rect(227,top+495,192,35),progression.AutoUpgradeEnabled?"자동 선택 ON":"자동 선택 OFF",
                selected:progression.AutoUpgradeEnabled,size:12))progression.SetAutoUpgrade(!progression.AutoUpgradeEnabled);
            ui.Text(new Rect(31,top+537,388,16),progression.AutoUpgradeEnabled?"자동 선택 설정 저장됨 · AUTO 이동과 별도":"설정 저장됨 · AUTO 이동 유지 · 키보드 1 / 2 / 3",
                9,KnowledgeHudTheme.Muted,TextAnchor.MiddleCenter);
        }
    }
}
