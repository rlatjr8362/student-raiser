using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StudentRaiser.EditorTools
{
    public static class MarbleEruptionPrototypeTools
    {
        [MenuItem("Student Raiser/Verify Marble Eruption")]
        public static void Verify() { RunVerification(); }

        public static bool RunVerification()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("대리석 솟구침 검증은 Play를 종료한 뒤 실행하세요.");
                return false;
            }
            var preview = EditorSceneManager.OpenPreviewScene(MichelangeloEncounterTools.ScenePath);
            try
            {
                DavidMichelangeloEncounter encounter = null;
                MarbleEruptionEffect effect = null;
                PlayerFollowCamera camera = null;
                foreach (var root in preview.GetRootGameObjects())
                {
                    if (root.TryGetComponent(out DavidMichelangeloEncounter found)) encounter = found;
                    if (root.TryGetComponent(out MarbleEruptionEffect foundEffect)) effect = foundEffect;
                    if (root.TryGetComponent(out PlayerFollowCamera foundCamera)) camera = foundCamera;
                    if (root.TryGetComponent(out SlamImpactEffect slam)) slam.SetCamera(null);
                }
                Require(encounter != null && effect != null && effect.HasAssets && camera != null, "장면·효과 이미지 연결이 누락되었습니다.");
                EnterMichelangelo(encounter, camera);
                var player = encounter.Player;
                var boss = encounter.CurrentEnemy;
                var skill = encounter.CurrentMarbleAttack;
                Require(skill != null && boss.GetComponent<BossSlamAttack>() == null,
                    "미켈란젤로에게 전용 스킬 대신 철구 공격이 연결되었습니다.");
                var skillSettings = new SerializedObject(skill);
                skillSettings.FindProperty("randomizePattern").boolValue = false;
                skillSettings.ApplyModifiedPropertiesWithoutUndo();
                var initialHealth = player.CurrentHealth;
                Require(skill.BeginAttack() && skill.TargetCount == 1 && effect.VisibleCount == 1,
                    "첫 시전은 한 곳의 균열만 예고해야 합니다.");
                var locked = skill.LockedTarget(0);
                player.transform.position += Vector3.down * 2f;
                skill.Advance(skill.TimeToFirstEruption - 0.01f);
                Require(player.CurrentHealth == initialHealth && skill.ImpactCount == 0 && skill.LockedTarget(0) == locked,
                    "예고 중 피해가 발생하거나 위치가 학생을 따라갑니다.");
                skill.Advance(0.1f);
                Require(player.CurrentHealth == initialHealth && skill.ImpactCount == 1,
                    "균열에서 빠져나온 학생이 피해를 받았습니다.");
                var risingFound = false;
                foreach (var sprite in effect.GetComponentsInChildren<SpriteRenderer>())
                    if (sprite.name == "Rising Marble")
                        risingFound |= sprite.enabled && sprite.maskInteraction == SpriteMaskInteraction.VisibleInsideMask
                            && sprite.transform.localPosition.y < 0f && sprite.transform.localPosition.y > -3.4f;
                Require(risingFound, "기둥이 바닥 마스크 아래에서 위로 이동하지 않습니다.");
                skill.Advance(20f);
                Require(skill.CompletedCasts == 1 && effect.VisibleCount == 0, "첫 공격 후 효과가 남습니다.");
                camera.RefreshView();
                Require(skill.BeginAttack() && skill.TargetCount == 1, "두 번째 시전까지는 한 곳이어야 합니다.");
                player.transform.position += Vector3.down * 2f;
                skill.Advance(20f);
                camera.RefreshView();
                Require(skill.BeginAttack() && skill.TargetCount == 3 && effect.VisibleCount == 3,
                    "세 번째 시전부터 세 곳을 예고하지 않습니다.");
                var first = skill.LockedTarget(0);
                var second = skill.LockedTarget(1);
                var third = skill.LockedTarget(2);
                player.transform.position += Vector3.down * 2f;
                var beforeTriple = skill.ImpactCount;
                skill.Advance(skill.TimeToFirstEruption + 0.01f);
                Require(skill.ImpactCount == beforeTriple + 1 && skill.LockedTarget(0) == first
                    && skill.LockedTarget(1) == second && skill.LockedTarget(2) == third,
                    "세 기둥이 동시에 적중하거나 위치가 바뀝니다.");
                skill.Advance(0.65f);
                Require(skill.ImpactCount == beforeTriple + 2, "두 번째 기둥 순서가 잘못되었습니다.");
                skill.Advance(0.65f);
                Require(skill.ImpactCount == beforeTriple + 3 && player.CurrentHealth == initialHealth,
                    "세 번째 기둥 순서 또는 빈 방향으로의 회피가 잘못되었습니다.");

                skill.ResetAttack();
                camera.RefreshView();
                Require(skill.BeginAttack(), "피격 검증용 시전을 시작할 수 없습니다.");
                skill.Advance(skill.TimeToFirstEruption + 0.01f);
                Require(player.CurrentHealth == initialHealth - skill.Damage, "균열에 남아 있는 학생에게 피해가 들어가지 않습니다.");
                skill.Advance(0.05f);
                Require(player.CurrentHealth == initialHealth - skill.Damage, "솟는 동안 피해가 중복됩니다.");
                skill.ResetAttack();
                skill.BeginAttack();
                var impactsBeforeDeath = skill.ImpactCount;
                boss.ApplyDamage(int.MaxValue);
                skill.Advance(100f);
                Require(skill.ImpactCount == impactsBeforeDeath && effect.VisibleCount == 0 && !skill.IsCasting,
                    "보스 사망 후 예약된 기둥이 솟습니다.");
                encounter.Advance(0f);
                Require(encounter.Phase == DavidMichelangeloPhase.Victory, "스킬 취소 후 최종 승리가 누락되었습니다.");
                EnterMichelangelo(encounter, camera);
                skill = encounter.CurrentMarbleAttack;
                skill.BeginAttack();
                player.ApplyDamage(int.MaxValue);
                skill.Advance(100f);
                encounter.Advance(0f);
                Require(encounter.Phase == DavidMichelangeloPhase.Defeat && effect.VisibleCount == 0
                    && skill.ImpactCount == 0 && !skill.enabled, "학생 패배 후 기둥·피해가 남습니다.");
                EnterMichelangelo(encounter, camera);
                skill = encounter.CurrentMarbleAttack;
                Require(skill.CompletedCasts == 0 && skill.BeginAttack() && skill.TargetCount == 1,
                    "재도전 시 첫 단일 공격으로 복구되지 않습니다.");
                skillSettings.FindProperty("randomizePattern").boolValue = true;
                skillSettings.ApplyModifiedPropertiesWithoutUndo();
                skill.ResetAttack();
                var randomHealth = player.CurrentHealth;
                for (var cast = 0; cast < 3; cast++)
                {
                    camera.RefreshView();
                    Require(skill.BeginAttack() && (cast < 2 ? skill.TargetCount == 1
                        : skill.TargetCount >= 1 && skill.TargetCount <= 5)
                        && effect.VisibleCount == skill.TargetCount, "무작위 기둥 또는 단일 준비 단계가 잘못되었습니다.");
                    var targets = new Vector2[skill.TargetCount];
                    for (var i = 0; i < targets.Length; i++) targets[i] = skill.LockedTarget(i);
                    player.transform.position = skill.LockedEscapePoint;
                    var previousImpacts = skill.ImpactCount;
                    skill.Advance(skill.TimeToFirstEruption - .01f);
                    Require(skill.ImpactCount == previousImpacts, "무작위 공격이 예고 종료 전에 피해를 줍니다.");
                    for (var i = 0; i < targets.Length; i++)
                        Require(skill.LockedTarget(i) == targets[i], "무작위 예고가 학생을 따라 이동합니다.");
                    skill.Advance(100f);
                    Require(skill.ImpactCount == previousImpacts + targets.Length && player.CurrentHealth == randomHealth
                        && effect.VisibleCount == 0, "무작위 공격의 횟수·탈출 공간·효과 정리가 잘못되었습니다.");
                }
                Debug.Log("[MarbleEruption] PASS: 기존 3연속 및 무작위 5연속, 이미지·바닥 마스크·고정 예고·순차 1회 피해·탈출 공간·사망 취소·재도전 검증 통과.");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return false;
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void EnterMichelangelo(DavidMichelangeloEncounter encounter, PlayerFollowCamera camera)
        {
            encounter.RestartEncounter();
            encounter.CurrentEnemy.ApplyDamage(int.MaxValue);
            encounter.Advance(0f);
            encounter.Advance(1f);
            camera.RefreshView();
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
