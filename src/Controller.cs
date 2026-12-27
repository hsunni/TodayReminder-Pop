using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace TodayReminder
{
    /// <summary>把規則、視窗和 Windows 的喚醒／解鎖事件接在一起。</summary>
    public class Controller
    {
        public readonly Store Store;
        public readonly Engine Engine;
        public readonly GoogleSync Google;
        public readonly Thunderbird Thunderbird;
        public ThunderbirdWindow ThunderbirdUi { get; private set; }
        public GoogleWindow GoogleUi { get; private set; }
        DateTime lastSync = DateTime.MinValue;
        bool toldLogin;
        readonly Func<DateTime> clock;
        readonly string dataDir;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        HwndSource source;
        System.Windows.Forms.NotifyIcon tray;
        DateTime lastTick, lastRefresh;
        DateTime? askAt;
        string lastDay;
        bool askNewDay;
        public bool Locked { get; private set; }
        public bool Exiting { get; private set; }
        public bool PositionDirty;
        public AskWindow Ask { get; private set; }
        public ReminderWindow Reminder { get; private set; }
        public WidgetWindow Widget { get; private set; }
        public SettingsWindow SettingsUi { get; private set; }
        public Func<double> Idle = Native.IdleSeconds;
        public DateTime Now => clock();

        public Controller(string dataDir, Func<DateTime> clock)
        {
            this.dataDir = dataDir; this.clock = clock;
            Store = new Store(Path.Combine(dataDir, "data.json"));
            Store.Load();
            Engine = new Engine(Store, clock);
            Google = new GoogleSync(this, dataDir);
            Thunderbird = new Thunderbird(this, dataDir);
        }

        public void Start(bool startTimer = true)
        {
            lastTick = lastRefresh = Now; lastDay = Engine.Today;
            Widget = new WidgetWindow(this);
            Widget.Show();
            source = (HwndSource)PresentationSource.FromVisual(Widget);
            source.AddHook(Hook);
            Native.WTSRegisterSessionNotification(source.Handle, 0);
            BuildTray();
            Google.StateChanged += () =>
            {
                if (Ask != null) Ask.Topmost = !Google.LoggingIn;
                if (Google.NeedsLogin && !toldLogin) Notify("Google 登入已失效。請從選單重新連結，任務在這台電腦上照常運作。");
                toldLogin = Google.NeedsLogin;
            };
            RequestAsk(1);
            timer.Tick += (s, e) => Tick();
            if (startTimer) timer.Start();
        }

        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            var id = (int)w.ToInt64();
            if (msg == Native.WM_WTSSESSION_CHANGE)
            {
                if (id == Native.WTS_SESSION_LOCK) Locked = true;
                else if (id == Native.WTS_SESSION_UNLOCK) { Locked = false; RequestAsk(1); }
            }
            else if (msg == Native.WM_POWERBROADCAST && (id == Native.PBT_APMRESUMESUSPEND || id == Native.PBT_APMRESUMEAUTOMATIC)) RequestAsk(4);
            else if (msg == 0x7E /* WM_DISPLAYCHANGE */ || msg == 0x1A /* WM_SETTINGCHANGE */)
                Widget.Dispatcher.BeginInvoke(new Action(() => Widget.Place()), DispatcherPriority.Background);
            return IntPtr.Zero;
        }

        /// <summary>幾秒後詢問。喚醒和解鎖常常接連發生，合併成一次。</summary>
        void RequestAsk(int seconds) { askAt = Now.AddSeconds(seconds); lastSync = DateTime.MinValue; }

        public void Tick()
        {
            var now = Now;
            // 有些筆電的新式待機不會送出喚醒事件，用時間突然跳很多來補判斷。
            if (now - lastTick > TimeSpan.FromMinutes(2) && askAt == null) RequestAsk(3);
            // 系統時間被往回調時，不要讓排程卡住。
            if (lastTick - now > TimeSpan.FromMinutes(2)) askAt = null;
            lastTick = now;

            if (Engine.Today != lastDay) { lastDay = Engine.Today; askNewDay = true; RefreshAll(); }
            // 電腦一直開著跨日：等早上六點後、人真的在用電腦時再問。
            if (askNewDay && !Locked && now.Hour >= 6 && Idle() < 60) { askNewDay = false; if (!Engine.PlannedToday && askAt == null) RequestAsk(0); }

            if (PositionDirty && System.Windows.Input.Mouse.LeftButton != System.Windows.Input.MouseButtonState.Pressed) { PositionDirty = false; Store.Save(); }

            Widget.UpdateClock(); Ask?.UpdateClock();
            if (Locked) return;
            // 手機上改的東西靠定時去拿；喚醒和解鎖後會馬上拿一次。
            if (now - lastSync > TimeSpan.FromMinutes(2) || now < lastSync) { lastSync = now; Google.Kick(); }
            if (askAt != null && now >= askAt)
            {
                askAt = null; askNewDay = false;
                if (Ask != null) Restore();
                else if (Engine.ShouldAsk()) ShowAsk();
            }
            Thunderbird.Collect(); ThunderbirdUi?.Poll();
            UpdateReminder();
            if (now - lastRefresh > TimeSpan.FromSeconds(20)) { lastRefresh = now; Widget.Refresh(); }
        }

        public void ShowAsk()
        {
            if (Ask != null)
            {
                if (Ask.Brief == Engine.PlannedToday) { Restore(); return; }
                Ask.Close();
            }
            Ask = new AskWindow(this, Engine.PlannedToday);
            Ask.Show();
        }

        void Restore()
        {
            if (Ask.WindowState == WindowState.Minimized) Ask.WindowState = WindowState.Normal;
            Ask.Activate(); Ask.Entry.Box.Focus();
        }

        public void ShowList() { ShowAsk(); Ask.OpenList(); }

        public void AskClosed(AskResult r)
        {
            var brief = Ask != null && Ask.Brief;
            Ask = null;
            if (r == AskResult.Later) askAt = Now.AddMinutes(10);
            else if (brief) Engine.MarkAsked();
            else Engine.MarkPlanned();
            RefreshAll();
        }

        void UpdateReminder()
        {
            var due = Engine.DueNow();
            if (due.Count == 0) { var r = Reminder; Reminder = null; r?.CloseQuietly(); return; }
            // 正在填今天的任務時先不打斷；停手超過一分鐘才跳。
            if (Reminder == null && Ask != null && Now - Ask.LastActivity < TimeSpan.FromMinutes(1)) return;
            var fresh = false;
            if (Reminder == null)
            {
                var w = new ReminderWindow(this); Reminder = w;
                w.Closed += (s, e) => { if (Reminder == w) Reminder = null; };
                fresh = w.Show(due);
                w.Show();
            }
            else fresh = Reminder.Show(due);
            if (fresh && Engine.Settings.Sound) System.Media.SystemSounds.Exclamation.Play();
        }

        /// <summary>視窗自己要關（例如 Alt+F4）時先放手，避免更新畫面時又去關它一次。</summary>
        public void ReminderClosing(ReminderWindow w) { if (Reminder == w) Reminder = null; }

        /// <summary>執行一個會改資料的動作，然後更新所有畫面。</summary>
        public void Do(Action a)
        {
            try { a(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log(ex); Notify("存檔失敗，請確認磁碟空間。剛才的變更還沒寫入硬碟。"); }
            RefreshAll();
        }

        void RefreshAll()
        {
            Widget?.Refresh();
            Ask?.Refresh();
            if (!Locked && Reminder != null) UpdateReminder();
        }

        public ContextMenu BuildMenu(AskWindow from)
        {
            var m = Theme.Menu();
            if (from == null) m.Items.Add(TaskRows.Item("新增任務", ShowAsk, icon: "＋"));
            else if (!from.Brief) m.Items.Add(TaskRows.Item("今天不用再問", from.Skip, icon: "略過"));
            if (Engine.PausedUntil > Now) m.Items.Add(TaskRows.Item("恢復提醒", Resume, icon: "恢復"));
            else m.Items.Add(TaskRows.Item("暫停提醒 1 小時", Pause, icon: "暫停"));
            m.Items.Add(TaskRows.Item(Google.Connected ? "Google 日曆" : Google.NeedsLogin ? "重新連結 Google 日曆" : "連結 Google 日曆", ShowGoogle, icon: "日曆"));
            m.Items.Add(TaskRows.Item(Thunderbird.Connected ? "Thunderbird" : "連結 Thunderbird", ShowThunderbird, icon: "信件"));
            m.Items.Add(TaskRows.Item("設定", ShowSettings, icon: "設定"));
            m.Items.Add(new Separator());
            m.Items.Add(TaskRows.Item("結束程式", Exit, icon: "結束"));
            m.Items.Add(new Separator());
            m.Items.Add(new MenuItem { Header = "目前版本：v" + typeof(Controller).Assembly.GetName().Version.ToString(3), IsEnabled = false });
            return m;
        }

        public void OpenDataFolder() { Directory.CreateDirectory(dataDir); Process.Start("explorer.exe", "\"" + dataDir + "\""); }

        public void Pause() { Engine.PausedUntil = Now.AddHours(1); RefreshAll(); }
        public void Resume() { Engine.PausedUntil = null; RefreshAll(); }

        public void ShowSettings()
        {
            if (SettingsUi != null) { SettingsUi.Activate(); return; }
            SettingsUi = new SettingsWindow(this);
            SettingsUi.Closed += (s, e) => SettingsUi = null;
            SettingsUi.Show();
        }

        public void ShowGoogle()
        {
            if (GoogleUi != null) { GoogleUi.Activate(); return; }
            GoogleUi = new GoogleWindow(this);
            GoogleUi.Closed += (s, e) => GoogleUi = null;
            GoogleUi.Show();
        }

        public void ShowThunderbird()
        {
            if (ThunderbirdUi != null) { ThunderbirdUi.Activate(); return; }
            ThunderbirdUi = new ThunderbirdWindow(this);
            ThunderbirdUi.Closed += (s, e) => ThunderbirdUi = null;
            ThunderbirdUi.Show();
        }

        public void OpenMail(TaskItem t)
        {
            try { Thunderbird.OpenMail(t); }
            catch (System.ComponentModel.Win32Exception e) { Log(e); Notify("找不到 Thunderbird，沒辦法打開這封信。"); }
        }

        void BuildTray()
        {
            using (var icon = AppIcon.Open())
                tray = new System.Windows.Forms.NotifyIcon { Icon = new System.Drawing.Icon(icon, 16, 16), Text = "今日提醒", Visible = true };
            tray.MouseUp += (s, e) =>
            {
                if (e.Button != System.Windows.Forms.MouseButtons.Right) return;
                // 先把焦點拿過來，點選單外面時選單才會自己收掉。
                Native.SetForegroundWindow(source.Handle);
                var menu = BuildMenu(null); menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint; menu.IsOpen = true;
            };
            tray.DoubleClick += (s, e) => ShowAsk();
        }

        public void Notify(string text) => tray?.ShowBalloonTip(5000, "今日提醒", text, System.Windows.Forms.ToolTipIcon.Warning);

        public void Log(Exception ex)
        {
            try { Directory.CreateDirectory(dataDir); File.AppendAllText(Path.Combine(dataDir, "error.log"), Now.ToString("s") + " " + ex + Environment.NewLine); }
            catch (IOException) { }
        }

        public void Exit()
        {
            Exiting = true; timer.Stop();
            if (source != null) Native.WTSUnRegisterSessionNotification(source.Handle);
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            Application.Current.Shutdown();
        }
    }
}
