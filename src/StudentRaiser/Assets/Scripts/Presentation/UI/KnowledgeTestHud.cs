using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalPermanentProgression), typeof(SurvivalRunProgression))]
    [DefaultExecutionOrder(310)]
    public sealed partial class KnowledgeTestHud : MonoBehaviour
    {
        private enum Page { Battle = 0, Student = 1, Equipment = 2, Skills = 3, Challenges = 4, Stationery = 5, Auto = 6 }
        private static readonly string[] NavTitles = { "학생", "장비", "스킬", "도전", "문방구" };
        private SurvivalWaveDirector director;
        private SurvivalRunProgression progression;
        private SurvivalPermanentProgression permanent;
        private SurvivalAutoMove autoMove;
        private PlayerMovementInput input;
        private KnowledgeHudTheme ui;
        private Page page;
        private float height;
        private Vector2 priorityScroll;
        private string notice;
        private float noticeUntil;
        private bool Hunting => autoMove != null && autoMove.isActiveAndEnabled && autoMove.AutoHuntEnabled;
        private bool CanHunt => autoMove != null && autoMove.isActiveAndEnabled;
        private const float BattleControlsHeight = 88f;
        private const float BattleBottomInset = BattleControlsHeight + 44f;
        private const float BattleStageTop = 76f;

        private void Awake()
        {
            director = GetComponent<SurvivalWaveDirector>();
            progression = GetComponent<SurvivalRunProgression>();
            permanent = GetComponent<SurvivalPermanentProgression>();
            autoMove = GetComponent<SurvivalAutoMove>();
        }

        private void OnEnable()
        {
            input = director.Player != null ? director.Player.GetComponent<PlayerMovementInput>() : null;
            if (input != null)
            {
                input.CompactOverlay = true;
                input.IsUIBlockingInput = IsBlockingInput;
                input.IsPointerInGameplayArea = AllowsPointer;
            }
            director.RunRestarted += ResetPage;
            director.RunEnded += ResetPage;
        }

        private bool IsBlockingInput() => AccountSavePanel.BlocksGameplayInput || !director.IsRunning || progression.ManagementOpen
            || progression.EditingPriority || progression.CurrentOffer.Count > 0;

        private bool AllowsPointer(Vector2 point)
        {
            var layout = ResponsiveScreenLayout.Current;
            return layout.AllowsGameplayPointer(layout.ToCanvas(point, Screen.height));
        }

        private void ResetPage()
        {
            damageReportOpen = false;
            CancelJoystickPlacement();
            page = Page.Battle;
            chestReceiptOpen = false;
            challengeAbandonConfirm = false;
            progression.SetManagementOpen(false);
            if (director.IsRunning && permanent.LastAutoEnhancementCount > 0)
                ShowNotice($"자동 장비 강화 +{permanent.LastAutoEnhancementCount / 100m:0.00} · 강화석 {Money(permanent.LastAutoEnhancementSpent)} 사용");
        }

        private void Update()
        {
            if (AccountSavePanel.BlocksGameplayInput || (GameAccountService.Instance?.RedeemingCoupon ?? false)) return;
            if (damageReportOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) CloseDamageReport();
                return;
            }
            if (joystickPlacementEditing) { UpdateJoystickPlacement(); return; }
            UpdatePriorityDragState();
            if (progression.CurrentOffer.Count > 0 && progression.ManagementOpen && !progression.EditingPriority)
                OpenPage(Page.Battle);
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (progression.EditingPriority) progression.SetEditingPriority(false);
                else if (chestReceiptOpen) chestReceiptOpen = false;
                else if (progression.ManagementOpen) OpenPage(Page.Battle);
            }
            if (progression.EditingPriority || progression.ManagementOpen || progression.AutoUpgradeEnabled) return;
            var offer = progression.CurrentOffer;
            if (offer.Count != 3) return;
            if (Input.GetKeyDown(KeyCode.Alpha1)) progression.TryChooseUpgrade(offer[0]);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) progression.TryChooseUpgrade(offer[1]);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) progression.TryChooseUpgrade(offer[2]);
        }

        private static void GetCanvas(out Vector2 origin, out float scale, out float canvasHeight)
        {
            var layout = ResponsiveScreenLayout.Current;
            scale = layout.Scale;
            origin = layout.Origin;
            canvasHeight = layout.Height;
        }

        private void OnGUI()
        {
            if (AccountSavePanel.IsOpen || SaveArchiveStore.RequiresRestart) return;
            if (director == null || director.Player == null || !permanent.isActiveAndEnabled) return;
            ui ??= new KnowledgeHudTheme(GetComponent<KnowledgeScenePresentation>()?.StudentArtwork);
            var wasEnabled = GUI.enabled;
            if (GameAccountService.Instance?.RedeemingCoupon ?? false) GUI.enabled = false;
            try { DrawResponsiveHud(); }
            finally { GUI.enabled = wasEnabled; }
        }

        private void DrawHeader() => DrawMonochromeHeader();

        private void DrawStage()
        {
            if (director.IsDungeon) { DrawDungeonStage(); return; }
            var elapsed = Mathf.FloorToInt((float)director.Elapsed);
            var challenge = GetComponent<KnowledgeChallengeProgression>();
            var difficulty = GetComponent<KnowledgeDifficultyProgression>();
            var stage = difficulty != null ? difficulty.ActiveStage : 1;
            var practice = challenge != null && challenge.IsPractice;
            var rewarded = practice && challenge.ActiveRewarded;
            var stageRect = practice ? new Rect(HudEdge, BattleStageTop, HudWidth, 37)
                : new Rect(StudentInfoRight - 150f, BattleStageTop, 150f, 37);
            KnowledgeHudTheme.Rounded(stageRect, KnowledgeHudTheme.Black(.42f),8);
            ui.Text(new Rect(stageRect.x + 5, BattleStageTop + 2, stageRect.width - 10, 18), practice
                ? $"{KnowledgeChallengeProgression.Title(challenge.ActiveChallenge).Split('·')[0].Trim()} · {(rewarded ? "보상 도전" : "위인 연습")}"
                : $"{stage}페이지", 12, KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter, true);
            ui.Text(new Rect(stageRect.x + 5, BattleStageTop + 21, stageRect.width - 10, 15), ExamTime(elapsed), 12,
                new Color32(212, 215, 191, 255), TextAnchor.MiddleCenter);
            if (director.CurrentBoss != null)
            {
                var boss = director.CurrentBoss;
                var bossTitle = director.IsTimedMainExam && director.Phase == SurvivalPhase.Boss
                    ? $"최종 보스 · {director.CurrentBossName}" : director.CurrentBossName;
                ui.Bar(new Rect((canvasWidth - 338f) * .5f, BattleStageTop + 48, 338, 23), (float)(boss.ExactCurrentHealth / boss.MaxHealth),
                    new Color32(159, 70, 62, 255), $"{bossTitle}  {boss.ExactCurrentHealth:0.##} / {boss.MaxHealth}");
                if (!string.IsNullOrEmpty(director.CurrentSkill) && !progression.ManagementOpen)
                {
                    KnowledgeHudTheme.Fill(new Rect((canvasWidth - 360f) * .5f, BattleStageTop + 77, 360, 25), new Color(0.12f, 0.16f, 0.13f, 0.82f));
                    ui.Text(new Rect((canvasWidth - 352f) * .5f, BattleStageTop + 77, 352, 25), director.CurrentSkill, 12, KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter);
                }
            }
        }

        private static string ExamTime(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";

        private void DrawBattleControls() => DrawMonochromeBattleControls();

        private void BattleSlot(Rect rect, int art, string title, string state, bool acquired)
        {
            KnowledgeHudTheme.Frame(new Rect(rect.x, rect.y, rect.width, 56), acquired ? new Color32(61, 80, 65, 255) : new Color32(43, 59, 49, 255),
                acquired ? new Color32(163, 153, 104, 255) : new Color32(79, 94, 78, 255));
            var previous = GUI.color;
            if (!acquired) GUI.color = new Color(0.65f, 0.69f, 0.65f, 0.55f);
            ui.Item(new Rect(rect.x + 5, rect.y + 3, rect.width - 10, 50), art);
            GUI.color = previous;
            ui.Text(new Rect(rect.x + 2, rect.y + 57, rect.width - 4, 16), title, 11, KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter, true);
            ui.Text(new Rect(rect.x, rect.y + 73, rect.width, 13), state, 9,
                acquired ? KnowledgeHudTheme.Gold : new Color32(157, 171, 151, 255), TextAnchor.MiddleCenter);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                skillBuilds = false;
                skillPassive = art == 1;
                selectedSkill = art == 1 ? RunUpgrade.Power : art == 3 ? RunUpgrade.Sharp
                    : art == 6 ? RunUpgrade.Eraser : RunUpgrade.Highlighter;
                OpenPage(Page.Skills);
            }
        }

        private void DrawNavigation() => DrawMonochromeNavigation();

        private void OpenPage(Page next)
        {
            if (next != Page.Battle && (progression.EditingPriority || progression.CurrentOffer.Count > 0)) return;
            if (next == Page.Skills && page != Page.Skills)
            {
                var build = GetComponent<KnowledgeCombatBuild>();
                if (build != null) selectedCombatBuild = build.SelectedBuild;
            }
            if (next != page) { challengeAbandonConfirm = false; CancelJoystickPlacement(); }
            page = next;
            progression.SetManagementOpen(next != Page.Battle);
        }

        private void DrawManagement()
        {
            var top = height - (page == Page.Auto ? 742 : 608);
            DrawManagementSheet(top);
            DrawManagementContents(top);
        }

        private void DrawManagementSheet(float top)
        {
            var title = page == Page.Student ? "나의 학생" : page == Page.Equipment ? "학용품 장비"
                : page == Page.Skills ? "공부 스킬" : page == Page.Challenges ? "위인의 시험"
                : page == Page.Stationery ? "학교 앞 문방구" : "게임 설정";
            var subtitle = page == Page.Skills ? "전투 조합은 다음 시험에 · 배운 강화는 이번 시험에"
                : page == Page.Challenges ? "다음에 도전할 시험을 정해요"
                : page == Page.Stationery ? "무료 상자와 도장 · 얻은 장비는 직접 장착"
                : page == Page.Auto ? "자동 학습 · 화면 · 소리 · 조이스틱 설정"
                : "성장은 저장되고, 다음 시험 시작부터 적용돼요";
            var art = page == Page.Student ? 0 : page == Page.Equipment ? 1 : page == Page.Skills ? 3
                : page == Page.Stationery ? 2 : 5;
            DrawSheet(top, title, subtitle, art);
            if (page == Page.Auto) DrawAccountSettingsButton(top);
        }

        private void DrawManagementContents(float top, bool drawSettingsTabs = true)
        {
            switch (page)
            {
                case Page.Student: DrawStudent(top); break;
                case Page.Equipment: DrawEquipment(top); break;
                case Page.Skills: DrawSkills(top); break;
                case Page.Challenges: DrawChallenges(top); break;
                case Page.Stationery: DrawStationery(top); break;
                default: DrawSettingsWithCoupon(top, drawSettingsTabs); break;
            }
        }

        private void DrawSheet(float top, string title, string subtitle, int art) => DrawMonochromeSheet(top,title,subtitle,art);

        private void DrawSubTabs(float top, string left, string right, ref bool second)
        {
            if (ui.Button(new Rect(26, top + 70, 195, 35), left, selected: !second, size: 13)) second = false;
            if (ui.Button(new Rect(227, top + 70, 197, 35), right, selected: second, size: 13)) second = true;
        }

        private int settingsTab;

        private void DrawAutoSettings(float top, bool drawTabs = true)
        {
            if (drawTabs) DrawControlSettingsTabs(top);
            if (settingsTab == 1) { DrawVisualSettings(top); return; }
            if (settingsTab == 2) { DrawJoystickSettings(top); return; }
            top += 40;
            if (SettingRow(top + 76, "AUTO 사냥", "이동 · 지식 수집 · 다음 시험 반복", Hunting, CanHunt)) ToggleHunt();
            if (SettingRow(top + 145, "레벨업 스킬 자동 선택", "AUTO 이동과 별도 · OFF면 세 카드 중 직접 선택", progression.AutoUpgradeEnabled))
            {
                progression.SetAutoUpgrade(!progression.AutoUpgradeEnabled);
                ShowNotice(progression.AutoUpgradeEnabled ? "스킬 자동 선택 ON · 설정을 저장했어요" : "스킬 자동 선택 OFF · 레벨업 때 직접 고르세요");
            }
            if (SettingRow(top + 214, "자동 장비 강화", "재도전 직전 강화석으로 장착 장비 강화", permanent.AutoEnhanceEnabled))
            {
                permanent.SetAutoEnhance(!permanent.AutoEnhanceEnabled);
                ShowNotice(permanent.AutoEnhanceEnabled ? "자동 장비 강화를 켰어요" : "자동 장비 강화를 껐어요");
            }
            ui.Text(new Rect(28, top + 294, 390, 22), "먼저 강화할 장비 종류", 14, bold: true);
            var pencilFirst = permanent.AutoEnhancePriority == PermanentUpgrade.Pencil;
            if (ui.Button(new Rect(26, top + 326, 194, 42), "1순위 · 무기", selected: pencilFirst, size: 13))
            {
                permanent.SetAutoEnhancePriority(PermanentUpgrade.Pencil);
                ShowNotice("장착한 무기를 먼저 강화하도록 저장했어요");
            }
            if (ui.Button(new Rect(228, top + 326, 196, 42), "1순위 · 책가방", selected: !pencilFirst, size: 13))
            {
                permanent.SetAutoEnhancePriority(PermanentUpgrade.Backpack);
                ShowNotice("책가방을 먼저 강화하도록 저장했어요");
            }
            ui.Text(new Rect(28, top + 379, 394, 41), "재도전 전 +0.01씩 최대 100회 강화해요.\n1순위를 강화한 뒤 남는 강화석으로 2순위를 올려요.", 11, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(26, top + 435, 398, 43), "이번 시험 강화 카드 · 순서 편집", size: 13)) progression.SetEditingPriority(true);
            ui.Text(new Rect(28, top + 488, 394, 30), permanent.HasResult
                ? (Hunting ? "닫으면 5초 뒤 자동 재도전 · R로 시작하면 자동 강화 생략"
                    : "준비가 되면 결과 화면에서 다음 시험을 시작하세요")
                : "메뉴를 닫으면 시험을 이어갑니다", 10, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
        }

        private void DrawVisualSettings(float top)
        {
            DrawFrameRateSettings(top + 112);
            if (SettingRow(top + 192, "몬스터 체력바", "일반 · 정예 몬스터 머리 위에 작게 표시", KnowledgeVisualPreferences.ShowMonsterHealthBars))
            {
                KnowledgeVisualPreferences.ShowMonsterHealthBars = !KnowledgeVisualPreferences.ShowMonsterHealthBars;
                ShowNotice(KnowledgeVisualPreferences.ShowMonsterHealthBars ? "몬스터 체력바를 켰어요" : "몬스터 체력바를 껐어요");
            }
            ui.Text(new Rect(28, top + 264, 390, 24), "전투 이펙트 스타일", 16, bold: true);
            var cooked = KnowledgeEffectStyle.Selected == CombatEffectStyle.Cooked;
            if (ui.Button(new Rect(26, top + 294, 194, 41), "기존 효과", selected: !cooked, size: 14))
                KnowledgeEffectStyle.Selected = CombatEffectStyle.Current;
            if (ui.Button(new Rect(228, top + 294, 196, 41), "선택 효과", selected: cooked, size: 14))
                KnowledgeEffectStyle.Selected = CombatEffectStyle.Cooked;
            ui.Text(new Rect(28, top + 340, 394, 18), "선택 효과는 고른 8종에만 적용해요 · 설정은 자동 저장", 11, KnowledgeHudTheme.Muted);
            DrawSoundSetting(top + 366, "전투 효과음", "게이지 드래그 · − / + 버튼으로 1%씩 조절", false);
            DrawSoundSetting(top + 486, "배경 BGM", "기본 배경 음악 · 계속 반복 재생", true);
        }

        private void DrawSoundSetting(float y, string title, string hint, bool music)
        {
            var enabled = music ? GameMusicPreferences.Enabled : CombatAudioPreferences.Enabled;
            var percent = music ? GameMusicPreferences.VolumePercent : CombatAudioPreferences.VolumePercent;
            KnowledgeHudTheme.Frame(new Rect(26, y, 398, 110), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            ui.Text(new Rect(39, y + 8, 283, 28), $"{title}  {percent}%", 15, bold: true);
            if (ui.Button(new Rect(339, y + 8, 72, 32), enabled ? "ON" : "OFF", selected: enabled, size: 13))
            {
                if (music) GameMusicPreferences.Enabled = !enabled;
                else CombatAudioPreferences.Enabled = !enabled;
            }
            var next = percent;
            if (ui.Button(new Rect(39, y + 48, 38, 36), "−", size: 18)) next--;
            next = ui.VolumeSlider(new Rect(86, y + 47, 276, 38), next);
            if (ui.Button(new Rect(373, y + 48, 38, 36), "+", size: 18)) next++;
            if (next != percent)
            {
                if (music) GameMusicPreferences.VolumePercent = next;
                else CombatAudioPreferences.VolumePercent = next;
            }
            ui.Text(new Rect(39, y + 88, 372, 16), hint, 10, KnowledgeHudTheme.Muted);
        }

        private bool SettingRow(float y, string title, string hint, bool active, bool enabled = true)
        {
            KnowledgeHudTheme.Frame(new Rect(26, y, 398, 60), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            ui.Text(new Rect(39, y + 7, 283, 25), title, 15, bold: true);
            ui.Text(new Rect(39, y + 34, 283, 17), hint, 10, KnowledgeHudTheme.Muted);
            return ui.Button(new Rect(339, y + 10, 72, 40), active ? "ON" : "OFF", selected: active, enabled: enabled, size: 14);
        }

        private void ToggleHunt()
        {
            if (!CanHunt) return;
            autoMove.SetAutoHunt(!autoMove.AutoHuntEnabled);
            ShowNotice(Hunting ? "AUTO 사냥을 시작해요" : "AUTO 사냥을 멈췄어요");
        }

        private void DrawResult()
        {
            var top = height - 694;
            if (!responsiveBackdropActive)
                KnowledgeHudTheme.Fill(new Rect(0, 100, 450, height - 172), new Color(0.06f, 0.13f, 0.09f, 0.52f));
            ui.PaperPanel(new Rect(16, top, 418, 520));
            var won = director.Phase == SurvivalPhase.Victory;
            var challenge = GetComponent<KnowledgeChallengeProgression>();
            var difficulty = GetComponent<KnowledgeDifficultyProgression>();
            var stage = difficulty != null ? difficulty.ActiveStage : 1;
            var practice = challenge != null && challenge.IsPractice;
            var rewarded = practice && challenge.ActiveRewarded;
            ui.Text(new Rect(35, top + 14, 380, 19), "오답노트 · 시험 기록", 11, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            ui.Text(new Rect(35, top + 42, 380, 35), practice ? (won ? (rewarded ? "오늘의 도전 통과!" : "위인 연습 통과!") : "다시 읽어볼 공격 패턴")
                : won ? "위인의 시험 통과!" : "오늘도 한 걸음 성장!", 26,
                KnowledgeHudTheme.Ink, TextAnchor.MiddleCenter, true);
            ui.Text(new Rect(35, top + 83, 380, 22), practice ? (rewarded ? "오늘의 보상 도전 · 본시험 페이지는 유지" : "위인 연습 기록 · 페이지 진행과 보상 없음")
                : won && stage == KnowledgeDifficultyProgression.AvailablePageCount && difficulty != null && difficulty.FirstBossSetComplete
                ? "20페이지 통과! · 21페이지부터 새 단원 준비 중"
                : won ? $"{stage}페이지 통과 · 선택 페이지 {difficulty?.Stage ?? stage}"
                : $"{stage}페이지 재도전 · {ExamTime((int)director.Elapsed)} 생존", 11,
                KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            KnowledgeHudTheme.Frame(new Rect(34, top + 118, 382, 65), new Color32(255, 235, 184, 255), new Color32(213, 177, 105, 255));
            if (rewarded)
            {
                ui.Text(new Rect(48, top + 123, 354, 30), permanent.LastDailyReward ?? "이번 도전 보상 없음", 17, KnowledgeHudTheme.Teal, bold: true);
                ui.Text(new Rect(48, top + 154, 354, 22), won ? "보상은 하루에 위인마다 한 번 받을 수 있어요." : "쓰러져도 횟수는 차감되지 않아요.", 10, KnowledgeHudTheme.Muted);
            }
            else
            {
                ui.Text(new Rect(48, top + 123, 155, 30), $"용돈  +{Money(permanent.LastReward)}", 18, KnowledgeHudTheme.Ink, bold: true);
                ui.Text(new Rect(207, top + 123, 194, 30), $"강화석  +{Money(permanent.LastGearStoneReward)}", 18,
                    KnowledgeHudTheme.Teal, TextAnchor.MiddleRight, true);
                ui.Text(new Rect(48, top + 154, 354, 22), practice ? "연습에서는 영구 성장 재화를 받지 않아요"
                    : $"스킬 포인트 +{Money(permanent.LastSkillPointReward)}{(won ? " · 각성 잉크 +4 · 파편 +3" : "")}", 11, KnowledgeHudTheme.Muted);
            }
            KnowledgeHudTheme.Frame(new Rect(34, top + 195, 382, 53), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            var chestReward = permanent.LastRunChestReward;
            var taskReady = false;
            for (var index = 0; index < SurvivalPermanentProgression.TaskCount; index++) taskReady |= permanent.CanClaimTask(index);
            var showTasks = chestReward == 0 && taskReady;
            ui.Text(new Rect(47, top + 200, 245, 22), chestReward > 0
                ? $"{(permanent.LastRunFirstClear ? "페이지 첫 통과" : "복습 통과")} · 상자 +{chestReward}"
                : showTasks ? "완료한 일일과제가 있어요!" : "메인 시험을 통과하면 무료 상자!",
                13, KnowledgeHudTheme.Teal, bold: true);
            ui.Text(new Rect(47, top + 223, 245, 18), chestReward > 0
                ? $"상자 경험치 +{permanent.LastRunChestXP} · 직접 열어주세요"
                : showTasks ? "도전 → 일일과제에서 무료 상자 받기"
                : practice ? "위인 연습에서는 상자를 받지 않아요" : "첫 통과 100개 · 반복 통과 10개", 10, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(305, top + 203, 99, 36), showTasks ? "과제 보기" : "문방구 보기", size: 11))
            {
                if (showTasks) { dungeonTab = 0; dailyTasks = true; OpenPage(Page.Challenges); }
                else { stationeryTab = 0; OpenPage(Page.Stationery); }
            }
            var support = permanent.LastSupportReward;
            var showSupport = support.Tickets > 0 || support.Pieces > 0;
            if (showSupport)
            {
                ui.Text(new Rect(45, top + 252, 270, 25), $"소환권 각각 +{support.Tickets} · 공방 조각 +{support.Pieces}", 10, KnowledgeHudTheme.Teal, bold: true);
                if (ui.Button(new Rect(310, top + 253, 105, 24), "정령·날개 소환", size: 10)) OpenSupportShop(SupportSlot.Spirit);
            }
            ResultGrowthLink(new Rect(34, top + (showSupport ? 280 : 258), 382, 89), true);
            ResultGrowthLink(new Rect(34, top + (showSupport ? 373 : 355), 382, 89), false);
            var priority = permanent.AutoEnhancePriority == PermanentUpgrade.Pencil ? "무기" : "책가방";
            ui.Text(new Rect(34, top + (showSupport ? 463 : 454), 382, 17), permanent.AutoEnhanceEnabled
                ? $"자동 장비 강화 ON · {priority} 먼저" : "자동 장비 강화 OFF · 강화석 모으기", 11, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            if (ui.Button(new Rect(34, top + 480, 185, 31), "시작 장비 조합", size: 12))
            { skillMastery = false; skillBuilds = true; OpenPage(Page.Skills); }
            if (ui.Button(new Rect(227, top + 480, 189, 31), "강화 순서와 AUTO 설정", size: 12)) OpenPage(Page.Auto);
            KnowledgeHudTheme.Fill(new Rect(16, height - 163, 418, 25), new Color(0.09f, 0.17f, 0.12f, 0.94f));
            ui.Text(new Rect(22, height - 162, 406, 23), Hunting ? $"{autoMove.AutoRestartSecondsRemaining}초 뒤 다음 시험" : "준비되면 다시 도전하세요", 13,
                KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter, true);
            if (ui.Button(new Rect(16, height - 127, 134, 43), Hunting ? "AUTO 멈추기" : "AUTO 시작",
                selected: Hunting, enabled: CanHunt, size: 12)) ToggleHunt();
            if (ui.Button(new Rect(160, height - 127, 274, 43), practice ? "다시 연습  (R)"
                : won && stage < KnowledgeDifficultyProgression.AvailablePageCount ? "선택 페이지 시작  (R)"
                : "이 페이지 다시 풀기  (R)", primary: true, size: 15)) director.RestartRun();
        }

        private void DrawChoices() => DrawMonochromeChoices();

        private static int UpgradeArt(RunUpgrade upgrade)
        {
            if (upgrade == RunUpgrade.Sharp || upgrade == RunUpgrade.SharpPower) return 3;
            if (upgrade == RunUpgrade.Highlighter || upgrade == RunUpgrade.HighlighterSpread) return 4;
            if (upgrade == RunUpgrade.Eraser || upgrade == RunUpgrade.EraserPower) return 6;
            if (upgrade == RunUpgrade.Pickup) return 5;
            if (upgrade == RunUpgrade.MoveSpeed) return 2;
            return 1;
        }

        private void DrawPriority() => DrawDraggablePriority();

        private void Dim()
        {
            if (responsiveBackdropActive) return;
            KnowledgeHudTheme.Fill(new Rect(-5000, -5000, 10000, 10000), new Color(0.04f, 0.10f, 0.07f, 0.70f));
        }

        private void ShowNotice(string text)
        {
            notice = text;
            noticeUntil = Time.unscaledTime + 2.3f;
        }

        private void DrawNotice()
        {
            if (string.IsNullOrEmpty(notice) || Time.unscaledTime >= noticeUntil) return;
            var y = progression.EditingPriority || progression.CurrentOffer.Count > 0 ? height - 42f
                : permanent.HasResult ? 116f : progression.ManagementOpen ? 150f : height - 230f;
            KnowledgeHudTheme.Frame(new Rect(28, y, 394, 37), new Color32(40, 67, 50, 255), new Color32(170, 162, 101, 255));
            ui.Text(new Rect(37, y + 2, 376, 33), notice, 11, KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter, true);
        }

        private static string Money(long amount)
        {
            if (amount >= 1000000000000L) return $"{amount / 1000000000000d:0.##}조";
            if (amount >= 100000000L) return $"{amount / 100000000d:0.##}억";
            if (amount >= 100000L) return $"{amount / 10000d:0.#}만";
            return amount.ToString("N0");
        }

        private void OnDisable()
        {
            CancelJoystickPlacement();
            CancelPriorityDrag();
            if (director != null)
            {
                director.RunRestarted -= ResetPage;
                director.RunEnded -= ResetPage;
            }
            if (input != null)
            {
                if (input.IsUIBlockingInput == IsBlockingInput) input.IsUIBlockingInput = null;
                if (input.IsPointerInGameplayArea == AllowsPointer) input.IsPointerInGameplayArea = null;
                input.CompactOverlay = false;
            }
            if (progression != null)
            {
                progression.SetManagementOpen(false);
                progression.SetEditingPriority(false);
            }
        }

        private void OnDestroy()
        {
            foreach (var sprite in runArtwork.Values)
                if (sprite != null) Destroy(sprite);
            foreach (var sprite in statArtwork.Values)
                if (sprite != null) Destroy(sprite);
            ui?.Dispose();
        }
    }
}
