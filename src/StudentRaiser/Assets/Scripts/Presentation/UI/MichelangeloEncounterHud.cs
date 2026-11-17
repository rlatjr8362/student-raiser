using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    public sealed class MichelangeloEncounterHud : MonoBehaviour
    {
        [SerializeField] private DavidMichelangeloEncounter encounter;
        private Font font;
        private GUIStyle label;
        private GUIStyle button;

        private void OnGUI()
        {
            if (encounter == null || encounter.Player == null) return;
            EnsureStyles();
            var safe = Screen.safeArea;
            var top = Screen.height - safe.yMax;
            var scale = safe.width / 450f;
            label.fontSize = Mathf.Max(14, Mathf.RoundToInt(20f * scale));
            GUI.Label(new Rect(safe.xMin, top + 8f * scale, safe.width, 34f * scale), "미켈란젤로의 시험", label);

            label.fontSize = Mathf.Max(12, Mathf.RoundToInt(16f * scale));
            var enemy = encounter.CurrentEnemy;
            if (enemy != null)
                DrawHealth(new Rect(safe.xMin + 24f * scale, top + 48f * scale, safe.width - 48f * scale, 26f * scale),
                    enemy.GetComponent<MarbleEruptionAttack>() == null ? "1 / 2  다비드 석상" : "2 / 2  미켈란젤로",
                    enemy.CurrentHealth, enemy.MaxHealth, new Color(0.58f, 0.27f, 0.24f));
            else
                GUI.Label(new Rect(safe.xMin, top + 48f * scale, safe.width, 26f * scale), "다비드 석상 격파!", label);

            var player = encounter.Player;
            DrawHealth(new Rect(safe.xMin + 24f * scale, top + 82f * scale, safe.width - 48f * scale, 22f * scale),
                "학생", player.CurrentHealth, player.MaxHealth, new Color(0.22f, 0.55f, 0.39f));

            if (encounter.Phase == DavidMichelangeloPhase.Transition)
            {
                GUI.Label(new Rect(safe.xMin, top + safe.height * 0.3f, safe.width, 72f * scale),
                    "이번에는 내가 직접 시험하겠다.\n미켈란젤로 등장!", label);
                return;
            }

            if (!encounter.HasEnded)
            {
                var marble = encounter.CurrentMarbleAttack;
                if (marble != null)
                {
                    GUI.Label(new Rect(safe.xMin, top + 110f * scale, safe.width, 30f * scale),
                        marble.IsWarning ? "균열 밖으로 피하세요!" : "공격이 끝나면 반격할 기회예요", label);
                    if (marble.IsCasting && !marble.IsRecovering)
                        GUI.Label(new Rect(safe.xMin, top + 142f * scale, safe.width, 30f * scale),
                            "네가 서 있는 자리도 작품이다.", label);
                    return;
                }
                var slam = encounter.CurrentAttack;
                var warning = slam != null && (slam.Phase == SlamPhase.Prepare || slam.Phase == SlamPhase.Swing);
                GUI.Label(new Rect(safe.xMin, top + 110f * scale, safe.width, 30f * scale),
                    warning ? "빨간 원 밖으로 피하세요!" : "공격 뒤의 빈틈을 노려요", label);
                return;
            }

            var defeated = encounter.Phase == DavidMichelangeloPhase.Defeat;
            var panel = new Rect(safe.center.x - 170f * scale, top + safe.height * 0.39f, 340f * scale, 150f * scale);
            GUI.Box(panel, GUIContent.none);
            label.fontSize = Mathf.Max(14, Mathf.RoundToInt(22f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 14f * scale, panel.width, 36f * scale),
                defeated ? "다시 도전해요" : "미켈란젤로의 시험 통과!", label);
            label.fontSize = Mathf.Max(12, Mathf.RoundToInt(16f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 54f * scale, panel.width, 25f * scale),
                defeated ? "공격 예고를 보고 원 밖으로 이동해요" : "다비드와 미켈란젤로를 쓰러뜨렸어요", label);
            button.fontSize = Mathf.Max(12, Mathf.RoundToInt(18f * scale));
            if (GUI.Button(new Rect(panel.x + 60f * scale, panel.y + 94f * scale, 220f * scale, 40f * scale),
                "처음부터 재도전  (R)", button)) encounter.RestartEncounter();
        }

        private void DrawHealth(Rect area, string title, int current, int maximum, Color color)
        {
            var previous = GUI.color;
            GUI.color = new Color(0.12f, 0.16f, 0.14f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(area.x + 2f, area.y + 2f,
                Mathf.Max(0f, area.width - 4f) * current / Mathf.Max(1, maximum), Mathf.Max(0f, area.height - 4f)),
                Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(area, $"{title}  {current} / {maximum}", label);
        }

        private void EnsureStyles()
        {
            if (label != null) return;
            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo", "sans-serif" }, 20);
            label = new GUIStyle(GUI.skin.label)
            {
                font = font,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.96f, 0.96f, 0.9f) }
            };
            button = new GUIStyle(GUI.skin.button) { font = font };
        }

        private void OnDestroy()
        {
            if (font != null) Destroy(font);
        }
    }
}
