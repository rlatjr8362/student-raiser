using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class NotebookOpening
    {
        public bool SoundPanelOpen { get; set; }
        private Texture2D controlBackground, hoverBackground, panelBackground;
        private GUIStyle controlStyle, rowStyle, titleStyle, sliderStyle, thumbStyle;

        public static void SetMusicVolume(int percent)
        {
            percent = Mathf.Clamp(percent, 0, 100);
            GameMusicPreferences.VolumePercent = percent;
            GameMusicPreferences.Enabled = percent > 0;
        }

        public static void SetEffectsVolume(int percent)
        {
            percent = Mathf.Clamp(percent, 0, 100);
            CombatAudioPreferences.VolumePercent = percent;
            CombatAudioPreferences.Enabled = percent > 0;
        }

        private void PrepareControlStyles(float scale)
        {
            if (controlStyle == null)
            {
                var font = Resources.Load<Font>("KnowledgeUI/Jua-Regular");
                controlBackground = RoundedControl(new Color(.09f, .07f, .14f, .76f));
                hoverBackground = RoundedControl(new Color(.24f, .19f, .30f, .92f));
                panelBackground = RoundedControl(new Color(.075f, .06f, .11f, .96f));
                controlStyle = new GUIStyle(GUI.skin.button)
                {
                    font = font, alignment = TextAnchor.MiddleCenter,
                    border = new RectOffset(14, 14, 14, 14), padding = new RectOffset(0, 0, 0, 0),
                    normal = { background = controlBackground, textColor = new Color(1f, .95f, .85f) },
                    hover = { background = hoverBackground, textColor = Color.white },
                    active = { background = hoverBackground, textColor = Color.white },
                    focused = { background = hoverBackground, textColor = Color.white }
                };
                rowStyle = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleLeft,
                    normal = { textColor = new Color(.94f, .90f, .85f) } };
                titleStyle = new GUIStyle(rowStyle);
                sliderStyle = new GUIStyle(GUI.skin.horizontalSlider);
                thumbStyle = new GUIStyle(GUI.skin.horizontalSliderThumb);
            }
            controlStyle.fontSize = Mathf.RoundToInt(17 * scale);
            rowStyle.fontSize = Mathf.RoundToInt(15 * scale);
            titleStyle.fontSize = Mathf.RoundToInt(18 * scale);
            sliderStyle.fixedHeight = 8 * scale;
            sliderStyle.margin = new RectOffset(0, 0, 0, 0);
            thumbStyle.fixedWidth = 18 * scale;
            thumbStyle.fixedHeight = 24 * scale;
        }

        // Coordinates are screen pixels within the device safe area, including landscape/notches.
        public void GetControlRects(out Rect sound, out Rect skip, out Rect panel, out float scale)
        {
            var safe = Screen.safeArea;
            scale = Mathf.Clamp(ResponsiveScreenLayout.Current.Scale, .01f, 2.4f);
            var right = safe.xMax - 12 * scale;
            var top = Screen.height - safe.yMax + 12 * scale;
            skip = new Rect(right - 82 * scale, top, 82 * scale, 44 * scale);
            sound = new Rect(skip.x - 52 * scale, top, 44 * scale, 44 * scale);
            panel = new Rect(right - 278 * scale, top + 52 * scale, 278 * scale, 158 * scale);
        }

        private void DrawOpeningControls()
        {
            GetControlRects(out var sound, out var skip, out var panel, out var scale);
            PrepareControlStyles(scale);
            if (SoundPanelOpen && Event.current.type == EventType.MouseDown
                && !panel.Contains(Event.current.mousePosition) && !sound.Contains(Event.current.mousePosition)
                && !skip.Contains(Event.current.mousePosition)) SoundPanelOpen = false;
            if (GUI.Button(sound, new GUIContent("", "사운드 조정"), controlStyle)) SoundPanelOpen = !SoundPanelOpen;
            DrawSpeaker(sound, scale);
            if (GUI.Button(skip, "스킵  ›", controlStyle)) End(true);
            if (!SoundPanelOpen) return;

            GUI.DrawTexture(panel, panelBackground, ScaleMode.StretchToFill);
            GUI.Label(new Rect(panel.x + 16 * scale, panel.y + 10 * scale, 180 * scale, 26 * scale), "사운드", titleStyle);
            if (GUI.Button(new Rect(panel.xMax - 40 * scale, panel.y + 6 * scale, 32 * scale, 32 * scale), "×", controlStyle))
                SoundPanelOpen = false;
            var music = GameMusicPreferences.Enabled ? GameMusicPreferences.VolumePercent : 0;
            var effectsLevel = CombatAudioPreferences.Enabled ? CombatAudioPreferences.VolumePercent : 0;
            var nextMusic = VolumeRow(panel, 56, "음악", music, scale);
            var nextEffects = VolumeRow(panel, 108, "효과음", effectsLevel, scale);
            if (nextMusic != music) SetMusicVolume(nextMusic);
            if (nextEffects != effectsLevel) SetEffectsVolume(nextEffects);
        }

        private int VolumeRow(Rect panel, float y, string text, int value, float scale)
        {
            var top = panel.y + y * scale;
            GUI.Label(new Rect(panel.x + 16 * scale, top - 5 * scale, 52 * scale, 28 * scale), text, rowStyle);
            var next = GUI.HorizontalSlider(new Rect(panel.x + 72 * scale, top, 143 * scale, 28 * scale),
                value, 0, 100, sliderStyle, thumbStyle);
            GUI.Label(new Rect(panel.x + 227 * scale, top - 5 * scale, 45 * scale, 28 * scale),
                Mathf.RoundToInt(next) + "%", rowStyle);
            return Mathf.RoundToInt(next);
        }

        private static void Line(Vector2 from, Vector2 to, float width, Color color)
        {
            var matrix = GUI.matrix;
            var tint = GUI.color;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg, from);
            GUI.DrawTexture(new Rect(from.x, from.y - width / 2f, Vector2.Distance(from, to), width), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = tint;
        }

        private static void DrawSpeaker(Rect rect, float scale)
        {
            if (Event.current.type != EventType.Repaint) return;
            var origin = new Vector2(rect.center.x - 12 * scale, rect.center.y - 10 * scale);
            var tint = GUI.color;
            var color = new Color(1f, .95f, .85f, tint.a);
            GUI.color = color;
            GUI.DrawTexture(new Rect(origin.x, origin.y + 7 * scale, 5 * scale, 7 * scale), Texture2D.whiteTexture);
            for (var i = 0; i < 7; i++)
                GUI.DrawTexture(new Rect(origin.x + (4 + i) * scale, origin.y + (7 - i) * scale,
                    scale + .5f, (7 + 2 * i) * scale), Texture2D.whiteTexture);
            var audible = (GameMusicPreferences.Enabled && GameMusicPreferences.VolumePercent > 0)
                || (CombatAudioPreferences.Enabled && CombatAudioPreferences.VolumePercent > 0);
            if (audible)
            {
                for (var radius = 8; radius <= 14; radius += 6)
                    for (var i = 0; i < 10; i++)
                    {
                        var a = Mathf.Lerp(-.7f, .7f, i / 10f);
                        var b = Mathf.Lerp(-.7f, .7f, (i + 1) / 10f);
                        var center = origin + new Vector2(8, 10.5f) * scale;
                        Line(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * scale,
                            center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius * scale, 1.5f * scale, color);
                    }
            }
            else Line(origin + new Vector2(15, 5) * scale, origin + new Vector2(24, 17) * scale, 2 * scale, color);
            GUI.color = tint;
        }

        private static Texture2D RoundedControl(Color color)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Intro control", filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++) for (var x = 0; x < size; x++)
            {
                var dx = Mathf.Max(14 - x, x - 49, 0);
                var dy = Mathf.Max(14 - y, y - 49, 0);
                var alpha = Mathf.Clamp01(14 - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color(color.r, color.g, color.b, color.a * alpha);
            }
            texture.SetPixels(pixels);texture.Apply(false, true);return texture;
        }

        private void DisposeOpeningControls()
        {
            if (controlBackground != null) Destroy(controlBackground);
            if (hoverBackground != null) Destroy(hoverBackground);
            if (panelBackground != null) Destroy(panelBackground);
        }
    }
}
