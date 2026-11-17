using UnityEngine;

namespace StudentRaiser
{
    // Preserve existing keys, values and explicit flush points behind one storage adapter.
    internal static class GamePreferences
    {
        private static readonly string Prefix=DiagnosticPrefix();
        internal static string StoragePrefix => Prefix;
        internal static bool IsDiagnostic => Prefix.StartsWith("RunBuildQA", System.StringComparison.Ordinal);
        private static string DiagnosticPrefix()
        {
            var args=System.Environment.GetCommandLineArgs();var index=System.Array.IndexOf(args,"-run-build-qa");
            if(index>=0 && index+1<args.Length)return "RunBuildQA20261111."+args[index+1]+".";
#if UNITY_ANDROID && !UNITY_EDITOR
            // Compatibility identifier: keep this exact prefix for every subsequent update.
            return "AndroidFresh20261111.";
#else
            return "";
#endif
        }
        public static string GetString(string key) { SaveArchiveStore.Initialize(); return PlayerPrefs.GetString(Prefix+key); }
        public static int GetInt(string key) { SaveArchiveStore.Initialize(); return PlayerPrefs.GetInt(Prefix+key); }
        public static void SetString(string key, string value) { SaveArchiveStore.Initialize(); if (!SaveArchiveStore.RequiresRestart) PlayerPrefs.SetString(Prefix+key, value); }
        public static void SetInt(string key, int value) { SaveArchiveStore.Initialize(); if (!SaveArchiveStore.RequiresRestart) PlayerPrefs.SetInt(Prefix+key, value); }
        public static void Save() { PlayerPrefs.Save(); SaveArchiveStore.Record(); }
    }
}
