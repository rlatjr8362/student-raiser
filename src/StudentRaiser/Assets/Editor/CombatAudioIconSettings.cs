using UnityEditor;
using UnityEngine;

namespace StudentRaiser.EditorTools
{
    [InitializeOnLoad]
    public static class CombatAudioIconSettings
    {
        static CombatAudioIconSettings()
        {
            EditorApplication.delayCall += HideSpeakerIcons;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static void HideSpeakerIcons()
        {
            // Hide only the editor's speaker annotation, preserving audio and gameplay telegraphs.
            GizmoUtility.SetIconEnabled(typeof(AudioSource), false);
            SceneView.RepaintAll();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode) HideSpeakerIcons();
        }
    }
}
