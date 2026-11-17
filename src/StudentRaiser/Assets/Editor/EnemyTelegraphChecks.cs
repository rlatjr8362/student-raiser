using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser.EditorTools
{
    public static class EnemyTelegraphChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static int checks;
        private static string output;

        [MenuItem("Tools/Student Raiser/이펙트/적 공격 통합 검증")]
        public static void Verify()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Play를 종료한 뒤 적 공격 통합 검증을 실행하세요."); return; }
            checks = 0;
            output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/enemy-telegraphs"));
            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/SurvivalMobSequenceTest.unity");
            try
            {
                var director = Find<SurvivalWaveDirector>(scene);
                var follow = Find<PlayerFollowCamera>(scene);
                var camera = follow.GetComponent<Camera>();
                camera.scene = scene;
                camera.aspect = 450f / 800f;
                foreach (var effect in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SlamImpactEffect>(true))) effect.SetCamera(null);
                director.RestartRun();
                director.Player.transform.position = Vector3.zero;
                follow.RefreshView();
                foreach (var mob in director.GetComponentsInChildren<SurvivalMob>()) director.Recycle(mob, false);
                foreach (var role in new[] { "Charger", "Ranged" })
                {
                    var mob = Spawn(director, role);
                    var duration = role == "Charger" ? .74f : .92f;
                    Check((bool)Call(mob, "TryBeginSpecial", 1f, Vector2.zero, Vector2.zero, 2.5f), role + " begins");
                    var surface = Field<EnemyAttackTelegraph>(mob, "attackOutline");
                    Check(surface.IsVisible, role + " visible");
                    Check(Mathf.Abs(surface.Radius - (role == "Charger" ? .48f : .86f)) < .001f, role + " damage width");
                    var position = surface.transform.position;
                    var scale = surface.transform.localScale;
                    director.Player.transform.position = new Vector3(0f, -2.5f);
                    Call(mob, "AdvanceAttack", duration * .55f, (Vector2)director.Player.transform.position);
                    Check(surface.transform.position == position && surface.transform.localScale == scale, role + " locked boundary");
                    Capture(scene, camera, role + "-warning");
                    Call(mob, "AdvanceAttack", 0f, (Vector2)director.Player.transform.position);
                    Check(surface.IsVisible, role + " zero delta preserves warning");
                    var hp = director.Player.CurrentHealth;
                    Call(mob, "AdvanceAttack", duration * .46f, (Vector2)director.Player.transform.position);
                    if (role == "Charger") Call(mob, "AdvanceAttack", .1f, (Vector2)director.Player.transform.position);
                    Check(director.Player.CurrentHealth == hp, role + " safe position avoids attack");
                    Capture(scene, camera, role + "-impact");
                    director.Recycle(mob, false);
                    Check(!surface.IsVisible, role + " pool clears warning");
                    director.Player.transform.position = Vector3.zero;
                }
                director.PreviewMiniBossNow();
                var slam = director.CurrentBoss.GetComponent<BossSlamAttack>();
                Check(slam != null && slam.BeginAttack(), "David starts");
                slam.Advance(slam.TimeToImpact * .65f);
                Capture(scene, camera, "David-warning");
                director.CurrentBoss.ApplyDamage(int.MaxValue); director.SynchronizeBossPhase();
                Check(!Find<SlamImpactEffect>(scene).IsWarningVisible, "David death clears warning");
                var marble = director.CurrentBoss.GetComponent<MarbleEruptionAttack>();
                Check(marble != null && marble.BeginAttack(), "Marble starts");
                var marblePoint = marble.LockedTarget(0);
                director.Player.transform.position = marble.LockedEscapePoint;
                marble.Advance(marble.TimeToFirstEruption * .65f);
                Check(marble.LockedTarget(0) == marblePoint, "Marble target fixed");
                Capture(scene, camera, "Marble-warning");
                marble.Advance(marble.TimeToFirstEruption * .35f + .04f);
                Check(marble.ImpactCount == 1, "Marble impact timing");
                Capture(scene, camera, "Marble-impact");
                director.CurrentBoss.ApplyDamage(int.MaxValue); director.SynchronizeBossPhase();
                Check(!marble.IsCasting, "Marble death cancels");
                director.Player.transform.position = Vector3.zero;
                var nuclear = director.CurrentBoss.GetComponent<OppenheimerCriticalChainAttack>();
                Check(nuclear != null && nuclear.BeginAttack(), "Critical starts");
                director.Player.transform.position = nuclear.LockedEscapePoint;
                nuclear.Advance(nuclear.WarningTime * .65f);
                Capture(scene, camera, "Critical-warning");
                nuclear.Advance(nuclear.WarningTime * .35f + .05f);
                Check(nuclear.ImpactCount == 1, "Critical impact timing");
                Capture(scene, camera, "Critical-impact");
                nuclear.Advance(100f);
                director.Player.transform.position = Vector3.zero;
                Check(nuclear.BeginAttack() && nuclear.TargetCount > 1, "Chain starts multiple targets");
                director.Player.transform.position = nuclear.LockedEscapePoint;
                nuclear.Advance(nuclear.WarningTime + .05f);
                Check(nuclear.ImpactCount == 2, "Chain one impact at a time");
                Capture(scene, camera, "Chain-countdowns");
                director.CurrentBoss.ApplyDamage(int.MaxValue); director.SynchronizeBossPhase();
                Check(!nuclear.IsCasting, "Chain death cancels");
                director.Player.transform.position = Vector3.zero;
                var time = director.CurrentBoss.GetComponent<EinsteinTimeAttack>();
                Check(time != null && time.BeginAttack(), "Time starts");
                director.Player.transform.position = new Vector3(-3f, -3f);
                time.Advance(.6f);
                Capture(scene, camera, "Time-warning");
                var warnings = scene.GetRootGameObjects().Where(r => r.name == "Einstein Fixed Time Paths")
                    .SelectMany(r => r.GetComponentsInChildren<EnemyAttackTelegraph>()).ToArray();
                Check(warnings.Length == 5 && warnings.All(w => Mathf.Abs(w.Radius - .18f) < .001f), "Five true-width time paths");
                var rotation = warnings[0].transform.rotation;
                time.Advance(time.ReturnTime - .6f - .3f);
                Check(warnings.All(w => w.IsVisible), "All return paths visible");
                Check(Quaternion.Angle(rotation, warnings[0].transform.rotation) > 179f, "Return arrows reverse");
                Capture(scene, camera, "Time-rewind-warning");
                time.CancelAttack();
                Check(warnings.All(w => !w.IsVisible), "Time cancellation clears all paths");
                director.RestartRun();
                Check(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyAttackTelegraph>(true)).All(w => !w.IsVisible), "Restart clears all warnings");
                EnemyTelegraphPreviewWindow.CaptureGallery();
                File.WriteAllText(Path.Combine(output, "integration-checks.txt"), $"PASS {checks} current-project Unity integration checks.\n" + Application.dataPath);
                Debug.Log($"[EnemyTelegraphs] PASS {checks} integration checks.");
            }
            catch (Exception exception)
            {
                File.WriteAllText(Path.Combine(output, "integration-checks.txt"), "FAIL\n" + exception);
                Debug.LogException(exception);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static SurvivalMob Spawn(SurvivalWaveDirector director, string role)
        {
            var method = typeof(SurvivalWaveDirector).GetMethod("SpawnMob", Private);
            var parameters = method.GetParameters();
            var args = parameters.Select(p => p.DefaultValue).ToArray();
            args[0] = 1; args[1] = (Vector3?)new Vector3(2.5f, 0);
            var assembly = typeof(SurvivalMob).Assembly;
            var roleType = assembly.GetType("StudentRaiser.ExamMobRole");
            args[2] = Activator.CreateInstance(assembly.GetType("StudentRaiser.SurvivalMobProfile"),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null,
                new object[] { Enum.Parse(roleType, role), 100, 1, 0f, .8f }, null);
            return (SurvivalMob)method.Invoke(director, args);
        }
        private static void Capture(Scene scene, Camera camera, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var floor in root.GetComponentsInChildren<EndlessClassroomFloor>()) { floor.SetCamera(camera); floor.RefreshTiles(); }
            var texture = new RenderTexture(450, 800, 24);
            var pixels = new Texture2D(450, 800, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            try
            {
                camera.targetTexture = texture; camera.Render(); RenderTexture.active = texture;
                pixels.ReadPixels(new Rect(0, 0, 450, 800), 0, 0); pixels.Apply();
                EnemyTelegraphPreviewWindow.SaveTga(pixels, Path.Combine(output, name + ".tga"));
            }
            finally
            {
                camera.targetTexture = previousTarget; RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(texture); UnityEngine.Object.DestroyImmediate(pixels);
            }
        }
        private static T Find<T>(Scene scene) where T : Component
            => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).FirstOrDefault();
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
        private static void Check(bool condition, string label)
        { if (!condition) throw new InvalidOperationException(label); checks++; }
    }
}
