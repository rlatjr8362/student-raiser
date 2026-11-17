using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser.EditorTools
{
    public static class BossSlamPrototypeTools
    {
        [MenuItem("Student Raiser/Open Boss Slam Prototype")]
        public static void OpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Play를 종료한 뒤 철구 공격 장면을 여세요.");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene("Assets/Scenes/BossSlamPrototype.unity");
        }

        [MenuItem("Student Raiser/Verify Boss Slam Prototype")]
        public static void Verify()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("철구 공격 검증은 Play를 종료한 뒤 실행하세요.");
                return;
            }
            var sourcePlayer = UnityEngine.Object.FindAnyObjectByType<PlayerHealth>();
            var sourceBoss = UnityEngine.Object.FindAnyObjectByType<BossSlamAttack>();
            var sourceEffect = UnityEngine.Object.FindAnyObjectByType<SlamImpactEffect>();
            if (sourcePlayer == null || sourceBoss == null || sourceEffect == null)
            {
                Debug.LogError("Student Raiser > Open Boss Slam Prototype으로 공격 장면을 먼저 여세요.");
                return;
            }

            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var playerObject = UnityEngine.Object.Instantiate(sourcePlayer.gameObject);
                SceneManager.MoveGameObjectToScene(playerObject, preview);
                var player = playerObject.GetComponent<PlayerHealth>();
                player.ResetHealth();
                var bossObject = UnityEngine.Object.Instantiate(sourceBoss.gameObject);
                SceneManager.MoveGameObjectToScene(bossObject, preview);
                var boss = bossObject.GetComponent<BossSlamAttack>();
                var health = bossObject.GetComponent<EnemyHealth>();
                health.ResetHealth();
                bossObject.GetComponent<BossChase>().SetTarget(player.transform);
                var effectObject = UnityEngine.Object.Instantiate(sourceEffect.gameObject);
                SceneManager.MoveGameObjectToScene(effectObject, preview);
                var effect = effectObject.GetComponent<SlamImpactEffect>();
                effect.SetCamera(null);
                boss.Bind(player, effect);
                boss.ResetAttack();

                player.transform.position = boss.ContactPoint;
                var effectsBefore = effect.ImpactCount;
                Require(boss.BeginAttack() && effect.IsWarningVisible, "공격 시작 시 예고가 보이지 않습니다.");
                var locked = boss.LockedPoint;
                boss.Advance(boss.TimeToImpact * 0.5f);
                Require(player.CurrentHealth == player.MaxHealth && effect.ImpactCount == effectsBefore,
                    "내려찍기 전에 피해나 임팩트가 발생합니다.");
                player.transform.position += Vector3.right * (boss.DamageRadius + player.HitRadius + 1f);
                boss.Advance(boss.TimeToImpact * 0.5f + 0.001f);
                Require(boss.Phase == SlamPhase.Impact && effect.ImpactCount == effectsBefore + 1,
                    "접촉 포즈와 임팩트 타이밍이 일치하지 않습니다.");
                Require(player.CurrentHealth == player.MaxHealth && boss.LockedPoint == locked && !effect.IsWarningVisible,
                    "피했는데 피해를 받거나 예고가 학생을 따라 움직입니다.");

                boss.ResetAttack();
                player.transform.position = boss.ContactPoint;
                effectsBefore = effect.ImpactCount;
                boss.BeginAttack();
                boss.Advance(boss.TimeToImpact + 0.001f);
                Require(player.CurrentHealth == player.MaxHealth - boss.Damage, "원 안의 학생에게 적중 피해가 들어가지 않습니다.");
                boss.Advance(0.05f);
                Require(player.CurrentHealth == player.MaxHealth - boss.Damage && effect.ImpactCount == effectsBefore + 1,
                    "접촉 포즈를 유지하는 동안 피해 또는 임팩트가 중복 발생합니다.");

                boss.ResetAttack();
                player.ResetHealth();
                boss.BeginAttack();
                effectsBefore = effect.ImpactCount;
                health.ApplyDamage(int.MaxValue);
                boss.Advance(10f);
                Require(player.CurrentHealth == player.MaxHealth && effect.ImpactCount == effectsBefore && !effect.IsWarningVisible,
                    "쓰러진 보스의 공격이 뒤늦게 적중합니다.");
                health.ResetHealth();
                player.ApplyDamage(int.MaxValue);
                Require(!player.IsAlive && !playerObject.GetComponent<PlayerMovement>().enabled
                    && !playerObject.GetComponent<PencilAutoAttack>().enabled, "학생 패배 후 이동이나 발사가 계속됩니다.");
                player.ResetHealth();
                boss.ResetAttack();
                Require(player.IsAlive && playerObject.GetComponent<PlayerMovement>().enabled
                    && playerObject.GetComponent<PencilAutoAttack>().enabled && !effect.IsWarningVisible,
                    "재도전 시 체력·조작·예고가 복구되지 않습니다.");

                Debug.Log("[BossSlamPrototype] PASS: 준비 중 무피해, 고정 예고, 이동 회피, 접촉 순간 1회 적중·임팩트, 사망 취소, 패배·재도전 검증 통과.");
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
