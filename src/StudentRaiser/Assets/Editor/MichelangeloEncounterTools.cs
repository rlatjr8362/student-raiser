using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StudentRaiser.EditorTools
{
    public static class MichelangeloEncounterTools
    {
        public const string ScenePath = "Assets/Scenes/MichelangeloEncounterPrototype.unity";

        [MenuItem("Student Raiser/Open Michelangelo Encounter Prototype")]
        public static void OpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Play를 종료한 뒤 미켈란젤로 등장 장면을 여세요.");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Student Raiser/Verify Michelangelo Encounter Prototype")]
        public static void Verify()
        {
            RunVerification();
        }

        // Verifies the saved new scene in isolation, without saving or replacing the open scene.
        public static bool RunVerification()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("미켈란젤로 등장 검증은 Play를 종료한 뒤 실행하세요.");
                return false;
            }
            var preview = EditorSceneManager.OpenPreviewScene(ScenePath);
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
                Require(encounter != null && michelangelo != null && effect != null, "새 장면의 연결이 누락되었습니다.");
                effect.SetCamera(null);
                var body = michelangelo.GetComponent<SpriteRenderer>();
                Require(body.sprite != null && AssetDatabase.GetAssetPath(body.sprite)
                    == "Assets/Art/Bosses/Michelangelo/MichelangeloBoss.png", "첨부한 미켈란젤로 그림이 연결되지 않았습니다.");
                encounter.RestartEncounter();
                var david = encounter.CurrentEnemy;
                var player = encounter.Player;
                var attack = player.GetComponent<PencilAutoAttack>();
                Require(encounter.Phase == DavidMichelangeloPhase.David && !michelangelo.gameObject.activeSelf
                    && attack.Target == david, "미켈란젤로가 처음부터 나오거나 첫 공격 대상이 잘못되었습니다.");

                player.ApplyDamage(17);
                var remainingHealth = player.CurrentHealth;
                var davidSlam = david.GetComponent<BossSlamAttack>();
                Require(davidSlam.BeginAttack() && effect.IsWarningVisible, "다비드의 공격 예고를 시작할 수 없습니다.");
                david.ApplyDamage(int.MaxValue);
                encounter.Advance(0f);
                Require(encounter.Phase == DavidMichelangeloPhase.Transition && !encounter.HasEnded
                    && !david.gameObject.activeSelf && !effect.IsWarningVisible
                    && attack.Target == null && !attack.enabled, "첫 보스 사망 후 승리하거나 이전 공격이 남습니다.");
                encounter.Advance(0.4f);
                Require(!michelangelo.gameObject.activeSelf, "미켈란젤로가 대기 시간 전에 나타납니다.");
                player.transform.position += Vector3.right * 5f;
                encounter.Advance(1f);
                Require(encounter.Phase == DavidMichelangeloPhase.Michelangelo && michelangelo.gameObject.activeSelf
                    && michelangelo.IsAlive && attack.Target == michelangelo && attack.enabled,
                    "미켈란젤로 등장 또는 자동공격 대상 전환에 실패했습니다.");
                Require(player.CurrentHealth == remainingHealth && Vector3.Distance(player.transform.position,
                    michelangelo.transform.position) < 5f, "단계 전환 시 학생 체력이 초기화되거나 화면에서 멀리 등장합니다.");
                encounter.Advance(100f);
                Require(encounter.CurrentEnemy == michelangelo && michelangelo.CurrentHealth == michelangelo.MaxHealth,
                    "미켈란젤로가 중복 등장하거나 잘못 초기화됩니다.");
                michelangelo.ApplyDamage(int.MaxValue);
                encounter.Advance(0f);
                Require(encounter.Phase == DavidMichelangeloPhase.Victory && !attack.enabled,
                    "미켈란젤로까지 처치한 뒤 승리하지 않습니다.");
                encounter.RestartEncounter();
                Require(encounter.CurrentEnemy == david && david.IsAlive && !michelangelo.gameObject.activeSelf
                    && player.CurrentHealth == player.MaxHealth && attack.Target == david && attack.enabled,
                    "승리 후 재도전이 다비드부터 복구되지 않습니다.");

                player.ApplyDamage(int.MaxValue);
                encounter.Advance(0f);
                Require(encounter.Phase == DavidMichelangeloPhase.Defeat && encounter.CurrentEnemy == david,
                    "다비드 단계에서 패배 처리가 잘못되었습니다.");
                encounter.RestartEncounter();
                david.ApplyDamage(int.MaxValue);
                encounter.Advance(0f);
                player.ApplyDamage(int.MaxValue);
                encounter.Advance(100f);
                Require(encounter.Phase == DavidMichelangeloPhase.Defeat && !michelangelo.gameObject.activeSelf,
                    "전환 중 학생이 쓰러져도 미켈란젤로가 등장합니다.");
                encounter.RestartEncounter();
                david.ApplyDamage(int.MaxValue);
                encounter.Advance(0f);
                encounter.Advance(1f);
                player.ApplyDamage(int.MaxValue);
                encounter.Advance(0f);
                Require(encounter.Phase == DavidMichelangeloPhase.Defeat && encounter.CurrentEnemy == michelangelo
                    && !michelangelo.GetComponent<MarbleEruptionAttack>().enabled && !attack.enabled,
                    "미켈란젤로 단계에서 패배 후 전투가 계속됩니다.");
                encounter.RestartEncounter();
                Require(encounter.Phase == DavidMichelangeloPhase.David && david.IsAlive
                    && !michelangelo.gameObject.activeSelf && attack.Target == david && !effect.IsWarningVisible,
                    "두 번째 단계 패배 후 처음부터 재도전할 수 없습니다.");

                Debug.Log("[MichelangeloEncounter] PASS: 첨부 그림, 첫 보스 사망·공격 취소, 지연 등장, 대상 전환, 학생 체력 유지, 최종 승리, 두 단계 패배·재도전 검증 통과.");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return false;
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
