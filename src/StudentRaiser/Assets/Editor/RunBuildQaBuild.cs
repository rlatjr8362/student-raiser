using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace StudentRaiser
{
    [InitializeOnLoad]
    public static class RunBuildQaBuild
    {
        private static bool building;
        private static double nextPoll;
        static RunBuildQaBuild(){EditorApplication.update+=Poll;}
        private static void Poll()
        {
            if(building||EditorApplication.timeSinceStartup<nextPoll)return;
            nextPoll=EditorApplication.timeSinceStartup+1d;
            const string request="Temp/RunBuildExpansion20261111/editor-build-request.txt";
            const string state="Temp/RunBuildExpansion20261111/editor-build-state.txt";
            if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var output=File.ReadAllText(request).Trim();
            var allowed=Path.GetFullPath("Temp/RunBuildExpansion20261111")+Path.DirectorySeparatorChar;
            if(!Path.GetFullPath(output).StartsWith(allowed,StringComparison.OrdinalIgnoreCase))return;
            building=true;File.Delete(request);File.WriteAllText(state,"building");
            try{BuildAt(output);File.WriteAllText(state,"passed");}
            catch(Exception e){File.WriteAllText(state,"failed\n"+e);Debug.LogException(e);}
            finally{building=false;}
        }
        public static void Build()
        {
            var args=Environment.GetCommandLineArgs();var i=Array.IndexOf(args,"-qa-output");
            if(i<0)throw new ArgumentException("Missing QA executable output path");
            BuildAt(Path.GetFullPath(args[i+1]));
        }
        public static void BuildAt(string output)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/SurvivalKnowledgeTest.unity"},
                locationPathName=output,target=BuildTarget.StandaloneWindows64,options=BuildOptions.None,extraScriptingDefines=new[]{"RUN_BUILD_QA"}});
            if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Run build QA build failed");
            Debug.Log("RUN_BUILD_PLAYER_BUILD_PASS "+output);
        }
    }
}
