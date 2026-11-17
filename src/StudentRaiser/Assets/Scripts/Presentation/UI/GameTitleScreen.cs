using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    /// <summary>The approved animated title art, shown once per app/editor Play session.</summary>
    [DefaultExecutionOrder(31990)]
    public sealed class GameTitleScreen : MonoBehaviour
    {
        private static GameTitleScreen instance;
        private static bool enteredGame;
        public static bool WaitingForStart => instance != null && !instance.begun;
        private readonly List<Behaviour> suspended = new();
        private TitleScreenArtwork artwork;
        private AudioSource music;
        private float previousScale, shownAt;
        private float musicReleasedAt = -1f, handoffGain = 1f;
        private bool previousPause, restored, begun, pressed;
        private float motionTime, pressScale = 1f, pressVelocity;

        internal static float StoryMusicGain => instance != null && instance.begun && instance.music != null
            && instance.music.clip != null ? Mathf.Sin(instance.MusicTransition * Mathf.PI * .5f) : 1f;
        private float MusicTransition => musicReleasedAt < 0 ? 0f : Mathf.Clamp01((Time.unscaledTime - musicReleasedAt) / .35f);

        internal static void ReleaseMusic()
        {
            if (instance != null && instance.begun && instance.musicReleasedAt < 0)
                instance.musicReleasedAt = Time.unscaledTime;
        }

        // Pixel bounds in the transparent 941 x 1671 UI sheet, with padding for shadows.
        private static readonly Rect ButtonPixels = new(218, 1300, 502, 182);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; enteredGame = false; }

        internal static void PrepareAfterRestore() => enteredGame = false;

        public static void Show()
        {
            if (enteredGame || instance != null || NotebookOpening.IsPlaying) return;
            new GameObject("Game title screen").AddComponent<GameTitleScreen>();
        }

        public static void BeginGame()
        {
            if (WaitingForStart) instance.Begin();
        }

        private void Awake()
        {
            instance = this;
            shownAt = Time.unscaledTime;
            previousScale = Time.timeScale;
            previousPause = AudioListener.pause;
            artwork = new TitleScreenArtwork(transform);
            Time.timeScale = 0f;
            AudioListener.pause = true;
            GameMusic.BeginOpening();
            SuspendControls();
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 0f;
            music.ignoreListenerPause = true;
            music.volume = 0f;
            music.clip = Resources.Load<AudioClip>("TitleScreen/SchoolLife");
            if (music.clip != null) music.Play();
        }

        private void Start() => SuspendControls();

        private void SuspendControls()
        {
            Suspend<SurvivalRunProgressionHud>();
            Suspend<SurvivalWaveHud>();
            Suspend<CombatPrototypeHud>();
            Suspend<MichelangeloEncounterHud>();
            Suspend<KnowledgeTestHud>();
            Suspend<PlayerMovementInput>();
            Suspend<SchoolStageMapHud>();
        }

        private void Suspend<T>() where T : Behaviour
        {
            foreach (var component in FindObjectsByType<T>(FindObjectsSortMode.None))
                if (component.enabled) { suspended.Add(component); component.enabled = false; }
        }

        private void LateUpdate()
        {
            // Title and story use the same saved music setting and the same unity gain.
            var fade = begun ? handoffGain * Mathf.Cos(MusicTransition * Mathf.PI * .5f)
                : Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - shownAt) / .4f);
            if (music != null) music.volume = GameMusicPreferences.Enabled ? GameMusicPreferences.VolumePercent / 100f * fade : 0f;
            if (begun)
            {
                if (!NotebookOpening.IsPlaying) ReleaseMusic();
                if (MusicTransition >= 1f) { music.Stop(); Destroy(gameObject); }
                return;
            }
            Time.timeScale = 0f;
            AudioListener.pause = true;
            // Advance once per rendered frame, independently of the paused simulation.
            // A focus/import hitch must not teleport the floating artwork on return.
            var step = Mathf.Min(Time.unscaledDeltaTime, .05f);
            motionTime += step;
            pressScale = Mathf.SmoothDamp(pressScale, pressed ? .985f : 1f,
                ref pressVelocity, .10f, Mathf.Infinity, step);
            artwork.Update(ArtworkRect, StartButtonRect, motionTime, pressScale);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space)) Begin();
        }

        private void Begin()
        {
            if (begun || AccountSavePanel.BlocksGameStart) return;
            begun = true;
            enteredGame = true;
            artwork.Hide();
            handoffGain = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - shownAt) / .4f);
            // Transfer the original pause/input state to the intro in the same call, with no
            // simulation frame or BGM restart between the two overlays.
            Restore();
            NotebookOpening.Play(true);
            // Keep School_Life playing while the video prepares, then crossfade for 0.35 s.
            // The invisible title object only owns its fading AudioSource at this point.
            if (music == null || music.clip == null) Destroy(gameObject);
        }

        public static Rect FitArtwork(Rect area)
        {
            const float aspect = 941f / 1672f;
            var width = Mathf.Min(area.width, area.height * aspect);
            var height = width / aspect;
            return new Rect(area.center.x - width / 2f, area.center.y - height / 2f, width, height);
        }

        public Rect ArtworkRect
        {
            get
            {
                var safe = Screen.safeArea;
                if (ResponsiveScreenLayout.Current.Wide)
                    return FitArtwork(new Rect(safe.x, Screen.height - safe.yMax, safe.width * .5f, safe.height));
                return FitArtwork(new Rect(safe.x, Screen.height - safe.yMax, safe.width, safe.height));
            }
        }

        public Rect StartButtonRect
        {
            get
            {
                var layout = ResponsiveScreenLayout.Current;
                return layout.Wide ? layout.ToScreenRect(layout.WideTitleButton(motionTime))
                    : ButtonRectAt(ArtworkRect, motionTime);
            }
        }

        public static Rect ButtonRectAt(Rect art, float seconds)
        {
            var bob = ButtonOffsetAt(seconds, art.height);
            var width = art.width * ButtonPixels.width / 941f;
            return new Rect(art.center.x - width / 2f,
                art.y + art.height * ButtonPixels.y / 1671f + bob,
                width, art.height * ButtonPixels.height / 1671f);
        }

        // +/- 2 px at 800 px high, with a gentle 4.8-second cycle and a soft entrance.
        internal static float ButtonOffsetAt(float seconds, float height)
            => Mathf.Sin(seconds * Mathf.PI * 2f / 4.8f) * height * .0025f
                * Mathf.SmoothStep(0f, 1f, seconds / 1.2f);

        public static Rect BackgroundRectAt(Rect art, float seconds) => art;

        private void OnGUI()
        {
            if (begun) return;
            var oldDepth = GUI.depth;
            var oldColor = GUI.color;
            GUI.depth = -30000;
            GUI.color = Color.white;
            var button = StartButtonRect;
            if (Event.current.type == EventType.MouseDown && button.Contains(Event.current.mousePosition)) pressed = true;
            if (Event.current.type == EventType.MouseUp) pressed = false;
            if (artwork.HasUi)
            {
                if (GUI.Button(button, new GUIContent("", "게임 시작"), GUIStyle.none)) Begin();
            }
            else
            {
                // Keep the game launchable if an art resource ever fails to load.
                GUI.Label(new Rect(ArtworkRect.center.x - 80, ArtworkRect.y + ArtworkRect.height * .25f, 160, 40), "수험생 키우기");
                if (GUI.Button(button, "게임 시작")) Begin();
            }
            if (Event.current.isMouse || Event.current.type == EventType.ScrollWheel) Event.current.Use();
            GUI.color = oldColor;
            GUI.depth = oldDepth;
        }

        private void Restore()
        {
            if (restored) return;
            restored = true;
            Time.timeScale = previousScale;
            AudioListener.pause = previousPause;
            foreach (var component in suspended) if (component != null) component.enabled = true;
        }

        private void OnDestroy()
        {
            if (music != null) music.Stop();
            Restore();
            if (instance == this) instance = null;
            if (!begun && !NotebookOpening.IsPlaying) GameMusic.EndOpening();
        }

        private void OnApplicationPause(bool paused)
        {
            if (music == null) return;
            if (paused) music.Pause();
            else music.UnPause();
        }
    }
}
