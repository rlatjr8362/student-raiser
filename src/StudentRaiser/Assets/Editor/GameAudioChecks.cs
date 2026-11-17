using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace StudentRaiser.EditorTools
{
    // Runs against the actual open project. Restores the four audio preferences afterwards.
    [InitializeOnLoad]
    public static class GameAudioChecks
    {
        private const string Pending = "StudentRaiser.GameAudioChecks";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string Request = Path.GetFullPath("Temp/GameAudioChecks.request");
        private static readonly string Output = Path.GetFullPath("../docs/test-results/game-audio-20261112/unity-checks.json");
        private static readonly string[] Keys = { "StudentRaiser.CombatAudioMuted", "StudentRaiser.CombatAudioAttenuation", "StudentRaiser.MusicMuted", "StudentRaiser.MusicAttenuation" };
        private static readonly Dictionary<string, int?> Saved = new Dictionary<string, int?>();
        private static readonly List<string> Passed = new List<string>();
        private static int phase;
        private static double next;
        private static AudioSource music;
        private static CombatAudio effects;
        private static SurvivalWaveDirector director;
        private static float savedScale;
        private static float beforePause;

        static GameAudioChecks()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingPlayMode && SessionState.GetBool(Pending, false))
                    Finish("Audio verification was interrupted before completion.");
            };
            if (SessionState.GetBool(Pending, false)) next = EditorApplication.timeSinceStartup + 2;
        }

        [MenuItem("Tools/Student Raiser/소리/BGM · 효과음 검증")]
        public static void Start()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Play를 종료한 뒤 소리 검증을 실행하세요."); return; }
            phase = 0; Passed.Clear(); Saved.Clear();
            next = EditorApplication.timeSinceStartup + 2;
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }

        private static object Call(object owner, string method, params object[] args)
            => owner.GetType().GetMethod(method, Private).Invoke(owner, args);
        private static void Check(bool pass, string message)
        {
            if (!pass) throw new Exception(message);
            Passed.Add(message);
        }
        private static void ResetCaches()
        {
            foreach (var type in new[] { typeof(CombatAudioPreferences), typeof(GameMusicPreferences) })
                type.GetMethod("ResetCache", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        }

        private static void Tick()
        {
            if (File.Exists(Request) && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                File.Delete(Request);
                Start();
            }
            if (!SessionState.GetBool(Pending, false) || !EditorApplication.isPlaying
                || EditorApplication.isCompiling || EditorApplication.timeSinceStartup < next) return;
            try
            {
                if (phase == 0)
                {
                    savedScale = Time.timeScale;
                    foreach (var key in Keys) Saved[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : (int?)null;
                    director = UnityEngine.Object.FindAnyObjectByType<SurvivalWaveDirector>();
                    Check(director != null, "Survival scene is active");
                    effects = director.GetComponent<CombatAudio>();
                    music = UnityEngine.Object.FindAnyObjectByType<GameMusic>().GetComponent<AudioSource>();
                    Check(music.clip != null && music.clip.length > 30, "Imported full BGM clip");
                    Check(music.loop && music.spatialBlend == 0 && music.isPlaying, "Looping 2D BGM plays");
                    typeof(GameMusic).GetMethod("Boot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                    Check(UnityEngine.Object.FindObjectsByType<GameMusic>(FindObjectsInactive.Exclude).Length == 1, "Repeated bootstrap keeps one music player");
                    CombatAudioPreferences.Enabled = GameMusicPreferences.Enabled = true;
                    CombatAudioPreferences.VolumePercent = 37;
                    GameMusicPreferences.VolumePercent = 41;
                    ResetCaches();
                    Check(CombatAudioPreferences.VolumePercent == 37 && GameMusicPreferences.VolumePercent == 41, "Separate 1-percent settings persist");
                    foreach (var value in new[] { 0, 1, 36, 37, 99, 100 })
                    {
                        CombatAudioPreferences.VolumePercent = value;
                        Check(CombatAudioPreferences.VolumePercent == value && GameMusicPreferences.VolumePercent == 41, "SFX independent at " + value);
                        GameMusicPreferences.VolumePercent = value;
                        Check(GameMusicPreferences.VolumePercent == value && CombatAudioPreferences.VolumePercent == value, "BGM precise at " + value);
                        GameMusicPreferences.VolumePercent = 41;
                    }
                    CombatAudioPreferences.VolumePercent = -1; GameMusicPreferences.VolumePercent = 101;
                    Check(CombatAudioPreferences.VolumePercent == 0 && GameMusicPreferences.VolumePercent == 100, "Volume endpoints clamp");
                    GameMusicPreferences.Enabled = false;
                    Check(music.volume == 0 && music.isPlaying && CombatAudioPreferences.Enabled, "BGM mute preserves playback and SFX preference");
                    GameMusicPreferences.Enabled = true;
                    CombatAudioPreferences.Enabled = false;
                    Check(music.volume > 0 && music.isPlaying, "SFX mute leaves BGM playing");
                    CombatAudioPreferences.Enabled = true; CombatAudioPreferences.VolumePercent = 100;
                    GameMusicPreferences.VolumePercent = 100;
                    var catalog = JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("CombatAudio/catalog").text);
                    Check(catalog.sounds.Length == Enum.GetValues(typeof(CombatSound)).Length, "Catalog covers all cues");
                    foreach (var row in catalog.sounds)
                        foreach (var name in row.clips)
                        {
                            var clip = Resources.Load<AudioClip>("CombatAudio/Clips/" + name);
                            Check(clip != null && clip.loadState == AudioDataLoadState.Loaded, "Prepared clip loads: " + name);
                        }
                    Call(effects, "StopAll");
                    Check((bool)Call(effects, "TryPlay", CombatSound.PencilHit, director.Player.transform.position, director), "Amplified pencil sound plays");
                    var gain = 0f;
                    foreach (var source in effects.GetComponentsInChildren<AudioSource>()) if (source.isPlaying) gain += source.volume;
                    Check(gain > .3f, "Amplified pencil source gain above .3");
                    beforePause = music.time;
                    Time.timeScale = 0;
                    next = EditorApplication.timeSinceStartup + .4;
                    phase = 1;
                }
                else if (phase == 1)
                {
                    Check(music.isPlaying && music.time > beforePause, "Music continues while combat time is paused");
                    foreach (var source in effects.GetComponentsInChildren<AudioSource>()) Check(!source.isPlaying, "Combat SFX respect pause");
                    Time.timeScale = 1;
                    music.time = music.clip.length - .15f;
                    next = EditorApplication.timeSinceStartup + .8;
                    phase = 2;
                }
                else if (phase == 2)
                {
                    Check(music.isPlaying && music.time < 3f, "Actual end-of-track loops to beginning");
                    Call(music.GetComponent<GameMusic>(), "OnApplicationPause", true);
                    Check(!music.isPlaying, "BGM pauses when application is suspended");
                    Call(music.GetComponent<GameMusic>(), "OnApplicationPause", false);
                    Check(music.isPlaying, "BGM resumes after application suspension");
                    var hud = director.GetComponent<KnowledgeTestHud>();
                    var pageType = typeof(KnowledgeTestHud).GetNestedType("Page", BindingFlags.NonPublic);
                    Call(hud, "OpenPage", Enum.Parse(pageType, "Auto"));
                    typeof(KnowledgeTestHud).GetField("showVisualSettings", Private).SetValue(hud, true);
                    Finish(null);
                }
            }
            catch (Exception error) { Finish(error.ToString()); }
        }

        private static void Finish(string error)
        {
            Time.timeScale = director != null && director.GetComponent<SurvivalRunProgression>().ManagementOpen ? 0f : savedScale;
            foreach (var pair in Saved)
                if (pair.Value.HasValue) PlayerPrefs.SetInt(pair.Key, pair.Value.Value); else PlayerPrefs.DeleteKey(pair.Key);
            PlayerPrefs.Save(); ResetCaches();
            typeof(GameMusic).GetMethod("RefreshVolume", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            SessionState.SetBool(Pending, false);
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            File.WriteAllText(Output, JsonUtility.ToJson(new Report { passed = error == null, checks = Passed.ToArray(), failure = error }, true));
            if (error == null) Debug.Log("GAME_AUDIO_CHECKS_PASS: " + Passed.Count);
            else Debug.LogError("GAME_AUDIO_CHECKS_FAIL: " + error);
        }

        [Serializable] private sealed class Catalog { public Row[] sounds; }
        [Serializable] private sealed class Row { public string[] clips; }
        [Serializable] private sealed class Report { public bool passed; public string[] checks; public string failure; }
    }
}
