using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private const float PriorityRowPitch = 82f;
        private const float PriorityRowHeight = 76f;
        private const float PriorityContentWidth = 375f;
        private int priorityDragControl, priorityDragFrom = -1, priorityDragTo = -1;
        private bool priorityDragging;
        private Vector2 priorityPressPoint, priorityPointer;
        private float priorityGrabOffset;
        private double priorityScrollTime;

        private void UpdatePriorityDragState()
        {
            if (priorityDragControl != 0 && (progression == null || !progression.EditingPriority
                || !Application.isFocused || Input.GetKeyDown(KeyCode.Escape))) CancelPriorityDrag();
        }

        private void OnApplicationFocus(bool focused) { if (!focused) CancelPriorityDrag(); }

        private void CancelPriorityDrag()
        {
            if (priorityDragControl != 0 && GUIUtility.hotControl == priorityDragControl) GUIUtility.hotControl = 0;
            priorityDragControl = 0;
            priorityDragFrom = priorityDragTo = -1;
            priorityDragging = false;
        }

        private void DrawDraggablePriority()
        {
            Dim();
            ui.PaperPanel(new Rect(13, 32, 424, height - 64));
            ui.Text(new Rect(32, 52, 386, 34), "나의 강화 순서", 23, KnowledgeHudTheme.Ink, TextAnchor.MiddleCenter, true);
            ui.Text(new Rect(32, 94, 386, 30), "카드를 잡고 끌어 순서를 바꾸세요 · 위아래 끝에서 자동 스크롤", 11,
                KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            ui.Text(new Rect(32, 125, 386, 23), priorityDragging ? $"놓으면 {priorityDragTo + 1}순위로 변경해요"
                : "AUTO는 성장·진화 우선 · 같은 점수면 내 순서대로", 11, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            var priority = progression.UpgradePriority;
            var viewport = new Rect(27, 160, 398, height - 279);
            var contentHeight = priority.Count * PriorityRowPitch;
            var control = GUIUtility.GetControlID(0x50A10D, FocusType.Passive);
            HandlePriorityDrag(control, viewport, priority.Count);
            ScrollPriorityDrag(viewport, contentHeight);
            UpdatePriorityDestination(viewport, priority.Count);

            priorityScroll = GUI.BeginScrollView(viewport, priorityScroll,
                new Rect(0, 0, PriorityContentWidth, contentHeight), false, false);
            for (var slot = 0; slot < priority.Count; slot++)
            {
                var row = new Rect(0, slot * PriorityRowPitch, PriorityContentWidth, PriorityRowHeight);
                if (priorityDragging && slot == priorityDragTo)
                {
                    KnowledgeHudTheme.Frame(row, KnowledgeHudTheme.Black(.035f), KnowledgeHudTheme.Black(.42f), 2f);
                    ui.Text(row, $"{slot + 1:00}  ·  여기에 놓기", 13, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
                    continue;
                }
                var index = priorityDragging ? RunPriorityOrder.PreviewIndex(slot, priorityDragFrom, priorityDragTo) : slot;
                DrawPriorityCard(row, priority[index], slot, false);
                var clickable = priorityDragControl == 0;
                if (ui.Button(new Rect(282, row.y + 19, 39, 37), "▲", enabled: clickable && slot > 0, size: 12))
                    progression.MovePriority(slot, -1);
                if (ui.Button(new Rect(327, row.y + 19, 39, 37), "▼", enabled: clickable && slot < priority.Count - 1, size: 12))
                    progression.MovePriority(slot, 1);
            }
            if (priorityDragging)
            {
                var y = priorityPointer.y - viewport.y + priorityScroll.y - priorityGrabOffset;
                var floating = new Rect(3, y, PriorityContentWidth - 6, PriorityRowHeight);
                KnowledgeHudTheme.Rounded(new Rect(floating.x + 2, floating.y + 4, floating.width, floating.height), KnowledgeHudTheme.Black(.20f), 10);
                DrawPriorityCard(floating, priority[priorityDragFrom], priorityDragTo, true);
            }
            GUI.EndScrollView();
            if (ui.Button(new Rect(29, height - 94, 392, 44), "순서 저장 · 돌아가기", primary: true, size: 14))
            {
                CancelPriorityDrag();
                progression.SetEditingPriority(false);
                ShowNotice("강화 카드 순서를 저장했어요");
            }
        }

        private void DrawPriorityCard(Rect row, RunUpgrade upgrade, int rank, bool floating)
        {
            KnowledgeHudTheme.Frame(row, floating ? Color.white : KnowledgeHudTheme.Card,
                floating ? KnowledgeHudTheme.Black(.82f) : KnowledgeHudTheme.Line, floating ? 2f : 1f);
            ui.Text(new Rect(row.x + 6, row.y + 6, 25, 26), (rank + 1).ToString("00"), 12, KnowledgeHudTheme.Muted);
            for (var line = 0; line < 3; line++)
                KnowledgeHudTheme.Rounded(new Rect(row.x + 10, row.y + 46 + line * 5, 13, 2), KnowledgeHudTheme.Black(.36f), 1);
            DrawRunArtwork(new Rect(row.x + 31, row.y + 16, 44, 44), upgrade);
            var card = RunUpgradeCard.Get(upgrade);
            ui.Text(new Rect(row.x + 81, row.y + 5, floating ? 277 : 196, 23), card.Title, 12, bold: true);
            ui.Text(new Rect(row.x + 81, row.y + 29, floating ? 277 : 194, 40), card.Effect, 10, KnowledgeHudTheme.Muted);
        }

        private void HandlePriorityDrag(int control, Rect viewport, int count)
        {
            var current = Event.current;
            if (priorityDragControl != 0 && GUIUtility.hotControl != priorityDragControl) CancelPriorityDrag();
            switch (current.GetTypeForControl(control))
            {
                case EventType.MouseDown when current.button == 0 && GUI.enabled && viewport.Contains(current.mousePosition):
                    var content = current.mousePosition - viewport.position + priorityScroll;
                    var index = Mathf.FloorToInt(content.y / PriorityRowPitch);
                    // The existing arrow buttons and scrollbar keep their own pointer controls.
                    if (content.x < 0 || content.x >= 278 || index < 0 || index >= count
                        || content.y - index * PriorityRowPitch >= PriorityRowHeight) break;
                    priorityDragControl = GUIUtility.hotControl = control;
                    priorityDragFrom = priorityDragTo = index;
                    priorityPressPoint = priorityPointer = current.mousePosition;
                    priorityGrabOffset = content.y - index * PriorityRowPitch;
                    priorityScrollTime = Time.realtimeSinceStartupAsDouble;
                    current.Use();
                    break;
                case EventType.MouseDrag when priorityDragControl == control:
                    priorityPointer = current.mousePosition;
                    if ((priorityPointer - priorityPressPoint).sqrMagnitude >= 36f) priorityDragging = true;
                    current.Use();
                    break;
                case EventType.MouseUp when priorityDragControl == control && current.button == 0:
                    priorityPointer = current.mousePosition;
                    UpdatePriorityDestination(viewport, count);
                    if (priorityDragging && viewport.Contains(priorityPointer))
                        progression.MovePriorityTo(priorityDragFrom, priorityDragTo);
                    CancelPriorityDrag();
                    current.Use();
                    break;
                case EventType.ScrollWheel when priorityDragControl == control:
                    priorityScroll.y = Mathf.Clamp(priorityScroll.y + current.delta.y * 20f, 0f,
                        Mathf.Max(0f, count * PriorityRowPitch - viewport.height));
                    current.Use();
                    break;
                case EventType.Ignore when priorityDragControl == control:
                    CancelPriorityDrag();
                    break;
            }
        }

        private void UpdatePriorityDestination(Rect viewport, int count)
        {
            if (!priorityDragging || count == 0) return;
            var top = priorityPointer.y - viewport.y + priorityScroll.y - priorityGrabOffset;
            priorityDragTo = Mathf.Clamp(Mathf.RoundToInt(top / PriorityRowPitch), 0, count - 1);
        }

        private void ScrollPriorityDrag(Rect viewport, float contentHeight)
        {
            if (!priorityDragging || Event.current.type != EventType.Repaint) return;
            var now = Time.realtimeSinceStartupAsDouble;
            var elapsed = Mathf.Clamp((float)(now - priorityScrollTime), 0f, .05f);
            priorityScrollTime = now;
            if (priorityPointer.x < viewport.x || priorityPointer.x > viewport.xMax) return;
            const float edge = 46f;
            var speed = priorityPointer.y < viewport.y + edge ? -Mathf.Clamp01((viewport.y + edge - priorityPointer.y) / edge)
                : priorityPointer.y > viewport.yMax - edge ? Mathf.Clamp01((priorityPointer.y - viewport.yMax + edge) / edge) : 0f;
            priorityScroll.y = Mathf.Clamp(priorityScroll.y + speed * 620f * elapsed, 0f,
                Mathf.Max(0f, contentHeight - viewport.height));
        }
    }
}
