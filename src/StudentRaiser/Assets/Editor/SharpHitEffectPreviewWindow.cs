using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StudentRaiser
{
    public sealed class SharpHitEffectPreviewWindow : EditorWindow
    {
        private string message;

        [MenuItem("Tools/Student Raiser/이펙트/샤프 명중 확인")]
        private static void Open()
        {
            GetWindow<SharpHitEffectPreviewWindow>("샤프 이펙트 확인");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("게임 화면에서 크기와 타격감 확인", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("전투 씬을 열고 Play를 누르세요. 실제 샤프 명중에 효과가 나옵니다. 아래 미리보기는 스킬 획득을 기다리지 않고 효과만 재생합니다.", MessageType.Info);
            var settings = KnowledgeSharpHitSettings.Load();
            if (settings == null)
            {
                EditorGUILayout.HelpBox("샤프 이펙트 설정을 불러오지 못했습니다. 파일 가져오기와 컴파일을 기다려 주세요.", MessageType.Warning);
                return;
            }

            var serialized = new SerializedObject(settings);
            serialized.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serialized.FindProperty("prefab"), new GUIContent("사용할 이펙트"));
            EditorGUILayout.PropertyField(serialized.FindProperty("worldScale"), new GUIContent("게임 표시 배율"));
            if (EditorGUI.EndChangeCheck())
            {
                serialized.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(settings);
                RefreshEffects();
            }

            if (GUILayout.Button("효과 프리팹 선택"))
            {
                Selection.activeObject = settings.Prefab;
                EditorGUIUtility.PingObject(settings.Prefab);
            }
            EditorGUILayout.HelpBox("표시 배율은 게임에서의 전체 크기입니다. 프리팹의 모양·색·속도를 수정하고 저장한 뒤 미리보기를 누르면 최신 설정을 다시 불러옵니다.", MessageType.None);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                if (GUILayout.Button("전투 씬 열기"))
                {
                    if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        StageUtility.GoToMainStage();
                        EditorSceneManager.OpenScene("Assets/Scenes/SurvivalKnowledgeTest.unity");
                    }
                }

            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                if (GUILayout.Button("저장한 효과로 게임 화면에서 미리보기")) Preview();

            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);
        }

        private void Preview()
        {
            var director = FindAnyObjectByType<SurvivalWaveDirector>();
            if (director == null || director.Player == null)
            {
                message = "SurvivalKnowledgeTest 전투 씬에서 Play를 눌러 주세요.";
                return;
            }
            var effects = KnowledgeSharpHitEffects.GetOrCreate(director);
            effects.Reload();
            var origin = director.Player.transform.position;
            var targets = new List<EnemyHealth>(1);
            director.CollectTargets(origin, 7f, 1, targets);
            var position = targets.Count > 0 ? targets[0].AimPoint : origin + new Vector3(.9f, .35f, 0f);
            message = effects.PreviewAt(position)
                ? "가까운 적 위치에 효과를 재생했습니다. 적이 없으면 학생 옆에 표시합니다. 미리보기는 피해를 주거나 스킬을 해금하지 않습니다."
                : "이펙트 프리팹에 Particle System이 연결되어 있는지 확인해 주세요.";
        }

        private static void RefreshEffects()
        {
            if (EditorApplication.isPlaying) FindAnyObjectByType<KnowledgeSharpHitEffects>()?.Reload();
        }
    }
}
