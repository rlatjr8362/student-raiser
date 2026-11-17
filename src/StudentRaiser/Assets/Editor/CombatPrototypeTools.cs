using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser.EditorTools
{
    public static class CombatPrototypeTools
    {
        [MenuItem("Student Raiser/Open Auto Attack Prototype")]
        public static void OpenScene()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Scenes/AutoAttackPrototype.unity");
        }

        [MenuItem("Student Raiser/Verify Auto Attack Prototype")]
        public static void Verify()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("자동공격 검증은 Play를 종료한 뒤 실행하세요.");
                return;
            }

            var source = UnityEngine.Object.FindAnyObjectByType<PencilAutoAttack>();
            if (source == null || source.Target == null)
            {
                Debug.LogError("Student Raiser > Open Auto Attack Prototype으로 자동공격 장면을 먼저 여세요.");
                return;
            }

            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var enemyObject = UnityEngine.Object.Instantiate(source.Target.gameObject);
                SceneManager.MoveGameObjectToScene(enemyObject, preview);
                var enemy = enemyObject.GetComponent<EnemyHealth>();
                enemy.ResetHealth();
                Require(enemy.ApplyDamage(-10) == 0 && enemy.CurrentHealth == enemy.MaxHealth, "음수 피해가 체력을 바꿉니다.");
                Require(enemy.ApplyDamage(int.MaxValue) == enemy.MaxHealth && enemy.CurrentHealth == 0 && !enemy.IsAlive,
                    "과도한 피해를 받았을 때 체력 0 또는 사망 처리가 잘못됐습니다.");
                Require(enemy.ApplyDamage(10) == 0, "쓰러진 적이 피해를 다시 받습니다.");
                enemy.ResetHealth();

                var player = UnityEngine.Object.Instantiate(source.gameObject);
                SceneManager.MoveGameObjectToScene(player, preview);
                var attack = player.GetComponent<PencilAutoAttack>();
                attack.SetTarget(enemy);
                var start = player.transform.position;

                player.transform.position += Vector3.right * (attack.AttackRange + 30f);
                Require(attack.Tick(0f) == null, "사거리 밖에서 연필을 발사합니다.");
                player.transform.position = start;
                Require(attack.IsInRange, "시작 위치가 자동공격 사거리 밖입니다.");
                var shot = attack.Tick(0f);
                Require(shot != null && enemy.CurrentHealth == enemy.MaxHealth, "발사 전에 피해를 주거나 연필을 발사하지 않습니다.");
                Require(attack.Tick(0f) == null, "같은 순간에 중복 발사합니다.");
                shot.Advance(1f);
                Require(enemy.CurrentHealth == enemy.MaxHealth - attack.Damage, "연필 적중 피해가 올바르지 않습니다.");
                Require(attack.Tick(attack.AttackInterval * 0.5f) == null, "공격 간격보다 빨리 재발사합니다.");
                var nextShot = attack.Tick(attack.AttackInterval);
                Require(nextShot != null, "공격 간격이 지나도 재발사하지 않습니다.");

                attack.RestartEncounter();
                Require(enemy.CurrentHealth == enemy.MaxHealth && attack.ActiveProjectileCount == 0,
                    "다시 연습 시 적 체력 또는 남은 연필이 초기화되지 않습니다.");
                Require(nextShot == null || nextShot.IsFinished, "이전 연습의 연필이 남아 있습니다.");
                enemy.ApplyDamage(int.MaxValue);
                Require(attack.Tick(10f) == null, "쓰러진 적에게 계속 발사합니다.");

                var center = enemy.AimPoint;
                Require(PencilProjectile.HitsTarget(enemy.HitBounds, center + Vector3.left * 20f,
                    center + Vector3.right * 20f, 0.08f), "빠른 연필이 적을 통과합니다.");
                var offset = Vector3.up * (enemy.HitBounds.extents.y + 2f);
                Require(!PencilProjectile.HitsTarget(enemy.HitBounds, center + offset + Vector3.left * 20f,
                    center + offset + Vector3.right * 20f, 0.08f), "빗나간 연필이 적중합니다.");

                Debug.Log("[AutoAttackPrototype] PASS: 사거리, 발사 간격, 적중 피해, 사망, 재연습 초기화, 빠른 투사체와 빗나감 검증 통과.");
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
