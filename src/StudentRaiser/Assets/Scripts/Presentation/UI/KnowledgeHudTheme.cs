using UnityEngine;

namespace StudentRaiser
{
    // White/black surfaces. The emphasis comes from opacity and typography, not hue.
    internal sealed class KnowledgeHudTheme
    {
        public static readonly Color Ink = Black(.94f);
        public static readonly Color Panel = White(.96f);
        public static readonly Color Card = White(.94f);
        public static readonly Color Line = Black(.14f);
        public static readonly Color Paper = Color.white;
        public static readonly Color Muted = Black(.54f);
        // Retain the public color roles for all existing menus.
        public static readonly Color Gold = Black(.90f);
        public static readonly Color Teal = Black(.86f);
        public static readonly Color Red = Black(.92f);
        public static Color Black(float opacity) => new Color(0f,0f,0f,opacity);
        public static Color White(float opacity) => new Color(1f,1f,1f,opacity);

        private static Color Monochrome(Color color)
        {
            if(Mathf.Abs(color.r-color.g)<.001f && Mathf.Abs(color.g-color.b)<.001f)return color;
            var light=color.grayscale;
            return light>.5f ? White(color.a*(.7f+light*.3f)) : Black(color.a*(.7f+(1f-light)*.3f));
        }
        private readonly Font font;
        private readonly bool ownsFont;
        private readonly GUIStyle label;
        private readonly Texture2D atlas;
        private readonly Texture2D student;
        private readonly Texture2D studentPortrait;
        private readonly Texture2D pencilArt;
        private readonly Texture2D backpackArt;
        private readonly Texture2D sharpArt;
        private readonly Texture2D highlighterArt;
        private readonly Texture2D eraserArt;
        // Both student illustrations have transparent side margins outside this region.
        private static readonly Rect StudentPortraitUv = new Rect(.055f, 0f, .86f, 1f);
        private static readonly Rect[] ItemUvs =
        {
            new Rect(0f, .5f, 1f / 3f, .5f), new Rect(1f / 3f, .5f, 1f / 3f, .5f),
            new Rect(2f / 3f, .5f, 1f / 3f, .5f), new Rect(0f, 0f, 1f / 3f, .5f),
            new Rect(1f / 3f, 0f, 1f / 3f, .5f), new Rect(2f / 3f, 0f, 1f / 3f, .5f)
        };

        public KnowledgeHudTheme(Texture2D studentArtwork = null)
        {
            font = Resources.Load<Font>("KnowledgeUI/Jua-Regular");
            ownsFont = font == null;
            if (ownsFont) font = Font.CreateDynamicFontFromOSFont(new[]
                { "Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo", "sans-serif" }, 20);
            atlas = Resources.Load<Texture2D>("KnowledgeUI/StudyAtlas");
            student = studentArtwork != null ? studentArtwork : Resources.Load<Texture2D>("KnowledgeUI/StudentHero");
            studentPortrait = Resources.Load<Texture2D>("KnowledgeUI/StudentPortraitV3");
            pencilArt = Resources.Load<Texture2D>("KnowledgeUI/PencilV2");
            backpackArt = Resources.Load<Texture2D>("KnowledgeUI/BackpackV2");
            sharpArt = Resources.Load<Texture2D>("KnowledgeUI/SharpV2");
            highlighterArt = Resources.Load<Texture2D>("KnowledgeUI/HighlighterV2");
            eraserArt = Resources.Load<Texture2D>("KnowledgeUI/EraserV1");
            label = new GUIStyle(GUI.skin.label)
            {
                font = font, wordWrap = true, padding = new RectOffset(),
                clipping = TextClipping.Clip, richText = false
            };
        }

        public void Dispose()
        {
            if (ownsFont && font != null) Object.Destroy(font);
        }

        public static void Fill(Rect rect, Color color)
        {
            if (rect.width <= 0 || rect.height <= 0) return;
            rect = PixelAligned(rect);
            if (rect.width <= 0 || rect.height <= 0) return;
            var previous = GUI.color;
            GUI.color = Monochrome(color);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        public static void Frame(Rect rect, Color color, Color border, float thickness = 1f)
        {
            rect = PixelAligned(rect);
            var scale = Mathf.Abs(GUI.matrix.m00);
            if (scale > .001f) thickness = Mathf.Max(1f, Mathf.Round(thickness * scale)) / scale;
            var radius=Mathf.Min(10f,Mathf.Min(rect.width,rect.height)*.23f);
            Rounded(new Rect(rect.x,rect.y+2,rect.width,rect.height),Black(.045f),radius);
            Rounded(rect,border,radius);
            var face=new Rect(rect.x+thickness,rect.y+thickness,rect.width-thickness*2,rect.height-thickness*2);
            var surface=Monochrome(color);
            // A pale black wash needs a white base rather than accumulating over the outline.
            if(surface.r<.001f&&surface.a<.25f)Rounded(face,Color.white,Mathf.Max(0f,radius-thickness));
            Rounded(face,surface,Mathf.Max(0f,radius-thickness));
        }

        public static void Rounded(Rect rect,Color color,float radius=10f)
        {
            if(rect.width<=0f||rect.height<=0f)return;
            rect=PixelAligned(rect);
            if(rect.width<=0f||rect.height<=0f)return;
            var previous=GUI.color;GUI.color=Color.white;
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0f,Monochrome(color),0f,radius);
            GUI.color=previous;
        }

