using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace StudentRaiser
{
    // Build from a frozen source copy so the shared editor stays on its current target.
    public static class AccountAndroidApkBuild
    {
        public static void Build()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-apk-output");
            if (index < 0 || index + 1 >= args.Length)
                throw new ArgumentException("Provide -apk-output and an APK path.");
            var path = Path.GetFullPath(args[index + 1]);
            if (!string.Equals(Path.GetExtension(path), ".apk", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Output must be .apk");
            if (File.Exists(path)) throw new IOException("Preserve the existing APK; choose a new output path.");
            var config = Resources.Load<TextAsset>("GameAccountConfig");
            if (config == null || !config.text.Contains("https://student-raiser-login.rlatjr8362.workers.dev"))
                throw new InvalidOperationException("The production account server is not configured.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            PlayerSettings.companyName = "StudentRaiser";
            PlayerSettings.productName = "수험생 키우기 테스트";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.studentraiser.knowledgepreview");
            PlayerSettings.bundleVersion = "1.3.20261112";
            PlayerSettings.Android.bundleVersionCode = 4;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.buildApkPerCpuArchitecture = false;
            // The previous preview APK builder also uses Unity's bundled preview signing key.
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.minifyRelease = false;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SurvivalKnowledgeTest.unity" },
                target = BuildTarget.Android,
                locationPathName = path,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Account APK build failed: " + report.summary.result);
            Debug.Log("ACCOUNT_ANDROID_APK_PASS version=1.3.20261112 code=4 bytes=" + report.summary.totalSize);
        }
    }
}
