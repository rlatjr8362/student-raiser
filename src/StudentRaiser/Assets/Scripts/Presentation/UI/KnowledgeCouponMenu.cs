using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private const int CouponCodeLength = 64;
        private const string CouponInputName = "KnowledgeCouponCode";
        private bool couponEntryOpen;
        private string couponCode = "", couponMessage;
        private GUIStyle couponInputStyle;

        private void DrawSettingsWithCoupon(float top, bool drawTabs = true)
        {
            if (couponEntryOpen) { DrawCouponEntry(top); return; }

            // The responsive panel owns scrolling; keep one continuous settings page.
            DrawAutoSettings(top, drawTabs);

            if (ui.Button(new Rect(26, top + 610, 398, 43), "쿠폰 등록하기", size: 14))
            {
                couponEntryOpen = true;
                couponCode = "";
                couponMessage = null;
                GUI.FocusControl(null);
            }
        }

        private void DrawCouponEntry(float top)
        {
            if (ui.Button(new Rect(26, top + 70, 128, 35), "‹ 설정으로", size: 13))
            {
                couponEntryOpen = false;
                couponCode = "";
                couponMessage = null;
                GUI.FocusControl(null);
                return;
            }

            ui.Text(new Rect(28, top + 122, 394, 30), "쿠폰 등록하기", 22, bold: true);
            ui.Text(new Rect(28, top + 159, 394, 26), "받으신 쿠폰 코드를 입력해 주세요", 12, KnowledgeHudTheme.Muted);

            var field = new Rect(26, top + 198, 398, 54);
            EnsureCouponInputStyle();
            var currentEvent = Event.current;
            var enter = currentEvent.type == EventType.KeyDown
                && (currentEvent.keyCode == KeyCode.Return || currentEvent.keyCode == KeyCode.KeypadEnter)
                && GUI.GetNameOfFocusedControl() == CouponInputName;
            if (enter) currentEvent.Use();
            KnowledgeHudTheme.Frame(field, KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            GUI.SetNextControlName(CouponInputName);
            var edited = GUI.TextField(new Rect(field.x + 2, field.y + 2, field.width - 4, field.height - 4),
                couponCode, CouponCodeLength, couponInputStyle);
            if (edited != couponCode) { couponCode = edited; couponMessage = null; }
            if (couponCode.Length == 0 && GUI.GetNameOfFocusedControl() != CouponInputName)
                ui.Text(new Rect(field.x + 14, field.y, field.width - 28, field.height), "쿠폰 코드를 입력하세요", 16, KnowledgeHudTheme.Muted);

            if (ui.Button(new Rect(26, top + 267, 118, 43), "지우기", enabled: couponCode.Length > 0, size: 14))
            {
                couponCode = "";
                couponMessage = null;
                GUI.FocusControl(CouponInputName);
            }
            var submit = ui.Button(new Rect(154, top + 267, 270, 43),
                (GameAccountService.Instance?.RedeemingCoupon ?? false) ? "등록 중…" : "등록", primary: true,
                enabled: !string.IsNullOrWhiteSpace(couponCode), size: 15);
            if (submit || enter) SubmitCouponEntry();

            if (!string.IsNullOrEmpty(couponMessage))
            {
                KnowledgeHudTheme.Frame(new Rect(26, top + 329, 398, 78), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                ui.Text(new Rect(41, top + 340, 368, 56), couponMessage, 13, KnowledgeHudTheme.Ink, TextAnchor.MiddleCenter);
            }
            if (ui.Button(new Rect(26, top + 424, 398, 43), "로그인 · 계정 관리", size: 13))
                AccountSavePanel.OpenFromSettings();
            ui.Text(new Rect(28, top + 480, 394, 30), "쿠폰은 로그인한 계정당 한 번 사용할 수 있어요", 11,
                KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
        }

        private void EnsureCouponInputStyle()
        {
            if (couponInputStyle != null) return;
            couponInputStyle = new GUIStyle(GUI.skin.textField)
            {
                font = Resources.Load<Font>("KnowledgeUI/Jua-Regular") ?? GUI.skin.font,
                fontSize = 18, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(12, 12, 4, 4), border = new RectOffset(),
                wordWrap = false, richText = false
            };
            foreach (var state in new[] { couponInputStyle.normal, couponInputStyle.focused,
                couponInputStyle.hover, couponInputStyle.active })
            {
                state.background = Texture2D.whiteTexture;
                state.textColor = KnowledgeHudTheme.Ink;
            }
        }

        private void SubmitCouponEntry()
        {
            couponCode = couponCode.Trim();
            GUI.FocusControl(null);
            if (couponCode.Length == 0) { couponMessage = "쿠폰 코드를 입력해 주세요."; return; }
            var account = GameAccountService.Instance;
            if (account == null) { couponMessage = "계정 연결을 준비 중이에요. 잠시 후 다시 시도해 주세요."; return; }
            if (account.RedeemCoupon(couponCode, permanent, message => couponMessage = message, out var error))
                couponMessage = "쿠폰을 등록하고 있어요. 잠시만 기다려 주세요.";
            else couponMessage = error;
        }
    }
}
