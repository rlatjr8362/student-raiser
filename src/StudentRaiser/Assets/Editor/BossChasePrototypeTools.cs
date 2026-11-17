using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser.EditorTools
{
    public static class BossChasePrototypeTools
    {
        [MenuItem("Student Raiser/Open Boss Chase Prototype")]
        public static void OpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Play를 종료한 뒤 보스 추격 장면을 여세요.");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene("Assets/Scenes/BossChasePrototype.unity");
        }

        [MenuItem("Student Raiser/Verify Boss Chase Prototype")]
        public static void Verify()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("보스 추격 검증은 Play를 종료한 뒤 실행하세요.");
                return;
            }
            var sourcePlayer = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
            var sourceBoss = UnityEngine.Object.FindAnyObjectByType<BossChase>();
            var sourceCamera = UnityEngine.Object.FindAnyObjectByType<PlayerFollowCamera>();
            var sourceFloor = UnityEngine.Object.FindAnyObjectByType<EndlessClassroomFloor>();
            if (sourcePlayer == null || sourceBoss == null || sourceCamera == null || sourceFloor == null)
            {
                Debug.LogError("Student Raiser > Open Boss Chase Prototype으로 추격 장면을 먼저 여세요.");
                return;
            }

            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var player = UnityEngine.Object.Instantiate(sourcePlayer.gameObject);
                SceneManager.MoveGameObjectToScene(player, preview);
                var movement = player.GetComponent<PlayerMovement>();
                var start = player.transform.position;
                foreach (var direction in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
                {
                    player.transform.position = start;
                    movement.Move(direction, 50f);
                    Require(Mathf.Abs(Vector3.Distance(start, player.transform.position) - movement.MoveSpeed * 50f) < 0.01f,
                        "옛 교실 경계에 이동이 막힙니다.");
                }
                player.transform.position = start;

                var boss = UnityEngine.Object.Instantiate(sourceBoss.gameObject);
                SceneManager.MoveGameObjectToScene(boss, preview);
                var health = boss.GetComponent<EnemyHealth>();
                health.ResetHealth();
                var renderer = boss.GetComponent<SpriteRenderer>();
                Require(renderer.sprite != null && renderer.sprite.texture.width > 1000,
                    "보스 PNG가 Sprite로 연결되지 않았습니다.");
                Require(health.HitBounds.size.x < renderer.bounds.size.x,
                    "보스의 판정이 체인과 철구까지 포함합니다.");
                var chase = boss.GetComponent<BossChase>();
                chase.SetTarget(player.transform);
                var before = Vector3.Distance(boss.transform.position, chase.PursuitPoint);
                chase.Advance(0.25f);
                Require(Vector3.Distance(boss.transform.position, chase.PursuitPoint) < before,
                    "보스가 학생 쪽으로 이동하지 않습니다.");
                chase.Advance(100f);
                Require(Mathf.Abs(Vector3.Distance(boss.transform.position, chase.PursuitPoint) - chase.StoppingDistance) < 0.01f,
                    "보스가 학생을 지나치거나 겹칩니다.");
                health.ApplyDamage(int.MaxValue);
                var stopped = boss.transform.position;
                player.transform.position += Vector3.right * 10f;
                chase.Advance(1f);
                Require(Vector3.Distance(stopped, boss.transform.position) < 0.001f,
                    "쓰러진 보스가 계속 추격합니다.");
                health.ResetHealth();
                chase.RestartPursuit();
                Require(Vector3.Distance(player.transform.position, boss.transform.position) < 8f,
                    "재연습 시 보스가 학생 근처에 돌아오지 않습니다.");

                var cameraObject = UnityEngine.Object.Instantiate(sourceCamera.gameObject);
                SceneManager.MoveGameObjectToScene(cameraObject, preview);
                var camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                var follow = cameraObject.GetComponent<PlayerFollowCamera>();
                follow.Follow(player.transform);
                follow.RefreshView();
                var cameraStart = camera.transform.position;
                player.transform.position += new Vector3(300f, -250f, 0f);
                follow.RefreshView();
                Require(Vector3.Distance(camera.transform.position - cameraStart, new Vector3(300f, -250f, 0f)) < 0.01f,
                    "카메라가 학생 이동을 따라가지 않습니다.");

                var floorObject = UnityEngine.Object.Instantiate(sourceFloor.gameObject);
                SceneManager.MoveGameObjectToScene(floorObject, preview);
                var floor = floorObject.GetComponent<EndlessClassroomFloor>();
                floor.SetCamera(camera);
                foreach (var aspect in new[] { 9f / 16f, 9f / 20f })
                {
                    camera.aspect = aspect;
                    follow.RefreshView();
                    floor.RefreshTiles();
                    var count = floor.TileCount;
                    Require(count > 0, "반복 바닥이 생성되지 않습니다.");
                    player.transform.position += new Vector3(-1500f, 1100f, 0f);
                    follow.RefreshView();
                    floor.RefreshTiles();
                    Require(floor.TileCount == count, "이동할 때마다 바닥 오브젝트 수가 증가합니다.");
                    var coverage = new Bounds();
                    var first = true;
                    foreach (var tile in floorObject.GetComponentsInChildren<SpriteRenderer>())
                    {
                        if (!tile.enabled) continue;
                        if (first) { coverage = tile.bounds; first = false; }
                        else coverage.Encapsulate(tile.bounds);
                    }
                    var min = camera.WorldToViewportPoint(coverage.min);
                    var max = camera.WorldToViewportPoint(coverage.max);
                    Require(min.x <= 0f && min.y <= 0f && max.x >= 1f && max.y >= 1f,
                        "먼 거리로 이동하거나 화면 비율을 바꿨을 때 배경 끝이 보입니다.");
                }
                Debug.Log("[BossChasePrototype] PASS: 무제한 이동, 보스 이미지·몸통 판정, 추격·정지·재연습, 카메라 추적, 9:16/9:20 반복 바닥 검증 통과.");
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
