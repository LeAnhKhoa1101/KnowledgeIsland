using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace KnowledgeIsland
{
    // Talks to Server/ProgressApi over HTTP(S). One instance lives across scenes.
    //   - sign up / sign in with a username + password; only a signed token is kept on the device
    //   - sync = upload local snapshot + queued counter ops, download the merged state (SaveData)
    //   - offline: progress keeps being saved locally; retries with back-off, and immediately
    //     when the network comes back or the game returns to the foreground
    public sealed class CloudSync : MonoBehaviour
    {
        public enum State { SignedOut, Idle, Syncing, Synced, Offline, Error }

        private const string Prefix = "KnowledgeIsland.Cloud.";
        private const int TimeoutSeconds = 8;
#if UNITY_EDITOR
        public const string DefaultServer = "http://localhost:8000";
#else
        public const string DefaultServer = "http://192.168.1.9:8000";
#endif

        private static CloudSync instance;
        public static bool HasInstance => instance != null;
        public static CloudSync Instance
        {
            get
            {
                if (instance == null)
                {
                    var obj = new GameObject("Cloud Sync");
                    instance = obj.AddComponent<CloudSync>();
                    DontDestroyOnLoad(obj);
                }
                return instance;
            }
        }

        public event Action StatusChanged;
        // The server refused some shop ops (e.g. the same gold was already spent on another device).
        public event Action<int> TransactionsRejected;
        public State Status { get; private set; } = State.SignedOut;
        public string StatusText { get; private set; } = "";
        public DateTime LastSync { get; private set; }

        private bool syncing, dirty;
        private float debounce = -1, retryAt = -1, retryDelay = 5;
        private NetworkReachability lastReachability;

        public string ServerUrl
        {
            get => PlayerPrefs.GetString(Prefix + "Server", DefaultServer);
            set { PlayerPrefs.SetString(Prefix + "Server", (value ?? "").Trim().TrimEnd('/')); PlayerPrefs.Save(); }
        }

        public string Token => PlayerPrefs.GetString(Prefix + "Token", "");
        public string Username => PlayerPrefs.GetString(Prefix + "User", "");
        public string DisplayName => PlayerPrefs.GetString(Prefix + "Name", "");
        public bool SignedIn => !string.IsNullOrEmpty(Token);

        // Settings > "Lưu trữ và đồng bộ dữ liệu": off = changes stay on this device until "Đồng bộ ngay".
        public bool AutoSync
        {
            get => PlayerPrefs.GetInt(Prefix + "AutoSync", 1) == 1;
            set
            {
                PlayerPrefs.SetInt(Prefix + "AutoSync", value ? 1 : 0);
                PlayerPrefs.Save();
                if (value && SignedIn && SendableOps() > 0) SyncNow();
                else if (SignedIn && Status != State.Syncing) SetStatus(State.Idle, PendingText(value ? "Tự động đồng bộ đã bật" : "Tự động đồng bộ đã tắt"));
            }
        }

        // The backend moved from port 8080 to 8000 (Docker/Adafruit IO update): carry saved addresses over once.
        private void MigrateServerPort()
        {
            if (PlayerPrefs.GetInt(Prefix + "Port8000", 0) == 1) return;
            string saved = PlayerPrefs.GetString(Prefix + "Server", "");
            if (saved.EndsWith(":8080")) PlayerPrefs.SetString(Prefix + "Server", saved.Substring(0, saved.Length - 5) + ":8000");
            PlayerPrefs.SetInt(Prefix + "Port8000", 1);
            PlayerPrefs.Save();
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
            MigrateServerPort();
            SaveData.Changed += OnLocalChange;
            lastReachability = Application.internetReachability;
            SetStatus(SignedIn ? State.Idle : State.SignedOut, SignedIn ? PendingText("Đang chờ đồng bộ") : "Chưa đăng nhập — tiến độ lưu trên máy này");
        }

        private void Start()
        {
            if (SignedIn && AutoSync) SyncNow();
        }

        private void OnDestroy()
        {
            SaveData.Changed -= OnLocalChange;
            if (instance == this) instance = null;
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && SignedIn && AutoSync) SyncNow();
        }

        private void OnLocalChange()
        {
            if (!SignedIn) return;
            dirty = true;
            if (AutoSync && debounce < 0) debounce = 2f;   // batch the many small changes of one round
            if (Status != State.Syncing && Status != State.Offline) SetStatus(State.Idle, PendingText(AutoSync ? "Có thay đổi mới" : "Có dữ liệu chưa đồng bộ"));
        }

        private void Update()
        {
            if (!SignedIn) return;
            var reach = Application.internetReachability;
            if (reach != lastReachability)
            {
                bool back = lastReachability == NetworkReachability.NotReachable && reach != NetworkReachability.NotReachable;
                lastReachability = reach;
                if (back && AutoSync) { retryDelay = 5; SyncNow(); }
            }
            if (debounce >= 0)
            {
                debounce -= Time.unscaledDeltaTime;
                if (debounce < 0) SyncNow();
            }
            if (retryAt >= 0 && Time.unscaledTime >= retryAt)
            {
                retryAt = -1;
                SyncNow();
            }
        }

        private string PendingText(string lead)
        {
            int n = SaveData.PendingCount;
            return n > 0 ? lead + " (" + n + " thay đổi chờ gửi)" : lead;
        }

        private void SetStatus(State state, string text)
        {
            Status = state;
            StatusText = text;
            StatusChanged?.Invoke();
        }

        // ------------------------------------------------------------ account

        public void Register(string username, string password, string displayName, Action<bool, string> done) =>
            StartCoroutine(Auth("/api/auth/register", username, password, displayName, done));

        public void Login(string username, string password, Action<bool, string> done) =>
            StartCoroutine(Auth("/api/auth/login", username, password, null, done));

        private IEnumerator Auth(string path, string username, string password, string displayName, Action<bool, string> done)
        {
            username = (username ?? "").Trim().ToLowerInvariant();
            var body = JsonUtility.ToJson(new AuthRequest { username = username, password = password, displayName = displayName });
            SetStatus(State.Syncing, "Đang kết nối máy chủ…");
            using (var request = Post(path, body, false))
            {
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    var auth = JsonUtility.FromJson<AuthResponse>(request.downloadHandler.text);
                    // A different child signing in on a shared device: their cloud progress replaces the local one,
                    // so one profile's progress never leaks into another. Guest progress ("" owner) is merged.
                    string owner = SaveData.Owner;
                    if (!string.IsNullOrEmpty(owner) && owner != auth.username) SaveData.ResetLocalProgress();
                    SaveData.Owner = auth.username;
                    PlayerPrefs.SetString(Prefix + "Token", auth.token);
                    PlayerPrefs.SetString(Prefix + "User", auth.username);
                    PlayerPrefs.SetString(Prefix + "Name", auth.displayName);
                    PlayerPrefs.Save();
                    done?.Invoke(true, "Xin chào " + auth.displayName + "!");
                    SyncNow();
                }
                else
                {
                    string message = Describe(request);
                    SetStatus(State.SignedOut, message);
                    done?.Invoke(false, message);
                }
            }
        }

        // Signing out keeps the local progress on this device (and tries to upload it first).
        public void Logout(Action done = null) => StartCoroutine(LogoutRoutine(done));

        private IEnumerator LogoutRoutine(Action done)
        {
            debounce = retryAt = -1;
            while (syncing) yield return null;
            if (SignedIn && SaveData.PendingCount > 0) yield return SyncRoutine();
            PlayerPrefs.DeleteKey(Prefix + "Token");
            PlayerPrefs.Save();
            SetStatus(State.SignedOut, SaveData.PendingCount > 0
                ? "Đã đăng xuất — còn " + SaveData.PendingCount + " thay đổi chưa gửi, vẫn lưu trên máy"
                : "Đã đăng xuất — tiến độ vẫn lưu trên máy này");
            done?.Invoke();
        }

        // ------------------------------------------------------------ sync

        public void SyncNow()
        {
            debounce = -1;
            if (!SignedIn) { SetStatus(State.SignedOut, "Chưa đăng nhập — tiến độ lưu trên máy này"); return; }
            if (syncing) { dirty = true; return; }
            StartCoroutine(SyncRoutine());
        }

        private IEnumerator SyncRoutine()
        {
            syncing = true;
            dirty = false;
            SetStatus(State.Syncing, "Đang đồng bộ…");
            string server = ServerUrl;
            bool economy = SaveData.ServerEconomyFor(server);
            var ops = SaveData.PendingOps();
            // Shop ops are only sent once the server has shown it understands them (an older server would drop them).
            if (!economy) ops.RemoveAll(o => SaveData.IsEconomyOp(o.key));
            foreach (var op in ops) SaveData.InFlight.Add(op.id);
            var payload = new SyncRequest { deviceId = SaveData.DeviceId, snapshot = SaveData.Snapshot(), ops = ops };
            using (var request = Post("/api/sync", JsonUtility.ToJson(payload), true))
            {
                yield return request.SendWebRequest();
                foreach (var op in ops) SaveData.InFlight.Remove(op.id);
                syncing = false;
                if (request.result == UnityWebRequest.Result.Success)
                {
                    var response = JsonUtility.FromJson<SyncResponse>(request.downloadHandler.text);
                    SaveData.Acknowledge(response.acknowledged);
                    if (response.state != null && response.state.economy >= 1 && !economy)
                    {
                        SaveData.MarkServerEconomy(server);
                        dirty = true;   // send the waiting shop ops right away
                    }
                    if (response.rejected != null && response.rejected.Count > 0) TransactionsRejected?.Invoke(response.rejected.Count);
                    SaveData.Changed -= OnLocalChange;           // applying the server state is not a new local change
                    SaveData.ApplyServer(response.state);
                    SaveData.Changed += OnLocalChange;
                    LastSync = DateTime.Now;
                    retryDelay = 5;
                    SetStatus(State.Synced, "Đã đồng bộ lúc " + LastSync.ToString("HH:mm") + " • " + DisplayName);
                    if (dirty || SendableOps() > 0) { debounce = 1; }
                }
                else if (request.responseCode == 401)
                {
                    PlayerPrefs.DeleteKey(Prefix + "Token");
                    PlayerPrefs.Save();
                    SetStatus(State.Error, "Phiên đăng nhập đã hết hạn — hãy đăng nhập lại (tiến độ vẫn lưu trên máy)");
                }
                else
                {
                    // Ops stay queued with the same ids: a retry can never count them twice.
                    if (AutoSync) retryAt = Time.unscaledTime + retryDelay;
                    retryDelay = Mathf.Min(60, retryDelay * 2);
                    bool offline = request.result == UnityWebRequest.Result.ConnectionError || request.responseCode == 0;
                    SetStatus(offline ? State.Offline : State.Error,
                        (offline ? "Mất kết nối — đã lưu trên máy" : "Máy chủ lỗi — đã lưu trên máy") + PendingSuffix());
                }
            }
        }

        // Ops this server can take now (shop ops wait until the server supports them).
        private int SendableOps()
        {
            bool economy = SaveData.ServerEconomyFor(ServerUrl);
            int n = 0;
            foreach (var op in SaveData.PendingOps()) if (economy || !SaveData.IsEconomyOp(op.key)) n++;
            return n;
        }

        private static string PendingSuffix()
        {
            int n = SaveData.PendingCount;
            return n > 0 ? " (" + n + " thay đổi chờ gửi)" : "";
        }

        // ------------------------------------------------------------ cloud (Adafruit IO through the backend)

        public sealed class ConnectionReport
        {
            public bool backendOk;
            public string backendError;
            public AdafruitStatus adafruit;   // null if the backend is older or unreachable
        }

        // "Kiểm tra kết nối": GET /health, then GET /api/cloud/status. Never needs a login.
        public void CheckConnection(Action<ConnectionReport> done) => StartCoroutine(CheckRoutine(done));

        private IEnumerator CheckRoutine(Action<ConnectionReport> done)
        {
            var report = new ConnectionReport();
            using (var health = Get("/health", false))
            {
                yield return health.SendWebRequest();
                report.backendOk = health.result == UnityWebRequest.Result.Success;
                if (!report.backendOk) report.backendError = Describe(health);
            }
            if (report.backendOk)
                using (var status = Get("/api/cloud/status", false))
                {
                    yield return status.SendWebRequest();
                    if (status.result == UnityWebRequest.Result.Success)
                        try { report.adafruit = JsonUtility.FromJson<CloudStatusResponse>(status.downloadHandler.text)?.adafruit; } catch { }
                }
            LastCheck = report;
            done?.Invoke(report);
        }

        public ConnectionReport LastCheck { get; private set; }

        // "Đồng bộ ngay": game sync first (SQLite on the backend), then ask the backend to push to Adafruit IO now.
        public void SyncNowWithCloud(Action<bool, string> done) => StartCoroutine(SyncWithCloudRoutine(done));

        private IEnumerator SyncWithCloudRoutine(Action<bool, string> done)
        {
            if (!SignedIn) { done?.Invoke(false, "Hãy đăng nhập hồ sơ trước (Hồ sơ & tài khoản)."); yield break; }
            while (syncing) yield return null;
            SyncNow();
            yield return null;
            while (syncing) yield return null;
            if (Status != State.Synced) { done?.Invoke(false, StatusText); yield break; }
            using (var push = Post("/api/cloud/sync", "{}", true))
            {
                yield return push.SendWebRequest();
                if (push.result != UnityWebRequest.Result.Success) { done?.Invoke(true, "Đã lưu lên máy chủ game. Cloud: " + Describe(push)); yield break; }
                CloudPushResponse r = null;
                try { r = JsonUtility.FromJson<CloudPushResponse>(push.downloadHandler.text); } catch { }
                done?.Invoke(true, r != null && !string.IsNullOrEmpty(r.message) ? r.message : "Đã đồng bộ.");
            }
        }

        // "Khôi phục tiến trình", step 1: send what is waiting, then read the server copy (for the comparison dialog).
        public void FetchServerProgress(Action<SyncResponse, string> done) => StartCoroutine(FetchRoutine(done));

        private IEnumerator FetchRoutine(Action<SyncResponse, string> done)
        {
            if (!SignedIn) { done(null, "Hãy đăng nhập hồ sơ trước để khôi phục tiến trình."); yield break; }
            while (syncing) yield return null;
            if (SendableOps() > 0)
            {
                SyncNow();
                yield return null;
                while (syncing) yield return null;
                if (SendableOps() > 0) { done(null, "Còn " + SaveData.PendingCount + " thay đổi chưa gửi được (" + StatusText + "). Kết nối mạng rồi thử lại để không mất tiến trình."); yield break; }
            }
            using (var request = Get("/api/progress", true))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) { done(null, Describe(request)); yield break; }
                SyncResponse r = null;
                try { r = JsonUtility.FromJson<SyncResponse>(request.downloadHandler.text); } catch { }
                done(r, r == null || r.state == null ? "Phản hồi không hợp lệ từ máy chủ." : null);
            }
        }

        // Step 2 (the player chose the server copy): this device takes exactly the server progress.
        // Only offered when nothing is waiting to be sent, so no local change can be lost.
        public void RestoreFromServer(ProgressSnapshot state)
        {
            if (state == null || SaveData.PendingCount > 0) return;
            bool introSeen = SaveData.ShopIntroSeen;
            SaveData.Changed -= OnLocalChange;
            SaveData.ResetLocalProgress();
            SaveData.ApplyServer(state);
            SaveData.ShopIntroSeen = introSeen;
            SaveData.Changed += OnLocalChange;
            LastSync = DateTime.Now;
            SetStatus(State.Synced, "Đã khôi phục tiến trình từ máy chủ lúc " + LastSync.ToString("HH:mm"));
        }

        // ------------------------------------------------------------ recognition (museum)

        public void Recognize(RecognizeRequest payload, Action<RecognizeResponse, string> done) => StartCoroutine(RecognizeRoutine(payload, done));

        private IEnumerator RecognizeRoutine(RecognizeRequest payload, Action<RecognizeResponse, string> done)
        {
            using (var request = Post("/api/recognize", JsonUtility.ToJson(payload), false))
            {
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    RecognizeResponse response = null;
                    try { response = JsonUtility.FromJson<RecognizeResponse>(request.downloadHandler.text); } catch { }
                    done(response, response == null ? "Phản hồi không hợp lệ từ máy chủ." : null);
                }
                else done(null, Describe(request));
            }
        }

        // ------------------------------------------------------------ helpers

        private UnityWebRequest Post(string path, string json, bool auth)
        {
            var request = new UnityWebRequest(ServerUrl + path, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };
            request.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            if (auth) request.SetRequestHeader("Authorization", "Bearer " + Token);
            return request;
        }

        private UnityWebRequest Get(string path, bool auth)
        {
            var request = UnityWebRequest.Get(ServerUrl + path);
            request.timeout = TimeoutSeconds;
            if (auth) request.SetRequestHeader("Authorization", "Bearer " + Token);
            return request;
        }

        public static string Describe(UnityWebRequest request)
        {
            if (request.result == UnityWebRequest.Result.ConnectionError)
                return request.error != null && request.error.ToLowerInvariant().Contains("timeout")
                    ? "Hết thời gian chờ máy chủ. Kiểm tra mạng rồi thử lại."
                    : "Không kết nối được máy chủ. Kiểm tra mạng và địa chỉ máy chủ.";
            if (request.responseCode == 429) return "Thử quá nhiều lần, chờ một phút rồi thử lại nhé.";
            string text = request.downloadHandler?.text;
            if (!string.IsNullOrEmpty(text))
            {
                try
                {
                    var err = JsonUtility.FromJson<ErrorResponse>(text);
                    if (err != null && !string.IsNullOrEmpty(err.message)) return err.message;
                }
                catch { }
            }
            return "Máy chủ báo lỗi " + request.responseCode + ".";
        }
    }
}
