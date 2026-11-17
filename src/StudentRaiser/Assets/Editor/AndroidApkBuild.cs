using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace StudentRaiser
{
    public static class AndroidApkBuild
    {
        public static void BuildFreshStart()
        {
            Build("1.1.20261111", 2);
        }

        public static void BuildLatest()
        {
            Build("1.2.20261112", 3);
        }

        private static void Build(string version, int versionCode)
        {
            var args=Environment.GetCommandLineArgs();var index=Array.IndexOf(args,"-apk-output");
            if(index<0 || index+1>=args.Length)throw new ArgumentException("Provide -apk-output and an APK path.");
            var path=Path.GetFullPath(args[index+1]);
            if(Path.GetExtension(path)!=".apk")throw new ArgumentException("Output must be .apk");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            PlayerSettings.companyName="StudentRaiser";
            PlayerSettings.productName="수험생 키우기 테스트";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.studentraiser.knowledgepreview");
            PlayerSettings.bundleVersion=version;PlayerSettings.Android.bundleVersionCode=versionCode;
            PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion=(AndroidSdkVersions)36;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android,Il2CppCompilerConfiguration.Release);
            PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
            PlayerSettings.Android.buildApkPerCpuArchitecture=false;
            PlayerSettings.Android.useCustomKeystore=false;
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.Portrait;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.OpenGLES3});
            EditorUserBuildSettings.buildAppBundle=false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject=false;
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes=new[]{"Assets/Scenes/SurvivalKnowledgeTest.unity"},
                target=BuildTarget.Android,locationPathName=path,options=BuildOptions.None,
                extraScriptingDefines=new[]{"STUDENT_RAISER_APK_SMOKE"}
            });
            if(report.summary.result!=BuildResult.Succeeded)
                throw new InvalidOperationException("APK build failed: "+report.summary.result);
            Debug.Log("ANDROID_APK_PASS version="+version+" code="+versionCode+" bytes="+report.summary.totalSize+" path="+path);
        }
    }
}
