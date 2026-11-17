using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private void DrawAccountSettingsButton(float top)
        {
            var account = GameAccountService.Instance;
            if (ui.Button(new Rect(286, top + 16, 100, 31),
                account != null && account.SignedIn ? "계정 관리" : "로그인",
                primary: true, enabled: account != null, size: 13))
                AccountSavePanel.OpenFromSettings();
        }
    }
}