        private static Rect PixelAligned(Rect rect)
        {
            var matrix=GUI.matrix;
            if(Mathf.Abs(matrix.m01)>.001f||Mathf.Abs(matrix.m10)>.001f
                ||Mathf.Abs(matrix.m00)<.001f||Mathf.Abs(matrix.m11)<.001f)return rect;
            var left=(Mathf.Round(rect.xMin*matrix.m00+matrix.m03)-matrix.m03)/matrix.m00;
            var right=(Mathf.Round(rect.xMax*matrix.m00+matrix.m03)-matrix.m03)/matrix.m00;
            var top=(Mathf.Round(rect.yMin*matrix.m11+matrix.m13)-matrix.m13)/matrix.m11;
            var bottom=(Mathf.Round(rect.yMax*matrix.m11+matrix.m13)-matrix.m13)/matrix.m11;
            return Rect.MinMaxRect(left,top,right,bottom);
        }

        public void PaperPanel(Rect rect)
        {
            rect=PixelAligned(rect);
            var scale=Mathf.Abs(GUI.matrix.m00);
            var edge=scale>.001f?Mathf.Max(1f,Mathf.Round(scale))/scale:1f;
            Rounded(new Rect(rect.x-3,rect.y+5,rect.width+6,rect.height),Black(.12f),20f);
            Rounded(rect,Line,18f);
            Rounded(new Rect(rect.x+edge,rect.y+edge,rect.width-edge*2,rect.height-edge*2),Panel,17f);
        }

        public void Text(Rect rect, string text, int size = 15, Color? color = null,
            TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false)
        {
            label.fontSize = size;
            label.fontStyle = ownsFont && bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = alignment;
            label.normal.textColor = Monochrome(color ?? Ink);
            GUI.Label(rect, text, label);
        }

        public bool Button(Rect rect, string text, bool primary = false, bool selected = false,
            bool enabled = true, int size = 15)
        {
            rect=PixelAligned(rect);
            var active = enabled && GUI.enabled;
            var hover = active && rect.Contains(Event.current.mousePosition);
            var pressed = hover && Input.GetMouseButton(0);
            var strong=active&&(primary||selected);
            var body=strong?Black(hover ? .80f : .94f):active?White(hover?1f:.88f):Black(.055f);
            var edge=strong?Black(.94f):active?Black(.17f):Black(.08f);
            var face=new Rect(rect.x,rect.y+(pressed?1:0),rect.width,rect.height-(pressed?1:0));
            Frame(face,body,edge);
            var wasEnabled = GUI.enabled;
            GUI.enabled = active;
            var clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            GUI.enabled = wasEnabled;
            Text(new Rect(face.x + 4, face.y, face.width - 8, face.height), text, size,
                !active ? Black(.32f) : strong ? Paper : Ink, TextAnchor.MiddleCenter, true);
            return clicked;
        }

        public void FittedText(Rect rect,string text,int maximumSize,int minimumSize,Color color,
            TextAnchor alignment=TextAnchor.MiddleRight,bool bold=true)
        {
            var wrap=label.wordWrap;
            label.wordWrap=false;
            label.fontStyle=ownsFont&&bold?FontStyle.Bold:FontStyle.Normal;
            var content=new GUIContent(text);
            var size=maximumSize;
            for(;size>minimumSize;size--)
            {label.fontSize=size;if(label.CalcSize(content).x<=rect.width)break;}
            Text(rect,text,size,color,alignment,bold);
            label.wordWrap=wrap;
        }

        public void Badge(Rect rect, string text, Color color)
        {
            Rounded(rect,color,5f);
            Text(rect, text, 11, Paper, TextAnchor.MiddleCenter);
        }

