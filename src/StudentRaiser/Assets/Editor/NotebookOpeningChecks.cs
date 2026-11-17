using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;

namespace StudentRaiser
{
    // Explicit local diagnostic request; executes in the actual open project, never a copied scene.
    [InitializeOnLoad]
    public static class NotebookOpeningChecks
    {
        private static readonly string Request = Path.GetFullPath(Application.dataPath + "/../Temp/notebook-opening-qa.request");
        private static readonly string Output = Path.GetFullPath(Application.dataPath + "/../../docs/test-results/title-screen-20261112");
        private const string StateKey = "NotebookOpening.QA.State";
        private static float started;
        private static int captured;
        private static int controlsCheck;
        private static Rect firstButtonRect;
        private static double titleCombatTime;
        private static int titleCrossfadeSamples;
        private static float previousMusicVolume;
        private static float previousMusicTime;
        private static int crossfadeSamples;
        private static int audibleMusicSamples;
        private static readonly float[] MusicSamples = new float[1024];
        private static readonly double[] Samples = { .7, 2.05, 4.7, 7.5, 10.3, 12.2 };
        static NotebookOpeningChecks() { EditorApplication.update += Tick; }

        [MenuItem("Student Raiser/Opening/Verify Playback And Skip")]
        public static void Begin()
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            Directory.CreateDirectory(Path.GetDirectoryName(Request));
            File.WriteAllText(Request, "requested");
        }

