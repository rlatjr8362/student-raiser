using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StudentRaiser.EditorTools
{
    public static class SurvivalWavePrototypeTools
    {
        private const string ScenePath = "Assets/Scenes/SurvivalWavesPrototype.unity";

        [MenuItem("Student Raiser/Open Survival Waves Prototype")]
        public static void OpenScene()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Play를 종료한 뒤 생존 웨이브 장면을 여세요."); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Student Raiser/Test Wave Mini Boss Now")]
        public static void PreviewBoss()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("생존 웨이브를 Play한 뒤 사용하세요."); return; }
            var director = UnityEngine.Object.FindAnyObjectByType<SurvivalWaveDirector>();
            if (director != null) director.PreviewMiniBossNow();
        }

        [MenuItem("Student Raiser/Verify Survival Waves Prototype")]
        public static void Verify()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Play를 종료한 뒤 웨이브 검증을 실행하세요."); return; }
            var preview = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                SurvivalWaveDirector director = null;
                DavidMichelangeloEncounter encounter = null;
                foreach (var root in preview.GetRootGameObjects())
                {
                    if (root.TryGetComponent(out SurvivalWaveDirector found)) director = found;
                    var candidate = root.GetComponent<DavidMichelangeloEncounter>();
                    if (candidate != null) encounter = candidate;
                }
                Require(director != null && encounter != null, "웨이브와 보스 전투의 연결이 없습니다.");
                director.RestartRun();
                Require(director.Phase == SurvivalPhase.Waves && director.ActiveCount == 4 && director.CurrentBoss == null,
                    "시작 몬스터 수 또는 보스 등장 시점이 잘못됐습니다.");
                var player = director.Player;
                var mobs = director.GetComponentsInChildren<SurvivalMob>();
                var mob = mobs[0];
                mob.transform.position = player.transform.position + Vector3.up * 3f;
                var distance = Vector3.Distance(mob.transform.position, player.transform.position);
                mob.Advance(0.1f);
                Require(Vector3.Distance(mob.transform.position, player.transform.position) < distance, "일반몹이 학생을 추격하지 않습니다.");
                var weaponSettings = new SerializedObject(player.GetComponent<PencilAutoAttack>());
                var pencil = weaponSettings.FindProperty("pencil").objectReferenceValue as SpriteRenderer;
                var staleShot = PencilProjectile.Spawn(pencil, mob.Health, 10, 12f, 2f);
                var oldLife = mob.Health.LifeVersion;
                mob.Health.ApplyDamage(int.MaxValue);
                director.Advance(0f);
                Require(director.Kills == 1 && !mob.IsSpawned, "처치한 몹이 회수되지 않습니다.");
                for (var i = 0; i < 6; i++) director.Advance(0.25f);
                Require(mob.IsSpawned && mob.Health.LifeVersion != oldLife && director.CreatedCount == 4,
                    "몬스터를 재사용하지 않거나 생명주기가 초기화되지 않습니다.");
                var health = mob.Health.CurrentHealth;
                staleShot.Advance(1f);
                Require(mob.Health.CurrentHealth == health, "이전 몬스터를 향한 연필이 재사용된 몬스터를 공격합니다.");

                director.TryContactDamage(5);
                director.TryContactDamage(5);
                Require(player.CurrentHealth == player.MaxHealth - 5, "여러 몹의 접촉 피해가 한 번에 중첩됩니다.");
                director.Advance((float)(299d - director.Elapsed));
                Require(director.Phase == SurvivalPhase.Waves, "5분보다 먼저 미니보스가 등장합니다.");
                var remainingHealth = player.CurrentHealth;
                director.Advance(1f);
                Require(director.Phase == SurvivalPhase.MiniBoss && director.CurrentBoss != null
                    && player.CurrentHealth == remainingHealth, "5분 등장 또는 학생 체력 유지가 잘못됐습니다.");
                var targets = new List<EnemyHealth>();
                director.CollectTargets(player.transform.position, 8f, 3, targets);
                Require(targets.Count > 0 && targets[0] == director.CurrentBoss && targets.Count <= 3,
                    "보스 우선 자동 조준이 잘못됐습니다.");
                director.CurrentBoss.ApplyDamage(int.MaxValue);
                encounter.Advance(0f);
                director.SynchronizeBossPhase();
                Require(director.Phase == SurvivalPhase.Boss && director.CurrentBoss != null
                    && encounter.Phase == DavidMichelangeloPhase.Michelangelo && player.CurrentHealth == remainingHealth,
                    "미니보스 처치 직후 보스가 나타나지 않거나 체력이 초기화됩니다.");
                director.CurrentBoss.ApplyDamage(int.MaxValue);
                encounter.Advance(0f);
                director.SynchronizeBossPhase();
                Require(director.Phase == SurvivalPhase.Victory && director.ActiveCount == 0,
                    "최종 보스 처치 후 승리하거나 소환을 멈추지 않습니다.");
                director.RestartRun();
                Require(director.Phase == SurvivalPhase.Waves && director.Elapsed == 0d && director.Kills == 0
                    && director.CurrentBoss == null && player.CurrentHealth == player.MaxHealth, "재도전 초기화가 잘못됐습니다.");
                player.ApplyDamage(int.MaxValue);
                director.Advance(0f);
                Require(director.Phase == SurvivalPhase.Defeat && director.ActiveCount == 0, "패배 후에도 소환이 계속됩니다.");
                Debug.Log("[SurvivalWaves] PASS: 시작·추격, 풀 재사용·이전 연필 무효화, 접촉 피해 제한, 5분 미니보스, 즉시 보스, 체력 유지, 승패·재도전 검증 통과.");
            }
            catch (Exception exception) { Debug.LogException(exception); }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
