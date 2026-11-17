using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StudentRaiser.EditorTools
{
    public static class ScienceBossPrototypeTools
    {
        [MenuItem("Student Raiser/Test Science Mini Boss Now")]
        public static void PreviewScienceMiniBoss()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("15 Mob Sequence Test를 Play한 뒤 과학 미니보스 확인 메뉴를 사용하세요.");
                return;
            }
            var director = UnityEngine.Object.FindAnyObjectByType<SurvivalWaveDirector>();
            if (director == null || director.ScienceBosses == null || !director.IsRunning) return;
            EnterScienceBosses(director);
        }

        [MenuItem("Student Raiser/Verify Science Bosses")]
        public static void Verify()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("과학 보스 검증은 Play를 종료한 뒤 실행하세요.");
                return;
            }
            var preview = EditorSceneManager.OpenPreviewScene("Assets/Scenes/SurvivalMobSequenceTest.unity");
            try
            {
                SurvivalWaveDirector director = null;
                PlayerFollowCamera camera = null;
                foreach (var root in preview.GetRootGameObjects())
                {
                    if (root.TryGetComponent(out SurvivalWaveDirector found)) director = found;
                    if (root.TryGetComponent(out PlayerFollowCamera foundCamera)) camera = foundCamera;
                    if (root.TryGetComponent(out SlamImpactEffect slam)) slam.SetCamera(null);
                }
                Require(director != null && director.ScienceBosses != null && camera != null, "과학 보스 연결이 없습니다.");
                director.RestartRun();
                director.Player.ApplyDamage(7);
                var health = director.Player.CurrentHealth;
                var count = director.ActiveCount;
                var nextRank = director.NextMobRank;
                EnterScienceBosses(director);
                camera.RefreshView();
                Require(director.Phase == SurvivalPhase.MiniBoss && director.CurrentBossName == "오펜하이머"
                    && director.Player.CurrentHealth == health && director.ActiveCount == count && director.NextMobRank == nextRank,
                    "오펜하이머 순서·남은 체력·잡몹 상태가 잘못되었습니다.");
                var oppenheimer = director.CurrentBoss.GetComponent<OppenheimerCriticalChainAttack>();
                Require(oppenheimer != null, "오펜하이머 공격 컴포넌트가 없습니다.");
                var criticalSettings = new SerializedObject(oppenheimer);
                criticalSettings.FindProperty("randomizePattern").boolValue = false;
                criticalSettings.ApplyModifiedPropertiesWithoutUndo();
                Require(oppenheimer.BeginAttack() && oppenheimer.TargetCount == 1,
                    "오펜하이머의 임계점 시전 연결이 잘못되었습니다.");
                var locked = oppenheimer.LockedTarget(0);
                director.Player.transform.position += Vector3.down * 2f;
                oppenheimer.Advance(oppenheimer.WarningTime - .01f);
                Require(oppenheimer.ImpactCount == 0 && oppenheimer.LockedTarget(0) == locked,
                    "임계점이 예고 전에 폭발하거나 위치가 따라 움직입니다.");
                oppenheimer.Advance(.02f);
                Require(oppenheimer.ImpactCount == 1 && director.Player.CurrentHealth == health,
                    "임계점을 회피했는데 피해를 받았습니다.");
                oppenheimer.Advance(100f);
                camera.RefreshView();
                Require(oppenheimer.CompletedCasts == 1 && oppenheimer.BeginAttack() && oppenheimer.TargetCount == 3,
                    "연쇄 반응의 세 구체가 연결되지 않았습니다.");
                director.Player.transform.position += Vector3.down * 2f;
                oppenheimer.Advance(oppenheimer.WarningTime + .01f);
                Require(oppenheimer.ImpactCount == 2, "연쇄 반응이 동시에 폭발합니다.");
                oppenheimer.Advance(.7f);
                Require(oppenheimer.ImpactCount == 3, "두 번째 연쇄 폭발 시점이 잘못되었습니다.");
                oppenheimer.Advance(.7f);
                Require(oppenheimer.ImpactCount == 4 && director.Player.CurrentHealth == health,
                    "세 번째 연쇄 폭발 또는 회피가 잘못되었습니다.");
                oppenheimer.Advance(100f);
                criticalSettings.FindProperty("randomizePattern").boolValue = true;
                criticalSettings.ApplyModifiedPropertiesWithoutUndo();
                for (var cast = 0; cast < 2; cast++)
                {
                    camera.RefreshView();
                    Require(oppenheimer.BeginAttack() && (cast == 0 ? oppenheimer.TargetCount == 1
                        : oppenheimer.TargetCount > 1 && oppenheimer.TargetCount <= 5),
                        "단일 임계점과 무작위 연쇄 폭발의 교대가 잘못되었습니다.");
                    var targets = new Vector2[oppenheimer.TargetCount];
                    for (var i = 0; i < targets.Length; i++) targets[i] = oppenheimer.LockedTarget(i);
                    director.Player.transform.position = oppenheimer.LockedEscapePoint;
                    var impacts = oppenheimer.ImpactCount;
                    oppenheimer.Advance(oppenheimer.WarningTime - .01f);
                    Require(oppenheimer.ImpactCount == impacts, "무작위 구체가 예고 전에 폭발합니다.");
                    for (var i = 0; i < targets.Length; i++)
                        Require(oppenheimer.LockedTarget(i) == targets[i], "무작위 구체가 학생을 따라 움직입니다.");
                    oppenheimer.Advance(.02f);
                    Require(oppenheimer.ImpactCount == impacts + 1, "무작위 구체가 동시에 폭발합니다.");
                    if (cast == 0)
                    {
                        oppenheimer.Advance(100f);
                        Require(director.Player.CurrentHealth == health, "무작위 임계점의 탈출 지점이 안전하지 않습니다.");
                    }
                }
                // Defeat the boss while random chain impacts are still queued.
                var beforeCancel = oppenheimer.ImpactCount;
                director.CurrentBoss.ApplyDamage(int.MaxValue);
                director.SynchronizeBossPhase();
                oppenheimer.Advance(100f);
                Require(!oppenheimer.IsCasting && director.Phase == SurvivalPhase.Boss && director.CurrentBossName == "아인슈타인"
                    && director.Player.CurrentHealth == health && oppenheimer.ImpactCount == beforeCancel,
                    "무작위 연쇄 공격 취소·아인슈타인 전환이 잘못되었습니다.");
                var einstein = director.CurrentBoss.GetComponent<EinsteinTimeAttack>();
                Require(einstein != null && einstein.BeginAttack(), "아인슈타인 시간 기술이 연결되지 않았습니다.");
                director.Player.transform.position += Vector3.right * 20f;
                einstein.Advance(.8f);
                Require(einstein.HitCount == 0, "시간차 탄환이 준비 중 피해를 줍니다.");
                einstein.Advance(einstein.ReturnTime + .01f);
                Require(einstein.IsRewinding && einstein.SkillName == "시간 되감기" && director.Player.CurrentHealth == health,
                    "되감기 단계 또는 고정 탄환 경로 회피가 잘못되었습니다.");
                einstein.Advance(100f);
                Require(!einstein.IsCasting && einstein.CompletedCasts == 1 && einstein.HitCount == 0,
                    "되감은 탄환이 종료되지 않거나 회피한 학생을 맞힙니다.");
                einstein.ResetAttack();
                einstein.BeginAttack();
                director.Player.ApplyDamage(int.MaxValue);
                einstein.Advance(100f);
                director.Advance(0f);
                Require(director.Phase == SurvivalPhase.Defeat && !einstein.IsCasting && director.ActiveCount == 0,
                    "학생 패배 후 탄환 또는 잡몹이 남습니다.");
                director.RestartRun();
                Require(director.ScienceBosses.Phase == ScienceBossPhase.Dormant && director.Elapsed == 0d,
                    "재도전 시 보스 순서와 시간이 초기화되지 않습니다.");
                EnterScienceBosses(director);
                director.CurrentBoss.ApplyDamage(int.MaxValue); director.SynchronizeBossPhase();
                director.CurrentBoss.ApplyDamage(int.MaxValue); director.SynchronizeBossPhase();
                Require(director.Phase == SurvivalPhase.Victory && director.ActiveCount == 0,
                    "아인슈타인을 처치한 뒤 최종 승리하지 않습니다.");
                Debug.Log("[ScienceBosses] PASS: 네 보스 순서·체력/잡몹 유지·임계점·기존/무작위 연쇄 반응·시간차 탄환·되감기·취소·재도전·최종 승리.");
            }
            catch (Exception exception) { Debug.LogException(exception); }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void EnterScienceBosses(SurvivalWaveDirector director)
        {
            if (director.Phase == SurvivalPhase.Waves) director.PreviewMiniBossNow();
            for (var i = 0; i < 2 && !director.ScienceBosses.HasStarted && director.CurrentBoss != null; i++)
            {
                director.CurrentBoss.ApplyDamage(int.MaxValue);
                director.SynchronizeBossPhase();
            }
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
