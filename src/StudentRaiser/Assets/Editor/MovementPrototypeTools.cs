using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser.EditorTools
{
    public static class MovementPrototypeTools
    {
        private const string ScenePath = "Assets/Scenes/MovementPrototype.unity";

        [MenuItem("Student Raiser/Open Movement Prototype")]
        public static void OpenScene()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Student Raiser/Verify Movement Prototype")]
        public static void Verify()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("이동 검증은 Play를 종료한 뒤 실행하세요.");
                return;
            }

            var source = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
            var sourceCamera = UnityEngine.Object.FindAnyObjectByType<PortraitArenaCamera>();
            if (source == null || sourceCamera == null || source.Arena == null)
            {
                Debug.LogError("Student Raiser > Open Movement Prototype으로 이동 장면을 먼저 여세요.");
                return;
            }

            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var player = UnityEngine.Object.Instantiate(source.gameObject);
                SceneManager.MoveGameObjectToScene(player, preview);
                var movement = player.GetComponent<PlayerMovement>();
                var start = movement.Arena.bounds.center;
                var directions = new[]
                {
                    Vector2.right, Vector2.left, Vector2.up, Vector2.down,
                    new Vector2(1f, 1f), new Vector2(-1f, 1f),
                    new Vector2(1f, -1f), new Vector2(-1f, -1f)
                };

                foreach (var rate in new[] { 30, 60, 120 })
                foreach (var direction in new[] { Vector2.right, new Vector2(1f, 1f) })
                {
                    player.transform.position = start;
                    for (var frame = 0; frame < rate / 2; frame++) movement.Move(direction, 1f / rate);
                    Require(Mathf.Abs(Vector3.Distance(start, player.transform.position) - movement.MoveSpeed * 0.5f) < 0.001f,
                        "프레임 속도 또는 대각선 방향에 따라 이동 속도가 달라집니다.");
                }

                foreach (var direction in directions)
                {
                    player.transform.position = start;
                    movement.Move(direction, 100f);
                    var body = player.GetComponent<SpriteRenderer>().bounds;
                    var floor = movement.Arena.bounds;
                    Require(body.min.x >= floor.min.x && body.max.x <= floor.max.x
                            && body.min.y >= floor.min.y && body.max.y <= floor.max.y,
                        "학생이 전투장 경계를 벗어났습니다.");
                }

                player.transform.position = start;
                movement.Move(Vector2.zero, 1f);
                Require(Vector3.Distance(start, player.transform.position) < 0.001f, "입력이 없어도 학생이 움직입니다.");
                Require(player.transform.childCount == 1, "학생의 연필 참조를 확인하세요.");
                var pencil = player.transform.GetChild(0);
                var pencilStart = pencil.position;
                movement.Move(Vector2.up, 0.25f);
                Require(Vector3.Distance(pencil.position - pencilStart, player.transform.position - start) < 0.001f,
                    "연필이 학생과 함께 이동하지 않습니다.");

                var cameraObject = UnityEngine.Object.Instantiate(sourceCamera.gameObject);
                SceneManager.MoveGameObjectToScene(cameraObject, preview);
                var camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                var fitter = cameraObject.GetComponent<PortraitArenaCamera>();
                var bounds = movement.Arena.bounds;
                foreach (var aspect in new[] { 9f / 16f, 9f / 20f, 3f / 4f })
                {
                    camera.aspect = aspect;
                    fitter.FitToArena();
                    foreach (var corner in new[]
                             {
                                 new Vector3(bounds.min.x, bounds.min.y, 0f),
                                 new Vector3(bounds.max.x, bounds.max.y, 0f)
                             })
                    {
                        var point = camera.WorldToViewportPoint(corner);
                        Require(point.z > 0f && point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f,
                            "화면 비율을 바꿨을 때 전투장이 잘립니다.");
                    }
                }

                Debug.Log("[MovementPrototype] PASS: 30/60/120fps, 대각선 속도, 8방향 경계, 정지, 연필 동행, 9:16/9:20/3:4 카메라 검증 통과.");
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
