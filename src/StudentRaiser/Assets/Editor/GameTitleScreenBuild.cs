using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace StudentRaiser
{
    public static class GameTitleScreenBuild
    {
        [MenuItem("Student Raiser/Opening/Build Layered Title Preview")]
        public static void BuildLayeredTitle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                throw new InvalidOperationException("Stop Play Mode before building the title game.");
            var folder = Path.GetFullPath(Application.dataPath + "/../../builds/Windows/TitleLayersMotionV2_20261113");
            var evidence = Path.GetFullPath(Application.dataPath + "/../../docs/test-results/title-layers-motion-v2-20261113");
            Directory.CreateDirectory(evidence);
            File.WriteAllText(Path.Combine(evidence, "preview-build-state.txt"), "building");
            try
            {
                PortraitPreview.Build(Path.Combine(folder, "StudentRaiserPreview.exe"));
                File.WriteAllText(Path.Combine(evidence, "preview-build-state.txt"), "succeeded");
            }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(evidence, "preview-build-state.txt"), "failed\n" + error);
                throw;
            }
        }

        [MenuItem("Student Raiser/Opening/Build Animated Title Game")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                throw new InvalidOperationException("Stop Play Mode before building the title game.");
            var folder = Path.GetFullPath(Application.dataPath + "/../../builds/Windows/TitleScreen20261112");
            var evidence = Path.GetFullPath(Application.dataPath + "/../../docs/test-results/title-screen-20261112");
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(evidence);
            var width = PlayerSettings.defaultScreenWidth;
            var height = PlayerSettings.defaultScreenHeight;
            var mode = PlayerSettings.fullScreenMode;
            var resize = PlayerSettings.resizableWindow;
            try
            {
                PlayerSettings.defaultScreenWidth = 450;
                PlayerSettings.defaultScreenHeight = 800;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.resizableWindow = true;
                File.WriteAllText(Path.Combine(evidence, "build-state.txt"), "building");
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { "Assets/Scenes/SurvivalKnowledgeTest.unity" },
                    target = BuildTarget.StandaloneWindows64,
                    locationPathName = Path.Combine(folder, "StudentRaiser.exe"), options = BuildOptions.None });
                File.WriteAllLines(Path.Combine(evidence, "build-errors.txt"), report.steps.SelectMany(step => step.messages)
                    .Where(message => message.type == LogType.Error || message.type == LogType.Exception).Select(message => message.content));
                if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException(report.summary.result.ToString());
                File.WriteAllText(Path.Combine(evidence, "build-state.txt"), "succeeded\n" + folder + "\nbytes=" + report.summary.totalSize);
            }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(evidence, "build-state.txt"), "failed\n" + error);
                throw;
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