        private static void Tick()
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling) return;
            if (File.ReadAllText(Request) == "reset-seen")
            {
                NotebookOpeningTools.ResetSeen();
                File.Delete(Request);
                return;
            }
            try
            {
                var stage = SessionState.GetInt(StateKey, 0);
                if (stage == 0)
                {
                    if (EditorApplication.isPlaying)
                    { File.Delete(Request); Debug.LogWarning("인트로 검증은 Play 종료 후 실행하세요."); return; }
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "SurvivalKnowledgeTest")
                        throw new Exception("Open SurvivalKnowledgeTest before running the diagnostic.");
                    Directory.CreateDirectory(Output);
                    if (File.Exists(Output + "/failure.txt")) File.Delete(Output + "/failure.txt");
                    File.WriteAllText(Output + "/checks.txt", "Project: " + Application.dataPath + "\n");
                    SessionState.SetInt(StateKey, 1);
                    SessionState.SetInt(StateKey + ".OriginalSeen", PlayerPrefs.GetInt(NotebookOpening.SeenKey, 0));
                    SessionState.SetInt(StateKey + ".MusicLevel", GameMusicPreferences.VolumePercent);
                    SessionState.SetInt(StateKey + ".EffectsLevel", CombatAudioPreferences.VolumePercent);
                    SessionState.SetBool(StateKey + ".MusicEnabled", GameMusicPreferences.Enabled);
                    SessionState.SetBool(StateKey + ".EffectsEnabled", CombatAudioPreferences.Enabled);
                    SessionState.SetBool(StateKey + ".ListenerPause", AudioListener.pause);
                    NotebookOpening.ShowOnNextStart();
                    EditorApplication.isPlaying = true;
                    return;
                }
                if (!EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode != EditorApplication.isPlaying) return;
                if (stage == 1)
                {
                    if (!GameTitleScreen.WaitingForStart || NotebookOpening.IsPlaying)
                        throw new Exception("The title must wait for the start button before preparing the intro.");
                    SessionState.SetBool(StateKey + ".RuntimeBackground", Application.runInBackground);
                    Application.runInBackground = true;
                    started = Time.realtimeSinceStartup;
                    firstButtonRect = UnityEngine.Object.FindAnyObjectByType<GameTitleScreen>().StartButtonRect;
                    titleCombatTime = UnityEngine.Object.FindAnyObjectByType<SurvivalWaveDirector>().Elapsed;
                    ScreenCapture.CaptureScreenshot(Output + "/title-start.png");
                    var gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                    EditorWindow.GetWindow(gameViewType).Show();
                    SessionState.SetInt(StateKey, 7);
                    return;
                }
                if (stage == 7)
                {
                    if (!GameTitleScreen.WaitingForStart || NotebookOpening.IsPlaying || Time.timeScale != 0 || !AudioListener.pause)
                        throw new Exception("Title did not suspend gameplay and audio.");
                    if (UnityEngine.Object.FindAnyObjectByType<SurvivalWaveDirector>().Elapsed != titleCombatTime)
                        throw new Exception("Combat timer advanced behind the title.");
                    CheckHudHidden<KnowledgeTestHud>();
                    CheckHudHidden<PlayerMovementInput>();
                    if (Time.realtimeSinceStartup - started < 1.1f) return;
                    var title = UnityEngine.Object.FindAnyObjectByType<GameTitleScreen>();
                    var titleMusic = title.GetComponent<AudioSource>();
                    var titleVolume = GameMusicPreferences.Enabled ? GameMusicPreferences.VolumePercent / 100f : 0f;
                    if (titleMusic == null || titleMusic.clip == null || titleMusic.clip.name != "SchoolLife"
                        || !titleMusic.isPlaying || !titleMusic.loop || !titleMusic.ignoreListenerPause
                        || Mathf.Abs(titleMusic.volume - titleVolume) > .001f)
                        throw new Exception("School_Life title music did not use the story music volume while combat was paused.");
                    if (Mathf.Abs(title.StartButtonRect.y - firstButtonRect.y) < .5f)
                        throw new Exception("The start button did not float while timeScale was zero.");
                    if (Resources.Load<Texture2D>("TitleScreen/KeyArtV1") == null || Resources.Load<Texture2D>("TitleScreen/TitleUiV1") == null)
                        throw new Exception("Missing approved title artwork.");
                    foreach (var area in new[] { new Rect(0, 0, 450, 800), new Rect(0, 0, 390, 844),
                        new Rect(0, 0, 800, 450), new Rect(0, 35, 360, 710) })
                    {
                        var art = GameTitleScreen.FitArtwork(area);
                        for (var sample = 0; sample < 60; sample++)
                        {
                            var button = GameTitleScreen.ButtonRectAt(art, sample * .2f);
                            var backdrop = GameTitleScreen.BackgroundRectAt(art, sample * .2f);
                            if (!area.Contains(button.min) || !area.Contains(button.max)) throw new Exception("Title button outside safe area.");
                            if (backdrop.xMin > art.xMin || backdrop.xMax < art.xMax || backdrop.yMin > art.yMin || backdrop.yMax < art.yMax)
                                throw new Exception("Background motion exposed an empty edge.");
                        }
                    }
                    Log("PASS: title waits for a start; combat and HUD/input/audio suspended; button animates at timeScale=0; four viewport/safe-area layouts have no cropped button or empty background edges.");
                    Log("PASS: user School_Life loops during the title at the shared story music volume; title audio bypasses the paused combat listener.");
                    ScreenCapture.CaptureScreenshot(Output + "/title-floating.png");
                    started = Time.realtimeSinceStartup;
                    SessionState.SetInt(StateKey, 8);
                    return;
                }
                if (stage == 8)
                {
                    if (Time.realtimeSinceStartup - started < .15f) return;
                    // Use an already-seen flag to verify returning players still enter the story.
                    PlayerPrefs.SetInt(NotebookOpening.SeenKey, 1);
                    GameTitleScreen.BeginGame();
                    GameTitleScreen.BeginGame();
                    if (!NotebookOpening.IsPlaying || UnityEngine.Object.FindObjectsByType<NotebookOpening>(FindObjectsSortMode.None).Length != 1)
                        throw new Exception("Start did not launch exactly one intro for a returning player.");
                    Log("PASS: start launches exactly one intro even when already seen; repeated activation is ignored.");
                    started = Time.realtimeSinceStartup;
                    captured = 0;
                    controlsCheck = 0;
                    titleCrossfadeSamples = 0;
                    ResetCrossfadeChecks();
                    SessionState.SetInt(StateKey, 2);
                    return;
                }
                if (Time.realtimeSinceStartup - started > 30) throw new Exception("Playback diagnostic timeout.");
                if (stage == 2)
                {
                    var opening = UnityEngine.Object.FindAnyObjectByType<NotebookOpening>();
                    if (opening != null)
                    {
                        var video = opening.GetComponent<VideoPlayer>();
                        CheckExclusiveAudio(opening);
                        CheckTitleMusicHandoff(opening);
                        if (video.isPrepared && video.time < 12.5 && Time.timeScale != 0) throw new Exception("Combat was not paused.");
                        CheckControls(opening, video);
                        if (captured < Samples.Length && video.time >= Samples[captured])
                        {
                            var old = RenderTexture.active;
                            RenderTexture.active = video.targetTexture;
                            var image = new Texture2D(video.targetTexture.width, video.targetTexture.height, TextureFormat.RGB24, false);
                            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
                            image.Apply();
                            File.WriteAllBytes(Output + "/cut-" + captured + ".png", image.EncodeToPNG());
                            UnityEngine.Object.Destroy(image);
                            RenderTexture.active = old;
                            captured++;
                        }
                        return;
                    }
                    if (captured != Samples.Length) throw new Exception("Missing decoded video frames: " + captured);
                    CheckRestored();
                    if (!NotebookOpening.HasBeenSeen) throw new Exception("First completion was not remembered.");
                    if (controlsCheck != 5) throw new Exception("Sound controls were not checked.");
                    if (GameMusicPreferences.Enabled && GameMusicPreferences.VolumePercent > 0 && titleCrossfadeSamples < 2)
                        throw new Exception("No School_Life/story music crossfade was observed.");
                    Log("PASS: School_Life/story equal-power crossfade observed; title music released after preparation. Samples: " + titleCrossfadeSamples);
                    // Re-delivery of the main scene event must not replay an already seen intro.
                    typeof(NotebookOpening).GetMethod("OnSceneLoaded", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                        .Invoke(null, new object[] { UnityEngine.SceneManagement.SceneManager.GetActiveScene(), UnityEngine.SceneManagement.LoadSceneMode.Single });
                    if (NotebookOpening.IsPlaying || GameTitleScreen.WaitingForStart) throw new Exception("A scene event reopened the title/intro during gameplay.");
                    Log("PASS: completion remembered; later scene event does not reopen the title or replay intro.");
                    Log("PASS: H264 prepared and decoded; six cut samples; combat paused; natural completion restored gameplay.");
                    CheckMusicHandoff();
                    started = Time.realtimeSinceStartup;
                    SessionState.SetInt(StateKey, 5);
                    return;
                }
                if (stage == 5 || stage == 6)
                {
                    var music = GetGameMusicSource();
                    if (music.volume + .0001f < previousMusicVolume) throw new Exception("Game BGM fade moved backwards.");
                    if (music.time + .05f < previousMusicTime) throw new Exception("Game BGM restarted after the transition.");
                    previousMusicVolume = music.volume;
                    previousMusicTime = music.time;
                    if (Time.realtimeSinceStartup - started < .65f) return;
                    var expected = GameMusicPreferences.Enabled ? .22f * GameMusicPreferences.VolumePercent / 100f : 0f;
                    if (Mathf.Abs(music.volume - expected) > .001f || !music.isPlaying)
                        throw new Exception("Game BGM did not finish fading to the saved level.");
                    Log("PASS: " + (stage == 5 ? "natural end" : "skip") + " crossfades during the screen transition, reaches the saved volume at handoff, and continues without restarting. Overlap samples: " + crossfadeSamples + "; non-silent BGM samples: " + audibleMusicSamples);
                    if (stage == 5)
                    {
                        NotebookOpening.Play();
                        ResetCrossfadeChecks();
                        started = Time.realtimeSinceStartup;
                        SessionState.SetInt(StateKey, 3);
                    }
                    else
                    {
                        RestorePreferences();
                        File.Delete(Request);
                        SessionState.SetInt(StateKey, 0);
                        EditorApplication.isPlaying = false;
                    }
                    return;
                }
                if (stage == 3 && Time.realtimeSinceStartup - started > 2)
                {
                    CheckExclusiveAudio(UnityEngine.Object.FindAnyObjectByType<NotebookOpening>());
                    NotebookOpening.Skip();
                    SessionState.SetInt(StateKey, 4);
                    return;
                }
                if (stage == 4 && NotebookOpening.IsPlaying)
                {
                    CheckExclusiveAudio(UnityEngine.Object.FindAnyObjectByType<NotebookOpening>());
                    return;
                }
                if (stage == 4)
                {
                    CheckRestored();
                    Log("PASS: replay and early skip restore Time.timeScale, HUD and input; no opening object remains.");
                    CheckMusicHandoff();
                    started = Time.realtimeSinceStartup;
                    SessionState.SetInt(StateKey, 6);
                }
            }
            catch (Exception exception)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/failure.txt", exception.ToString());
                if (SessionState.GetInt(StateKey, 0) != 0) RestorePreferences();
                if (File.Exists(Request)) File.Delete(Request);
                SessionState.SetInt(StateKey, 0);
                EditorApplication.isPlaying = false;
                Debug.LogException(exception);
            }
        }

        private static void CheckControls(NotebookOpening opening, VideoPlayer video)
        {
            if (!video.isPrepared) return;
            if (controlsCheck == 0 && video.time >= 1)
            {
                if (UnityEngine.Object.FindAnyObjectByType<GameTitleScreen>() != null)
                    throw new Exception("Title music did not finish its handoff to the story.");
                opening.GetControlRects(out var sound, out var skip, out var panel, out var scale);
                var safe = Screen.safeArea;
                var screenSafe = new Rect(safe.x, Screen.height - safe.yMax, safe.width, safe.height);
                if (!screenSafe.Contains(sound.min) || !screenSafe.Contains(skip.max) || sound.Overlaps(skip))
                    throw new Exception("Intro controls are outside safe area: " + screenSafe + "; " + sound + "; " + skip);
                CheckHudHidden<KnowledgeTestHud>();
                CheckHudHidden<SurvivalWaveHud>();
                CheckHudHidden<SurvivalRunProgressionHud>();
                CheckHudHidden<PlayerMovementInput>();
                if (opening.SoundPanelOpen) throw new Exception("Sound panel should initially be closed.");
                ScreenCapture.CaptureScreenshot(Output + "/intro-two-controls.png");
                controlsCheck = 1;
            }
            else if (controlsCheck == 1 && video.time >= 2)
            {
                opening.SoundPanelOpen = true;
                NotebookOpening.SetMusicVolume(23);
                NotebookOpening.SetEffectsVolume(61);
                controlsCheck = 2;
            }
            else if (controlsCheck == 2 && video.time >= 2.2)
            {
                CheckTrackVolume(opening, "OpeningScore", .23f);
                CheckTrackVolume(opening, "OpeningSfx", .61f);
                ScreenCapture.CaptureScreenshot(Output + "/intro-sound-panel.png");
                controlsCheck = 3;
            }
            else if (controlsCheck == 3 && video.time >= 2.6)
            {
                NotebookOpening.SetMusicVolume(0);
                NotebookOpening.SetEffectsVolume(0);
                controlsCheck = 4;
            }
            else if (controlsCheck == 4 && video.time >= 2.8)
            {
                CheckTrackVolume(opening, "OpeningScore", 0);
                CheckTrackVolume(opening, "OpeningSfx", 0);
                if (GameMusicPreferences.Enabled || CombatAudioPreferences.Enabled)
                    throw new Exception("Zero volume did not mute the corresponding game preference.");
                RestoreAudioPreferences();
                opening.SoundPanelOpen = false;
                controlsCheck = 5;
                Log("PASS: only sound/skip controls initially; sound panel changes actual audio tracks and shared preferences; mute works.");
            }
        }

        private static void CheckTitleMusicHandoff(NotebookOpening opening)
        {
            var title = UnityEngine.Object.FindAnyObjectByType<GameTitleScreen>();
            var video = opening.GetComponent<VideoPlayer>();
            if (title == null || !video.isPlaying || video.time >= .7) return;
            var level = GameMusicPreferences.Enabled ? GameMusicPreferences.VolumePercent / 100f : 0f;
            if (level <= 0) return;
            var outgoing = title.GetComponent<AudioSource>();
            foreach (var incoming in opening.GetComponents<AudioSource>())
                if (incoming.clip != null && incoming.clip.name == "OpeningScore" && incoming.isPlaying
                    && outgoing.volume > .001f && incoming.volume > .001f)
                {
                    var a = outgoing.volume / level;
                    var b = incoming.volume / level;
                    if (Mathf.Abs(a * a + b * b - 1f) > .04f)
                        throw new Exception("Title/story crossfade gains leave a gap or loudness spike.");
                    titleCrossfadeSamples++;
                }
        }

        private static void CheckHudHidden<T>() where T : Behaviour
        {
            foreach (var component in UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None))
                if (component.enabled) throw new Exception(typeof(T).Name + " is still enabled during intro.");
        }

        private static AudioSource GetGameMusicSource()
        {
            var music = UnityEngine.Object.FindAnyObjectByType<GameMusic>();
            if (music == null || music.GetComponent<AudioSource>().clip == null) throw new Exception("Missing game BGM.");
            return music.GetComponent<AudioSource>();
        }

        private static void CheckExclusiveAudio(NotebookOpening opening)
        {
            if (!AudioListener.pause || !NotebookOpening.BlocksGameAudio) throw new Exception("Game audio is not blocked during intro.");
            var music = GetGameMusicSource();
            var transitioning = (bool)typeof(NotebookOpening).GetField("finishing", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(opening);
            if (transitioning)
            {
                if (!music.isPlaying || !music.ignoreListenerPause) throw new Exception("Game BGM is silent during the screen transition.");
                if (music.volume + .0001f < previousMusicVolume || music.time + .05f < previousMusicTime)
                    throw new Exception("Game BGM dipped or restarted during the crossfade.");
                previousMusicVolume = music.volume;
                previousMusicTime = music.time;
                foreach (var track in opening.GetComponents<AudioSource>())
                    if (track.clip != null && track.clip.name == "OpeningScore" && track.isPlaying)
                    {
                        var level = GameMusicPreferences.Enabled ? GameMusicPreferences.VolumePercent / 100f : 0f;
                        if (level > 0)
                        {
                            var outgoing = track.volume / level;
                            var incoming = music.volume / (.22f * level);
                            if (Mathf.Abs(outgoing * outgoing + incoming * incoming - 1f) > .01f)
                                throw new Exception("Music crossfade leaves a gap in the transition gains.");
                            if (music.volume > 0 && track.volume > .001f) crossfadeSamples++;
                            music.GetOutputData(MusicSamples, 0);
                            if (Array.Exists(MusicSamples, sample => Mathf.Abs(sample) > .00001f)) audibleMusicSamples++;
                        }
                    }
                return;
            }
            if (music.isPlaying || music.volume != 0f) throw new Exception("Game BGM is playing over the intro.");
            // Background/foreground notifications must not resume BGM under the cinematic.
            music.GetComponent<GameMusic>().SendMessage("OnApplicationPause", false);
            if (music.isPlaying) throw new Exception("Returning to the app resumed BGM during intro.");
            foreach (var source in opening.GetComponents<AudioSource>())
                if (!source.ignoreListenerPause) throw new Exception("Intro track is blocked with game audio.");
        }

        private static void CheckMusicHandoff()
        {
            if (AudioListener.pause != SessionState.GetBool(StateKey + ".ListenerPause", false))
                throw new Exception("Audio listener state did not restore.");
            var source = GetGameMusicSource();
            if (!source.isPlaying || source.ignoreListenerPause || source.time + .05f < previousMusicTime || source.time < .7f)
                throw new Exception("BGM did not continue across the handoff: " + source.time);
            var expected = GameMusicPreferences.Enabled ? .22f * GameMusicPreferences.VolumePercent / 100f : 0f;
            if (Mathf.Abs(source.volume - expected) > .001f) throw new Exception("BGM is still fading after the screen transition.");
            if (expected > 0 && crossfadeSamples < 2) throw new Exception("No audible overlap was observed during the screen transition.");
            if (expected > 0 && audibleMusicSamples < 2) throw new Exception("BGM output stayed silent during the screen transition.");
            foreach (var track in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (track.clip != null && (track.clip.name == "OpeningScore" || track.clip.name == "OpeningSfx") && track.isPlaying)
                    throw new Exception("Cinematic audio overlaps game BGM after handoff.");
            previousMusicVolume = source.volume;
            previousMusicTime = source.time;
        }

        private static void ResetCrossfadeChecks()
        {
            previousMusicVolume = 0f;
            previousMusicTime = 0f;
            crossfadeSamples = 0;
            audibleMusicSamples = 0;
        }

        private static void CheckTrackVolume(NotebookOpening opening, string clip, float volume)
        {
            foreach (var source in opening.GetComponents<AudioSource>())
                if (source.clip != null && source.clip.name == clip)
                {
                    if (!source.isPlaying || Mathf.Abs(source.volume - volume) > .001f)
                        throw new Exception(clip + " did not apply the volume: " + source.volume);
                    return;
                }
            throw new Exception("Missing intro audio track: " + clip);
        }

        private static void RestoreAudioPreferences()
        {
            GameMusicPreferences.VolumePercent = SessionState.GetInt(StateKey + ".MusicLevel", 40);
            CombatAudioPreferences.VolumePercent = SessionState.GetInt(StateKey + ".EffectsLevel", 70);
            GameMusicPreferences.Enabled = SessionState.GetBool(StateKey + ".MusicEnabled", true);
            CombatAudioPreferences.Enabled = SessionState.GetBool(StateKey + ".EffectsEnabled", true);
        }

        private static void RestorePreferences()
        {
            RestoreAudioPreferences();
            Application.runInBackground = SessionState.GetBool(StateKey + ".RuntimeBackground", false);
            AudioListener.pause = SessionState.GetBool(StateKey + ".ListenerPause", false);
            PlayerPrefs.SetInt(NotebookOpening.SeenKey, SessionState.GetInt(StateKey + ".OriginalSeen", 0));
            PlayerPrefs.Save();
        }

        private static void CheckRestored()
        {
            if (Time.timeScale != 1) throw new Exception("Time scale did not restore: " + Time.timeScale);
            var hud = UnityEngine.Object.FindAnyObjectByType<KnowledgeTestHud>();
            if (hud == null || !hud.enabled) throw new Exception("HUD did not restore.");
            var input = UnityEngine.Object.FindAnyObjectByType<PlayerMovementInput>();
            if (input == null || !input.enabled) throw new Exception("Input did not restore.");
        }
        private static void Log(string text) => File.AppendAllText(Output + "/checks.txt", text + "\n");
    }
}
