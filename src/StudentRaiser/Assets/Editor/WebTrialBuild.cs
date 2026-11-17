using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace StudentRaiser.EditorTools
{
    // Builds the actual open project and restores its platform/settings afterwards.
    [InitializeOnLoad]
    public static class WebTrialBuild
    {
        private const string Key = "StudentRaiser.WebTrialBuild.";
        private static readonly string Request = Path.GetFullPath(Application.dataPath + "/../Temp/web-trial-build.request");
        private static readonly string Output = Path.GetFullPath(Application.dataPath + "/../../builds/Web/TitleMotion20261113");
        private static readonly string Evidence = Path.GetFullPath(Application.dataPath + "/../../docs/test-results/web-title-motion-20261113");

        [Serializable] private sealed class Settings
        {
            public int target, width, height, compression, memory, maximum;
            public bool fallback, caching;
        }
        [Serializable] private sealed class State
        {
            public string phase, message, project, output;
            public bool success;
            public long bytes;
        }

        static WebTrialBuild() { EditorApplication.update += Tick; }

        [MenuItem("Student Raiser/Web/Build Latest Trial")]
        public static void Queue()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Request));
            File.WriteAllText(Request, "build");
            Debug.Log("WEB_TRIAL_QUEUED");
        }

        private static void Write(string phase, string message, bool success = false, long bytes = 0)
        {
            Directory.CreateDirectory(Evidence);
            File.WriteAllText(Path.Combine(Evidence, "build-state.json"), JsonUtility.ToJson(new State
            {
                phase = phase, message = message, success = success, bytes = bytes,
                project = Application.dataPath, output = Output
            }, true));
        }

        private static void Tick()
        {
            if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling
                || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) return;
            try
            {
                var stage = SessionState.GetInt(Key + "Stage", 0);
                if (stage == 0)
                {
                    if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                        throw new InvalidOperationException("Unity Web Build Support is missing.");
                    var saved = new Settings
                    {
                        target = (int)EditorUserBuildSettings.activeBuildTarget,
                        width = PlayerSettings.defaultWebScreenWidth, height = PlayerSettings.defaultWebScreenHeight,
                        compression = (int)PlayerSettings.WebGL.compressionFormat,
                        fallback = PlayerSettings.WebGL.decompressionFallback, caching = PlayerSettings.WebGL.dataCaching,
                        memory = PlayerSettings.WebGL.initialMemorySize, maximum = PlayerSettings.WebGL.maximumMemorySize
                    };
                    SessionState.SetString(Key + "Settings", JsonUtility.ToJson(saved));
                    SessionState.SetInt(Key + "Stage", 1);
                    Write("switching-to-web", "Switching the current Unity project to Web.");
                    if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL
                        && !EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                        throw new InvalidOperationException("Could not switch to Web.");
                    return;
                }
                if (stage == 1)
                {
                    if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL) return;
                    SessionState.SetInt(Key + "Stage", 2);
                    Build();
                    Restore();
                    return;
                }
                var settings = JsonUtility.FromJson<Settings>(SessionState.GetString(Key + "Settings", ""));
                if (settings != null && EditorUserBuildSettings.activeBuildTarget != (BuildTarget)settings.target) return;
                Finish();
            }
            catch (Exception error)
            {
                SessionState.SetBool(Key + "Success", false);
                SessionState.SetString(Key + "Error", error.ToString());
                Write("failed", error.ToString());
                Debug.LogException(error);
                try { SessionState.SetInt(Key + "Stage", 2); Restore(); }
                catch (Exception restoreError) { Debug.LogException(restoreError); Finish(); }
            }
        }

        private static void Build()
        {
            PlayerSettings.defaultWebScreenWidth = 450;
            PlayerSettings.defaultWebScreenHeight = 800;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.initialMemorySize = 128;
            PlayerSettings.WebGL.maximumMemorySize = 1024;
            Directory.CreateDirectory(Output);
            Write("building", "Compiling the latest game, intro, music and drag ordering for browsers.");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SurvivalKnowledgeTest.unity" },
                target = BuildTarget.WebGL, locationPathName = Output, options = BuildOptions.None
            });
            var messages = report.steps.SelectMany(step => step.messages)
                .Where(message => message.type == LogType.Error || message.type == LogType.Exception)
                .Select(message => message.content).ToArray();
            File.WriteAllLines(Path.Combine(Evidence, "build-errors.txt"), messages);
            SessionState.SetString(Key + "Bytes", report.summary.totalSize.ToString());
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Web build " + report.summary.result + ": " + string.Join("\n", messages));
            SessionState.SetBool(Key + "Success", true);
            SessionState.SetString(Key + "Error", "");
            Write("restoring-editor", "Web build succeeded; restoring the previous editor target.", true, (long)report.summary.totalSize);
        }

        private static void Restore()
        {
            var json = SessionState.GetString(Key + "Settings", "");
            if (string.IsNullOrEmpty(json)) { Finish(); return; }
            var saved = JsonUtility.FromJson<Settings>(json);
            PlayerSettings.defaultWebScreenWidth = saved.width;
            PlayerSettings.defaultWebScreenHeight = saved.height;
            PlayerSettings.WebGL.compressionFormat = (WebGLCompressionFormat)saved.compression;
            PlayerSettings.WebGL.decompressionFallback = saved.fallback;
            PlayerSettings.WebGL.dataCaching = saved.caching;
            PlayerSettings.WebGL.initialMemorySize = saved.memory;
            PlayerSettings.WebGL.maximumMemorySize = saved.maximum;
            if (EditorUserBuildSettings.activeBuildTarget != (BuildTarget)saved.target)
                EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildPipeline.GetBuildTargetGroup((BuildTarget)saved.target), (BuildTarget)saved.target);
        }

        private static void Finish()
        {
            var success = SessionState.GetBool(Key + "Success", false);
            long.TryParse(SessionState.GetString(Key + "Bytes", "0"), out var bytes);
            Write(success ? "complete" : "failed", success ? "Web build and editor restoration complete." : SessionState.GetString(Key + "Error", "Build did not complete."), success, bytes);
            SessionState.SetInt(Key + "Stage", 0);
            SessionState.SetString(Key + "Settings", "");
            SessionState.SetBool(Key + "Success", false);
            File.Delete(Request);
            Debug.Log(success ? "WEB_TRIAL_BUILD_PASS " + Output : "WEB_TRIAL_BUILD_FAILED");
        }
    }
}
