using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser.EditorTools
{
    [InitializeOnLoad]
    public static class WorkspaceSetup
    {
        private const string ScenePath = "Assets/Scenes/BattlePrototype.unity";

        static WorkspaceSetup()
        {
            EditorApplication.delayCall += PrepareIfMissing;
        }

        [MenuItem("Student Raiser/Prepare Development Scene")]
        public static void Configure()
        {
            if (File.Exists(ScenePath))
            {
                Debug.Log("StudentRaiser: existing development scene was preserved.");
                return;
            }

            EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;
            EditorSettings.serializationMode = SerializationMode.ForceText;
            PlayerSettings.productName = "Student Raiser";
            PlayerSettings.companyName = "StudentRaiser";
            PlayerSettings.defaultScreenWidth = 450;
            PlayerSettings.defaultScreenHeight = 800;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Art/Placeholders");
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 8f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.10f, 0.16f, 0.14f);
            cameraObject.AddComponent<AudioListener>();

            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var pixels = new Color[256];
            for (var i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            texture.SetPixels(pixels);
            texture.Apply();
            texture.filterMode = FilterMode.Point;
            AssetDatabase.CreateAsset(texture, "Assets/Art/Placeholders/WhiteTexture.asset");
            var sprite = Sprite.Create(texture, new Rect(0, 0, 16, 16), Vector2.one * 0.5f, 16f);
            sprite.name = "DevelopmentSquare";
            AssetDatabase.CreateAsset(sprite, "Assets/Art/Placeholders/DevelopmentSquare.asset");

            AddMarker("Classroom Floor", sprite, Vector2.zero, new Vector2(8.5f, 14.5f), new Color(0.20f, 0.28f, 0.23f), -10);
            var player = AddMarker("Student - Player Placeholder", sprite, new Vector2(0f, -3.6f), new Vector2(0.65f, 0.85f), new Color(0.93f, 0.75f, 0.34f), 2);
            player.AddComponent<GameBootstrap>();
            AddMarker("David Statue - Boss Placeholder", sprite, new Vector2(0f, 3.2f), new Vector2(1.7f, 2.2f), new Color(0.80f, 0.82f, 0.76f), 1);
            AddMarker("Pencil Placeholder", sprite, new Vector2(0.48f, -3.35f), new Vector2(0.13f, 0.5f), new Color(0.97f, 0.88f, 0.57f), 3);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("StudentRaiser: portrait 2D workspace and BattlePrototype scene prepared successfully.");
        }

        private static void PrepareIfMissing()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(ScenePath)) return;
            Configure();
        }

        private static GameObject AddMarker(string name, Sprite sprite, Vector2 position, Vector2 size, Color color, int order)
        {
            var marker = new GameObject(name);
            marker.transform.position = position;
            marker.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = marker.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return marker;
        }
    }
}