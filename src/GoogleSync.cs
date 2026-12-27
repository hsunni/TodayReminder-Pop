using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;

namespace TodayReminder
{
    [DataContract]
    public class GoogleAccount
    {
        [DataMember] public string ClientId;
        [DataMember] public string ClientSecret;
        [DataMember] public string ProjectId;
        [DataMember] public string RefreshToken;
        [DataMember] public string CalendarId;
        [DataMember] public string SyncToken;
        [DataMember] public DateTime? LastSync;
    }

    /// <summary>給使用者看的錯誤，訊息可以直接顯示。</summary>
    public class GoogleException : Exception
    {
        public readonly HttpStatusCode Status; public readonly string Reason;
        public GoogleException(string message, HttpStatusCode status = 0, string reason = null) : base(message) { Status = status; Reason = reason; }
    }

    /// <summary>
    /// 跟自己建立的「今日提醒」日曆雙向同步。權限只有 calendar.app.created，讀不到使用者其他的日曆。
    /// 全部在 UI 執行緒上跑（網路等待是非同步的），所以不需要鎖。
    /// </summary>
    public class GoogleSync
    {
        const string Scope = "https://www.googleapis.com/auth/calendar.app.created";
        const string DonePrefix = "✓ ", CarriedPrefix = "→ ", DroppedPrefix = "✗ ", StartedPrefix = "進行中：";
        public string AuthUrl = "https://accounts.google.com/o/oauth2/v2/auth", TokenUrl = "https://oauth2.googleapis.com/token",
            RevokeUrl = "https://oauth2.googleapis.com/revoke", Api = "https://www.googleapis.com/calendar/v3";
        public Action<string> OpenBrowser = url => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

        readonly Controller c;
        readonly string file;
        readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        readonly DispatcherTimer debounce = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        GoogleAccount account = new GoogleAccount();
        string accessToken; DateTime accessExpires;
        CancellationTokenSource login;
        bool applying;

        public bool Busy { get; private set; }
        public bool Connected => account.RefreshToken != null && !NeedsLogin;
        public bool NeedsLogin { get; private set; }
        public bool HasClient => account.ClientId != null;
        /// <summary>JSON 檔屬於哪個 Google Cloud 專案，用來分辨新舊檔案。</summary>
        public string ProjectId => account.ProjectId;
        /// <summary>登入沒問題，但專案還沒啟用 Calendar API。</summary>
        public bool ApiDisabled { get; private set; }
        public const string SetupPage = "https://console.cloud.google.com/auth/overview/personal", ApiPage = "https://console.cloud.google.com/apis/library/calendar-json.googleapis.com";
        const string WrongAccount = "登入的帳號不對。請用建立 Google Cloud 專案的那個帳號登入。";
        public bool LoggingIn => login != null;
        public string Error { get; private set; }
        public DateTime? LastSync => account.LastSync;
        public event Action StateChanged;

        public GoogleSync(Controller c, string dataDir)
        {
            this.c = c; file = Path.Combine(dataDir, "google.dat");
            Load();
            debounce.Tick += async (s, e) => { debounce.Stop(); await Sync(); };
            c.Store.Changed += () => { if (!applying) Kick(); };
        }

        // 登入憑證用 Windows 的 DPAPI 加密，只有同一個 Windows 使用者解得開。
        void Load()
        {
            if (!File.Exists(file)) return;
            try
            {
                using (var s = new MemoryStream(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)))
                    account = (GoogleAccount)new DataContractJsonSerializer(typeof(GoogleAccount)).ReadObject(s) ?? account;
            }
            catch (Exception e) when (e is CryptographicException || e is SerializationException || e is IOException) { c.Log(e); }
        }

