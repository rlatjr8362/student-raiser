using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace StudentRaiser
{
    /// <summary>Story after the title button. Owns only its pause, input suspension and audio sources.</summary>
    [DefaultExecutionOrder(32000)]
    public sealed partial class NotebookOpening : MonoBehaviour
    {
        // The approved introduction is separate from the earlier animation-preview flag.
        public const string SeenKey = "StudentRaiser.NotebookOpening.ApprovedSeenV1";
        public static bool HasBeenSeen => GamePreferences.GetInt(SeenKey) == 1;
        public static void ShowOnNextStart() { GamePreferences.SetInt(SeenKey, 0); GamePreferences.Save(); }
        private static NotebookOpening instance;
        public static bool IsPlaying => instance != null;
        public static bool BlocksGameAudio => (instance != null && !instance.restored) || GameTitleScreen.WaitingForStart;
        public static void Skip() { if (instance != null) instance.End(true); }
        private VideoPlayer video;
        private AudioSource effects, score;
        private RenderTexture target;
        private readonly List<Behaviour> suspended = new();
        private float previousScale, prepareStarted, fadeStarted;
        private bool restored, finishing, started, persistSeen, previousListenerPause;
        private float overlay = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "SurvivalKnowledgeTest" || IsPlaying) return;
            // Automated gameplay diagnostics keep their usual direct combat start.
            if (System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.Contains("-qa") || a.EndsWith("-check"))) return;
            // Every explicit launch shows the approved title, including returning players.
            // The title opens the story; scene reloads during this session do not reopen it.
            GameTitleScreen.Show();
        }

        public static void Play(bool remember = false)
        {
            if (GameTitleScreen.WaitingForStart) { GameTitleScreen.BeginGame(); return; }
            if (IsPlaying) return;
            var opening = new GameObject("Notebook opening · 13 seconds").AddComponent<NotebookOpening>();
            opening.persistSeen = remember;
        }

        private void Awake()
        {
            instance = this;
            previousListenerPause = AudioListener.pause;
            AudioListener.pause = true;
            GameMusic.BeginOpening();
            previousScale = Time.timeScale;
            Time.timeScale = 0f;
            // No progression, inventory, health, stage or combat timer is reset.
            SuspendGameplayControls();
            target = new RenderTexture(1080, 1920, 0, RenderTextureFormat.ARGB32);
            target.Create();
            video = gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.source = VideoSource.Url;
            video.url = Application.streamingAssetsPath + "/Opening/notebook-opening-v1.mp4";
            video.renderMode = VideoRenderMode.RenderTexture;
            video.targetTexture = target;
            video.aspectRatio = VideoAspectRatio.FitInside;
            video.audioOutputMode = VideoAudioOutputMode.None;
            video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            video.waitForFirstFrame = true;
            video.isLooping = false;
            effects = AddTrack("Opening/OpeningSfx");
            score = AddTrack("Opening/OpeningScore");
            video.prepareCompleted += Prepared;
            video.loopPointReached += Finished;
            video.errorReceived += Failed;
            prepareStarted = Time.realtimeSinceStartup;
            video.Prepare();
        }

        private AudioSource AddTrack(string path)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.ignoreListenerPause = true;
            source.volume = 0f;
            source.clip = Resources.Load<AudioClip>(path);
            return source;
        }

        private void Start()
        {
            SuspendGameplayControls();
        }

        private void SuspendGameplayControls()
        {
            // Legacy HUDs become visible when KnowledgeTestHud is disabled, so suspend them too.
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

        private void Prepared(VideoPlayer player)
        {
            if (finishing) return;
            started = true;
            GameTitleScreen.ReleaseMusic();
            player.Play();
            if (effects.clip != null) effects.Play();
            if (score.clip != null) score.Play();
        }

        private void LateUpdate()
        {
            if (!restored) { Time.timeScale = 0; AudioListener.pause = true; }
            if (!started && !finishing && Time.realtimeSinceStartup - prepareStarted > 10f)
            { Debug.LogWarning("오프닝 준비 시간이 초과되어 전투로 이동합니다."); End(false); }
            if (started && !finishing && video.time >= 12.55) End(true);
            if (finishing)
            {
                overlay = 1f - Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - fadeStarted) / .45f);
                GameMusic.CrossfadeFromOpening(1f - overlay);
                if (overlay <= 0f)
                {
                    // Music is already playing; restoring combat must not restart it.
                    effects.Stop();
                    score.Stop();
                    Restore();
                    Destroy(gameObject);
                }
            }
            if (effects != null) effects.volume = CombatAudioPreferences.Enabled ? CombatAudioPreferences.VolumePercent / 100f * overlay : 0;
            var scoreGain = Mathf.Cos((1f - overlay) * Mathf.PI * .5f);
            if (score != null) score.volume = GameMusicPreferences.Enabled ? GameMusicPreferences.VolumePercent / 100f * scoreGain * GameTitleScreen.StoryMusicGain : 0;
            if (!finishing && Input.GetKeyDown(KeyCode.Escape))
            {
                if (SoundPanelOpen) SoundPanelOpen = false;
                else End(true);
            }
        }

        private void Finished(VideoPlayer _) => End(true);
        private void Failed(VideoPlayer _, string message)
        { Debug.LogWarning("오프닝을 재생할 수 없어 전투로 이동합니다: " + message); End(false); }

        private void End(bool seen)
        {
            if (finishing) return;
            finishing = true;
            GameTitleScreen.ReleaseMusic();
            fadeStarted = Time.unscaledTime;
            GameMusic.CrossfadeFromOpening(0f);
            if (seen && persistSeen) { GamePreferences.SetInt(SeenKey, 1); GamePreferences.Save(); }
        }

        private void Restore()
        {
            if (restored) return;
            restored = true;
            AudioListener.pause = previousListenerPause;
            GameMusic.EndOpening();
            Time.timeScale = previousScale;
            foreach (var component in suspended) if (component != null) component.enabled = true;
        }

        private void OnGUI()
        {
            var oldDepth = GUI.depth;
            var oldColor = GUI.color;
            GUI.depth = -30000;
            GUI.color = new Color(0, 0, 0, overlay);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(1, 1, 1, overlay);
            if (started && target != null)
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), target, ScaleMode.ScaleToFit);
            if (!finishing) DrawOpeningControls();
            if (Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseUp || Event.current.type == EventType.ScrollWheel)
                Event.current.Use();
            GUI.color = oldColor;
            GUI.depth = oldDepth;
        }

        private void OnApplicationPause(bool paused)
        {
            if (!started || finishing) return;
            if (paused) { video.Pause(); effects.Pause(); score.Pause(); }
            else { video.Play(); effects.UnPause(); score.UnPause(); }
        }

        private void OnDestroy()
        {
            if (effects != null) effects.Stop();
            if (score != null) score.Stop();
            Restore();
            if (video != null) { video.prepareCompleted -= Prepared; video.loopPointReached -= Finished; video.errorReceived -= Failed; video.Stop(); }
            if (target != null) { target.Release(); Destroy(target); }
            DisposeOpeningControls();
            if (instance == this) instance = null;
        }
    }
}
