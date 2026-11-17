using UnityEngine;

namespace StudentRaiser
{
    public sealed class SurvivalWaveHud : MonoBehaviour
    {
        [SerializeField] private SurvivalWaveDirector director;
        private SurvivalPermanentProgression permanent;
        private SurvivalAutoMove autoMove;
        private Font font;
        private GUIStyle label;
        private GUIStyle button;

        private void Awake()
        {
            permanent = GetComponent<SurvivalPermanentProgression>();
            autoMove = GetComponent<SurvivalAutoMove>();
        }

        private void OnGUI()
        {
            if (TryGetComponent<KnowledgeTestHud>(out var knowledgeHud) && knowledgeHud.isActiveAndEnabled) return;
            if (director == null || director.Player == null) return;
            EnsureStyles();
            var safe = Screen.safeArea;
            var top = Screen.height - safe.yMax;
            var scale = safe.width / 450f;
            var elapsed = Mathf.FloorToInt((float)director.Elapsed);
            label.fontSize = Mathf.Max(14, Mathf.RoundToInt(20f * scale));
            var status = $"{elapsed / 60:00}:{elapsed % 60:00}    처치 {director.Kills}";
            if (permanent != null && permanent.isActiveAndEnabled) status += $"    용돈 {permanent.PocketMoney:N0}";
            GUI.Label(new Rect(safe.xMin, top + 8f * scale, safe.width, 32f * scale),
                status, label);
            label.fontSize = Mathf.Max(12, Mathf.RoundToInt(16f * scale));
            var player = director.Player;
            DrawBar(new Rect(safe.xMin + 24f * scale, top + 44f * scale, safe.width - 48f * scale, 24f * scale),
                $"학생  {player.CurrentHealth} / {player.MaxHealth}", (float)player.CurrentHealth / player.MaxHealth,
                new Color(0.23f, 0.56f, 0.4f));
            var boss = director.CurrentBoss;
            if (boss != null)
                DrawBar(new Rect(safe.xMin + 24f * scale, top + 76f * scale, safe.width - 48f * scale, 26f * scale),
                    $"{(director.Phase == SurvivalPhase.MiniBoss ? "미니보스" : "보스")} · {director.CurrentBossName}  {boss.CurrentHealth} / {boss.MaxHealth}",
                    (float)boss.CurrentHealth / boss.MaxHealth, new Color(0.62f, 0.28f, 0.24f));
            else if (director.IsRunning)
                GUI.Label(new Rect(safe.xMin, top + 76f * scale, safe.width, 28f * scale),
                    $"{elapsed / 60 + 1}차 웨이브 · 미니보스까지 {Mathf.Max(0, Mathf.CeilToInt((float)(director.MiniBossAt - director.Elapsed)))}초", label);

            if (director.IsRunning)
            {
                if (director.IsSequential)
                    GUI.Label(new Rect(safe.xMin, top + 106f * scale, safe.width, 28f * scale),
                        $"잡몹 1~{director.MobTypeCount} 순환 · 다음 {director.NextMobRank}번", label);
                if (!string.IsNullOrEmpty(director.CurrentSkill))
                    GUI.Label(new Rect(safe.xMin, top + 136f * scale, safe.width, 28f * scale), director.CurrentSkill, label);
                return;
            }
            var won = director.Phase == SurvivalPhase.Victory;
            if (permanent != null && permanent.isActiveAndEnabled && permanent.HasResult)
            {
                DrawPermanentResult(safe, top, won);
                return;
            }
            var panel = new Rect(safe.center.x - 170f * scale, top + safe.height * 0.39f, 340f * scale, 150f * scale);
            GUI.Box(panel, GUIContent.none);
            label.fontSize = Mathf.Max(14, Mathf.RoundToInt(22f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 14f * scale, panel.width, 38f * scale),
                won ? "시험 통과!" : "다시 도전해요", label);
            label.fontSize = Mathf.Max(12, Mathf.RoundToInt(16f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 56f * scale, panel.width, 28f * scale),
                won ? director.VictoryDescription : "계속 움직이며 몬스터와 공격을 피해요", label);
            button.fontSize = Mathf.Max(12, Mathf.RoundToInt(18f * scale));
            if (GUI.Button(new Rect(panel.x + 60f * scale, panel.y + 96f * scale, 220f * scale, 40f * scale),
                "처음부터 재도전 (R)", button)) director.RestartRun();
        }