        void SaveAccount()
        {
            using (var s = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(GoogleAccount)).WriteObject(s, account);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, ProtectedData.Protect(s.ToArray(), null, DataProtectionScope.CurrentUser));
            }
        }

        // ---------- 登入 ----------

        /// <summary>讀 Google Cloud 下載的用戶端 JSON。</summary>
        public void UseClientFile(string path)
        {
            Dictionary<string, object> root;
            try { root = Parse(File.ReadAllText(path)); }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { throw new GoogleException("這個檔案不是 Google 下載的 JSON。"); }
            if (root.ContainsKey("web")) throw new GoogleException("這是「網頁應用程式」的用戶端，請重新建立，類型選「電腦版應用程式」。");
            var i = Get(root, "installed") as Dictionary<string, object>;
            if (Str(i, "client_id") == null) throw new GoogleException("這個檔案裡找不到用戶端資料，請選 Google Cloud 下載的 client_secret 開頭的 JSON。");
            // 換了用戶端就看不到舊用戶端建立的日曆，要重新建一本。
            if (account.ClientId != Str(i, "client_id")) account.CalendarId = null;
            account.ClientId = Str(i, "client_id"); account.ClientSecret = Str(i, "client_secret"); account.ProjectId = Str(i, "project_id");
            SaveAccount();
        }

        public async Task Login()
        {
            if (login != null) return;
            var cts = login = new CancellationTokenSource(TimeSpan.FromMinutes(5)); Error = null; Notify();
            var listener = new TcpListener(IPAddress.Loopback, 0);
            try
            {
                listener.Start();
                var redirect = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;
                string verifier = Token(48), state = Token(24), challenge;
                using (var sha = SHA256.Create()) challenge = B64(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
                OpenBrowser(AuthUrl + "?" + Query(new Dictionary<string, string>
                {
                    ["client_id"] = account.ClientId, ["redirect_uri"] = redirect, ["response_type"] = "code", ["scope"] = Scope,
                    ["code_challenge"] = challenge, ["code_challenge_method"] = "S256", ["state"] = state, ["access_type"] = "offline", ["prompt"] = "consent",
                }));
                using (cts.Token.Register(listener.Stop))
                {
                    var code = await WaitForCode(listener, state);
                    var r = await PostForm(new Dictionary<string, string>
                    {
                        ["client_id"] = account.ClientId, ["client_secret"] = account.ClientSecret, ["code"] = code,
                        ["code_verifier"] = verifier, ["grant_type"] = "authorization_code", ["redirect_uri"] = redirect,
                    });
                    if (!(Str(r, "scope") ?? Scope).Split(' ').Contains(Scope)) throw new GoogleException("登入時沒有勾選日曆權限，請再連結一次並勾選。");
                    if (Str(r, "refresh_token") == null) throw new GoogleException("Google 沒有給長期登入的憑證，請再連結一次。");
                    account.RefreshToken = Str(r, "refresh_token"); UseAccess(r);
                    NeedsLogin = false; SaveAccount();
                }
            }
            catch (Exception e) when (cts.IsCancellationRequested && (e is ObjectDisposedException || e is SocketException || e is InvalidOperationException))
            {
                Error = "登入已取消或超過 5 分鐘。";
            }
            catch (Exception e) when (IsExpected(e)) { Error = Explain(e); }
            finally { listener.Stop(); login = null; cts.Dispose(); Notify(); }
            if (Connected && Error == null) await Sync();
        }

        public void CancelLogin() => login?.Cancel();

        static async Task<string> WaitForCode(TcpListener listener, string state)
        {
            while (true)
                using (var client = await listener.AcceptTcpClientAsync())
                {
                    client.ReceiveTimeout = 5000;
                    var stream = client.GetStream(); string line;
                    using (var reader = new StreamReader(stream, Encoding.ASCII, false, 4096, true))
                    {
                        // 瀏覽器可能先開一條空的連線，不理它，繼續等下一條。
                        var read = reader.ReadLineAsync();
                        if (await Task.WhenAny(read, Task.Delay(5000)) != read) continue;
                        try { line = read.Result; } catch (AggregateException) { continue; }
                    }
                    var parts = (line ?? "").Split(' ');
                    var q = parts.Length > 1 && parts[1].Contains("?") ? ParseQuery(parts[1].Substring(parts[1].IndexOf('?') + 1)) : new Dictionary<string, string>();
                    var ok = q.ContainsKey("state") && q["state"] == state && (q.ContainsKey("code") || q.ContainsKey("error"));
                    var text = !ok ? "" : q.ContainsKey("code") ? "已經連結，可以關掉這個分頁，回到「今日提醒」。" : "沒有完成授權，可以關掉這個分頁。";
                    var body = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>今日提醒</title><body style='font:20px sans-serif;text-align:center;padding-top:20vh'>" + text);
                    var head = Encoding.ASCII.GetBytes("HTTP/1.1 " + (ok ? "200 OK" : "404 Not Found") + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
                    try { await stream.WriteAsync(head, 0, head.Length); await stream.WriteAsync(body, 0, body.Length); } catch (IOException) { }
                    if (!ok) continue;
                    if (q.ContainsKey("code")) return q["code"];
                    throw new GoogleException(q["error"] == "access_denied" ? "你在 Google 頁面取消了授權。" : q["error"] == "client_user_mismatch" ? WrongAccount : "Google 拒絕了登入（" + q["error"] + "）。");
                }
        }

        /// <summary>中斷連結：撤銷權限並刪掉憑證。日曆和裡面的內容都留著。</summary>
        public async Task Disconnect()
        {
            var token = account.RefreshToken;
            account.RefreshToken = null; accessToken = null; NeedsLogin = false; Error = null;
            SaveAccount(); Notify();
            if (token == null) return;
            try { using (await http.PostAsync(RevokeUrl, new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = token }))) { } }
            catch (Exception e) when (IsExpected(e)) { c.Log(e); }
        }

        // ---------- 同步 ----------

        /// <summary>有變更：等三秒沒有再變才同步。</summary>
        public void Kick() { if (!Connected) return; debounce.Stop(); debounce.Start(); }

        public async Task Sync()
        {
            if (!Connected || Busy) return;
            Busy = true; Notify();
            try
            {
                for (var attempt = 0; ; attempt++)
                {
                    try
                    {
                        if (account.CalendarId == null) await CreateCalendar();
                        await Pull();
                        await Push();
                        break;
                    }
                    catch (GoogleException e) when (attempt == 0 && e.Status == HttpStatusCode.Gone) { account.SyncToken = null; }
                    catch (GoogleException e) when (attempt == 0 && e.Status == HttpStatusCode.NotFound)
                    {
                        // 日曆在 Google 那邊被刪掉，或換了帳號：重建一本，全部重新上傳。
                        account.CalendarId = null;
                    }
                }
                account.LastSync = c.Now; Error = null; ApiDisabled = false;
                SaveAccount();
            }
            catch (Exception e) when (IsExpected(e)) { Error = Explain(e); c.Log(e); }
            finally { Busy = false; Notify(); }
            // 同步途中又改了東西，再排一次。
            if (Connected && Error == null && c.Store.Data.Tasks.Any(Dirty)) Kick();
        }

        async Task CreateCalendar()
        {
            var body = new Dictionary<string, object> { ["summary"] = "今日提醒", ["description"] = "由「今日提醒」桌面程式建立。" };
            if (TimeZoneInfo.Local.Id == "Taipei Standard Time") body["timeZone"] = "Asia/Taipei";
            var r = await Call(HttpMethod.Post, "/calendars", body);
            account.CalendarId = Str(r, "id"); account.SyncToken = null;
            foreach (var t in c.Store.Data.Tasks) t.SyncedHash = null;
            SaveTasks();
            SaveAccount();
        }

        string Events => "/calendars/" + Uri.EscapeDataString(account.CalendarId) + "/events";

        async Task Pull()
        {
            string page = null, next = null; var changed = false;
            var items = new List<Dictionary<string, object>>();
            do
            {
                var q = new Dictionary<string, string> { ["maxResults"] = "2500", ["showDeleted"] = "true" };
                if (account.SyncToken != null) q["syncToken"] = account.SyncToken;
                if (page != null) q["pageToken"] = page;
                var r = await Call(HttpMethod.Get, Events + "?" + Query(q), null);
                items.AddRange(((IEnumerable)Get(r, "items") ?? new object[0]).OfType<Dictionary<string, object>>());
                page = Str(r, "nextPageToken"); next = Str(r, "nextSyncToken") ?? next;
            } while (page != null);
            foreach (var e in items) changed |= Apply(e);
            if (changed) SaveTasks();
            // 任務先存好才往前推進度，中途當掉最多是重看一次。
            account.SyncToken = next; SaveAccount();
        }

        void SaveTasks()
        {
            applying = true;
            try { c.Do(c.Store.Save); } finally { applying = false; }
        }

        /// <summary>把 Google 那邊的一筆變更套用到本機。回傳本機資料有沒有改變。</summary>
        bool Apply(Dictionary<string, object> e)
        {
            var id = Str(e, "id");
            var t = c.Store.Data.Tasks.FirstOrDefault(x => EventId(x) == id);
            DateTimeOffset updated;
            if (!DateTimeOffset.TryParse(Str(e, "updated"), CultureInfo.InvariantCulture, DateTimeStyles.None, out updated)) updated = DateTimeOffset.MinValue;
            // 兩邊都改過時，後改的算數。
            if (t != null && Dirty(t) && t.UpdatedAt >= updated.LocalDateTime) return false;

            if (Str(e, "status") == "cancelled")
            {
                if (t == null) return false;
                var was = t.Deleted;
                t.Deleted = true; t.UpdatedAt = updated.LocalDateTime; t.SyncedHash = Hash(t);
                return !was;
            }
            // 重複活動沒辦法對應成單日任務，留在日曆裡不動它。
            if (Get(e, "recurrence") != null || Get(e, "recurringEventId") != null) return false;

            var title = Str(e, "summary") ?? ""; bool done = false, dropped = false, carried = false, started = false;
            if (title.StartsWith("✓")) { done = true; title = title.Substring(1); }
            else if (title.StartsWith(DroppedPrefix)) { dropped = true; title = title.Substring(1); }
            else if (title.StartsWith(CarriedPrefix)) { carried = true; title = title.Substring(1); }
            // 手機上打半形冒號也算。
            else if (title.StartsWith(StartedPrefix) || title.StartsWith("進行中:")) { started = true; title = title.Substring(StartedPrefix.Length); }
            title = title.Trim(); if (title.Length == 0) title = "（沒有名稱）";
            var start = Get(e, "start") as Dictionary<string, object>;
            DateTime day; DateTime? due = null; DateTimeOffset at;
            if (Str(start, "date") != null) day = Days.Parse(Str(start, "date"));
            else if (DateTimeOffset.TryParse(Str(start, "dateTime"), CultureInfo.InvariantCulture, DateTimeStyles.None, out at))
            {
                var l = at.LocalDateTime; due = new DateTime(l.Year, l.Month, l.Day, l.Hour, l.Minute, 0); day = Days.Of(due.Value);
            }
            else return false;

            if (t == null) { t = new TaskItem { ExternalId = id, CreatedAt = c.Now }; c.Store.Data.Tasks.Add(t); }
            var props = Get(Get(e, "extendedProperties") as Dictionary<string, object>, "private") as Dictionary<string, object>;
            c.Engine.ApplyRemote(t, title, day, due, done, dropped || carried ? t.Started : started);
            t.Dropped = dropped; t.CarriedTo = carried ? Str(props, "carriedTo") ?? t.CarriedTo : null;
            t.UpdatedAt = updated.LocalDateTime;
            var h = Hash(t); var changed = t.SyncedHash != h; t.SyncedHash = h;
            return changed;
        }

        async Task Push()
        {
            foreach (var t in c.Store.Data.Tasks.Where(Dirty).ToList())
            {
                var h = Hash(t);
                try { if (!await PushOne(t)) h = null; }
                // 單一任務的內容被拒絕時記錄下來跳過，不要擋住其他任務。
                catch (GoogleException e) when (e.Status == HttpStatusCode.BadRequest) { c.Log(e); }
                // 記下送出時的內容；等待途中又改的話，雜湊不同，下次會再送。
                t.SyncedHash = h;
                SaveTasks();
            }
        }

        /// <summary>回傳 false 代表 Google 那邊的活動已經不在了，下一輪重新新增。</summary>
        async Task<bool> PushOne(TaskItem t)
        {
            var path = Events + "/" + EventId(t);
            if (t.Deleted) { await Call(HttpMethod.Delete, path, null, HttpStatusCode.NotFound, HttpStatusCode.Gone); return true; }
            var isNew = t.SyncedHash == null;
            if (isNew)
            {
                var body = Body(t, false); body["id"] = EventId(t);
                if (await Call(HttpMethod.Post, Events, body, HttpStatusCode.Conflict) != null) return true;
            }
            if (await Call(new HttpMethod("PATCH"), path, Body(t, true), HttpStatusCode.NotFound, HttpStatusCode.Gone) != null) return true;
            // 這個 ID 用過又被清掉了，換一個新的。
            if (isNew) t.ExternalId = Guid.NewGuid().ToString("N");
            return false;
        }

        static string EventId(TaskItem t) => t.ExternalId ?? t.Id;

        static bool Dirty(TaskItem t) => !(t.Deleted && t.SyncedHash == null) && t.SyncedHash != Hash(t);

        /// <summary>只算會顯示在日曆上的內容，延後提醒之類的不會觸發上傳。</summary>
        static string Hash(TaskItem t)
        {
            var s = t.Deleted ? "deleted" : new JavaScriptSerializer().Serialize(Body(t, false));
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s)), 0, 8).Replace("-", "");
        }

        static Dictionary<string, object> Body(TaskItem t, bool patch)
        {
            var active = !t.Done && !t.Dropped && t.CarriedTo == null;
            Func<DateTime?, DateTime, Dictionary<string, object>> time = (at, date) =>
            {
                var d = new Dictionary<string, object>();
                if (at != null) d["dateTime"] = new DateTimeOffset(at.Value).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
                else d["date"] = Days.Key(date);
                // 從全天改成有時間（或反過來）時，要明確清掉另一種。
                if (patch) d[at != null ? "date" : "dateTime"] = null;
                return d;
            };
            var day = Days.Parse(t.Day);
            var b = new Dictionary<string, object>
            {
                ["summary"] = (t.Done ? DonePrefix : t.Dropped ? DroppedPrefix : t.CarriedTo != null ? CarriedPrefix : t.Started ? StartedPrefix : "") + t.Title,
                ["start"] = time(t.Due, day), ["end"] = time(t.Due?.AddMinutes(30), day.AddDays(1)),
                ["transparency"] = "transparent",
                ["reminders"] = new Dictionary<string, object>
                {
                    ["useDefault"] = false,
                    ["overrides"] = active && t.Due != null ? new object[] { new Dictionary<string, object> { ["method"] = "popup", ["minutes"] = 0 } } : new object[0],
                },
                ["extendedProperties"] = new Dictionary<string, object> { ["private"] = new Dictionary<string, object> { ["carriedTo"] = t.CarriedTo ?? "" } },
            };
            if (patch) b["status"] = "confirmed";
            return b;
        }

        // ---------- HTTP ----------

        void UseAccess(Dictionary<string, object> r)
        {
            accessToken = Str(r, "access_token");
            accessExpires = DateTime.UtcNow.AddSeconds(Convert.ToInt32(Get(r, "expires_in") ?? 3600) - 60);
        }

        async Task<Dictionary<string, object>> PostForm(Dictionary<string, string> form)
        {
            foreach (var k in form.Where(x => x.Value == null).Select(x => x.Key).ToList()) form.Remove(k);
            using (var r = await http.PostAsync(TokenUrl, new FormUrlEncodedContent(form))) return await Read(r);
        }

        /// <summary>呼叫日曆 API。遇到 allowed 裡的狀態碼時回傳 null，不當成錯誤。</summary>
        async Task<Dictionary<string, object>> Call(HttpMethod method, string path, object body, params HttpStatusCode[] allowed)
        {
            for (var attempt = 0; ; attempt++)
            {
                if (accessToken == null || DateTime.UtcNow >= accessExpires)
                    UseAccess(await PostForm(new Dictionary<string, string> { ["client_id"] = account.ClientId, ["client_secret"] = account.ClientSecret, ["grant_type"] = "refresh_token", ["refresh_token"] = account.RefreshToken }));
                using (var m = new HttpRequestMessage(method, Api + path))
                {
                    m.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                    if (body != null) m.Content = new StringContent(new JavaScriptSerializer().Serialize(body), Encoding.UTF8, "application/json");
                    using (var r = await http.SendAsync(m))
                    {
                        if (r.StatusCode == HttpStatusCode.Unauthorized && attempt == 0) { accessToken = null; continue; }
                        if (allowed.Contains(r.StatusCode)) return null;
                        return await Read(r);
                    }
                }
            }
        }

        async Task<Dictionary<string, object>> Read(HttpResponseMessage r)
        {
            var text = await r.Content.ReadAsStringAsync();
            Dictionary<string, object> d;
            try { d = string.IsNullOrWhiteSpace(text) ? new Dictionary<string, object>() : Parse(text); }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { d = new Dictionary<string, object>(); }
            if (r.IsSuccessStatusCode) return d;
            var reason = Get(d, "error") as string;
            var err = Get(d, "error") as Dictionary<string, object>;
            if (err != null) reason = Str(((IEnumerable)Get(err, "errors"))?.OfType<Dictionary<string, object>>().FirstOrDefault(), "reason") ?? Str(err, "status");
            if (reason == "invalid_grant")
            {
                accessToken = null; NeedsLogin = true;
                throw new GoogleException("Google 登入已失效，請重新連結。", r.StatusCode, reason);
            }
            ApiDisabled = reason == "accessNotConfigured" || reason == "SERVICE_DISABLED";
            throw new GoogleException(
                ApiDisabled ? "這個 Google Cloud 專案還沒有啟用 Google Calendar API。啟用後等一兩分鐘，再按「立即同步」。"
                : reason == "client_user_mismatch" ? WrongAccount
                : reason == "invalid_client" ? "用戶端資料不正確，請重新選擇 JSON 檔。"
                : (int)r.StatusCode == 429 || reason == "rateLimitExceeded" || reason == "userRateLimitExceeded" ? "Google 暫時限制流量，稍後會自動再試。"
                : "Google 回應錯誤（" + (int)r.StatusCode + (reason == null ? "" : " " + reason) + "），稍後會自動再試。", r.StatusCode, reason);
        }

        static bool IsExpected(Exception e) => e is GoogleException || e is HttpRequestException || e is TaskCanceledException || e is IOException || e is SocketException
            || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception;
        static string Explain(Exception e) => e is GoogleException ? e.Message : e is HttpRequestException || e is TaskCanceledException || e is SocketException ? "連不上 Google，恢復網路後會自動再試。" : "發生錯誤：" + e.Message;
        void Notify() => StateChanged?.Invoke();

        static Dictionary<string, object> Parse(string s) => new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(s) as Dictionary<string, object> ?? new Dictionary<string, object>();
        static object Get(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) ? v : null; }
        static string Str(Dictionary<string, object> d, string k) => Get(d, k) as string;
        static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        static string Token(int bytes) { var b = new byte[bytes]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return B64(b); }
        static string Query(Dictionary<string, string> q) => string.Join("&", q.Select(x => x.Key + "=" + Uri.EscapeDataString(x.Value)));
        static Dictionary<string, string> ParseQuery(string s)
        {
            var d = new Dictionary<string, string>();
            foreach (var p in s.Split('&')) { var i = p.IndexOf('='); if (i > 0) d[p.Substring(0, i)] = Uri.UnescapeDataString(p.Substring(i + 1).Replace('+', ' ')); }
            return d;
        }
    }
}
