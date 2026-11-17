using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private float canvasWidth = 450f;
        private Vector2 responsiveMenuScroll;
        private int responsivePanelKey = -1;
        private bool responsiveBackdropActive, responsiveScrollActive;
        private GUIStyle responsiveVerticalScrollbar;
        private Vector2 lastLayoutSize;
        private Rect lastLayoutSafeArea;
        private float NavigationOffset => (canvasWidth - 450f) * .5f;
        private float WalletLeft => canvasWidth - 142f;
        private float AutoLeft => canvasWidth - 152f;
        private float SettingsLeft => canvasWidth - 52f;

        private void DrawResponsiveHud()
        {
            var layout = ResponsiveScreenLayout.Current;
            var size = new Vector2(Screen.width, Screen.height);
            if (lastLayoutSize != size || lastLayoutSafeArea != layout.SafeArea)
            {
                lastLayoutSize = size; lastLayoutSafeArea = layout.SafeArea;
                CancelPriorityDrag();
                GUIUtility.hotControl = 0;
            }
            var oldMatrix = GUI.matrix;
            var oldDepth = GUI.depth;
            GUI.depth = -20;
            GUI.matrix = Matrix4x4.TRS(layout.Origin, Quaternion.identity, new Vector3(layout.Scale, layout.Scale, 1));
            canvasWidth = layout.Width;
            height = layout.Height;
            try
            {
                responsiveScrollActive = false;
                if (joystickPlacementEditing) { DrawJoystickPlacement(); return; }
                var panel = damageReportOpen ? 1 : progression.EditingPriority ? 2 : chestReceiptOpen ? 3
                    : progression.ManagementOpen ? 10 + (int)page : progression.CurrentOffer.Count > 0 ? 4 : permanent.HasResult ? 5 : 0;
                responsiveBackdropActive = panel != 0;
                var wasEnabled = GUI.enabled;
                if (panel != 0) GUI.enabled = false;
                try { DrawHeader(); DrawStage(); }
                finally { GUI.enabled = wasEnabled; }
                if (panel == 0)
                {
                    DrawBattleControls();
                    DrawNavigation();
                }
                else DrawResponsivePanel(layout, panel);
                if (!chestReceiptOpen) DrawResponsiveNotice(layout);
            }
            finally { responsiveBackdropActive = false; GUI.matrix = oldMatrix; GUI.depth = oldDepth; height = layout.Height; canvasWidth = layout.Width; }
        }

        private void DrawResponsivePanel(ResponsiveScreenLayout layout, int panel)
        {
            var scrollKey = panel * 10 + (panel == 10 + (int)Page.Auto ? (couponEntryOpen ? 3 : settingsTab) : 0);
            if (responsivePanelKey != scrollKey) { responsivePanelKey = scrollKey; responsiveMenuScroll = Vector2.zero; }
            // Draw the backdrop once, before any translated/clipped panel or scroll view.
            var backdropMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            try { KnowledgeHudTheme.Fill(new Rect(0, 0, Screen.width, Screen.height), KnowledgeHudTheme.Black(.16f)); }
            finally { GUI.matrix = backdropMatrix; }
            var rootMatrix = GUI.matrix;
            var navigation = panel >= 10 || panel == 5;
            if (layout.Wide && panel >= 10) { DrawShortManagement(layout); return; }
            if (layout.Wide && panel == 2)
            {
                GUI.matrix = rootMatrix * Matrix4x4.Translate(new Vector3(layout.MenuViewport(736, false).x, 0, 0));
                canvasWidth = 450f;
                try { DrawPriority(); }
                finally { GUI.matrix = rootMatrix; canvasWidth = layout.Width; }
                return;
            }
            if (!layout.Wide && layout.Height >= 800f - .01f)
            {
                responsiveMenuScroll = Vector2.zero;
                GUI.matrix = rootMatrix * Matrix4x4.Translate(new Vector3(layout.NavigationX, 0, 0));
                canvasWidth = 450f;
                try { DrawPanelContents(panel); if (navigation) DrawNavigation(); }
                finally { GUI.matrix = rootMatrix; canvasWidth = layout.Width; }
                return;
            }

            // Reuse the approved card layout at its readable scale, with scrolling for short screens.
            // Crop only the unused padding above/below the original 800-unit design.
            var first = panel >= 10 ? 800f - (page == Page.Auto ? 742f : 608f)
                : panel == 1 || panel == 5 ? 106f : panel == 2 ? 32f : panel == 3 ? 85f : 120f;
            var contentHeight = panel >= 10 ? 728f - first : panel == 1 ? 610f : panel == 2 ? 736f
                : panel == 3 ? 630f : panel == 4 ? 560f : 644f;
            // Dungeon results include several layouts; retain their full result body.
            if (panel == 5 && director.IsDungeon) { first = 32f; contentHeight = 718f; }
            var viewport = layout.MenuViewport(contentHeight, navigation);
            var scroll = layout.NeedsVerticalScroll(contentHeight, viewport.height);
            responsiveScrollActive = scroll;
            if (!scroll) responsiveMenuScroll = Vector2.zero;
            responsiveMenuScroll.y = Mathf.Clamp(responsiveMenuScroll.y, 0, Mathf.Max(0, contentHeight - viewport.height));
            if (scroll) responsiveMenuScroll = BeginResponsiveVerticalScroll(viewport, responsiveMenuScroll, contentHeight);
            else GUI.BeginGroup(viewport);
            try
            {
                GUI.BeginGroup(new Rect(0, -first, 450, 800));
                canvasWidth = 450f; height = 800f;
                try { DrawPanelContents(panel); }
                finally { GUI.EndGroup(); canvasWidth = layout.Width; height = layout.Height; }
            }
            finally { if (scroll) GUI.EndScrollView(); else GUI.EndGroup(); }
            if (navigation)
            {
                GUI.matrix = rootMatrix * Matrix4x4.Translate(new Vector3(viewport.x, 0, 0));
                canvasWidth = 450f;
                try { DrawNavigation(); }
                finally { GUI.matrix = rootMatrix; canvasWidth = layout.Width; }
            }
        }

        private void DrawShortManagement(ResponsiveScreenLayout layout)
        {
            var rootMatrix = GUI.matrix;
            var auto = page == Page.Auto;
            var fixedTabs = auto && !couponEntryOpen;
            var crop = fixedTabs ? 112f : 66f;
            var fullContent = auto ? 670f : 536f;
            var panel = layout.MenuViewport(fullContent, true);
            GUI.matrix = rootMatrix * Matrix4x4.Translate(new Vector3(panel.x, 0, 0));
            canvasWidth = 450f;
            try
            {
                // Title, close button, settings tabs and navigation stay in reach while content scrolls.
                DrawManagementSheet(8f);
                if (fixedTabs) DrawControlSettingsTabs(8f);
                var viewport = new Rect(0, 8f + crop, panel.width, layout.Height - 88f - crop);
                var contentHeight = fullContent - crop;
                var scroll = layout.NeedsVerticalScroll(contentHeight, viewport.height);
                responsiveScrollActive = scroll;
                if (!scroll) responsiveMenuScroll = Vector2.zero;
                responsiveMenuScroll.y = Mathf.Clamp(responsiveMenuScroll.y, 0, Mathf.Max(0, contentHeight - viewport.height));
                if (scroll) responsiveMenuScroll = BeginResponsiveVerticalScroll(viewport, responsiveMenuScroll, contentHeight);
                else GUI.BeginGroup(viewport);
                try
                {
                    GUI.BeginGroup(new Rect(0, -crop, 450, 800));
                    height = 800;
                    try { DrawManagementContents(0, false); }
                    finally { height = layout.Height; GUI.EndGroup(); }
                }
                finally { if (scroll) GUI.EndScrollView(); else GUI.EndGroup(); }
                DrawNavigation();
            }
            finally { GUI.matrix = rootMatrix; canvasWidth = layout.Width; height = layout.Height; }
        }

        private Vector2 BeginResponsiveVerticalScroll(Rect viewport, Vector2 position, float contentHeight)
        {
            // The panel already supplies its surface. A skin background here becomes a rectangular
            // patch around rounded cards; horizontal scrolling has no purpose for this fixed-width UI.
            var background = GUI.skin.scrollView;
            responsiveVerticalScrollbar ??= new GUIStyle(GUI.skin.verticalScrollbar)
            { fixedWidth = 16f, margin = new RectOffset() };
            GUI.skin.scrollView = GUIStyle.none;
            try
            {
                position.x = 0;
                var result = GUI.BeginScrollView(viewport, position, new Rect(0, 0, 450, contentHeight),
                    false, true, GUIStyle.none, responsiveVerticalScrollbar);
                return new Vector2(0, result.y);
            }
            finally { GUI.skin.scrollView = background; }
        }

        private void DrawPanelContents(int panel)
        {
            if (panel == 1) DrawDamageReport();
            else if (panel == 2) DrawPriority();
            else if (panel == 3) DrawChestReceipt();
            else if (panel >= 10) DrawManagement();
            else if (panel == 4) DrawChoices();
            else
            {
                if (director.IsDungeon) DrawDungeonResult(); else DrawResult();
                DrawDamageReportButton();
            }
        }

        private void DrawResponsiveNotice(ResponsiveScreenLayout layout)
        {
            if (string.IsNullOrEmpty(notice) || Time.unscaledTime >= noticeUntil) return;
            var matrix = GUI.matrix;
            GUI.matrix = matrix * Matrix4x4.Translate(new Vector3(layout.NavigationX, 0, 0));
            try { DrawNotice(); }
            finally { GUI.matrix = matrix; }
        }
    }
}
