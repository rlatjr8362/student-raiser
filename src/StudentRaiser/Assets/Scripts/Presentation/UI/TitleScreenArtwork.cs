using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StudentRaiser
{
    // Floating-point UI geometry avoids the whole-pixel stepping of slowly moving IMGUI textures.
    // Only the subject transforms animate: the room, student, logo and viewport stay fixed.
    internal sealed class TitleScreenArtwork
    {
        private const string Folder = "TitleScreen/LayersV2/";
        private const float Width = 941f, Height = 1672f;
        private readonly Canvas canvas;
        private readonly RectTransform artRoot;
        private readonly RawImage backdrop, wideBackdrop, logo, button;
        private readonly List<Subject> subjects = new();
        private Rect lastArt;
        private Vector2 lastScreen;
        private bool laidOut;
        internal bool HasUi => logo.texture != null;
        internal bool HasLayers { get; }
        internal int AnimatedSubjectCount => subjects.Count;

        private sealed class Subject
        {
            internal RectTransform Transform;
            internal Vector2 Rest;
            internal float Period, Phase, Horizontal, Vertical, Tilt;
        }

        internal TitleScreenArtwork(Transform owner)
        {
            var root = new GameObject("Title artwork canvas", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(owner, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            canvas.pixelPerfect = false;
            var rootRect = root.GetComponent<RectTransform>();
            backdrop = Image("Fixed letterbox", rootRect, Texture2D.whiteTexture);
            backdrop.color = new Color(.055f, .035f, .065f);
            var original = Resources.Load<Texture2D>("TitleScreen/KeyArtV1");
            var plate = Resources.Load<Texture2D>(Folder + "BackgroundPlateV2");
            var student = Resources.Load<Texture2D>(Folder + "StudentForegroundV3");
            var classical = Resources.Load<Texture2D>(Folder + "ClassicalBossV2");
            var fedora = Resources.Load<Texture2D>(Folder + "FedoraBossV2");
            var marble = Resources.Load<Texture2D>(Folder + "MarbleBossV2");
            var scientist = Resources.Load<Texture2D>(Folder + "ScientistBossV2");
            var minis = Resources.Load<Texture2D>(Folder + "MinibossesV2");
            var book = Resources.Load<Texture2D>(Folder + "MagicBookV2");
            HasLayers = plate && student && classical && fedora && marble && scientist && minis && book;
            wideBackdrop = Image("Fixed wide background", rootRect, HasLayers ? plate : original);
            wideBackdrop.color = new Color(.35f, .35f, .35f, 1f);
            artRoot = new GameObject("Fixed art viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            artRoot.SetParent(rootRect, false);
            artRoot.anchorMin = artRoot.anchorMax = artRoot.pivot = new Vector2(0, 1);
            artRoot.sizeDelta = new Vector2(Width, Height);
            Place(Image("Fixed room", artRoot, HasLayers ? plate : original).rectTransform, new Rect(0, 0, Width, Height));
            if (HasLayers)
            {
                // Keep the accepted timing; make each silhouette's movement readable at phone size.
                Add("Left paper bat", minis, new Rect(80, 155, 364, 199), new Rect(329, 183, 106, 58), 4.1f, .2f, 3f, 10f, 1.8f);
                Add("Right paper bat", minis, new Rect(593, 151, 346, 188), new Rect(619, 133, 108, 59), 4.8f, 2.0f, 2.6f, 11f, -1.5f);
                Add("Eraser miniboss", minis, new Rect(1116, 119, 337, 278), new Rect(378, 300, 85, 74), 5.2f, 1.3f, 1.4f, 6.5f, .9f);
                Add("Ghost miniboss", minis, new Rect(102, 593, 319, 335), new Rect(482, 237, 91, 96), 5.6f, 2.7f, 4f, 11.5f, 1.3f);
                Add("Book miniboss", minis, new Rect(567, 647, 399, 263), new Rect(457, 321, 118, 78), 4.7f, 3.8f, 1.6f, 6.5f, -.9f);
                Add("Paper miniboss", minis, new Rect(1101, 606, 343, 297), new Rect(570, 282, 99, 96), 5.0f, 5.0f, 1.4f, 7f, .85f);
                Add("Classical boss", classical, new Rect(197, 222, 314, 464), new Rect(197, 222, 314, 464), 6.8f, .5f, 1.2f, 6f, .42f);
                Add("Fedora boss", fedora, new Rect(561, 251, 290, 315), new Rect(561, 251, 290, 315), 7.4f, 2.0f, 1.4f, 5.8f, -.55f);
                Add("Marble boss", marble, new Rect(0, 386, 397, 739), new Rect(0, 386, 397, 739), 7.8f, 3.4f, 0f, 5.2f, .25f);
                Add("Scientist boss", scientist, new Rect(525, 450, 416, 782), new Rect(525, 450, 416, 782), 6.4f, 4.8f, 0f, 6.2f, -.35f);
                var hero = Image("Fixed student", artRoot, student, new Rect(66, 372, 868, 1221));
                Place(hero.rectTransform, new Rect(124, 615, 712, 994));
                Add("Magic book", book, new Rect(79, 73, 1394, 898), new Rect(0, 1412, 314, 202), 5.8f, .8f, 1.8f, 12.5f, 1.6f);
            }
            var ui = Resources.Load<Texture2D>("TitleScreen/TitleUiV1");
            logo = Image("Fixed title logo", rootRect, ui, new Rect(280, 360, 400, 270));
            button = Image("Floating start button", rootRect, ui, new Rect(218, 1300, 502, 182));
        }

        private static RawImage Image(string name, Transform parent, Texture texture, Rect? crop = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var result = go.GetComponent<RawImage>();
            result.texture = texture;
            result.raycastTarget = false;
            var rect = result.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(.5f, .5f);
            if (texture && crop.HasValue)
            {
                var pixels = crop.Value;
                result.uvRect = new Rect(pixels.x / texture.width, 1f - pixels.yMax / texture.height,
                    pixels.width / texture.width, pixels.height / texture.height);
            }
            return result;
        }

        private static void Place(RectTransform target, Rect rect)
        {
            target.sizeDelta = rect.size;
            target.anchoredPosition = new Vector2(rect.center.x, -rect.center.y);
        }

        private void Add(string name, Texture texture, Rect crop, Rect destination,
            float period, float phase, float horizontal, float vertical, float tilt)
        {
            var transform = Image(name, artRoot, texture, crop).rectTransform;
            // Breathing pivots near the base so the upper body leads, without stretching the image.
            transform.pivot = new Vector2(.5f, .15f);
            transform.sizeDelta = destination.size;
            transform.anchoredPosition = new Vector2(destination.center.x, -destination.yMax + destination.height * .15f);
            subjects.Add(new Subject { Transform = transform, Rest = transform.anchoredPosition,
                Period = period, Phase = phase, Horizontal = horizontal, Vertical = vertical, Tilt = tilt });
        }

        internal void Update(Rect art, Rect startButton, float seconds, float pressScale)
        {
            var screen = new Vector2(Screen.width, Screen.height);
            var layout = ResponsiveScreenLayout.Current;
            if (!laidOut || art != lastArt || screen != lastScreen)
            {
                laidOut = true; lastArt = art; lastScreen = screen;
                Place(backdrop.rectTransform, new Rect(Vector2.zero, screen));
                wideBackdrop.gameObject.SetActive(layout.Wide);
                Place(wideBackdrop.rectTransform, new Rect(Vector2.zero, screen));
                if (wideBackdrop.texture)
                {
                    var textureAspect = (float)wideBackdrop.texture.width / wideBackdrop.texture.height;
                    var windowAspect = screen.x / screen.y;
                    var uvHeight = Mathf.Min(1f, textureAspect / windowAspect);
                    var uvWidth = Mathf.Min(1f, windowAspect / textureAspect);
                    wideBackdrop.uvRect = new Rect((1f - uvWidth) * .5f, (1f - uvHeight) * .5f, uvWidth, uvHeight);
                }
                artRoot.anchoredPosition = new Vector2(art.x, -art.y);
                artRoot.localScale = new Vector3(art.width / Width, art.height / Height, 1f);
                var logoWidth = art.width * 400f / Width;
                var logoRect = new Rect(art.center.x - logoWidth * .5f, art.y + art.height * 360f / 1671f,
                    logoWidth, art.height * 270f / 1671f);
                Place(logo.rectTransform, layout.Wide ? layout.ToScreenRect(layout.WideTitleLogo) : logoRect);
            }
            var envelope = Mathf.SmoothStep(0, 1, seconds / 1.2f);
            foreach (var subject in subjects)
            {
                var phase = seconds * (Mathf.PI * 2f / subject.Period) + subject.Phase;
                subject.Transform.anchoredPosition = subject.Rest + envelope * new Vector2(
                    Mathf.Sin(phase * .79f + .4f) * subject.Horizontal, Mathf.Sin(phase) * subject.Vertical);
                subject.Transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(phase + .65f) * subject.Tilt * envelope);
            }
            Place(button.rectTransform, startButton);
            button.rectTransform.localScale = Vector3.one * pressScale;
        }

        internal void Hide() => canvas.gameObject.SetActive(false);
    }
}
