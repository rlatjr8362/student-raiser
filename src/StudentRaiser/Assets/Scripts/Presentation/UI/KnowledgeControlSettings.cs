using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private bool joystickPlacementEditing;
        private Vector2 joystickPlacement;
        private int placementFinger = -1;
        private bool placementMouse;
        private Rect placementSafeArea;

        private void DrawControlSettingsTabs(float top)
        {
            if (ui.Button(new Rect(26, top + 70, 126, 35), "자동 학습", selected: settingsTab == 0, size: 13)) settingsTab = 0;
            if (ui.Button(new Rect(158, top + 70, 132, 35), "화면 · 소리", selected: settingsTab == 1, size: 13)) settingsTab = 1;
            if (ui.Button(new Rect(296, top + 70, 128, 35), "조이스틱 설정", selected: settingsTab == 2, size: 13)) settingsTab = 2;
        }

        private void DrawFrameRateSettings(float y)
        {
            KnowledgeHudTheme.Frame(new Rect(26, y, 398, 70), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            ui.Text(new Rect(39, y + 8, 180, 25), "화면 프레임", 15, bold: true);
            ui.Text(new Rect(39, y + 36, 180, 25), "30 절전 · 60 부드럽게", 10, KnowledgeHudTheme.Muted);
            if (ui.Button(new Rect(234, y + 15, 83, 40), "30프레임", selected: GameFrameRate.Selected == 30, size: 12))
                GameFrameRate.Selected = 30;
            if (ui.Button(new Rect(325, y + 15, 86, 40), "60프레임", selected: GameFrameRate.Selected == 60, size: 12))
                GameFrameRate.Selected = 60;
        }

        private void DrawJoystickSettings(float top)
        {
            var y = top + 120;
            KnowledgeHudTheme.Frame(new Rect(26, y, 398, 96), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            ui.Text(new Rect(39, y + 9, 200, 27), "조이스틱 고정", 16, bold: true);
            if (ui.Button(new Rect(260, y + 8, 62, 40), JoystickPreferences.Fixed ? "ON" : "OFF",
                selected: JoystickPreferences.Fixed, size: 13)) JoystickPreferences.Fixed = !JoystickPreferences.Fixed;
            if (ui.Button(new Rect(330, y + 8, 81, 40), "위치 설정", size: 12)) BeginJoystickPlacement();
            ui.Text(new Rect(39, y + 55, 372, 31), JoystickPreferences.Fixed
                ? "정해 둔 원 안에서 드래그해요. 위치 설정에서 바꿀 수 있어요."
                : "전투 화면 어디서든 드래그하면 그곳에 조이스틱이 나타나요.", 11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(28, top + 244, 394, 27), "조금만 움직여도 최대 이동 속도로 걸어요", 15, bold: true);
            ui.Text(new Rect(28, top + 283, 394, 65), "당기는 거리로 이동 속도가 달라지지 않아요.\n처음 누른 자리에 원이 고정돼요.\n손을 떼면 이동 입력이 끝나요.", 12, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(28, top + 372, 394, 48), "캐릭터가 잘 보이는 곳에 고정해 보세요.\n메뉴와 버튼을 누를 때는 이동하지 않아요.", 12, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(28, top + 461, 394, 24), "고정 여부와 위치는 다음 실행에도 유지돼요", 11, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
        }

        private void BeginJoystickPlacement()
        {
            joystickPlacement = ResponsiveScreenLayout.Current.JoystickCenter(JoystickPreferences.Position,
                Screen.height, PlayerMovementInput.StickRadius);
            placementSafeArea = Screen.safeArea;
            joystickPlacementEditing = true;
            placementFinger = -1;
            placementMouse = false;
            notice = null;
        }

        private void CancelJoystickPlacement()
        {
            joystickPlacementEditing = false;
            placementFinger = -1;
            placementMouse = false;
        }

        private void UpdateJoystickPlacement()
        {
            if (placementSafeArea != Screen.safeArea)
            {
                var normalized = new Vector2((joystickPlacement.x - placementSafeArea.xMin) / Mathf.Max(1f, placementSafeArea.width),
                    (joystickPlacement.y - placementSafeArea.yMin) / Mathf.Max(1f, placementSafeArea.height));
                joystickPlacement = ResponsiveScreenLayout.Current.JoystickCenter(normalized, Screen.height, PlayerMovementInput.StickRadius);
                placementSafeArea = Screen.safeArea;
                placementFinger = -1; placementMouse = false;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) { CancelJoystickPlacement(); return; }
            if (!Application.isFocused) { placementFinger = -1; placementMouse = false; return; }
            if (Input.touchCount > 0)
            {
                placementMouse = false;
                for (var i = 0; i < Input.touchCount; i++)
                {
                    var touch = Input.GetTouch(i);
                    if (placementFinger < 0 && touch.phase == TouchPhase.Began && CanPlaceJoystick(touch.position))
                        placementFinger = touch.fingerId;
                    if (touch.fingerId != placementFinger) continue;
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) placementFinger = -1;
                    else MoveJoystickPlacement(touch.position);
                    return;
                }
                placementFinger = -1;
                return;
            }
            placementFinger = -1;
            var mouse = (Vector2)Input.mousePosition;
            if (Input.GetMouseButtonDown(0)) placementMouse = CanPlaceJoystick(mouse);
            if (placementMouse && Input.GetMouseButton(0)) MoveJoystickPlacement(mouse);
            else placementMouse = false;
        }

        private void MoveJoystickPlacement(Vector2 point)
        {
            if (CanPlaceJoystick(point)) joystickPlacement = point;
        }

        private bool CanPlaceJoystick(Vector2 point)
        {
            return ResponsiveScreenLayout.Current.CanPlaceJoystick(point, Screen.height, PlayerMovementInput.StickRadius);
        }

        private void DrawJoystickPlacement()
        {
            var wasEnabled = GUI.enabled;
            GUI.enabled = false;
            try { DrawBattleControls(); }
            finally { GUI.enabled = wasEnabled; }
            KnowledgeHudTheme.Fill(new Rect(0, 0, canvasWidth, height), KnowledgeHudTheme.Black(.28f));
            var left = (canvasWidth - 450f) * .5f;
            ui.PaperPanel(new Rect(left + 15, 12, 420, 86));
            ui.Text(new Rect(left + 29, 21, 392, 29), "조이스틱 위치 설정", 21, bold: true);
            ui.Text(new Rect(left + 29, 57, 392, 30), "빈 곳을 누르거나 원을 끌어 위치를 정하세요", 12, KnowledgeHudTheme.Muted);
            GetCanvas(out var origin, out var scale, out _);
            var center = (new Vector2(joystickPlacement.x, Screen.height - joystickPlacement.y) - origin) / scale;
            var radius = PlayerMovementInput.StickRadius / scale;
            KnowledgeHudTheme.Rounded(new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2),
                KnowledgeHudTheme.White(.65f), radius);
            KnowledgeHudTheme.Rounded(new Rect(center.x - radius * .32f, center.y - radius * .32f, radius * .64f, radius * .64f),
                KnowledgeHudTheme.Black(.65f), radius);
            ui.PaperPanel(new Rect(left + 15, height - 74, 420, 68));
            if (ui.Button(new Rect(left + 26, height - 62, 194, 45), "취소", size: 15)) CancelJoystickPlacement();
            if (ui.Button(new Rect(left + 228, height - 62, 196, 45), "저장 · 고정하기", size: 15))
            {
                var safe = Screen.safeArea;
                JoystickPreferences.Position = new Vector2((joystickPlacement.x - safe.xMin) / Mathf.Max(1f, safe.width),
                    (joystickPlacement.y - safe.yMin) / Mathf.Max(1f, safe.height));
                JoystickPreferences.Fixed = true;
                CancelJoystickPlacement();
                ShowNotice("선택한 위치에 조이스틱을 고정했어요");
            }
        }
    }
}
