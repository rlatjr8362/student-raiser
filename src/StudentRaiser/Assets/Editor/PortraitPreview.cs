using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace StudentRaiser
{
    internal static class PortraitPreview
    {
        private const string Scene = "Assets/Scenes/SurvivalKnowledgeTest.unity";
        private const string Product = "Student Raiser Preview";
        private const string Executable = "StudentRaiserPreview.exe";

        [MenuItem("Student Raiser/Build and Open Portrait Preview")]
        private static void BuildAndOpen()
        {
            var running = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Executable));
            try
            {
                if (running.Length > 0)
                {
                    EditorUtility.DisplayDialog("세로 미리보기", "열려 있는 미리보기 창을 닫은 뒤 다시 실행하세요.", "확인");
                    return;
                }
            }
            finally
            {
                foreach (var process in running) process.Dispose();
            }

            var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../builds/Windows/PortraitPreview", Executable));
            Build(output);
            Process.Start(new ProcessStartInfo(output) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(output) });
        }

        [MenuItem("Student Raiser/Build and Open Portrait Preview", true)]
        private static bool CanBuildAndOpen() => !EditorApplication.isPlayingOrWillChangePlaymode && !BuildPipeline.isBuildingPlayer;

        public static void BuildFromCommandLine()
        {
            var arguments = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(arguments, "-studentPreviewOutput");
            if (index < 0 || index + 1 >= arguments.Length)
                throw new ArgumentException("Provide -studentPreviewOutput followed by an absolute .exe path.");
            Build(Path.GetFullPath(arguments[index + 1]));
        }

        internal static void Build(string output)
        {
            if (!string.Equals(Path.GetExtension(output), ".exe", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The Windows preview output must be an .exe file.", nameof(output));
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var product = PlayerSettings.productName;
            var width = PlayerSettings.defaultScreenWidth;
            var height = PlayerSettings.defaultScreenHeight;
            var mode = PlayerSettings.fullScreenMode;
            var resizable = PlayerSettings.resizableWindow;
            var background = PlayerSettings.runInBackground;
            try
            {
                PlayerSettings.productName = Product;
                PlayerSettings.defaultScreenWidth = 450;
                PlayerSettings.defaultScreenHeight = 800;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.runInBackground = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { Scene },
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException($"Portrait preview build {report.summary.result}.");
            }
            finally
            {
                PlayerSettings.productName = product;
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
                PlayerSettings.fullScreenMode = mode;
                PlayerSettings.resizableWindow = resizable;
                PlayerSettings.runInBackground = background;
            }
            UnityEngine.Debug.Log("PORTRAIT_PREVIEW_PASS " + output);
        }
    }
}
