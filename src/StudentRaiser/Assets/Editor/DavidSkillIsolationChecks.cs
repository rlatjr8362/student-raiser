using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StudentRaiser.EditorTools
{
    public static class DavidSkillIsolationChecks
    {
        [MenuItem("Student Raiser/Verify David Skill Isolation")]
        public static void Verify()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Play를 종료한 뒤 다비드 스킬 분리를 검증하세요.");
                return;
            }
            var preview = EditorSceneManager.OpenPreviewScene("Assets/Scenes/MichelangeloEncounterPrototype.unity");
            try
            {
                DavidMichelangeloEncounter encounter = null;
                EnemyHealth michelangelo = null;
                SlamImpactEffect effect = null;
                foreach (var root in preview.GetRootGameObjects())
                {
                    if (root.TryGetComponent(out DavidMichelangeloEncounter found)) encounter = found;
                    if (root.name == "Michelangelo - Sculptor") michelangelo = root.GetComponent<EnemyHealth>();
                    if (root.TryGetComponent(out SlamImpactEffect foundEffect)) effect = foundEffect;
                }
                Require(encounter != null && michelangelo != null && effect != null, "전투 장면의 보스 참조가 없습니다.");
                effect.SetCamera(null);
                encounter.RestartEncounter();
                var david = encounter.CurrentEnemy;
                var davidSlam = david.GetComponent<BossSlamAttack>();
                Require(encounter.CurrentAttack == davidSlam && davidSlam.enabled, "다비드의 전용 스킬이 꺼졌습니다.");
                Require(davidSlam.BeginAttack() && effect.IsWarningVisible, "다비드의 공격 예고가 나오지 않습니다.");
                david.ApplyDamage(int.MaxValue);
                encounter.Advance(0f);
                Require(!effect.IsWarningVisible && encounter.CurrentAttack == null, "전환 중 다비드의 공격이 남아 있습니다.");
                encounter.Advance(10f);
                var inheritedSlam = michelangelo.GetComponent<BossSlamAttack>();
                Require(encounter.Phase == DavidMichelangeloPhase.Michelangelo && michelangelo.gameObject.activeSelf,
                    "미켈란젤로가 등장하지 않습니다.");
                Require((inheritedSlam == null || !inheritedSlam.enabled) && encounter.CurrentAttack == null,
                    "미켈란젤로가 다비드의 철구 스킬을 사용합니다.");
                var chase = michelangelo.GetComponent<BossChase>();
                Require(chase != null && chase.enabled, "미켈란젤로의 추격까지 비활성화됐습니다.");
                var before = Vector3.Distance(michelangelo.transform.position, chase.PursuitPoint);
                chase.Advance(0.2f);
                Require(Vector3.Distance(michelangelo.transform.position, chase.PursuitPoint) < before,
                    "스킬을 끈 뒤 미켈란젤로가 움직이지 않습니다.");
                encounter.RestartEncounter();
                Require(encounter.CurrentEnemy == david && encounter.CurrentAttack == davidSlam && davidSlam.enabled
                    && (inheritedSlam == null || !inheritedSlam.enabled), "재도전 후 스킬 소유자가 바뀝니다.");
                CombatAudioIconSettings.HideSpeakerIcons();
                Require(GizmoUtility.TryGetGizmoInfo(typeof(AudioSource), out var audioInfo) && !audioInfo.iconEnabled,
                    "AudioSource 스피커 아이콘이 계속 표시됩니다.");
                Debug.Log("[DavidSkillIsolation] PASS: 다비드 전용 스킬, 전환 취소, 미켈란젤로 스킬 차단·추격 유지, 재도전, 스피커 아이콘 숨김 검증 통과.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
