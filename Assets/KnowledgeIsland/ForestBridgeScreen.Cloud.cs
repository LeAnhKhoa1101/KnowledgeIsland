using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Settings > "Lưu trữ và đồng bộ dữ liệu": backend, Adafruit IO and sync status, auto-sync switch,
    // "Đồng bộ ngay", "Khôi phục tiến trình", "Kiểm tra kết nối". The game only talks to its backend;
    // the backend holds the Adafruit IO key (Server/.env) and mirrors summary values to the cloud.
    public sealed partial class ForestBridgeScreen
    {
        private GameObject cloudOverlay, restoreOverlay;
        private Image cloudIcon, cloudSpinner, cloudCheck;
        private Image[] cloudDots;
        private Text[] cloudValues;
        private Text cloudMessage, restoreLocal, restoreServer, restoreNote;
        private Image autoSyncToggle;
        private Button cloudSyncButton, cloudRestoreButton, cloudCheckButton, restoreUseServer;
        private bool cloudBusy;
        private ProgressSnapshot restoreCandidate;

        private static readonly Color32 DotGreen = new Color32(80, 200, 90, 255), DotOrange = new Color32(255, 170, 60, 255),
            DotRed = new Color32(235, 90, 70, 255), DotGray = new Color32(170, 160, 150, 255);

        private void BuildCloudPanel(Transform canvas)
        {
            var safe = UiKit.Overlay("Cloud Overlay", canvas);
            cloudOverlay = safe.parent.gameObject;
            var paper = UiKit.Card("Cloud Card", safe, new Vector2(.09f, .025f), new Vector2(.91f, .955f), "Lưu trữ và đồng bộ dữ liệu", out _);
            UiKit.IconButton("icon_close", paper.parent, new Vector2(.905f, .83f), new Vector2(.97f, .96f), CloseCloudPanel);

            // Cloud picture with a spinner while syncing and a check mark on success.
            cloudIcon = UiKit.Picture("Cloud Icon", "cloud_2", paper, new Vector2(.02f, .76f), new Vector2(.2f, .96f));
            cloudIcon.preserveAspect = true;
            cloudIcon.color = new Color(.78f, .9f, 1f);
            Ambient.Add(cloudIcon, Ambient.Mode.Bob, 4, 1.1f);
            cloudSpinner = UiKit.Picture("Sync Spinner", "icon_restart", cloudIcon.transform, new Vector2(.3f, .18f), new Vector2(.7f, .82f));
            cloudSpinner.preserveAspect = true;
            cloudSpinner.gameObject.AddComponent<CloudSpin>();
            cloudSpinner.gameObject.SetActive(false);
            cloudCheck = UiKit.Picture("Sync Check", "icon_ok", cloudIcon.transform, new Vector2(.3f, .18f), new Vector2(.7f, .82f));
            cloudCheck.preserveAspect = true;
            cloudCheck.gameObject.SetActive(false);
            UiKit.Label("Tiến độ luôn được lưu trên máy này trước. Khi có mạng, máy chủ game cất giữ tiến độ và gửi số liệu tóm tắt lên Adafruit IO Cloud để thầy cô xem trên Dashboard. Em không cần nhập khóa bí mật nào.",
                paper, 17, new Vector2(.22f, .77f), new Vector2(.97f, .96f), false, UiKit.InkSoft, TextAnchor.MiddleLeft);

            string[] captions = { "Máy chủ game", "Adafruit IO Cloud", "Trạng thái đồng bộ", "Đồng bộ gần nhất" };
            cloudDots = new Image[captions.Length];
            cloudValues = new Text[captions.Length];
            for (int i = 0; i < captions.Length; i++)
            {
                float y = .645f - i * .1f;
                var row = UiKit.Panel("Status Row " + i, paper, new Color(1, 1, 1, i % 2 == 0 ? .35f : .18f), new Vector2(.03f, y), new Vector2(.97f, y + .09f));
                cloudDots[i] = UiKit.Picture("Dot", "dot_on", row, new Vector2(.01f, .15f), new Vector2(.05f, .85f));
                cloudDots[i].preserveAspect = true;
                UiKit.Label(captions[i], row, 19, new Vector2(.065f, 0), new Vector2(.34f, 1), true, UiKit.Ink, TextAnchor.MiddleLeft);
                cloudValues[i] = UiKit.Label("…", row, 18, new Vector2(.35f, 0), new Vector2(.99f, 1), false, UiKit.Ink, TextAnchor.MiddleLeft);
            }

            UiKit.Label("Tự động đồng bộ (sau mỗi màn, khi mua đồ, khi có mạng trở lại)", paper, 18, new Vector2(.04f, .225f), new Vector2(.74f, .315f), true, UiKit.Ink, TextAnchor.MiddleLeft);
            autoSyncToggle = UiKit.Picture("Auto Sync Toggle", "toggle_on", paper, new Vector2(.77f, .23f), new Vector2(.95f, .31f));
            autoSyncToggle.preserveAspect = true;
            autoSyncToggle.raycastTarget = true;
            var toggleButton = autoSyncToggle.gameObject.AddComponent<Button>();
            toggleButton.targetGraphic = autoSyncToggle;
            toggleButton.onClick.AddListener(() =>
            {
                var cloud = CloudSync.Instance;
                cloud.AutoSync = !cloud.AutoSync;
                PlayEffect(correctClip, .5f);
                RefreshCloudPanel();
            });
            autoSyncToggle.gameObject.AddComponent<ButtonFeedback>();

            cloudSyncButton = UiKit.TextButton("Đồng bộ ngay", paper, new Vector2(.03f, .08f), new Vector2(.27f, .2f), CloudSyncNow, ButtonStyle.Green, 21);
            cloudRestoreButton = UiKit.TextButton("Khôi phục tiến trình", paper, new Vector2(.28f, .08f), new Vector2(.55f, .2f), CloudRestore, ButtonStyle.Orange, 19);
            cloudCheckButton = UiKit.TextButton("Kiểm tra kết nối", paper, new Vector2(.56f, .08f), new Vector2(.8f, .2f), () => CloudCheck(true), ButtonStyle.Blue, 20);
            UiKit.TextButton("Tài khoản", paper, new Vector2(.81f, .08f), new Vector2(.97f, .2f), () => { CloseCloudPanel(); OpenOverlay(profileOverlay); }, ButtonStyle.Gray, 19);
            cloudMessage = UiKit.Label("", paper, 16, new Vector2(.03f, .005f), new Vector2(.97f, .075f), true, UiKit.Title, TextAnchor.MiddleCenter);
            cloudOverlay.SetActive(false);
            BuildRestoreDialog(canvas);
        }

        private void BuildRestoreDialog(Transform canvas)
        {
            var safe = UiKit.Overlay("Restore Overlay", canvas, .6f);
            restoreOverlay = safe.parent.gameObject;
            var paper = UiKit.Card("Restore Card", safe, new Vector2(.16f, .06f), new Vector2(.84f, .93f), "Khôi phục tiến trình", out _);
            restoreNote = UiKit.Label("", paper, 17, new Vector2(.04f, .8f), new Vector2(.96f, .97f), false, UiKit.InkSoft, TextAnchor.MiddleCenter);
            var left = UiKit.Panel("Local", paper, new Color(1, 1, 1, .35f), new Vector2(.03f, .24f), new Vector2(.49f, .78f));
            var right = UiKit.Panel("Server", paper, new Color(.85f, 1, .85f, .45f), new Vector2(.51f, .24f), new Vector2(.97f, .78f));
            UiKit.Label("Trên máy này", left, 21, new Vector2(.04f, .84f), new Vector2(.96f, .98f), true, UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.Label("Trên máy chủ", right, 21, new Vector2(.04f, .84f), new Vector2(.96f, .98f), true, UiKit.Title, TextAnchor.MiddleCenter);
            restoreLocal = UiKit.Label("", left, 18, new Vector2(.06f, .02f), new Vector2(.96f, .83f), false, UiKit.Ink, TextAnchor.UpperLeft);
            restoreServer = UiKit.Label("", right, 18, new Vector2(.06f, .02f), new Vector2(.96f, .83f), false, UiKit.Ink, TextAnchor.UpperLeft);
            restoreUseServer = UiKit.TextButton("Dùng bản máy chủ", paper, new Vector2(.06f, .06f), new Vector2(.48f, .2f), ConfirmRestore, ButtonStyle.Green, 21);
            UiKit.TextButton("Giữ bản trên máy", paper, new Vector2(.52f, .06f), new Vector2(.94f, .2f), () => CloseOverlay(restoreOverlay), ButtonStyle.Gray, 21);
            restoreOverlay.SetActive(false);
        }

        private void OpenCloudPanel()
        {
            cloudMessage.text = "";
            cloudCheck.gameObject.SetActive(false);
            OpenOverlay(cloudOverlay);
            RefreshCloudPanel();
            CloudCheck(false);
        }

        private void CloseCloudPanel() => CloseOverlay(cloudOverlay);

        private bool CloudPanelOpen => cloudOverlay != null && cloudOverlay.activeSelf;

        // ------------------------------------------------------------ status

        private void RefreshCloudPanel()
        {
            if (!CloudPanelOpen) return;
            var cloud = CloudSync.Instance;
            var check = cloud.LastCheck;
            bool syncing = cloud.Status == CloudSync.State.Syncing || cloudBusy;
            cloudSpinner.gameObject.SetActive(syncing);
            if (syncing) cloudCheck.gameObject.SetActive(false);

            // 1. backend
            if (check == null) SetRow(0, DotGray, "Đang kiểm tra… (" + cloud.ServerUrl + ")");
            else if (check.backendOk) SetRow(0, DotGreen, "Đã kết nối • " + cloud.ServerUrl);
            else SetRow(0, DotRed, "Chưa kết nối • " + cloud.ServerUrl);

            // 2. Adafruit IO (as reported by the backend)
            var a = check?.adafruit;
            if (check == null) SetRow(1, DotGray, "Đang kiểm tra…");
            else if (!check.backendOk) SetRow(1, DotGray, "Chưa kết nối (cần máy chủ game trước)");
            else if (a == null) SetRow(1, DotGray, "Máy chủ game là bản cũ, chưa hỗ trợ Adafruit IO");
            else switch (a.state)
            {
                case "connected": SetRow(1, DotGreen, "Đã kết nối" + (string.IsNullOrEmpty(a.lastPublishUtc) ? "" : " • đã gửi lúc " + LocalTime(a.lastPublishUtc))); break;
                case "starting": SetRow(1, DotOrange, "Đang kết nối…"); break;
                case "rate_limited": SetRow(1, DotOrange, "Đang chờ giới hạn tốc độ của Cloud (dữ liệu vẫn an toàn)"); break;
                case "offline": SetRow(1, DotOrange, "Tạm mất kết nối Cloud – máy chủ sẽ tự gửi lại"); break;
                case "auth_failed": SetRow(1, DotRed, "Khóa Adafruit IO trên máy chủ chưa đúng (nhờ người lớn kiểm tra)"); break;
                case "not_configured": SetRow(1, DotGray, "Máy chủ chưa cài đặt Adafruit IO"); break;
                case "disabled": SetRow(1, DotGray, "Đang tắt trên máy chủ"); break;
                default: SetRow(1, DotGray, a.message ?? a.state); break;
            }

            // 3. sync state
            int pending = SaveData.PendingCount;
            switch (cloud.Status)
            {
                case CloudSync.State.Syncing: SetRow(2, DotOrange, "Đang đồng bộ…"); break;
                case CloudSync.State.SignedOut: SetRow(2, DotGray, "Chưa đăng nhập – tiến độ chỉ lưu trên máy này"); break;
                case CloudSync.State.Offline: SetRow(2, DotOrange, "Đang chơi offline" + (pending > 0 ? " • " + pending + " thay đổi chờ gửi" : "")); break;
                case CloudSync.State.Error: SetRow(2, DotRed, cloud.StatusText); break;
                default:
                    if (pending > 0) SetRow(2, DotOrange, "Có dữ liệu chưa đồng bộ (" + pending + " thay đổi)" + (cloud.AutoSync ? "" : " – bấm Đồng bộ ngay"));
                    else if (cloud.Status == CloudSync.State.Synced) SetRow(2, DotGreen, "Đồng bộ thành công");
                    else SetRow(2, DotGreen, "Đã kết nối – không có thay đổi mới");
                    break;
            }

            // 4. last sync times
            string game = cloud.LastSync == default ? "chưa có trong lần chơi này" : cloud.LastSync.ToString("HH:mm dd/MM");
            string sent = a != null && !string.IsNullOrEmpty(a.lastPublishUtc) ? LocalTime(a.lastPublishUtc) : "chưa gửi";
            SetRow(3, cloud.LastSync == default ? DotGray : DotGreen, "Máy chủ game: " + game + "  •  Cloud: " + sent);

            autoSyncToggle.sprite = Jungle.Get(cloud.AutoSync ? "toggle_on" : "toggle_off");
            cloudSyncButton.interactable = !syncing && cloud.SignedIn;
            cloudRestoreButton.interactable = !syncing && cloud.SignedIn;
            cloudCheckButton.interactable = !cloudBusy;
            UiKit.SetText(cloudSyncButton, syncing ? "Đang đồng bộ…" : "Đồng bộ ngay");
        }

        private void SetRow(int i, Color32 dot, string text)
        {
            cloudDots[i].color = dot;
            cloudDots[i].sprite = Jungle.Get(dot.Equals(DotGray) ? "dot_off" : "dot_on");
            cloudValues[i].text = text;
        }

        private static string LocalTime(string isoUtc) =>
            DateTime.TryParse(isoUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t.ToLocalTime().ToString("HH:mm dd/MM") : isoUtc;

        // ------------------------------------------------------------ actions

        private void CloudCheck(bool announce)
        {
            if (cloudBusy) return;
            cloudBusy = true;
            if (announce) cloudMessage.text = "Đang kiểm tra kết nối…";
            RefreshCloudPanel();
            CloudSync.Instance.CheckConnection(report =>
            {
                cloudBusy = false;
                if (this == null) return;
                if (announce)
                    cloudMessage.text = !report.backendOk ? "Không kết nối được máy chủ game: " + report.backendError + " Em vẫn chơi được bình thường, tiến độ lưu trên máy."
                        : report.adafruit == null ? "Máy chủ game hoạt động tốt."
                        : report.adafruit.state == "connected" ? "Mọi thứ đều kết nối tốt!" : "Máy chủ game tốt. Cloud: " + report.adafruit.message;
                if (announce && report.backendOk) CloudSuccess();
                RefreshCloudPanel();
            });
        }

        private void CloudSyncNow()
        {
            var cloud = CloudSync.Instance;
            if (!cloud.SignedIn) { cloudMessage.text = "Hãy đăng nhập hồ sơ trước (nút Tài khoản)."; return; }
            cloudBusy = true;
            cloudMessage.text = "Đang đồng bộ…";
            RefreshCloudPanel();
            cloud.SyncNowWithCloud((ok, message) =>
            {
                cloudBusy = false;
                if (this == null) return;
                cloudMessage.text = message;
                if (ok) { CloudSuccess(); CloudCheck(false); }
                else PlayEffect(retryClip, .5f);
                RefreshCloudPanel();
            });
        }

        private void CloudRestore()
        {
            var cloud = CloudSync.Instance;
            if (!cloud.SignedIn) { cloudMessage.text = "Hãy đăng nhập hồ sơ trước để khôi phục tiến trình."; return; }
            cloudBusy = true;
            cloudMessage.text = "Đang tải bản lưu trên máy chủ…";
            RefreshCloudPanel();
            cloud.FetchServerProgress((response, error) =>
            {
                cloudBusy = false;
                if (this == null) return;
                RefreshCloudPanel();
                if (error != null) { cloudMessage.text = error; PlayEffect(retryClip, .5f); return; }
                ShowRestoreDialog(response);
            });
        }

        // Shows both saves side by side; nothing is overwritten unless the player picks the server copy.
        private void ShowRestoreDialog(SyncResponse server)
        {
            restoreCandidate = server.state;
            var local = SaveData.Snapshot();
            local.items = SaveData.LoadItems();   // the sync snapshot carries no bag/outfits (they travel as ops): read them here
            local.skins = SaveData.Skins();
            restoreLocal.text = Describe(local, SaveData.Gold, "lưu trên máy này");
            restoreServer.text = Describe(server.state, server.state.gold, string.IsNullOrEmpty(server.updatedAt) ? "chưa có" : LocalTime(server.updatedAt));
            bool same = Describe(local, SaveData.Gold, "") == Describe(server.state, server.state.gold, "");
            restoreNote.text = same
                ? "Hai bản lưu giống nhau – tiến độ của em đã được cất giữ an toàn trên máy chủ."
                : "Bản trên máy chủ là bản đã gộp từ mọi thiết bị em đăng nhập (sao, màn, vàng và túi đồ được tính đúng một lần). Chọn \"Dùng bản máy chủ\" để máy này lấy đúng bản đó.";
            OpenOverlay(restoreOverlay);
        }

        private static string Describe(ProgressSnapshot s, long gold, string updated)
        {
            int[] stars = s.stars ?? new int[0];
            int completed = 0, total = 0;
            foreach (int v in stars) { if (v > 0) completed++; total += v; }
            int xp = ProgressRules.TotalXp(stars);
            int items = 0;
            if (s.items != null) foreach (var stack in s.items) items += Mathf.Max(0, stack.count);
            return "XP: " + xp + "  •  Cấp " + ProgressRules.Level(xp)
                + "\nVàng: " + CurrencyManager.Format(gold)
                + "\nMàn hoàn thành: " + completed + "/" + StageCount
                + "\nTổng sao: " + total + "/" + (StageCount * 3)
                + "\nCâu đúng: " + s.correct + "  •  Câu sai: " + s.wrong
                + "\nSinh vật: " + (s.creatures?.Count ?? 0) + "  •  Vật phẩm: " + items
                + "\nTrang phục: " + (s.skins?.Count ?? 0)
                + (updated.Length > 0 ? "\nCập nhật: " + updated : "");
        }

        private void ConfirmRestore()
        {
            if (restoreCandidate == null) return;
            if (SaveData.PendingCount > 0)
            {
                restoreNote.text = "Vừa có thay đổi mới chưa gửi. Bấm Khôi phục tiến trình lại một lần nữa nhé.";
                return;
            }
            CloudSync.Instance.RestoreFromServer(restoreCandidate);
            restoreCandidate = null;
            CloseOverlay(restoreOverlay);
            cloudMessage.text = "Đã khôi phục tiến trình từ máy chủ!";
            CloudSuccess();
            RefreshCloudPanel();
            RefreshHome();
        }

        private void CloudSuccess()
        {
            PlayEffect(correctClip, .6f);
            if (!CloudPanelOpen) return;
            cloudSpinner.gameObject.SetActive(false);
            cloudCheck.gameObject.SetActive(true);
            if (!UiMotion.Reduced && isActiveAndEnabled) StartCoroutine(PopCheck());
        }

        private IEnumerator PopCheck()
        {
            var t = cloudCheck.transform;
            for (float x = 0; x < 1; x += Time.unscaledDeltaTime / .35f)
            {
                float s = x < .6f ? Mathf.Lerp(.2f, 1.25f, x / .6f) : Mathf.Lerp(1.25f, 1f, (x - .6f) / .4f);
                t.localScale = Vector3.one * s;
                yield return null;
            }
            t.localScale = Vector3.one;
        }

        private void PlayEffect(AudioClip clip, float volume)
        {
            if (effectSource != null && clip != null) effectSource.PlayOneShot(clip, volume);
        }
    }

    // Rotating sync arrow on the cloud icon.
    public sealed class CloudSpin : MonoBehaviour
    {
        private void Update() => transform.Rotate(0, 0, -200 * Time.unscaledDeltaTime);
    }
}