        public int VolumeSlider(Rect rect, int percent)
        {
            var id = GUIUtility.GetControlID(FocusType.Keyboard, rect);
            var current = Event.current;
            var left = rect.x + 10f;
            var width = rect.width - 20f;
            percent = Mathf.Clamp(percent, 0, 100);
            switch (current.GetTypeForControl(id))
            {
                case EventType.MouseDown when GUI.enabled && current.button == 0 && rect.Contains(current.mousePosition):
                    GUIUtility.hotControl = GUIUtility.keyboardControl = id;
                    percent = Mathf.RoundToInt(Mathf.Clamp01((current.mousePosition.x - left) / width) * 100f);
                    current.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    percent = Mathf.RoundToInt(Mathf.Clamp01((current.mousePosition.x - left) / width) * 100f);
                    current.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id && current.button == 0:
                    GUIUtility.hotControl = 0;
                    current.Use();
                    break;
                case EventType.KeyDown when GUI.enabled && GUIUtility.keyboardControl == id:
                    if (current.keyCode == KeyCode.LeftArrow || current.keyCode == KeyCode.DownArrow) percent--;
                    else if (current.keyCode == KeyCode.RightArrow || current.keyCode == KeyCode.UpArrow) percent++;
                    else if (current.keyCode == KeyCode.Home) percent = 0;
                    else if (current.keyCode == KeyCode.End) percent = 100;
                    else break;
                    current.Use();
                    break;
            }
            percent = Mathf.Clamp(percent, 0, 100);
            var x = left + width * percent / 100f;
            var y = rect.center.y;
            Rounded(new Rect(left, y - 3f, width, 6f), Black(.14f), 3f);
            Rounded(new Rect(left, y - 3f, x - left, 6f), Black(.86f), 3f);
            Rounded(new Rect(x - 10f, y - 10f, 20f, 20f), Color.white, 10f);
            Rounded(new Rect(x - 8f, y - 8f, 16f, 16f), Black(.92f), 8f);
            return percent;
        }

        public bool CloseButton(Rect rect)
        {
            Rounded(rect,Black(.075f),9f);
            KnowledgeHudIcons.Draw(new Rect(rect.x+5,rect.y+5,rect.width-10,rect.height-10),
                KnowledgeHudIcons.Close,Black(.92f));
            return GUI.Button(new Rect(rect.x-4,rect.y-4,rect.width+8,rect.height+8),
                new GUIContent(string.Empty,"닫기"),GUIStyle.none);
        }

        public void Bar(Rect rect, float value, Color color, string text = null)
        {
            Rounded(rect,Black(.35f),rect.height*.5f);
            var fill = new Rect(rect.x + 2, rect.y + 2, (rect.width - 4) * Mathf.Clamp01(value), rect.height - 4);
            Rounded(fill,Black(.90f),rect.height*.5f);
            if (text != null) Text(rect, text, 12, Paper, TextAnchor.MiddleCenter, true);
        }

        public void Item(Rect rect, int index)
        {
            if (index == 0) { Portrait(rect); return; }
            var artwork = index == 1 ? pencilArt : index == 2 ? backpackArt
                : index == 3 ? sharpArt : index == 4 ? highlighterArt : index == 6 ? eraserArt : null;
            if (artwork != null) { GUI.DrawTexture(rect, artwork, ScaleMode.ScaleToFit, true); return; }
            if (atlas == null || index < 0 || index >= ItemUvs.Length) return;
            DrawTextureRegion(rect, atlas, ItemUvs[index]);
        }

        public void Portrait(Rect rect)
        {
            if (studentPortrait != null)
            {
                GUI.DrawTexture(rect, studentPortrait, ScaleMode.ScaleToFit, true);
                return;
            }
            if (student != null)
            {
                if (student.name is "StudentHero" or "StudentHeroV2") DrawTextureRegion(rect, student, StudentPortraitUv);
                else GUI.DrawTexture(rect, student, ScaleMode.ScaleToFit, true);
                return;
            }
            if (atlas != null) DrawTextureRegion(rect, atlas, ItemUvs[0]);
        }

        public void Sprite(Rect rect, Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return;
            var source = sprite.rect;
            var texture = sprite.texture;
            var uv = new Rect(source.x / texture.width, source.y / texture.height,
                source.width / texture.width, source.height / texture.height);
            DrawTextureRegion(rect, texture, uv);
        }

        internal static void DrawTextureRegion(Rect rect, Texture2D texture, Rect uv)
        {
            var size = new Vector2(texture.width * uv.width, texture.height * uv.height);
            size *= Mathf.Min(rect.width / size.x, rect.height / size.y);
            GUI.DrawTextureWithTexCoords(new Rect(rect.center - size * .5f, size), texture, uv, true);
        }

        public void Icon(Rect rect, int kind, Color accent)
        {
            if (kind == 0) Item(rect, 1);
            else if (kind == 1) Item(rect, 2);
            else if (kind == 2) Portrait(rect);
            else if (kind == 3) Item(rect, 5);
            else if (kind == 4)
            {
                // Keep the badge in the scaled UI coordinate space at every aspect ratio.
                Frame(new Rect(rect.x + 2, rect.y + 3, rect.width - 4, rect.height - 6), accent, Ink, 2);
                Text(rect, "A", Mathf.RoundToInt(rect.height * .68f), Ink, TextAnchor.MiddleCenter, true);
            }
            else Item(rect, 5);
        }
    }
}
