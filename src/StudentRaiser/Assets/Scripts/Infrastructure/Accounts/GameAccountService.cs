using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace StudentRaiser
{
    [DefaultExecutionOrder(-32000)]
    public sealed partial class GameAccountService : MonoBehaviour
    {
        [Serializable] private sealed class Config { public string serverUrl; }
        [Serializable] internal sealed class Providers { public bool google, kakao, naver; }
        [Serializable] private sealed class StartRequest { public string provider; }
        [Serializable] private sealed class LoginStart { public string requestId, pollToken, authorizeUrl; public int expiresIn; }
        [Serializable] private sealed class PollRequest { public string requestId, pollToken; }
        [Serializable] private sealed class LoginResult { public string status, accessToken, accountId, provider; public long expiresAt; }
        [Serializable] private sealed class Session { public string server, token, accountId, provider; public long expiresAt; }
        [Serializable] private sealed class SessionInfo { public string id, provider; }
        [Serializable] private sealed class SaveReply { public bool hasSave; public long revision, updated; public string archive; }
        [Serializable] private sealed class SaveRequest { public long expectedRevision; public string archive; }
        internal static GameAccountService Instance { get; private set; }
        internal string Message { get; private set; } = "게스트 기록은 이 기기에 저장돼요.";
        internal bool Configured { get; private set; }
        internal bool Busy { get; private set; }
        internal bool ApplyingSave { get; private set; }
        internal bool SignedIn => session != null && !string.IsNullOrEmpty(session.token);
        internal bool NeedsChoice { get; private set; }
        internal string PendingLoginUrl { get; private set; }
        internal bool HasCloudSave => remote != null && remote.hasSave;
        internal bool CanChooseRecord => remote != null;
        internal string Provider => session?.provider;
        internal Providers Available { get; private set; } = new Providers();
        internal string CloudSummary => remote != null && remote.hasSave ? Describe(remote.archive) : "아직 계정에 저장된 기록이 없어요.";
        internal string LocalSummary => Describe(SaveArchiveStore.Capture());
        private string server;
        private Session session;
        private SaveReply remote;
        private bool linked, dirty;
        private long revision, changeCount;
        private float nextUpload;
        private int generation;
        private string lastLocalArchive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (GamePreferences.IsDiagnostic || Instance != null) return;
            var go = new GameObject("Accounts and save backup");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameAccountService>();
            go.AddComponent<AccountSavePanel>();
        }

        private void Awake()
        {
            Instance = this;
            SaveArchiveStore.Initialize();
            SaveArchiveStore.Record();
            lastLocalArchive = SaveArchiveStore.Capture();
            SaveArchiveStore.Saved += OnSaved;
            if (GamePreferences.IsDiagnostic) return;
            var asset = Resources.Load<TextAsset>("GameAccountConfig");
            var config = asset != null ? Parse<Config>(asset.text) : null;
            if (!ValidServer(config?.serverUrl, out server))
            { Message = "계정 로그인은 연결 준비 중이에요. 게스트로 계속할 수 있어요."; return; }
            Configured = true;
            StartCoroutine(Connect());
        }

        internal static bool ValidServer(string value, out string normalized)
        {
            normalized = null;
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query)
                || !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo)) return false;
            if (uri.Scheme != "https"
#if UNITY_EDITOR
                && !(uri.Scheme == "http" && uri.IsLoopback)
#endif
                ) return false;
            normalized = uri.GetLeftPart(UriPartial.Authority);
            return true;
        }

        private IEnumerator Connect()
        {
            Busy = true;
            using (var request = Request("GET", "/v1/providers"))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) { NetworkFailure(request); Busy = false; yield break; }
                Available = Parse<Providers>(request.downloadHandler.text) ?? new Providers();
            }
            var saved = GameAccountSessionVault.Read();
            session = string.IsNullOrEmpty(saved) ? null : Parse<Session>(saved);
            if (session == null || session.server != server || session.expiresAt <= DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
            { session = null; Busy = false; yield break; }
            using (var request = Request("GET", "/v1/session"))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) { NetworkFailure(request); Busy = false; yield break; }
                var verified = Parse<SessionInfo>(request.downloadHandler.text);
                if (verified == null || verified.id != session.accountId || verified.provider != session.provider)
                { session = null; GameAccountSessionVault.Write(""); Busy = false; yield break; }
            }
            yield return FetchCloud(true);
            Busy = false;
        }

        internal void RetryConnection() { if (!Busy && Configured) StartCoroutine(Connect()); }
        internal void Login(string provider)
        {
            if (Busy || !Configured || SignedIn || SaveArchiveStore.RequiresRestart) return;
            if (!(provider == "google" && Available.google || provider == "kakao" && Available.kakao || provider == "naver" && Available.naver)) return;
            StartCoroutine(LoginFlow(provider, ++generation));
        }

        private IEnumerator LoginFlow(string provider, int attempt)
        {
            Busy = true;
            LoginStart login;
            using (var request = Request("POST", "/v1/login/start", new StartRequest { provider = provider }))
            {
                yield return request.SendWebRequest();
                if (attempt != generation) yield break;
                if (request.result != UnityWebRequest.Result.Success) { NetworkFailure(request); Busy = false; yield break; }
                login = Parse<LoginStart>(request.downloadHandler.text);
            }
            // Only open this configured server. Never accept a redirect origin supplied by arbitrary JSON.
            if (login == null || string.IsNullOrEmpty(login.pollToken) || !Uri.TryCreate(login.authorizeUrl, UriKind.Absolute, out var target)
                || target.GetLeftPart(UriPartial.Authority) != server || !target.AbsolutePath.StartsWith("/login/", StringComparison.Ordinal))
            { Message = "로그인 응답을 확인하지 못했어요."; Busy = false; yield break; }
            Message = "브라우저에서 로그인한 뒤 게임으로 돌아와 주세요.";
            PendingLoginUrl = login.authorizeUrl;
            Application.OpenURL(login.authorizeUrl);
            var until = Time.realtimeSinceStartup + 300;
            while (attempt == generation && Time.realtimeSinceStartup < until)
            {
                yield return new WaitForSecondsRealtime(2.5f);
                if (attempt != generation) yield break;
                using var request = Request("POST", "/v1/login/poll", new PollRequest { requestId = login.requestId, pollToken = login.pollToken });
                yield return request.SendWebRequest();
                if (attempt != generation) yield break;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    if (request.responseCode == 0 || request.responseCode >= 500) continue;
                    NetworkFailure(request); Busy = false; yield break;
                }
                var result = Parse<LoginResult>(request.downloadHandler.text);
                if (result?.status == "complete" && !string.IsNullOrEmpty(result.accessToken) && !string.IsNullOrEmpty(result.accountId))
                {
                    PendingLoginUrl = null;
                    session = new Session { server = server, token = result.accessToken, accountId = result.accountId,
                        provider = result.provider, expiresAt = result.expiresAt };
                    GameAccountSessionVault.Write(JsonUtility.ToJson(session));
                    Message = "로그인됐어요. 계정 기록을 불러오고 있어요.";
                    yield return FetchCloud(true);
                    Busy = false; yield break;
                }
                if (result?.status == "cancelled" || result?.status == "failed")
                { Message = "로그인이 취소되었거나 완료되지 않았어요. 기록은 유지돼요."; Busy = false; yield break; }
            }
            if (attempt == generation) { Message = "로그인 대기 시간이 지났어요. 다시 시도해 주세요."; Busy = false; }
        }

        internal void OpenLoginBrowser() { if (!string.IsNullOrEmpty(PendingLoginUrl)) Application.OpenURL(PendingLoginUrl); }
        internal void CancelLogin() { generation++; PendingLoginUrl = null; Busy = false; Message = "게스트로 계속할 수 있어요."; }

        private IEnumerator FetchCloud(bool automatic = false)
        {
            linked = false; NeedsChoice = false; remote = null;
            using var request = Request("GET", "/v1/save");
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) { NetworkFailure(request); yield break; }
            remote = Parse<SaveReply>(request.downloadHandler.text);
            if (remote == null || remote.revision < 0 || remote.hasSave && !SaveArchiveCodec.TryDecode(remote.archive, out _, out _))
            { Message = "계정 기록을 확인하지 못했어요. 기기 기록은 유지돼요."; remote = null; yield break; }
            revision = remote.revision;
            var action = AccountSyncPolicy.AfterFetch(automatic, remote.hasSave,
                SaveArchiveStore.GetMetadata("Owner") == session.accountId,
                SaveArchiveStore.GetMetadata("Revision") == revision.ToString(),
                SaveArchiveStore.GetMetadata("Dirty") == "1");
            if (action == AccountSyncAction.KeepLocal)
            {
                linked = true;
                dirty = SaveArchiveStore.GetMetadata("Dirty") == "1";
                nextUpload = Time.realtimeSinceStartup + 5;
                Message = "계정에 연결됐어요. 변경된 기록은 자동 저장돼요.";
                if (automatic) AccountSavePanel.FinishLogin();
            }
            else if (action == AccountSyncAction.SaveFirstRecord)
            {
                yield return Upload();
                if (linked) AccountSavePanel.FinishLogin();
            }
            else if (action == AccountSyncAction.LoadAccount)
                yield return RestoreCloud();
            else
            {
                NeedsChoice = true;
                Message = !remote.hasSave ? "현재 기기 기록을 계정에 처음 저장할 수 있어요."
                    : automatic ? "이 기기와 다른 기기에서 각각 진행한 기록이 있어요. 이어 할 기록을 한 번만 골라 주세요."
                    : "기기 기록과 계정 기록을 확인하고 이어 할 기록을 골라 주세요.";
            }
        }

        internal void UseLocal()
        {
            if (!Busy && SignedIn && remote != null && !SaveArchiveStore.RequiresRestart)
                StartCoroutine(Upload());
        }

        private IEnumerator Upload()
        {
            Busy = true;
            var capturedChange = changeCount;
            var archive = SaveArchiveStore.Capture();
            using var request = Request("PUT", "/v1/save", new SaveRequest { expectedRevision = revision, archive = archive });
            yield return request.SendWebRequest();
            if (request.responseCode == 409)
            {
                yield return FetchCloud();
                linked = false; NeedsChoice = remote != null;
                Message = "다른 기기에서 기록이 바뀌었어요. 이어 할 기록을 다시 골라 주세요.";
            }
            else if (request.result != UnityWebRequest.Result.Success) NetworkFailure(request);
            else
            {
                var result = Parse<SaveReply>(request.downloadHandler.text);
                if (result != null && result.revision > revision)
                {
                    revision = result.revision; linked = true; NeedsChoice = false;
                    remote = new SaveReply { hasSave = true, revision = revision, updated = result.updated, archive = archive };
                    dirty = capturedChange != changeCount;
                    SaveArchiveStore.SetMetadata("Owner", session.accountId);
                    SaveArchiveStore.SetMetadata("Revision", revision.ToString());
                    SaveArchiveStore.SetMetadata("Dirty", dirty ? "1" : "0");
                    Message = "계정에 기록을 저장했어요.";
                }
                else { linked = false; Message = "서버의 저장 응답을 확인하지 못했어요. 다시 연결해 주세요."; }
            }
            nextUpload = Time.realtimeSinceStartup + 30;
            Busy = false;
        }

        internal bool UseCloud(out string error)
        {
            error = "계정 기록이 없거나 현재 작업 중이에요.";
            if (Busy || !SignedIn || !HasCloudSave) return false;
            if (!SaveArchiveCodec.TryDecode(remote.archive, out _, out error)) return false;
            StartCoroutine(RestoreChosenCloud());
            return true;
        }

        private IEnumerator RestoreChosenCloud()
        {
            Busy = true;
            yield return RestoreCloud();
            Busy = false;
        }

        internal void Logout() { if (!Busy && SignedIn) StartCoroutine(LogoutFlow()); }
        private IEnumerator LogoutFlow()
        {
            Busy = true;
            using var request = Request("POST", "/v1/logout", new object());
            yield return request.SendWebRequest();
            session = null; remote = null; linked = NeedsChoice = dirty = false;
            GameAccountSessionVault.Write("");
            Message = "로그아웃했어요. 기기 기록은 유지돼요."; Busy = false;
        }

        private void OnSaved()
        {
            var current = SaveArchiveStore.Capture();
            if (CouponSaveSnapshot.Matches(lastLocalArchive, current)) return;
            lastLocalArchive = current;
            changeCount++;
            // Persist the dirty marker even offline, so restarting cannot lose unsent progress.
            if (!string.IsNullOrEmpty(SaveArchiveStore.GetMetadata("Owner"))) SaveArchiveStore.SetMetadata("Dirty", "1");
            dirty = true;
        }

        private void Update()
        {
            if (!Busy && linked && dirty && SignedIn && !SaveArchiveStore.RequiresRestart && Time.realtimeSinceStartup >= nextUpload)
                StartCoroutine(Upload());
        }
        private void OnApplicationPause(bool paused)
        {
            if (!paused || SaveArchiveStore.RequiresRestart) return;
            GamePreferences.Save();
            // Best effort before a mobile/browser suspension; the local copy remains the durable fallback.
            if (!Busy && linked && dirty && SignedIn) StartCoroutine(Upload());
        }
        private void OnApplicationQuit() { if (!SaveArchiveStore.RequiresRestart) GamePreferences.Save(); }
        private void OnDestroy() { SaveArchiveStore.Saved -= OnSaved; if (Instance == this) Instance = null; }

        private UnityWebRequest Request(string method, string path, object body = null)
        {
            var request = new UnityWebRequest(server + path, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = 20 };
#if !UNITY_WEBGL || UNITY_EDITOR
            // workers.dev rejects some generic library user agents before the Worker runs.
            request.SetRequestHeader("User-Agent", "StudentRaiser/" + UnityEngine.Application.version);
#endif
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            if (SignedIn) request.SetRequestHeader("Authorization", "Bearer " + session.token);
            return request;
        }
        private void NetworkFailure(UnityWebRequest request)
        {
            if (request.responseCode == 401) { session = null; linked = false; GameAccountSessionVault.Write(""); Message = "로그인이 만료됐어요. 다시 로그인해 주세요. 기기 기록은 유지돼요."; }
            else Message = "서버에 연결하지 못했어요. 기기 기록은 유지돼요. 잠시 후 다시 시도해 주세요.";
        }
        private static T Parse<T>(string json) where T : class
        { try { return JsonUtility.FromJson<T>(json); } catch (ArgumentException) { return null; } }

        internal static string Describe(string archive)
        {
            if (!SaveArchiveCodec.TryDecode(archive, out var payload, out _)) return "기록을 확인할 수 없어요.";
            WalletSummary wallet = null; PageSummary page = null;
            foreach (var entry in payload.entries)
            {
                if (entry.key == SaveArchiveCodec.WalletKey) wallet = Parse<WalletSummary>(entry.text);
                if (entry.key == "StudentRaiser.Knowledge.Difficulty") page = Parse<PageSummary>(entry.text);
            }
            return $"용돈 {wallet?.pocketMoney ?? 0:N0} · 강화석 {wallet?.gearStones ?? 0:N0}\n클리어 {page?.cleared ?? 0}페이지 · {DateTimeOffset.FromUnixTimeMilliseconds(Math.Min(payload.savedAt, 253402300799999)).LocalDateTime:MM/dd HH:mm}";
        }
        [Serializable] private sealed class WalletSummary { public long pocketMoney, gearStones; }
        [Serializable] private sealed class PageSummary { public int cleared; }
    }
}
