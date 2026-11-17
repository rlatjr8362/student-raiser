using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    public sealed class CombatPrototypeHud : MonoBehaviour
    {
        [SerializeField] private EnemyHealth enemy;
        [SerializeField] private PencilAutoAttack attack;
        [SerializeField] private BossChase pursuingBoss;
        [SerializeField] private string encounterTitle = "몽당연필 연습";
        [SerializeField] private PlayerHealth player;
        [SerializeField] private BossSlamAttack bossAttack;

        private Font font;
        private GUIStyle label;
        private GUIStyle button;

        private void Update()
        {
            if (enemy != null && (!enemy.IsAlive || (player != null && !player.IsAlive)) && Input.GetKeyDown(KeyCode.R)) Retry();
        }

        private void OnGUI()
        {
            if (enemy == null || attack == null) return;
            EnsureStyles();
            var safe = Screen.safeArea;
            var top = Screen.height - safe.yMax;
            var scale = safe.width / 450f;
            label.fontSize = Mathf.Max(14, Mathf.RoundToInt(20f * scale));
            GUI.Label(new Rect(safe.xMin, top + 8f * scale, safe.width, 34f * scale), encounterTitle, label);

            var healthBar = new Rect(safe.xMin + 24f * scale, top + 48f * scale, safe.width - 48f * scale, 26f * scale);
            var previousColor = GUI.color;
            GUI.color = new Color(0.12f, 0.16f, 0.14f);
            GUI.DrawTexture(healthBar, Texture2D.whiteTexture);
            var fill = new Rect(healthBar.x + 2f, healthBar.y + 2f,
                Mathf.Max(0f, healthBar.width - 4f) * enemy.CurrentHealth / enemy.MaxHealth, Mathf.Max(0f, healthBar.height - 4f));
            GUI.color = new Color(0.58f, 0.27f, 0.24f);
            GUI.DrawTexture(fill, Texture2D.whiteTexture);
            GUI.color = previousColor;
            label.fontSize = Mathf.Max(12, Mathf.RoundToInt(16f * scale));
            GUI.Label(healthBar, $"다비드 석상  {enemy.CurrentHealth} / {enemy.MaxHealth}", label);

            var defeated = player != null && !player.IsAlive;
            if (player != null)
            {
                var playerBar = new Rect(safe.xMin + 24f * scale, top + 82f * scale, safe.width - 48f * scale, 22f * scale);
                GUI.color = new Color(0.12f, 0.16f, 0.14f);
                GUI.DrawTexture(playerBar, Texture2D.whiteTexture);
                GUI.color = new Color(0.22f, 0.55f, 0.39f);
                GUI.DrawTexture(new Rect(playerBar.x, playerBar.y,
                    playerBar.width * player.CurrentHealth / player.MaxHealth, playerBar.height), Texture2D.whiteTexture);
                GUI.color = previousColor;
                GUI.Label(playerBar, $"학생  {player.CurrentHealth} / {player.MaxHealth}", label);
            }

            if (enemy.IsAlive && !defeated)
            {
                var hint = attack.IsInRange ? "이동하면서도 자동으로 공격해요" : "석상에 가까이 가면 자동으로 공격해요";
                if (bossAttack != null)
                    hint = bossAttack.Phase == SlamPhase.Prepare || bossAttack.Phase == SlamPhase.Swing
                        ? "빨간 원 밖으로 피하세요!" : "내려찍은 뒤의 빈틈을 노려요";
                GUI.Label(new Rect(safe.xMin, top + (player != null ? 110f : 82f) * scale, safe.width, 30f * scale), hint, label);
                return;
            }

            var panel = new Rect(safe.center.x - 170f * scale,
                top + safe.height * 0.39f, 340f * scale, 150f * scale);
            GUI.Box(panel, GUIContent.none);
            label.fontSize = Mathf.Max(14, Mathf.RoundToInt(22f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 14f * scale, panel.width, 36f * scale), defeated ? "다시 도전해요" : "연습 완료!", label);
            label.fontSize = Mathf.Max(12, Mathf.RoundToInt(16f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 54f * scale, panel.width, 25f * scale),
                defeated ? "철구가 내려오기 전에 원 밖으로 이동해요" : "몽당연필로 석상을 쓰러뜨렸어요", label);
            button.fontSize = Mathf.Max(12, Mathf.RoundToInt(18f * scale));
            if (GUI.Button(new Rect(panel.x + 60f * scale, panel.y + 94f * scale, 220f * scale, 40f * scale),
                    "다시 연습  (R)", button)) Retry();
        }

        private void Retry()
        {
            if (player != null) player.ResetHealth();
            attack.RestartEncounter();
            if (pursuingBoss != null) pursuingBoss.RestartPursuit();
            if (bossAttack != null) bossAttack.ResetAttack();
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
