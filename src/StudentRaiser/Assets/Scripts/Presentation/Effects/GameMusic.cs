using UnityEngine;

namespace StudentRaiser
{
    public static class GameMusicPreferences
    {
        private const string MuteKey = "StudentRaiser.MusicMuted";
        private const string LevelKey = "StudentRaiser.MusicAttenuation";
        private static bool? muted;
        private static int? level;

        public static bool Enabled
        {
            get => !(muted ??= GamePreferences.GetInt(MuteKey) == 1);
            set
            {
                if (Enabled == value) return;
                muted = !value;
                GamePreferences.SetInt(MuteKey, value ? 0 : 1);
                GamePreferences.Save();
                GameMusic.RefreshVolume();
            }
        }

        public static int VolumePercent
        {
            get => level ??= Mathf.Clamp(40 - GamePreferences.GetInt(LevelKey), 0, 100);
            set
            {
                var next = Mathf.Clamp(value, 0, 100);
                if (VolumePercent == next) return;
                level = next;
                GamePreferences.SetInt(LevelKey, 40 - next);
                GamePreferences.Save();
                GameMusic.RefreshVolume();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetCache() { muted = null; level = null; }
    }

    // One continuous music player across combat, menus, retries and scene changes.
    [DisallowMultipleComponent]
    public sealed class GameMusic : MonoBehaviour
    {
        // SFX retain .85 of the mix budget; their prepared clips peak below .90.
        // Reserve .22 for music even when both sliders are at 100%.
        internal const float MixGain = .22f;
        // DefaultBgm.mp3 contains 0.5 seconds of digital silence before its first note.
        private const float FirstNoteSeconds = .5f;
        private static GameMusic instance;
        [SerializeField, HideInInspector]
        private AudioSource source;
        private bool waitingForOpening;
        private float openingFade = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;
            var existing = FindAnyObjectByType<GameMusic>();
            if (existing != null) { instance = existing; RefreshVolume(); return; }
            new GameObject("Game BGM").AddComponent<GameMusic>();
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.reverbZoneMix = 0f;
            source.priority = 128;
            source.clip = Resources.Load<AudioClip>("Audio/DefaultBgm");
            waitingForOpening = NotebookOpening.BlocksGameAudio;
            openingFade = waitingForOpening ? 0f : 1f;
            RefreshVolume();
            if (source.clip != null)
            {
                if (!waitingForOpening) PlayFromFirstNote();
            }
            else Debug.LogWarning("기본 BGM 음원을 찾을 수 없습니다: Audio/DefaultBgm", this);
        }

        private void OnEnable()
        {
            if (instance != null && instance != this) return;
            instance = this;
            // Unity can reload scripts while the music object and native AudioSource survive.
            if (source == null) source = GetComponent<AudioSource>();
            if (NotebookOpening.BlocksGameAudio) BeginOpening();
            RefreshVolume();
        }

        internal static void BeginOpening()
        {
            if (instance == null || instance.source == null) return;
            instance.waitingForOpening = true;
            instance.openingFade = 0f;
            instance.source.ignoreListenerPause = false;
            instance.source.Stop();
            RefreshVolume();
        }

        // The opening drives both sides of the crossfade with the screen transition.
        internal static void CrossfadeFromOpening(float progress)
        {
            if (instance == null) Boot();
            if (instance == null || instance.source == null) return;
            if (instance.waitingForOpening)
            {
                instance.waitingForOpening = false;
                instance.openingFade = 0f;
                // Combat stays paused until the overlay disappears; only music may enter early.
                instance.source.ignoreListenerPause = true;
                RefreshVolume();
                if (instance.source.clip != null) instance.PlayFromFirstNote();
            }
            instance.openingFade = Mathf.Clamp01(progress);
            RefreshVolume();
        }

        internal static void EndOpening()
        {
            if (instance == null || instance.source == null) return;
            // Also handles an opening destroyed before its normal transition.
            CrossfadeFromOpening(1f);
            instance.source.ignoreListenerPause = false;
            RefreshVolume();
        }

        private void PlayFromFirstNote()
        {
            source.time = FirstNoteSeconds;
            source.Play();
        }

        internal static void RefreshVolume()
        {
            if (instance == null || instance.source == null) return;
            instance.source.volume = GameMusicPreferences.Enabled && !instance.waitingForOpening
                ? MixGain * GameMusicPreferences.VolumePercent / 100f * Mathf.Sin(instance.openingFade * Mathf.PI * .5f) : 0f;
        }

        // Time.timeScale pauses combat, while the BGM continues in settings/level-up menus.
        private void OnApplicationPause(bool paused)
        {
            if (source == null) return;
            if (paused) source.Pause();
            else if (!waitingForOpening) source.UnPause();
        }

        private void OnDestroy() { if (instance == this) instance = null; }
    }
}
