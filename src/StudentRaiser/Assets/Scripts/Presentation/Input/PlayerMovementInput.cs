using System;
using UnityEngine;

namespace StudentRaiser
{
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMovement))]
    public sealed class PlayerMovementInput : MonoBehaviour
    {
        [SerializeField] private bool showMovementTitle = true;
        private PlayerMovement movement;
        private int fingerId = -1;
        private bool mouseDragging;
        private MobileJoystickState stick;
        private Vector2 screenSize;
        private Rect lastSafeArea;
        private bool waitForPointerRelease;
        private Vector2 fixedCenter;
        private Vector2 fixedPreference;
        private bool fixedCenterValid;
        private bool fixedCenterCompact;
        private Texture2D disc;
        private Font labelFont;
        private GUIStyle labelStyle;
        internal Func<Vector2, Vector2> ResolveMoveInput { get; set; }
        internal Func<bool> IsUIBlockingInput { get; set; }
        internal Func<Vector2, bool> IsPointerInGameplayArea { get; set; }
        internal bool CompactOverlay { get; set; }

        internal static float StickRadius => ResponsiveScreenLayout.Current.Scale * 45f;
        private Vector2 FixedCenter
        {
            get
            {
                if (!fixedCenterValid || fixedPreference != JoystickPreferences.Position || fixedCenterCompact != CompactOverlay)
                {
                    fixedCenterCompact = CompactOverlay;
                    fixedPreference = JoystickPreferences.Position;
                    fixedCenter = CompactOverlay
                        ? ResponsiveScreenLayout.Current.JoystickCenter(fixedPreference, Screen.height, StickRadius)
                        : MobileJoystickState.ScreenPosition(fixedPreference, Screen.safeArea, StickRadius);
                    fixedCenterValid = true;
                }
                return fixedCenter;
            }
        }

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
        }

        private void Update()
        {
            var size = new Vector2(Screen.width, Screen.height);
            if (screenSize != size || lastSafeArea != Screen.safeArea)
            {
                screenSize = size; lastSafeArea = Screen.safeArea; fixedCenterValid = false;
                ReleasePointer();
                waitForPointerRelease = Input.touchCount > 0 || Input.GetMouseButton(0);
            }
            if (waitForPointerRelease)
            {
                waitForPointerRelease = Input.touchCount > 0 || Input.GetMouseButton(0);
                movement.SetMoveInput(Vector2.zero);
                return;
            }
            if (IsUIBlockingInput?.Invoke() == true)
            {
                ReleasePointer();
                movement.SetMoveInput(Vector2.zero);
                return;
            }
            ReadPointer();
            var keyboard = new Vector2(
                (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f)
                - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f),
                (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f)
                - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f));
            var direction = keyboard.sqrMagnitude > 0f ? keyboard : stick.Direction;
            movement.SetMoveInput(ResolveMoveInput?.Invoke(direction) ?? direction);
        }

        private void ReadPointer()
        {
            if (Input.touchCount > 0)
            {
                mouseDragging = false;
                for (var i = 0; i < Input.touchCount; i++)
                {
                    var touch = Input.GetTouch(i);
                    if (fingerId < 0 && touch.phase == TouchPhase.Began && IsInControlArea(touch.position))
                    {
                        fingerId = touch.fingerId;
                        stick.Begin(JoystickPreferences.Fixed ? FixedCenter : touch.position);
                    }

                    if (touch.fingerId != fingerId) continue;
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                        ReleasePointer();
                    else
                        stick.Move(touch.position, StickRadius);
                    return;
                }

                ReleasePointer();
                return;
            }

            if (fingerId >= 0) ReleasePointer();
            var mouse = (Vector2)Input.mousePosition;
            if (Input.GetMouseButtonDown(0) && IsInControlArea(mouse))
            {
                mouseDragging = true;
                stick.Begin(JoystickPreferences.Fixed ? FixedCenter : mouse);
            }

            if (mouseDragging && Input.GetMouseButton(0))
                stick.Move(mouse, StickRadius);
            else
                ReleasePointer();
        }

        private bool IsInControlArea(Vector2 point)
        {
            var safe = Screen.safeArea;
            return safe.Contains(point) && (IsPointerInGameplayArea?.Invoke(point) ?? true)
                && (!JoystickPreferences.Fixed || (point - FixedCenter).sqrMagnitude <= StickRadius * StickRadius);
        }

        private void ReleasePointer()
        {
            fingerId = -1;
            mouseDragging = false;
            stick.Release();
        }

        private void OnDisable()
        {
            ReleasePointer();
            if (movement != null) movement.SetMoveInput(Vector2.zero);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) OnDisable();
        }

        private void OnGUI()
        {
            if (IsUIBlockingInput?.Invoke() == true) return;
            if (CompactOverlay && !JoystickPreferences.Fixed && fingerId < 0 && !mouseDragging) return;
            EnsureDrawingResources();
            var safe = Screen.safeArea;
            var top = Screen.height - safe.yMax;
            labelStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(safe.width * 0.044f));
            if (showMovementTitle && !CompactOverlay)
                GUI.Label(new Rect(safe.xMin, top + 12f, safe.width, 32f), "이동 연습", labelStyle);
            labelStyle.fontSize = Mathf.Max(12, Mathf.RoundToInt(safe.width * 0.035f));
            if (!CompactOverlay)
                GUI.Label(new Rect(safe.xMin, Screen.height - safe.yMin - 42f, safe.width, 30f),
                    "WASD · 방향키 / 화면을 드래그", labelStyle);

            var center = JoystickPreferences.Fixed ? FixedCenter : fingerId >= 0 || mouseDragging
                ? stick.Origin
                : new Vector2(safe.center.x, safe.yMin + safe.height * 0.14f);
            center.y = Screen.height - center.y;
            var radius = StickRadius;
            var previousColor = GUI.color;
            GUI.color = new Color(0.8f, 0.91f, 0.86f, 0.18f);
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), disc);
            var knob = center + new Vector2(stick.Deflection.x, -stick.Deflection.y) * radius * 0.65f;
            var knobRadius = radius * 0.32f;
            GUI.color = new Color(0.96f, 0.81f, 0.42f, 0.85f);
            GUI.DrawTexture(new Rect(knob.x - knobRadius, knob.y - knobRadius, knobRadius * 2f, knobRadius * 2f), disc);
            GUI.color = previousColor;
        }

        private void EnsureDrawingResources()
        {
            if (disc == null)
            {
                disc = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                disc.name = "Movement Joystick";
                disc.hideFlags = HideFlags.HideAndDontSave;
                var pixels = new Color[64 * 64];
                for (var y = 0; y < 64; y++)
                for (var x = 0; x < 64; x++)
                {
                    var distance = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f));
                    pixels[y * 64 + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(31.5f - distance));
                }
                disc.SetPixels(pixels);
                disc.Apply(false, true);
            }

            if (labelStyle != null) return;
            labelFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo", "sans-serif" }, 20);
            labelStyle = new GUIStyle(GUI.skin.label)
            {
                font = labelFont,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.94f, 0.96f, 0.89f) }
            };
        }

        private void OnDestroy()
        {
            if (disc != null) Destroy(disc);
            if (labelFont != null) Destroy(labelFont);
        }
    }
}
