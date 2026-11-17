using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser.EditorTools
{
    /// <summary>Renders the production telegraph shader in an isolated preview scene.</summary>
    public sealed class EnemyTelegraphPreviewWindow : EditorWindow
    {
        private PreviewRenderUtility preview;
        private GameObject root;
        private EnemyAttackTelegraph[] samples;
        private float progress = .65f;
        private bool animate = true, impact;
        private double previousTime;
        private readonly string[] labels = { "돌진", "원거리", "석재 · 내려찍기", "임계점 · 연쇄 반응", "시간차 탄환", "시간 되감기" };

        [MenuItem("Tools/Student Raiser/이펙트/적 공격 예고 미리보기 %&t")]
        public static void Open() => GetWindow<EnemyTelegraphPreviewWindow>("적 공격 예고");

        private void OnEnable()
        {
            previousTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        private void EnsurePreview()
        {
            if (preview != null) return;
            preview = new PreviewRenderUtility();
            preview.camera.orthographic = true;
            preview.camera.orthographicSize = 5.2f;
            preview.camera.transform.position = new Vector3(0f, 0f, -10f);
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(.20f, .245f, .22f);
            root = new GameObject("Enemy telegraph preview");
            preview.AddSingleGO(root);
            samples = BuildGallery(root.transform);
        }

        public static EnemyAttackTelegraph[] BuildGallery(Transform parent)
        {
            var samples = new EnemyAttackTelegraph[6];
            for (var i = 0; i < samples.Length; i++)
            {
                var center = new Vector2(i % 2 == 0 ? -2.6f : 2.6f, 3.2f - i / 2 * 3.2f);
                samples[i] = EnemyAttackTelegraph.Create(parent, ((EnemyAttackTheme)i).ToString());
                if (i == 0 || i >= 4)
                    samples[i].Lane(center + Vector2.left * (i == 5 ? -1.25f : 1.25f), center + Vector2.right * (i == 5 ? -1.25f : 1.25f),
                        i == 0 ? .48f : .18f, (EnemyAttackTheme)i, i >= 4);
                else samples[i].Circle(center, i == 1 ? .86f : 1.05f, (EnemyAttackTheme)i, i >= 2);
            }
            return samples;
        }

        private void Tick()
        {
            var now = EditorApplication.timeSinceStartup;
            if (animate) progress = (progress + (float)(now - previousTime) / (impact ? 1.2f : 2.5f)) % 1f;
            previousTime = now;
            if (animate) Repaint();
        }

        private void OnGUI()
        {
            EnsurePreview();
            EditorGUILayout.LabelField("판정 크기와 발동 시간을 공유하는 바닥 예고", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                animate = GUILayout.Toggle(animate, "재생", "Button");
                impact = GUILayout.Toggle(impact, "발동 충격파", "Button");
                progress = EditorGUILayout.Slider(progress, 0f, 1f);
            }
            var rect = GUILayoutUtility.GetRect(200, 1200, 240, 1000, GUILayout.ExpandHeight(true));
            foreach (var sample in samples)
            {
                if (impact) sample.SetImpact(progress); else sample.SetProgress(progress);
            }
            if (Event.current.type == EventType.Repaint)
            {
                preview.BeginPreview(rect, GUIStyle.none);
                preview.camera.aspect = rect.width / Mathf.Max(1f, rect.height);
                preview.camera.orthographicSize = Mathf.Max(5.2f, 5.3f / preview.camera.aspect);
                preview.Render();
                GUI.DrawTexture(rect, preview.EndPreview(), ScaleMode.StretchToFill);
                for (var i = 0; i < labels.Length; i++)
                {
                    var world = new Vector3(i % 2 == 0 ? -2.6f : 2.6f, 4.35f - i / 2 * 3.2f, 0f);
                    var point = preview.camera.WorldToViewportPoint(world);
                    GUI.Label(new Rect(rect.x + rect.width * point.x - 80, rect.y + rect.height * (1f - point.y), 160, 22),
                        labels[i], EditorStyles.whiteLabel);
                }
            }
            EditorGUILayout.HelpBox("외곽선은 실제 판정 크기로 고정됩니다. 내부 표시가 차오른 뒤 발동하며, 되감기는 화살표 방향도 반대로 바뀝니다.", MessageType.None);
        }

        [MenuItem("Tools/Student Raiser/이펙트/적 공격 예고 검증 및 캡처")]
        public static void CaptureGallery()
        {
            var shader = Resources.Load<Material>("CombatEffects/EnemyTelegraph").shader;
            if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Enemy telegraph shader compilation failed.");
            var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/enemy-telegraphs"));
            Directory.CreateDirectory(output);
            var utility = new PreviewRenderUtility();
            try
            {
                utility.camera.orthographic = true;
                utility.camera.orthographicSize = 5.2f;
                utility.camera.transform.position = new Vector3(0, 0, -10);
                utility.camera.clearFlags = CameraClearFlags.SolidColor;
                var gallery = new GameObject("Capture gallery");
                utility.AddSingleGO(gallery);
                var views = BuildGallery(gallery.transform);
                foreach (var light in new[] { false, true })
                {
                    utility.camera.backgroundColor = light ? new Color(.68f, .72f, .60f) : new Color(.18f, .24f, .21f);
                    foreach (var frame in new[] { .15f, .65f, .95f })
                    {
                        foreach (var view in views) view.SetProgress(frame);
                        utility.BeginStaticPreview(new Rect(0, 0, 1000, 1000));
                        utility.Render();
                        var image = utility.EndStaticPreview();
                        SaveTga(image, Path.Combine(output, $"gallery-{(light ? "light" : "dark")}-{frame:F2}.tga"));
                        DestroyImmediate(image);
                    }
                }
                foreach (var view in views) view.SetImpact(.22f);
                utility.BeginStaticPreview(new Rect(0, 0, 1000, 1000)); utility.Render();
                var impactImage = utility.EndStaticPreview();
                SaveTga(impactImage, Path.Combine(output, "gallery-impact.tga")); DestroyImmediate(impactImage);
                File.WriteAllText(Path.Combine(output, "shader-check.txt"), "PASS: production shader compiled and rendered in the current Unity project.\n" + Application.dataPath);
                Debug.Log("[EnemyTelegraphs] Gallery captured: " + output);
            }
            finally { utility.Cleanup(); }
        }

        // No optional ImageConversion package required; uncompressed TGA preserves the captured pixels.
        public static void SaveTga(Texture2D image, string path)
        {
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                var header = new byte[18]; header[2] = 2;
                header[12] = (byte)image.width; header[13] = (byte)(image.width >> 8);
                header[14] = (byte)image.height; header[15] = (byte)(image.height >> 8);
                header[16] = 32; header[17] = 8; writer.Write(header);
                foreach (var p in image.GetPixels32()) { writer.Write(p.b); writer.Write(p.g); writer.Write(p.r); writer.Write(p.a); }
            }
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            if (preview != null) preview.Cleanup();
            preview = null; root = null; samples = null;
        }
    }
}
