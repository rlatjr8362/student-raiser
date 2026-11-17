using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace StudentRaiser
{
    // Shared by the title screen and the in-game settings header.
    [DefaultExecutionOrder(-31900)]
    public sealed class AccountSavePanel : MonoBehaviour
    {
        private static AccountSavePanel instance;
        private static int closedAtFrame = -1;
        internal static bool IsOpen { get; private set; }
        internal static bool BlocksGameStart => IsOpen || SaveArchiveStore.RequiresRestart || GameAccountService.Instance?.ApplyingSave == true;
        internal static bool BlocksGameplayInput => BlocksGameStart || closedAtFrame == Time.frameCount;
        private readonly List<Behaviour> suspended = new List<Behaviour>();
        private bool fromSettings;
        private float previousTimeScale;
        private string code = "", notice = "", confirm;
        private Vector2 scroll;
        private GUIStyle text, button, heading, field;
        private Font font;
        private KnowledgeHudTheme theme;
        private GameAccountService Account => GameAccountService.Instance;
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void SRAccountDownload(string value);
        [DllImport("__Internal")] private static extern void SRAccountRestart();
        [DllImport("__Internal")] private static extern void SRAccountUpload();
#endif

        private void Awake() { instance = this; closedAtFrame = -1; }

        internal static void FinishLogin()
        {
            if (instance != null && IsOpen) instance.Close();
        }

        internal static void FinishSceneRestore()
        {
            if (instance == null) return;
            // The old scene is gone; never resume its pause or its suspended components.
            instance.suspended.Clear(); instance.fromSettings = false;
            instance.notice = ""; instance.confirm = null;
            IsOpen = false; closedAtFrame = Time.frameCount;
        }

        internal static void OpenFromSettings()
        {
            if (instance != null && !IsOpen) instance.Open(true);
        }

        private void Open(bool settings)
        {
            fromSettings = settings;
            previousTimeScale = Time.timeScale;
            IsOpen = true;
            notice = ""; confirm = null; scroll = Vector2.zero;
            if (settings)
            {
                // These components have no progression teardown. Keep the HUD enabled so its
                // OnDisable cannot close ManagementOpen and release the settings pause.
                Suspend<SurvivalWaveDirector>();
                Suspend<PlayerMovementInput>();
                Time.timeScale = 0f;
            }
        }

        private void Suspend<T>() where T : Behaviour
        {
            foreach (var component in FindObjectsByType<T>(FindObjectsSortMode.None))
                if (component.enabled) { suspended.Add(component); component.enabled = false; }
        }

        private void Close()
        {
            if (SaveArchiveStore.RequiresRestart) return;
            IsOpen = false; confirm = null;
            closedAtFrame = Time.frameCount;
            Resume();
        }

        private void Resume()
        {
            if (fromSettings) Time.timeScale = previousTimeScale;
            foreach (var component in suspended) if (component != null) component.enabled = true;
            suspended.Clear(); fromSettings = false;
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (fromSettings) Time.timeScale = 0f;
            if (Input.GetKeyDown(KeyCode.Escape) && !SaveArchiveStore.RequiresRestart) Close();
        }

        private void OnGUI()
        {
            if (Account == null || !IsOpen && !GameTitleScreen.WaitingForStart && !Account.ApplyingSave) return;
            EnsureStyles();
            var matrix = GUI.matrix;
            var depth = GUI.depth;
            var color = GUI.color;
            GUI.matrix = Matrix4x4.identity;
            GUI.depth = -32000;
            GUI.color = Color.white;
            if (IsOpen) KnowledgeHudTheme.Fill(new Rect(0, 0, Screen.width, Screen.height), KnowledgeHudTheme.Black(.55f));
            var safe = Screen.safeArea;
            var layout = ResponsiveScreenLayout.Current;
            var scale = layout.Scale;
            var height = safe.height / Mathf.Max(.01f, scale);
            var left = layout.Wide ? layout.Width - 462f : (layout.Width - 450f) * .5f;
            GUI.matrix = Matrix4x4.TRS(new Vector3(layout.Origin.x + left * scale, layout.Origin.y, 0), Quaternion.identity, Vector3.one * scale);
            if (Account.ApplyingSave)
            {
                theme.PaperPanel(new Rect(8, 8, 434, height - 16));
                GUI.Label(new Rect(30, height * .4f, 390, 90), "계정 기록을 불러오고 있어요.\n잠시만 기다려 주세요.", heading);
            }
            else if (!IsOpen)
            {
                if (GUI.Button(new Rect(280, 12, 156, 40), Account.SignedIn ? "계정 · 저장 기록" : "로그인 · 기록 백업", button))
                    Open(false);
            }
            else
            {
                theme.PaperPanel(new Rect(8, 8, 434, height - 16));
                GUI.Label(new Rect(24, 18, 330, 36), "계정과 저장 기록", heading);
                if (!SaveArchiveStore.RequiresRestart && GUI.Button(new Rect(362, 18, 64, 36), "닫기", button))
                    Close();
                var view = new Rect(20, 66, 410, height - 80);
                scroll = GUI.BeginScrollView(view, scroll, new Rect(0, 0, 386, 1100));
                DrawContents();
                GUI.EndScrollView();
                if (Event.current.isMouse || Event.current.type == EventType.ScrollWheel) Event.current.Use();
            }
            GUI.matrix = matrix; GUI.depth = depth; GUI.color = color;
        }

        private void EnsureStyles()
        {
            if (text != null) return;
            theme = new KnowledgeHudTheme();
            font = Resources.Load<Font>("KnowledgeUI/Jua-Regular");
            text = new GUIStyle(GUI.skin.label) { font = font, fontSize = 16, wordWrap = true, richText = false };
            text.normal.textColor = KnowledgeHudTheme.Ink;
            heading = new GUIStyle(text) { fontSize = 22 };
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 16, wordWrap = true };
            field = new GUIStyle(GUI.skin.textArea) { font = font, fontSize = 12, wordWrap = true, richText = false };
        }

        private void DrawContents()
        {
            GUI.Label(new Rect(0, 0, 382, 72), Account.Message, text);
            if (SaveArchiveStore.RequiresRestart)
            {
                GUI.Label(new Rect(0, 80, 382, 78), "기록 복원을 마쳤어요. 게임을 다시 실행하면 복원한 기록으로 시작해요.", text);
                if (GUI.Button(new Rect(0, 165, 382, 48), "적용하고 다시 실행하기", button)) Restart();
                return;
            }
            GUI.enabled = !Account.Busy;
            if (!Account.SignedIn)
            {
                ProviderButton(new Rect(0, 80, 382, 43), "Google로 계속하기", "google", Account.Available.google);
                ProviderButton(new Rect(0, 129, 382, 43), "카카오로 계속하기", "kakao", Account.Available.kakao);
                ProviderButton(new Rect(0, 178, 382, 43), "네이버로 계속하기", "naver", Account.Available.naver);
                GUI.Label(new Rect(0, 229, 382, 65), Account.Configured
                    ? "로그인하면 계정 기록을 자동으로 불러와요. 처음 사용하는 계정에는 이 기기 기록이 저장돼요."
                    : "소셜 로그인은 서비스 연결 후 사용할 수 있어요. 지금은 게스트로 플레이하고 백업을 보관해 주세요.", text);
            }
            else
            {
                GUI.Label(new Rect(0, 80, 382, 30), ProviderName(Account.Provider) + " 계정에 로그인됨", text);
                GUI.Label(new Rect(0, 116, 382, 63), "이 기기: " + Account.LocalSummary, text);
                GUI.Label(new Rect(0, 183, 382, 66), "계정: " + Account.CloudSummary, text);
                GUI.enabled = !Account.Busy && Account.CanChooseRecord;
                if (GUI.Button(new Rect(0, 257, 382, 43), Account.HasCloudSave ? "이 기기 기록을 계정에 저장" : "이 기기 기록을 계정에 처음 저장", button))
                    Ask(Account.HasCloudSave ? "upload" : "first-upload");
                if (Account.HasCloudSave && GUI.Button(new Rect(0, 307, 382, 43), "계정 기록을 이 기기에 복원", button)) Ask("cloud");
                GUI.enabled = !Account.Busy;
                if (GUI.Button(new Rect(0, 358, 382, 38), "로그아웃 · 기기 기록 유지", button)) Ask("logout");
            }
            GUI.enabled = true;
            if (Account.Busy && !string.IsNullOrEmpty(Account.PendingLoginUrl))
            {
                if (GUI.Button(new Rect(0, 304, 250, 43), "로그인 창 열기", button)) Account.OpenLoginBrowser();
                if (GUI.Button(new Rect(258, 304, 124, 43), "로그인 취소", button)) Account.CancelLogin();
            }
            else if (Account.Configured && !Account.Busy && GUI.Button(new Rect(0, 408, 382, 38), "서버와 다시 연결", button)) Account.RetryConnection();

            GUI.Label(new Rect(0, 460, 382, 32), "기록 백업 · 복원", heading);
            GUI.Label(new Rect(0, 498, 382, 60), "업데이트할 때 앱을 지우지 말고 설치해 주세요. 앱 삭제나 다른 주소로 옮기기 전에는 백업을 보관해 주세요.", text);
            if (GUI.Button(new Rect(0, 564, 186, 42), "백업 코드 만들기", button))
            {
                var archive = SaveArchiveStore.Capture();
                code = SaveArchiveCodec.ToCode(archive);
                try { GUIUtility.systemCopyBuffer = code; } catch (Exception) { }
                notice = "백업 코드를 만들었어요. 아래 전체 코드를 따로 보관해 주세요.";
#if UNITY_WEBGL && !UNITY_EDITOR
                SRAccountDownload(archive);
#else
                try
                {
                    var path = Path.Combine(Application.persistentDataPath, "student-raiser-export-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
                    File.WriteAllText(path, archive);
                    notice += "\n백업 파일: " + path;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
#endif
            }
            if (GUI.Button(new Rect(194, 564, 188, 42), "클립보드 붙여넣기", button))
            {
                try { code = GUIUtility.systemCopyBuffer ?? ""; }
                catch (Exception) { notice = "아래 입력란에 직접 붙여 넣어 주세요."; }
            }
            code = GUI.TextArea(new Rect(0, 614, 382, 104), code, SaveArchiveCodec.MaximumBytes * 2, field);
            GUI.enabled = !Account.Busy;
            if (GUI.Button(new Rect(0, 726, 382, 43), "입력한 백업을 확인하고 복원", button))
            {
                if (SaveArchiveCodec.TryDecode(code, out _, out var error)) Ask("import");
                else notice = error;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            if (GUI.Button(new Rect(0, 777, 186, 40), "백업 파일 열기", button)) SRAccountUpload();
#endif
            if (!string.IsNullOrEmpty(SaveArchiveStore.BeforeRestore) && GUI.Button(new Rect(194, 777, 188, 40), "복원 전 기록 되돌리기", button)) Ask("previous");
            GUI.enabled = true;
            if (!string.IsNullOrEmpty(confirm))
            {
                var description = confirm == "cloud" ? "기기 기록을 계정 기록으로 바꿔요. 복원 전 기록은 별도 보관돼요."
                    : confirm == "upload" ? "계정 기록을 현재 기기 기록으로 바꿔요. 다른 기기에서 사용 중인지 확인해 주세요."
                    : confirm == "first-upload" ? "현재 기기 기록을 이 계정에 처음 저장할까요?"
                    : confirm == "logout" ? "로그아웃 후에도 기기 기록은 남아요. 다른 사람이 이 기기를 사용하면 같은 기록을 볼 수 있어요."
                    : "기기 기록을 선택한 백업으로 바꿔요. 복원 후에는 게임을 다시 실행해 주세요.";
                GUI.Label(new Rect(0, 830, 382, 70), description, text);
                GUI.enabled = !Account.Busy;
                if (GUI.Button(new Rect(0, 906, 186, 43), "확인 · 진행", button)) Confirm();
                if (GUI.Button(new Rect(194, 906, 188, 43), "취소", button)) confirm = null;
                GUI.enabled = true;
            }
            GUI.Label(new Rect(0, 960, 382, 126), notice + (string.IsNullOrEmpty(SaveArchiveStore.LastWarning) ? "" : "\n" + SaveArchiveStore.LastWarning), text);
        }

        private void ProviderButton(Rect rect, string title, string provider, bool available)
        {
            var enabled = GUI.enabled;
            GUI.enabled = enabled && available;
            if (GUI.Button(rect, available ? title : title + " · 준비 중", button)) Account.Login(provider);
            GUI.enabled = enabled;
        }
        private static string ProviderName(string provider) => provider == "google" ? "Google" : provider == "kakao" ? "카카오" : "네이버";
        private void Ask(string action) { confirm = action; scroll.y = 750; }
        private void Confirm()
        {
            var action = confirm; confirm = null;
            if (action == "upload" || action == "first-upload") Account.UseLocal();
            else if (action == "logout") Account.Logout();
            else if (action == "cloud") { if (!Account.UseCloud(out var error)) notice = error; }
            else if (SaveArchiveStore.Restore(action == "previous" ? SaveArchiveStore.BeforeRestore : code, out var error))
                notice = "복원했어요. 게임을 다시 실행해 주세요.";
            else notice = error;
        }

        // Browser file picker sends the complete file through the Unity instance, never to a remote service.
        [UnityEngine.Scripting.Preserve]
        public void ReceiveBackup(string value) { code = value; notice = "백업 파일을 읽었어요. 복원 버튼을 눌러 확인해 주세요."; }
        private static void Restart()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SRAccountRestart();
#elif UNITY_EDITOR
            Debug.Log("복원 완료. Play를 종료하고 다시 실행해 주세요.");
#else
            Application.Quit();
#endif
        }
        private void OnDestroy()
        {
            Resume();
            IsOpen = false;
            if (instance == this) instance = null;
            theme?.Dispose();
        }
    }
}
