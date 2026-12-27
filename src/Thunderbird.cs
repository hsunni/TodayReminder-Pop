using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace TodayReminder
{
    /// <summary>
    /// 和 Thunderbird 附加元件溝通。附加元件有事時，Thunderbird 會用「原生訊息」另外啟動這個 exe，
    /// 從標準輸入送一則訊息進來。那個程序只把信件放進 mail 資料夾就結束，由平常執行的程式收走，
    /// 所以寫入任務資料的永遠只有一個程序；程式沒開的時候，信也不會遺失。
    /// </summary>
    public class Thunderbird
    {
        public const string AddonId = "todayreminder@todayreminder.app", HostName = "today_reminder", MutexName = @"Local\TodayReminder.Single";
        /// <summary>測試時換掉，兩組測試同時跑才不會互相影響。</summary>
        public string RegistryKey = @"Software\Mozilla\NativeMessagingHosts\" + HostName;
        public const string SyncPage = "https://calendar.google.com/calendar/syncselect";
        /// <summary>一次標這麼多星號，多半是搬信箱或整批操作，不是要變成任務。</summary>
        const int MaxStars = 20;

        readonly Controller c;
        readonly string dir;
        public Action<string, string> Run = (file, args) => Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true });

        public Thunderbird(Controller c, string dataDir) { this.c = c; dir = dataDir; }

        string Manifest => Path.Combine(dir, "thunderbird-host.json");
        string Seen => SeenFile(dir);
        public string Addon => Path.Combine(dir, "TodayReminder-Thunderbird.xpi");
        static string SeenFile(string dir) => Path.Combine(dir, "thunderbird-connected");
        static string Inbox(string dir) => Path.Combine(dir, "mail");

        public bool Prepared { get { using (var k = Registry.CurrentUser.OpenSubKey(RegistryKey)) return k != null; } }
        /// <summary>附加元件真的聯絡過我們。</summary>
        public bool Connected => Prepared && File.Exists(Seen);

        /// <summary>登記這個 exe，並放好附加元件檔。程式搬家或更新後再呼叫一次就會改用新位置。</summary>
        public void Prepare()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Manifest, new JavaScriptSerializer().Serialize(new Dictionary<string, object>
            {
                ["name"] = HostName, ["description"] = "今日提醒", ["path"] = Process.GetCurrentProcess().MainModule.FileName,
                ["type"] = "stdio", ["allowed_extensions"] = new[] { AddonId },
            }), new UTF8Encoding(false));
            using (var s = typeof(Thunderbird).Assembly.GetManifestResourceStream("thunderbird.xpi"))
            using (var f = File.Create(Addon)) s.CopyTo(f);
            using (var k = Registry.CurrentUser.CreateSubKey(RegistryKey)) k.SetValue("", Manifest);
        }

        public void Disconnect()
        {
            Registry.CurrentUser.DeleteSubKeyTree(RegistryKey, false);
            foreach (var f in new[] { Manifest, Seen, Addon }) File.Delete(f);
        }

        public void ShowAddon() => Run("explorer.exe", "/select,\"" + Addon + "\"");

        /// <summary>
        /// 信件編號是寄件人決定的，引號、反斜線和空白一定要編碼才能放進命令列。
        /// 其他字元照原樣：Thunderbird 140 不會解碼，全部編碼的話會找不到信。
        /// </summary>
        public static string MailUri(string id) => "mid:" + System.Text.RegularExpressions.Regex.Replace(id, @"[^A-Za-z0-9@.!#$%&'*+/=?^_`{|}~:,;()\[\]-]", m => char.IsSurrogate(m.Value[0]) ? "" : Uri.EscapeDataString(m.Value));

        /// <summary>在 Thunderbird 打開這封信。</summary>
        public void OpenMail(TaskItem t)
        {
            var uri = MailUri(t.MailId);
            var exe = FindExe();
            if (exe != null) Run(exe, "\"" + uri + "\""); else Run(uri, "");
        }

        static string FindExe()
        {
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
                using (var k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\thunderbird.exe"))
                {
                    var p = (k?.GetValue("") as string)?.Trim('"');
                    if (p != null && File.Exists(p)) return p;
                }
            return null;
        }

        /// <summary>把 Thunderbird 送來的信件變成今天的任務。</summary>
        public void Collect()
        {
            var inbox = Inbox(dir);
            if (!Directory.Exists(inbox)) return;
            var files = Directory.GetFiles(inbox, "*.json").OrderBy(f => f, StringComparer.Ordinal).ToList();
            if (files.Count == 0) return;
            var skipped = 0;
            c.Do(() =>
            {
                foreach (var f in files)
                {
                    try
                    {
                        var m = Parse(File.ReadAllText(f));
                        var mails = (m["mails"] as IEnumerable).OfType<Dictionary<string, object>>().ToList();
                        var star = m["by"] as string == "star";
                        if (star && mails.Count > MaxStars) skipped += mails.Count;
                        else if (!star || c.Engine.Settings.MailStar)
                            foreach (var x in mails) c.Engine.AddMail(x["subject"] as string, x["id"] as string);
                    }
                    catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is KeyNotFoundException || e is NullReferenceException) { c.Log(e); }
                    File.Delete(f);
                }
            });
            if (skipped > 0) c.Notify("一次有 " + skipped + " 封信標上星號，沒有自動變成任務。要加入的話，在 Thunderbird 選取後按右鍵「加入今天 todo」。");
        }

        static Dictionary<string, object> Parse(string s) => (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(s);

        // ---------- 由 Thunderbird 啟動的程序 ----------

        /// <summary>Thunderbird 啟動時會帶附加元件的 ID 當參數。</summary>
        public static bool IsHost(string[] args) => args.Contains(AddonId);

        public static void Host(string dir, Stream input, Stream output, DateTime now, bool running)
        {
            Dictionary<string, object> reply;
            try { reply = Answer(dir, Parse(Encoding.UTF8.GetString(ReadMessage(input))), now, running); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is InvalidOperationException || e is InvalidCastException || e is KeyNotFoundException)
            {
                reply = new Dictionary<string, object> { ["ok"] = false, ["error"] = e.GetType().Name };
            }
            var b = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(reply));
            output.Write(BitConverter.GetBytes(b.Length), 0, 4); output.Write(b, 0, b.Length); output.Flush();
        }

        static byte[] ReadMessage(Stream s)
        {
            Func<int, byte[]> read = n =>
            {
                var b = new byte[n];
                for (int at = 0, got; at < n; at += got) if ((got = s.Read(b, at, n - at)) <= 0) throw new EndOfStreamException();
                return b;
            };
            var length = BitConverter.ToInt32(read(4), 0);
            if (length < 0 || length > 4 << 20) throw new InvalidDataException("message too long");
            return read(length);
        }

        static Dictionary<string, object> Answer(string dir, Dictionary<string, object> m, DateTime now, bool running)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(SeenFile(dir), "");
            var r = new Dictionary<string, object> { ["ok"] = true, ["running"] = running };
            if (m["type"] as string == "add")
            {
                var inbox = Inbox(dir); Directory.CreateDirectory(inbox);
                var mails = ((IEnumerable)m["mails"]).Cast<Dictionary<string, object>>().Select(x => new Dictionary<string, object> { ["id"] = x["id"], ["subject"] = x["subject"] }).ToArray();
                var name = Path.Combine(inbox, now.Ticks + "-" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(name + ".tmp", new JavaScriptSerializer().Serialize(new Dictionary<string, object> { ["by"] = m["by"], ["mails"] = mails }));
                File.Move(name + ".tmp", name + ".json");
            }
            else
            {
                var store = new Store(Path.Combine(dir, "data.json")); store.Peek();
                var day = Days.Of(now);
                r["day"] = day.ToString("M/d ddd", new System.Globalization.CultureInfo("zh-TW"));
                r["color"] = day.DayOfWeek == DayOfWeek.Sunday ? "sun" : day.DayOfWeek == DayOfWeek.Saturday ? "sat" : "";
                r["tasks"] = new Engine(store, () => now).TodayTasks().Where(t => t.CarriedTo == null && !t.Dropped).Select(t => new Dictionary<string, object>
                {
                    ["title"] = t.Title, ["time"] = t.Due?.ToString("HH:mm") ?? "", ["state"] = t.Done ? "done" : t.InProgress ? "doing" : "open",
                }).ToArray();
            }
            return r;
        }

        public static void Host()
        {
            Mutex running; var alive = Mutex.TryOpenExisting(MutexName, out running); running?.Dispose();
            using (var i = Console.OpenStandardInput())
            using (var o = Console.OpenStandardOutput())
                Host(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TodayReminder"), i, o, DateTime.Now, alive);
        }
    }
}
