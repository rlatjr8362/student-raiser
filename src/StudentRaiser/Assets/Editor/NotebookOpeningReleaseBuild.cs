using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace StudentRaiser
{
    // Local build in the actual open project, preserving the existing running preview.
    [InitializeOnLoad]
    public static class NotebookOpeningReleaseBuild
    {
        private const string ScenePath = "Assets/Scenes/SurvivalKnowledgeTest.unity";
        private static readonly string Request = Path.GetFullPath(Application.dataPath + "/../Temp/notebook-opening-build.request");
        static NotebookOpeningReleaseBuild() { EditorApplication.update += Tick; }

        private static void Tick()
        {
            if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling
                || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) return;
            File.Delete(Request);
            Build();
        }

        [MenuItem("Student Raiser/Opening/Build Game With Approved Intro")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            var folder = Path.GetFullPath(Application.dataPath + "/../../builds/Windows/OpeningBgm20261112");
            var reportFolder = Path.GetFullPath(Application.dataPath + "/../../docs/test-results/opening-bgm-transition-20261112");
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(reportFolder);
            var width = PlayerSettings.defaultScreenWidth;
            var height = PlayerSettings.defaultScreenHeight;
            var mode = PlayerSettings.fullScreenMode;
            var resize = PlayerSettings.resizableWindow;
            try
            {
                File.WriteAllText(Path.Combine(reportFolder, "build-state.txt"), "building\n" + folder);
                PlayerSettings.defaultScreenWidth = 450;
                PlayerSettings.defaultScreenHeight = 800;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.resizableWindow = true;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath }, target = BuildTarget.StandaloneWindows64,
                    locationPathName = Path.Combine(folder, "StudentRaiser.exe"), options = BuildOptions.None
                });
                File.WriteAllLines(Path.Combine(reportFolder, "build-errors.txt"), report.steps
                    .SelectMany(step => step.messages)
                    .Where(message => message.type == LogType.Error || message.type == LogType.Exception)
                    .Select(message => message.content));
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("Opening build failed: " + report.summary.result);
                File.WriteAllText(Path.Combine(reportFolder, "build.txt"),
                    "PASS: approved intro with continuous BGM Windows build\n" + folder + "\nbytes=" + report.summary.totalSize + "\n");
                File.WriteAllText(Path.Combine(reportFolder, "build-state.txt"), "succeeded\n" + folder);
                Debug.Log("APPROVED_OPENING_BUILD_PASS " + folder);
            }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(reportFolder, "build-failure.txt"), error.ToString());
                File.WriteAllText(Path.Combine(reportFolder, "build-state.txt"), "failed\n" + error.Message);
                Debug.LogException(error);
            }
            finally
            {
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
                PlayerSettings.fullScreenMode = mode;
                PlayerSettings.resizableWindow = resize;
            }
        }
    }
}