        private void DrawPermanentResult(Rect safe, float top, bool won)
        {
            GUI.depth = -12;
            var scale = Mathf.Min(safe.width / 450f, safe.height / 710f);
            if (scale <= 0f) return;
            var canToggleAuto = autoMove != null && autoMove.isActiveAndEnabled;
            var height = (canToggleAuto ? 390f : 365f) * scale;
            var panel = new Rect(safe.center.x - 184f * scale, top + (safe.height - height) / 2f,
                368f * scale, height);
            var previous = GUI.color;
            GUI.color = new Color(0.03f, 0.06f, 0.08f, 0.76f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(0.08f, 0.16f, 0.20f, 1f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = previous;

            label.fontSize = Mathf.Max(15, Mathf.RoundToInt(25f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 12f * scale, panel.width, 38f * scale),
                won ? "시험 통과!" : "시험 종료", label);
            label.fontSize = Mathf.Max(13, Mathf.RoundToInt(18f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 54f * scale, panel.width, 28f * scale),
                $"이번 판 +{permanent.LastReward:N0} 용돈    보유 {permanent.PocketMoney:N0}", label);
            label.fontSize = Mathf.Max(11, Mathf.RoundToInt(14f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 83f * scale, panel.width, 23f * scale),
                $"완료 {SurvivalPermanentProgression.FinishReward}  ·  처치 {permanent.KillReward:N0}  ·  승리 {permanent.VictoryReward}", label);
            GUI.Label(new Rect(panel.x, panel.y + 119f * scale, panel.width, 28f * scale),
                "영구 강화 · 다음 판부터 적용", label);

            button.fontSize = Mathf.Max(11, Mathf.RoundToInt(15f * scale));
            DrawEquipmentRow(panel, scale, 155f, PermanentUpgrade.Pencil, "몽당연필",
                "연필 피해", SurvivalPermanentProgression.PencilDamagePerLevel);
            DrawEquipmentRow(panel, scale, 218f, PermanentUpgrade.Backpack, "책가방",
                "최대 체력", SurvivalPermanentProgression.BackpackHealthPerLevel);
            var startButton = new Rect(panel.center.x - 107f * scale, panel.y + 294f * scale, 214f * scale, 46f * scale);
            if (canToggleAuto)
            {
                var auto = autoMove.AutoHuntEnabled;
                var countdown = auto ? $"{autoMove.AutoRestartSecondsRemaining}초 후 다음 시험 시작" : "AUTO 사냥 꺼짐";
                GUI.Label(new Rect(panel.x, panel.y + 277f * scale, panel.width, 28f * scale), countdown, label);
                if (GUI.Button(new Rect(panel.x + 24f * scale, panel.y + 317f * scale, 138f * scale, 46f * scale),
                    auto ? "AUTO 사냥 끄기" : "AUTO 사냥 켜기", button)) autoMove.SetAutoHunt(!auto);
                startButton = new Rect(panel.x + 171f * scale, panel.y + 317f * scale, 173f * scale, 46f * scale);
            }
            if (GUI.Button(startButton,
                "다음 시험 시작 (R)", button)) director.RestartRun();
        }

        private void DrawEquipmentRow(Rect panel, float scale, float y, PermanentUpgrade upgrade,
            string name, string stat, int perLevel)
        {
            var level = permanent.Level(upgrade);
            var effect = $"{stat} +{level * perLevel:0.00} → +{(level + .01m) * perLevel:0.00}";
            GUI.Label(new Rect(panel.x + 15f * scale, panel.y + y * scale, 178f * scale, 54f * scale),
                $"{name} +{level:0.00}\n{effect}", label);
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && permanent.CanBuy(upgrade);
            if (GUI.Button(new Rect(panel.xMax - 151f * scale, panel.y + (y + 6f) * scale,
                130f * scale, 42f * scale), $"강화 +0.01 · {permanent.NextCost(upgrade)}", button))
                permanent.TryBuy(upgrade);
            GUI.enabled = wasEnabled;
        }

        private void DrawBar(Rect area, string text, float fraction, Color color)
        {
            var previous = GUI.color;
            GUI.color = new Color(0.1f, 0.15f, 0.12f, 0.9f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(area.x + 2f, area.y + 2f, Mathf.Max(0f, area.width - 4f) * Mathf.Clamp01(fraction),
                Mathf.Max(0f, area.height - 4f)), Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(area, text, label);
        }

        private void EnsureStyles()
        {
            if (label != null) return;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo", "sans-serif" }, 20);
            label = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.97f, 0.96f, 0.9f) } };
            button = new GUIStyle(GUI.skin.button) { font = font };
        }

        private void OnDestroy()
        {
            if (font != null) Destroy(font);
        }
    }
}
