using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalRunProgression))]
    [DefaultExecutionOrder(300)]
    public sealed class SurvivalRunProgressionHud : MonoBehaviour
    {
        private SurvivalRunProgression progression;
        private SurvivalAutoMove autoMove;
        private KnowledgeTestHud knowledgeHud;
        private Font font;
        private GUIStyle label;
        private GUIStyle choiceButton;

        private void Awake()
        {
            progression = GetComponent<SurvivalRunProgression>();
            autoMove = GetComponent<SurvivalAutoMove>();
            if (GetComponent<SurvivalPermanentProgression>() != null)
            {
                if (GetComponent<KnowledgeChallengeProgression>() == null) gameObject.AddComponent<KnowledgeChallengeProgression>();
                if (GetComponent<KnowledgeCombatBuild>() == null) gameObject.AddComponent<KnowledgeCombatBuild>();
                if (GetComponent<KnowledgeDifficultyProgression>() == null) gameObject.AddComponent<KnowledgeDifficultyProgression>();
                knowledgeHud = GetComponent<KnowledgeTestHud>() ?? gameObject.AddComponent<KnowledgeTestHud>();
                if (GetComponent<KnowledgeScenePresentation>() == null) gameObject.AddComponent<KnowledgeScenePresentation>();
                if (GetComponent<KnowledgeWeaponPresentation>() == null) gameObject.AddComponent<KnowledgeWeaponPresentation>();
            }
        }

        private void Update()
        {
            if (knowledgeHud != null && knowledgeHud.isActiveAndEnabled) return;
            if (progression.EditingPriority)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) progression.SetEditingPriority(false);
                return;
            }
            var offer = progression.CurrentOffer;
            if (offer.Count == 0 || progression.AutoUpgradeEnabled) return;
            if (Input.GetKeyDown(KeyCode.Alpha1)) progression.TryChooseUpgrade(offer[0]);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) progression.TryChooseUpgrade(offer[1]);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) progression.TryChooseUpgrade(offer[2]);
        }

        private void OnGUI()
        {
            if (knowledgeHud != null && knowledgeHud.isActiveAndEnabled) return;
            if (!progression.isActiveAndEnabled) return;
            EnsureStyles();
            var safe = Screen.safeArea;
            var top = Screen.height - safe.yMax;
            var scale = Mathf.Min(safe.width / 450f, safe.height / 710f);
            if (scale <= 0f) return;
            if (progression.EditingPriority || progression.CurrentOffer.Count > 0) GUI.depth = -10;
            label.fontSize = Mathf.Max(11, Mathf.RoundToInt(16f * scale));
            choiceButton.fontSize = Mathf.Max(11, Mathf.RoundToInt(15f * scale));

            var status = new Rect(safe.center.x - 171f * scale, top + Mathf.Min(167f * (safe.width / 450f), safe.height * 0.4f),
                342f * scale, 48f * scale);
            Fill(status, new Color(0.06f, 0.14f, 0.18f, 0.92f));
            var bar = new Rect(status.x, status.yMax - 3f * scale,
                status.width * progression.Experience / progression.ExperienceRequired, 3f * scale);
            Fill(bar, new Color(0.28f, 0.87f, 0.85f));
            var weapon = progression.Weapon;
            GUI.Label(status, $"Lv. {progression.Level}  ·  지식 {progression.Experience}/{progression.ExperienceRequired}\n"
                + $"연필 {weapon.MaximumTargets}발  ·  피해 {weapon.Damage}  ·  간격 {weapon.AttackInterval:0.00}초  ·  거리 {weapon.AttackRange:0.0}", label);

            if (progression.EditingPriority) DrawPriority(safe, top, scale);
            else if (progression.CurrentOffer.Count > 0) DrawChoices(safe, top, scale);
            else if (progression.RunActive)
                DrawControls(new Rect(status.x, status.yMax + 4f * scale, status.width, 36f * scale), scale);
        }

        private void DrawChoices(Rect safe, float top, float scale)
        {
            var panel = DrawOverlay(safe, top, scale, 368f);
            label.fontSize = Mathf.Max(14, Mathf.RoundToInt(26f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 16f * scale, panel.width, 38f * scale), "레벨업 · 이번 시험 강화", label);
            label.fontSize = Mathf.Max(11, Mathf.RoundToInt(15f * scale));
            var hint = progression.AutoUpgradeEnabled ? "AUTO가 첫 번째 강화를 선택합니다" : "강화를 하나 고르세요";
            GUI.Label(new Rect(panel.x, panel.y + 55f * scale, panel.width, 28f * scale), hint, label);

            var offer = progression.CurrentOffer;
            for (var slot = 0; slot < offer.Count; slot++)
            {
                var upgrade = offer[slot];
                var card = RunUpgradeCard.Get(upgrade);
                var rank = progression.GetRank(upgrade);
                var title = rank == 0 ? card.Title : $"{card.Title} Lv. {rank + 1}";
                var area = new Rect(panel.x + 22f * scale, panel.y + (90f + slot * 68f) * scale,
                    panel.width - 44f * scale, 61f * scale);
                var text = $"{slot + 1} · {title}\n{card.Effect}";
                if (progression.AutoUpgradeEnabled)
                {
                    Fill(area, slot == 0 ? new Color(0.14f, 0.37f, 0.40f) : new Color(0.12f, 0.23f, 0.27f));
                    GUI.Label(area, text, label);
                }
                else if (GUI.Button(area, text, choiceButton))
                {
                    progression.TryChooseUpgrade(upgrade);
                    return;
                }
            }
            DrawControls(new Rect(panel.x + 22f * scale, panel.yMax - 60f * scale,
                panel.width - 44f * scale, 40f * scale), scale);
        }

        private void DrawControls(Rect row, float scale)
        {
            const float spacing = 6f;
            var hasAutoMove = autoMove != null && autoMove.isActiveAndEnabled;
            var columns = hasAutoMove ? 3 : 2;
            var width = (row.width - (columns - 1) * spacing * scale) / columns;
            var x = row.x;
            var hunting = hasAutoMove && autoMove.AutoHuntEnabled;
            if (hasAutoMove)
            {
                if (GUI.Button(new Rect(x, row.y, width, row.height), hunting ? "AUTO 사냥 ON" : "AUTO 사냥 OFF", choiceButton))
                    autoMove.SetAutoHunt(!hunting);
                x += width + spacing * scale;
            }
            var auto = progression.AutoUpgradeEnabled ? "자동 강화 ON" : "자동 강화 OFF";
            var wasEnabled = GUI.enabled;
            if (GUI.Button(new Rect(x, row.y, width, row.height), auto, choiceButton))
                progression.SetAutoUpgrade(!progression.AutoUpgradeEnabled);
            GUI.enabled = wasEnabled;
            if (GUI.Button(new Rect(row.xMax - width, row.y, width, row.height),
                hasAutoMove ? "우선순위" : "강화 우선순위", choiceButton))
                progression.SetEditingPriority(true);
        }

        private void DrawPriority(Rect safe, float top, float scale)
        {
            var priority = progression.UpgradePriority;
            var panel = DrawOverlay(safe, top, scale, 124f + priority.Count * 42f);
            label.fontSize = Mathf.Max(14, Mathf.RoundToInt(24f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 10f * scale, panel.width, 36f * scale), "강화 우선순위", label);
            label.fontSize = Mathf.Max(11, Mathf.RoundToInt(14f * scale));
            GUI.Label(new Rect(panel.x, panel.y + 48f * scale, panel.width, 26f * scale),
                "이번에 나온 세 장 중 순위가 높은 카드가 먼저 나와요", label);

            for (var index = 0; index < priority.Count; index++)
            {
                var row = new Rect(panel.x + 16f * scale, panel.y + (76f + index * 42f) * scale,
                    panel.width - 32f * scale, 38f * scale);
                Fill(row, new Color(0.12f, 0.23f, 0.27f));
                GUI.Label(new Rect(row.x, row.y, row.width - 102f * scale, row.height),
                    $"{index + 1}. {RunUpgradeCard.Get(priority[index]).Title}", label);
                var wasEnabled = GUI.enabled;
                GUI.enabled = wasEnabled && index > 0;
                if (GUI.Button(new Rect(row.xMax - 98f * scale, row.y, 45f * scale, row.height), "▲", choiceButton))
                    progression.MovePriority(index, -1);
                GUI.enabled = wasEnabled && index < priority.Count - 1;
                if (GUI.Button(new Rect(row.xMax - 49f * scale, row.y, 45f * scale, row.height), "▼", choiceButton))
                    progression.MovePriority(index, 1);
                GUI.enabled = wasEnabled;
            }

            if (GUI.Button(new Rect(panel.center.x - 75f * scale, panel.yMax - 42f * scale, 150f * scale,
                34f * scale), "완료", choiceButton)) progression.SetEditingPriority(false);
        }

        private static Rect DrawOverlay(Rect safe, float top, float scale, float height)
        {
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.03f, 0.06f, 0.08f, 0.76f));
            var panel = new Rect(safe.center.x - 183f * scale, top + (safe.height - height * scale) / 2f,
                366f * scale, height * scale);
            Fill(panel, new Color(0.31f, 0.78f, 0.76f));
            Fill(new Rect(panel.x + 2f * scale, panel.y + 2f * scale, panel.width - 4f * scale,
                panel.height - 4f * scale), new Color(0.08f, 0.16f, 0.2f));
            return panel;
        }

        private static void Fill(Rect area, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void EnsureStyles()
        {
            if (label != null) return;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo", "sans-serif" }, 20);
            label = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.9f, 0.98f, 0.98f) } };
            choiceButton = new GUIStyle(GUI.skin.button) { font = font, alignment = TextAnchor.MiddleCenter };
        }

        private void OnDestroy()
        {
            if (font != null) Destroy(font);
        }
    }
}
