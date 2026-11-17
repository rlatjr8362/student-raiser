using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StudentRaiser.EditorTools
{
    public static class SurvivalMobSequenceTestTools
    {
        private const string ScenePath = "Assets/Scenes/SurvivalMobSequenceTest.unity";

        [MenuItem("Student Raiser/Open 15 Mob Sequence Test")]
        public static void OpenScene()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Play를 종료한 뒤 15종 테스트 장면을 여세요."); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Student Raiser/Verify 15 Mob Sequence Test")]
        public static void Verify()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Play를 종료한 뒤 검증을 실행하세요."); return; }
            var preview = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                SurvivalWaveDirector director = null;
                foreach (var root in preview.GetRootGameObjects())
                    if (root.TryGetComponent(out SurvivalWaveDirector found)) director = found;
                Require(director != null && director.IsSequential && director.MobTypeCount == 15 && director.MiniBossAt == 60d,
                    "15종 순차 소환·60초 설정을 확인하세요.");
                var settings = new SerializedObject(director);
                var sprites = settings.FindProperty("mobSprites");
                Require(settings.FindProperty("sequentialSpawnInterval").floatValue == 1f, "소환 간격이 1초가 아닙니다.");
                for (var i = 0; i < 15; i++)
                {
                    var sprite = sprites.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                    Require(sprite != null && AssetDatabase.GetAssetPath(sprite) == $"Assets/Art/Mobs/Mob{i + 1:00}.png",
                        $"{i + 1}번 이미지의 순서 또는 연결을 확인하세요.");
                }

                settings.FindProperty("maximumMobs").intValue = 4;
                settings.ApplyModifiedPropertiesWithoutUndo();
                director.RestartRun();
                var initial = director.GetComponentsInChildren<SurvivalMob>();
                Require(initial.Length == 4 && director.NextMobRank == 5, "처음 1~4번이 소환되지 않습니다.");
                for (var i = 0; i < 4; i++) Require(initial[i].Rank == i + 1, "시작 소환 순서가 틀렸습니다.");
                AdvanceOneSecond(director);
                Require(director.ActiveCount == 4 && director.NextMobRank == 5, "최대 수에 도달했을 때 순서가 건너뜁니다.");
                director.Recycle(initial[0], false);
                AdvanceOneSecond(director);
                Require(initial[0].Rank == 5 && initial[0].IsSpawned && director.CreatedCount == 4,
                    "회수한 몹이 다음 순번으로 재사용되지 않습니다.");

                settings.FindProperty("maximumMobs").intValue = 64;
                settings.ApplyModifiedPropertiesWithoutUndo();
                director.RestartRun();
                foreach (var mob in director.GetComponentsInChildren<SurvivalMob>()) director.Recycle(mob, false);
                // Reuse one slot across two wrap boundaries, including every newly imported image/stat profile.
                for (var spawn = 4; spawn < 34; spawn++)
                {
                    AdvanceOneSecond(director);
                    var mobs = director.GetComponentsInChildren<SurvivalMob>();
                    var expected = spawn % 15 + 1;
                    Require(mobs.Length == 1 && mobs[0].Rank == expected, "1~15 순서 반복이 잘못됐습니다.");
                    Require(mobs[0].Health.MaxHealth == new SurvivalMobProfile(expected).Health
                        && mobs[0].GetComponent<SpriteRenderer>().sprite == sprites.GetArrayElementAtIndex(expected - 1).objectReferenceValue,
                        "순번에 맞는 이미지나 능력치가 적용되지 않습니다.");
                    director.Recycle(mobs[0], false);
                }

                director.RestartRun();
                Require(director.Elapsed == 0d && director.NextMobRank == 5, "재도전 시 시간·순번이 초기화되지 않습니다.");
                director.Advance(59f);
                Require(director.Phase == SurvivalPhase.Waves && director.CurrentBoss == null, "60초 전에 미니보스가 나옵니다.");
                director.TryContactDamage(5);
                var health = director.Player.CurrentHealth;
                director.Advance(1f);
                Require(director.Phase == SurvivalPhase.MiniBoss && director.CurrentBoss != null
                    && director.Player.CurrentHealth == health, "60초 미니보스 등장 또는 기존 체력 유지가 잘못됐습니다.");
                RequireReinforcement(director);
                var nextRank = director.NextMobRank;
                var existingMobs = director.ActiveCount;
                director.CurrentBoss.ApplyDamage(int.MaxValue);
                director.SynchronizeBossPhase();
                Require(director.Phase == SurvivalPhase.Boss && director.CurrentBoss != null
                    && director.NextMobRank == nextRank && director.ActiveCount == existingMobs
                    && director.Player.CurrentHealth == health, "즉시 보스 전환 중 몹·순번·체력이 초기화됩니다.");
                RequireReinforcement(director);
                director.CurrentBoss.ApplyDamage(int.MaxValue);
                director.SynchronizeBossPhase();
                if (director.ScienceBosses != null)
                {
                    Require(director.Phase == SurvivalPhase.MiniBoss && director.CurrentBossName == "오펜하이머"
                        && director.Player.CurrentHealth == health, "오펜하이머 미니보스 전환 또는 체력 유지가 잘못됐습니다.");
                    RequireReinforcement(director);
                    director.CurrentBoss.ApplyDamage(int.MaxValue);
                    director.SynchronizeBossPhase();
                    Require(director.Phase == SurvivalPhase.Boss && director.CurrentBossName == "아인슈타인"
                        && director.Player.CurrentHealth == health, "아인슈타인 보스 전환 또는 체력 유지가 잘못됐습니다.");
                    RequireReinforcement(director);
                    director.CurrentBoss.ApplyDamage(int.MaxValue);
                    director.SynchronizeBossPhase();
                }
                Require(director.Phase == SurvivalPhase.Victory && director.ActiveCount == 0, "보스 처치 후 승리 처리가 잘못됐습니다.");
                director.RestartRun();
                director.Player.ApplyDamage(int.MaxValue);
                director.Advance(0f);
                AdvanceOneSecond(director);
                Require(director.Phase == SurvivalPhase.Defeat && director.ActiveCount == 0, "패배 후에도 몹이 소환됩니다.");
                Debug.Log("[15 Mob Test] PASS: 15종 순서·반복·풀 재사용·최대 수 제한, 60초 미니보스, 즉시 보스, 양쪽 보스전의 잡몹 소환, 승패·재도전.");
            }
            catch (Exception exception) { Debug.LogException(exception); }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void RequireReinforcement(SurvivalWaveDirector director)
        {
            var count = director.ActiveCount;
            var next = director.NextMobRank;
            AdvanceOneSecond(director);
            Require(director.ActiveCount == count + 1 && director.NextMobRank == next % 15 + 1,
                "보스전 중 잡몹 소환이 멈추거나 순서가 바뀝니다.");
        }

        private static void AdvanceOneSecond(SurvivalWaveDirector director)
        {
            for (var i = 0; i < 4; i++) director.Advance(0.25f);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
