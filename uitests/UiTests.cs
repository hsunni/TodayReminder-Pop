using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TodayReminder;

// 在真的視窗上按真的按鈕，時間用假時鐘快轉；喚醒／解鎖用真的 Windows 訊息送進去。
static partial class UiTests
{
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    static int total, fail; static string shots;
    static DateTime now = new DateTime(2026, 12, 26, 9, 0, 0);
    static Controller c; static ContextMenu mmd;

    static void Ok(bool v, string name) { total++; if (!v) fail++; Console.WriteLine((v ? "ok   " : "FAIL ") + name); }
    static void Pump() { Application.Current.Dispatcher.Invoke(new Action(() => { }), DispatcherPriority.ApplicationIdle); }
    static void Go(double minutes) { now = now.AddMinutes(minutes); c.Tick(); Pump(); }
    /// <summary>電腦開著、正常經過一段時間（每分鐘檢查一次），不會被當成睡眠。</summary>
    static void Run(int minutes) { for (var i = 0; i < minutes; i++) Go(1); }
    static void Msg(int m, int w) { SendMessage(new WindowInteropHelper(c.Widget).Handle, m, (IntPtr)w, IntPtr.Zero); Pump(); }
    static void Lock() => Msg(0x2B1, 7);
    static void Unlock() { Msg(0x2B1, 8); Go(0.05); }
    static void Wake() { Msg(0x218, 0x12); Msg(0x218, 7); Go(0.1); }

    static IEnumerable<T> All<T>(DependencyObject o) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
        {
            var ch = VisualTreeHelper.GetChild(o, i);
            if (ch is T) yield return (T)ch;
            foreach (var x in All<T>(ch)) yield return x;
        }
    }
    static string Name(DependencyObject d) => AutomationProperties.GetName(d) + "|" + ((d as ContentControl)?.Content as string);
    static ButtonBase Find(Window w, string text) { Pump(); return All<ButtonBase>(w).FirstOrDefault(b => b.IsVisible && Name(b).Split('|').Contains(text)); }
    static void Click(Window w, string text)
    {
        var b = Find(w, text);
        if (b == null) { Ok(false, "找不到按鈕：" + text + "（有：" + string.Join(", ", All<ButtonBase>(w).Where(x => x.IsVisible).Select(Name)) + "）"); return; }
        if (b is ToggleButton t) t.IsChecked = t.IsChecked != true;
        b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pump();
    }
    static void Pick(ContextMenu m, string text)
    {
        var i = m.Items.OfType<MenuItem>().FirstOrDefault(x => (string)x.Header == text);
        if (i == null) { Ok(false, "找不到選單項目：" + text); return; }
        i.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
    }
    static void Type(EntryBar e, string s) { e.Box.Text = s; Pump(); e.Submit(); Pump(); }
    static bool Has(Window w, string s) { Pump(); return All<TextBlock>(w).Any(t => t.IsVisible && t.Text.Contains(s)) || All<NumText>(w).Any(t => t.IsVisible && t.Text.Contains(s)); }
    static void ShotMenu(FrameworkElement m, string name) => Save(m, m, name);
    static void Shot(Window w, string name) => Save(w, (Visual)w.Content, name);
    static void Save(FrameworkElement w, Visual content, string name)
    {
        Pump();
        var r = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var v = new DrawingVisual();
        using (var d = v.RenderOpen()) { var all = new Rect(0, 0, w.ActualWidth, w.ActualHeight); d.DrawRectangle(new SolidColorBrush(Color.FromRgb(120, 140, 160)), null, all); d.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None }, null, all); }
        r.Render(v);
        var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r));
        using (var f = File.Create(Path.Combine(shots, name + ".png"))) p.Save(f);
    }
    static TaskItem T(string title) => c.Store.Data.Tasks.First(t => t.Title == title);
    static TaskItem On(string title, int day) => c.Store.Data.Tasks.FirstOrDefault(t => t.Title == title && t.Day == "2026-12-" + day);
    static bool Centered(Window w) { Pump(); var a = SystemParameters.WorkArea; return Math.Abs(w.Left + w.ActualWidth / 2 - a.Left - a.Width / 2) < 2 && Math.Abs(w.Top + w.ActualHeight / 2 - a.Top - a.Height / 2) < 2; }

    [STAThread]
    static int Main(string[] args)
    {
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false)) { AutoFlush = true }); shots = args[0]; var dir = args[1];
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += (s, e) => app.Dispatcher.BeginInvoke(new Action(() =>
        {
            try { if (args.Length > 2) GoogleScenario(dir, args[2]); else Scenario(dir); } catch (Exception ex) { fail++; Console.WriteLine("FAIL exception " + ex); }
            Console.WriteLine((total - fail) + "/" + total + " passed"); Console.Out.Flush();
            Environment.Exit(fail == 0 ? 0 : 1);
        }));
        app.Run(); return 1;
    }

    static void Scenario(string dir)
    {
        c = new Controller(dir, () => now) { Idle = () => 0 };
        Theme.Motion = false; c.Start(false); Pump();
        Ok(c.Ask == null, "開機第一秒還沒跳"); Go(0.05);
        Ok(c.Ask != null && !c.Ask.Brief, "開機後跳出完整詢問"); Ok(Centered(c.Ask), "詢問視窗在正中間"); Ok(c.Ask.Topmost, "詢問視窗置頂");
        Ok(c.Ask.Clock.Text == "09:00", "左上角顯示現在時間"); Shot(c.Ask, "1-ask");
        var a = SystemParameters.WorkArea;
        Ok(Math.Abs(c.Widget.Left + c.Widget.ActualWidth - a.Right) < 2 && c.Widget.Top < 60, "小工具在右上角");

        // 輸入與小方框
        Type(c.Ask.Entry, "10:00 開會"); Ok(T("開會").Due == new DateTime(2026, 12, 26, 10, 0, 0), "文字時間");
        c.Ask.Entry.Box.Text = "喝水"; Pick(c.Ask.Entry.WhenMenu(), "每 15 分鐘提醒"); Ok(c.Ask.Entry.Hint.Text.Contains("每 15 分鐘"), "預覽間隔"); Shot(c.Ask, "2-interval");
        Click(c.Ask, "加入任務（Enter）"); Ok(T("喝水").IntervalMinutes == 15, "小方框選間隔 + Enter 圖示"); Ok(c.Ask.Entry.Interval == null, "加入後小方框歸零");
        c.Ask.Entry.Box.Text = "交報告"; Pick(c.Ask.Entry.WhenMenu(), "指定時間…");
        Click(InputWindow.Current, "關閉"); Ok(InputWindow.Current == null, "小輸入視窗 ✕"); Pick(c.Ask.Entry.WhenMenu(), "指定時間…"); InputWindow.Current.Box.Text = "亂打"; InputWindow.Current.Accept(); Ok(InputWindow.Current != null && InputWindow.Current.Error.IsVisible, "時間看不懂會說明"); Shot(InputWindow.Current, "3-time-input");
        InputWindow.Current.Box.Text = "上午8點"; InputWindow.Current.Accept(); Ok(InputWindow.Current != null, "過去的時間不接受");
        InputWindow.Current.Box.Text = "下午3點"; InputWindow.Current.Accept(); Ok(InputWindow.Current == null && c.Ask.Entry.Time?.Hour == 15, "小方框指定時間");
        c.Ask.Entry.Submit(); Ok(T("交報告").Due?.Hour == 15, "指定時間加入");
        Pick(c.Ask.Entry.WhenMenu(), "自訂分鐘數…"); InputWindow.Current.Box.Text = "0"; InputWindow.Current.Accept(); Ok(InputWindow.Current != null, "0 分鐘被擋");
        InputWindow.Current.Box.Text = "45"; InputWindow.Current.Accept(); Type(c.Ask.Entry, "伸展"); Ok(T("伸展").IntervalMinutes == 45, "自訂間隔 45");
        c.Ask.Entry.AddLines("洗衣服\r\n\r\n倒垃圾\r\n"); Ok(T("洗衣服").IntervalMinutes == null && T("倒垃圾") != null, "貼上多行");

        // 清單
        Ok(!c.Ask.ListOpen, "預設在輸入頁"); Click(c.Ask, "今天 todo ›"); Ok(c.Ask.ListOpen && Has(c.Ask, "洗衣服"), "點標題進清單"); Shot(c.Ask, "4-list");
        Click(c.Ask, "刪除「倒垃圾」"); Ok(T("倒垃圾").Deleted && !Has(c.Ask, "倒垃圾"), "刪除");
        var menu = TaskRows.Menu(c, T("洗衣服")); Pick(menu, "每 30 分鐘"); Ok(T("洗衣服").IntervalMinutes == 30, "清單改間隔"); Ok(Find(c.Ask, "每 30 分鐘") != null, "清單顯示新間隔");
        Pick(TaskRows.Menu(c, T("洗衣服")), "修改名稱…"); InputWindow.Current.Box.Text = "洗床單"; InputWindow.Current.Accept(); Ok(Has(c.Ask, "洗床單") && Has(c.Widget, "洗床單"), "改名同步到小工具");
        Pick(TaskRows.Menu(c, T("洗床單")), "不提醒"); Ok(T("洗床單").NextRemind == null, "不提醒");
        Click(c.Ask, "‹ 今天 todo"); Ok(!c.Ask.ListOpen, "返回輸入頁");

        // 進行中
        Click(c.Ask, "今天 todo ›"); Click(c.Ask, "標記為進行中「洗床單」"); Ok(T("洗床單").Started && T("洗床單").NextRemind == null, "標記進行中，不提醒的還是不提醒"); Ok(Has(c.Ask, "1 件進行中") && Has(c.Widget, "洗床單"), "標題下面數得出進行中");
        Click(c.Ask, "標記為進行中「伸展」"); Ok(Find(c.Ask, "每 1.5 小時") != null && Find(c.Widget, "每 1.5 小時") != null, "間隔 45 變 90 分鐘"); Ok(All<CheckBox>(c.Ask).Count(b => b.IsChecked == null) == 2 && All<CheckBox>(c.Widget).Count(b => b.IsChecked == null) == 2, "兩邊的框都填一半"); Click(c.Ask, "標記為進行中「交報告」"); Shot(c.Ask, "22-doing"); Shot(c.Widget, "23-doing-widget");
        mmd = TaskRows.Menu(c, T("伸展")); TaskRows.Open(mmd, Find(c.Ask, "選單")); Pump(); Ok(mmd.Items.OfType<MenuItem>().Any(i => (string)i.Header == "多久提醒一次（進行中會變 2 倍）"), "選單說明倍數"); ShotMenu(mmd, "24-doing-menu"); mmd.IsOpen = false;
        Click(c.Ask, "完成 伸展"); Ok(T("伸展").Done, "進行中按框就完成"); Click(c.Ask, "完成 伸展"); Ok(T("伸展").InProgress, "取消完成回到進行中"); Pick(TaskRows.Menu(c, T("伸展")), "取消進行中"); Ok(!T("伸展").Started && T("伸展").NextRemind == now.AddMinutes(45), "選單取消，間隔恢復");
        Click(c.Widget, "取消進行中「洗床單」"); Click(c.Widget, "取消進行中「交報告」"); Ok(!T("洗床單").Started && !Has(c.Ask, "件進行中"), "小工具也能取消"); Click(c.Ask, "‹ 今天 todo");

        // 放大、縮小
        Click(c.Ask, "放大或還原"); Ok(Math.Abs(c.Ask.ActualWidth - a.Width) < 2 && Math.Abs(c.Ask.ActualHeight - a.Height) < 2, "放大"); Shot(c.Ask, "5-large");
        Click(c.Ask, "放大或還原"); Ok(c.Ask.ActualWidth < 600 && Centered(c.Ask), "還原");
        Click(c.Ask, "縮小"); Ok(c.Ask.WindowState == WindowState.Minimized, "縮小"); c.ShowAsk(); Pump(); Ok(c.Ask.WindowState == WindowState.Normal, "從小工具叫回來");
        c.Ask.Entry.Box.Text = "打到一半"; Click(c.Ask, "開始今天"); Ok(c.Ask == null && c.Engine.PlannedToday, "開始今天"); Ok(T("打到一半") != null, "沒按 Enter 的內容有存");
        Shot(c.Widget, "6-widget");

        // 沒時間任務的提醒
        Run(14); Ok(c.Reminder == null, "14 分鐘還沒提醒"); Run(2);
        Ok(c.Reminder != null && Has(c.Reminder, "喝水") && !Has(c.Reminder, "伸展"), "15 分鐘的先提醒，其他不跟著跳"); Ok(Centered(c.Reminder), "提醒在正中間"); Ok(c.Reminder.Topmost && !c.Reminder.ShowActivated, "提醒置頂、不搶鍵盤"); Shot(c.Reminder, "7-untimed");
        Click(c.Reminder, "知道了 喝水"); Ok(c.Reminder == null, "知道了就關閉"); Run(14); Ok(c.Reminder == null, "還沒到下一輪"); Run(1); Ok(c.Reminder != null, "15 分鐘後再提醒");
        Click(c.Reminder, "完成 喝水"); Ok(T("喝水").Done && c.Reminder == null, "完成"); 
        while (now < new DateTime(2026, 12, 26, 9, 46, 0)) Go(1); Ok(c.Reminder != null && Has(c.Reminder, "伸展"), "45 分鐘的自訂間隔"); Click(c.Reminder, "知道了 伸展");

        // 時間到
        while (now < new DateTime(2026, 12, 26, 9, 59, 0)) Go(1); Ok(c.Reminder == null, "10 點前不跳"); while (now < new DateTime(2026, 12, 26, 10, 0, 30)) Go(0.5);
        Ok(c.Reminder != null && Has(c.Reminder, "開會") && Has(c.Reminder, "打到一半"), "10 點到了，和預設 60 分鐘的一起跳"); Shot(c.Reminder, "8-both");
        Click(c.Reminder, "延後 10 分鐘 開會"); Ok(c.Reminder != null && !Has(c.Reminder, "開會"), "延後一件，另一件還在"); Click(c.Reminder, "知道了 打到一半"); Ok(c.Reminder == null, "都處理完才關");
        Run(9); Ok(c.Reminder == null, "延後中"); Run(2); Ok(c.Reminder != null && Has(c.Reminder, "已過"), "延後 10 分鐘後再跳，標示已過多久"); Shot(c.Reminder, "9-late");
        Click(c.Reminder, "稍後再提醒"); Ok(c.Reminder == null && T("開會").NextRemind > now, "提醒按 ✕ 等於延後"); Run(11);
        Click(c.Reminder, "延後 1 小時 開會"); Ok(T("開會").NextRemind == now.AddMinutes(60), "延後 1 小時");
        c.Pause(); foreach (var t in c.Engine.TodayTasks().Where(t => !t.Done)) t.NextRemind = now; Go(0.1); Ok(c.Reminder == null && Has(c.Widget, "暫停"), "暫停"); c.Resume(); Go(0.1); Ok(c.Reminder != null, "恢復");
        var before = c.Engine.DueNow().Count; Ok(before > 1, "多件一起"); Click(c.Reminder, "全部稍後再提醒"); Ok(c.Reminder == null && c.Engine.DueNow().Count == 0, "全部稍後");

        // 鎖定、喚醒
        c.Engine.SetInterval(T("伸展"), 1); Lock(); Go(5); Ok(c.Reminder == null && c.Ask == null, "鎖定時不跳"); 
        var asked = c.Store.Data.LastAsked; c.Store.Data.LastAsked = now.AddMinutes(-5); Unlock(); Ok(c.Ask == null, "5 分鐘前才問過，解鎖不再問"); Ok(c.Reminder != null, "鎖定期間錯過的，解鎖後補提醒"); Click(c.Reminder, "完成 伸展"); c.Reminder?.Close(); Pump();
        Run(1); Lock(); now = now.AddMinutes(40); Unlock(); Ok(c.Ask != null && c.Ask.Brief, "隔 40 分鐘解鎖，跳簡短詢問"); Ok(Has(c.Ask, "有要新增的嗎"), "簡短問句"); Shot(c.Ask, "10-brief");
        Click(c.Ask, "沒有，關閉"); Ok(c.Ask == null, "一鍵關掉"); Wake(); Ok(c.Ask == null, "剛問過，喚醒不再問"); 
        now = now.AddMinutes(45); Wake(); Ok(c.Ask != null && c.Ask.Brief, "睡眠喚醒會問"); Unlock(); Ok(c.Ask != null, "喚醒+解鎖只有一個視窗"); Click(c.Ask, "關閉"); Ok(c.Ask == null, "✕ 關閉");
        c.Reminder?.Close(); Pump(); Go(0.1); now = now.AddMinutes(50); c.Tick(); Go(0.1); Ok(c.Ask != null, "沒有喚醒訊息時，靠時間跳動補判斷"); Click(c.Ask, "沒有，關閉"); c.Reminder?.Close(); Pump();

        // 小工具
        Type(c.Widget.Entry, "18:00 吃飯"); Ok(T("吃飯").Due?.Hour == 18 && Has(c.Widget, "吃飯"), "小工具新增"); Pick(c.Widget.Entry.WhenMenu(), "每 2 小時提醒"); Type(c.Widget.Entry, "看信"); Ok(T("看信").IntervalMinutes == 120, "小工具小方框");
        Click(c.Widget, "完成 吃飯"); Ok(T("吃飯").Done, "小工具勾選"); Click(c.Widget, "完成 吃飯"); Ok(!T("吃飯").Done && T("吃飯").NextRemind == T("吃飯").Due, "取消勾選，恢復提醒"); Shot(c.Widget, "11-widget");
        var h = c.Widget.ActualHeight; Click(c.Widget, "收合或展開"); Ok(c.Widget.ActualHeight < 80 && !Has(c.Widget, "今天 todo") && Find(c.Widget, "打開清單") != null && Has(c.Widget, c.Engine.TodayTasks().Count(x => x.Done) + "/" + c.Engine.TodayTasks().Count), "收合只剩色帶和進度"); Shot(c.Widget, "12-folded"); Click(c.Widget, "打開清單"); Ok(c.Ask != null && c.Ask.ListOpen, "收合時按進度打開清單"); Click(c.Ask, "關閉"); Click(c.Widget, "收合或展開"); Ok(Math.Abs(c.Widget.ActualHeight - h) < 2, "展開");
        Click(c.Widget, "打開清單"); Ok(c.Ask != null && c.Ask.ListOpen, "小工具標題打開清單"); Ok(c.Reminder == null, "清單開著"); 
        T("看信").NextRemind = now; Go(0.2); Ok(c.Reminder == null, "正在操作時不打斷"); Go(1.2); Ok(c.Reminder != null, "停手一分鐘後照常提醒"); Click(c.Reminder, "知道了 看信"); Click(c.Ask, "關閉");

        // 從提醒視窗標記進行中
        T("看信").NextRemind = now; Go(1.2); Shot(c.Reminder, "25-reminder-start"); Click(c.Reminder, "開始做了 看信"); Ok(c.Reminder == null && T("看信").Started && T("看信").NextRemind == now.AddMinutes(240), "提醒視窗按開始做了，2 小時變 4 小時");
        T("看信").NextRemind = now; Go(0.2); Ok(Has(c.Reminder, "進行中，每 4 小時") && Find(c.Reminder, "開始做了 看信") == null, "再提醒時標示進行中"); Click(c.Reminder, "知道了 看信");

        // 太長的名稱、調整寬度
        const string Long = "把下週專題報告的投影片改好寄給老師，記得附上參考資料和分工表"; var lt = c.Engine.Add("20:00 " + Long); c.Do(() => { });
        Func<Window, FullText> mq = win => { Pump(); return All<FullText>(win).First(x => ((TextBlock)x.Child).Text.StartsWith(Long)); };
        var q = mq(c.Widget); Ok(q.Prepare() && ((FrameworkElement)q.Parent).ToolTip == q.Tip && ((TextBlock)q.Tip.Content).Text == Long, "太長的任務有全名提示"); Shot(c.Widget, "26-long"); q.Tip.IsOpen = true; Pump(); Ok(q.Tip.ActualHeight > 30 && q.Tip.ActualWidth <= 380, "提示框會換行"); ShotMenu(q.Tip, "27-tip"); q.Tip.IsOpen = false; Pump();
        Go(0.5); Ok(mq(c.Widget) == q, "定時更新不重建"); Ok(!All<FullText>(c.Widget).First(x => ((TextBlock)x.Child).Text == "開會").Prepare(), "放得下的不顯示提示");
        var edge = c.Widget.Left + c.Widget.ActualWidth; c.Widget.Resize(700, true); Pump(); Ok(c.Widget.ActualWidth == 700 && Math.Abs(c.Widget.Left + 700 - edge) < 1, "拖左邊變寬，右邊不動"); q = mq(c.Widget); Ok(!q.Prepare(), "變寬後放得下就不顯示提示"); Shot(c.Widget, "28-wide");
        c.Widget.Resize(10, true); Pump(); Ok(c.Widget.ActualWidth == 280 && Math.Abs(c.Widget.Left + 280 - edge) < 1, "最窄的限制"); c.Engine.SetStarted(lt, true); c.Do(() => { }); Shot(c.Widget, "29-narrow"); var lft = c.Widget.Left; c.Widget.Resize(330, false); Pump(); Ok(Math.Abs(c.Widget.Left - lft) < 1 && c.Widget.ActualWidth == 280, "已經靠在螢幕右邊，往右拖不會動"); c.Engine.Settings.WidgetRight = 200; c.Widget.Place(); lft = c.Widget.Left; c.Widget.Resize(330, false); Pump(); Ok(Math.Abs(c.Widget.Left - lft) < 1 && c.Widget.ActualWidth == 330, "拖右邊，左邊不動"); c.Widget.Resize(9999, true); Pump(); Ok(c.Widget.ActualWidth <= 900 && c.Widget.Left >= 0, "最寬的限制");
        c.Engine.Settings.WidgetWidth = null; c.Engine.Settings.WidgetRight = null; c.Widget.Resize(308, true); Pump(); c.Engine.Settings.WidgetRight = null; c.Widget.Place();
        // 有多少任務就多長
        {
            var w = c.Widget; var sv = w.Scroller; var wa = SystemParameters.WorkArea; var many = new System.Collections.Generic.List<TaskItem>();
            Action<int> fill = n => { while (c.Engine.TodayTasks().Count < n) many.Add(c.Engine.Add("任務 " + (many.Count + 1))); while (c.Engine.TodayTasks().Count > n) { c.Engine.Delete(many.Last()); many.RemoveAt(many.Count - 1); } c.Do(() => { }); Pump(); };
            Func<double> gap = () => ((FrameworkElement)((StackPanel)sv.Content).Children[0]).Margin.Top;
            var n0 = c.Engine.TodayTasks().Count; var h0 = w.ActualHeight; Ok(sv.ScrollableHeight < 1, "任務少時不捲動");
            fill(n0 + 3); var h3 = w.ActualHeight; Ok(h3 > h0 + 90 && sv.ScrollableHeight < 1 && gap() == 5, "多三個就變長"); Shot(w, "30-longer");
            fill(30); Console.WriteLine("ok 資訊：工作區 " + wa.Height + "，30 個時高 " + w.ActualHeight + "，列距 " + gap() + "，還要捲 " + sv.ScrollableHeight); Ok(w.Top + w.ActualHeight - 14 <= wa.Bottom + 1 && w.Top >= wa.Top, "30 個不超出螢幕"); Ok(gap() < 5 || sv.ScrollableHeight < 1, "放不下就排緊一點"); Shot(w, "31-thirty");
            fill(34); var h30 = w.ActualHeight; var s30 = sv.ScrollableHeight; fill(38); Ok(sv.ScrollableHeight > s30 + 60 && Math.Abs(w.ActualHeight - h30) < 2, "超過 30 個才捲動，不再變長"); Shot(w, "32-more");
            Ok(w.Entry.TranslatePoint(new Point(0, w.Entry.ActualHeight), w).Y < w.ActualHeight - 14, "輸入框沒被擠掉");
            c.Engine.Settings.WidgetTop = wa.Height - 200; w.Place(); Pump(); Ok(w.Top + w.ActualHeight - 14 <= wa.Bottom + 1, "放在下面時往上長");
            Click(w, "收合或展開"); Ok(w.ActualHeight < 130 && Math.Abs(w.Top - (wa.Top + wa.Height - 200)) < 2, "收合後回到原來的位置"); Click(w, "收合或展開"); c.Engine.Settings.WidgetTop = null; w.Place();
            fill(n0); Ok(Math.Abs(w.ActualHeight - h0) < 2 && gap() == 5, "刪掉後縮回來");
        }
        c.ShowList();  c.Engine.Rename(lt, Long + Long); c.Do(() => { }); Pump(); q = mq(c.Ask); Ok(q.Prepare() && ((TextBlock)q.Tip.Content).Text == Long + Long, "主清單也有全名提示"); Click(c.Ask, "關閉"); c.Do(() => c.Engine.Delete(lt));

        // 設定
        c.ShowSettings(); Pump(); Click(c.SettingsUi, "關閉"); Ok(c.SettingsUi == null, "設定 ✕"); c.ShowSettings(); Pump(); Shot(c.SettingsUi, "13-settings"); c.SettingsUi.Untimed.Text = "abc"; c.SettingsUi.Save(); Pump(); Ok(c.SettingsUi != null && c.SettingsUi.Error.IsVisible, "設定檢查數字");
        c.SettingsUi.Untimed.Text = "40"; c.SettingsUi.Factor.Text = "11"; c.SettingsUi.Save(); Pump(); Ok(c.SettingsUi != null && Has(c.SettingsUi, "1 到 10"), "倍數檢查"); c.SettingsUi.Factor.Text = "3"; c.SettingsUi.Snooze.Text = "5"; c.SettingsUi.Reask.Text = "0"; c.SettingsUi.OnTop.IsChecked = false; c.SettingsUi.Auto.IsChecked = true; Click(c.SettingsUi, "儲存");
        Ok(c.SettingsUi == null && c.Engine.Settings.UntimedMinutes == 40 && !c.Widget.Topmost && Autostart.Enabled, "設定儲存、開機啟動寫入"); Ok(T("打到一半").NextRemind == now.AddMinutes(40), "預設間隔立即生效"); Ok(T("看信").NextRemind == now.AddMinutes(360), "倍數立即生效");
        c.ShowSettings(); Pump(); c.SettingsUi.Auto.IsChecked = false; Click(c.SettingsUi, "儲存"); Ok(!Autostart.Enabled, "關閉開機啟動");
        Lock(); Unlock(); Ok(c.Ask != null, "間隔設 0，每次解鎖都問"); Click(c.Ask, "沒有，關閉");

        // 跨日
        c.Idle = () => 9999; Lock(); now = new DateTime(2026, 12, 27, 2, 0, 0); c.Tick(); Ok(c.Engine.PlannedToday, "凌晨 2 點還算同一天"); now = new DateTime(2026, 12, 27, 8, 0, 0); c.Idle = () => 0; Unlock();
        Ok(c.Ask != null && !c.Ask.Brief, "隔天重新完整詢問"); Ok(Has(c.Ask, "之前沒做完的") && c.Reminder == null, "列出昨天沒做完的"); Ok(Has(c.Ask, "看信（進行中）"), "隔天標示進行中"); Shot(c.Ask, "14-leftovers");
        Click(c.Ask, "不做了 洗床單"); Click(c.Ask, "已完成 看信"); Click(c.Ask, "10 分鐘後再問"); Ok(c.Ask == null && !c.Engine.PlannedToday, "稍後再問"); Run(9); Ok(c.Ask == null, "還沒到"); Run(2); Ok(c.Ask != null && !c.Ask.Brief, "10 分鐘後又問");
        Ok(!T("洗床單").Dropped, "稍後再問時，還不套用選擇"); Click(c.Ask, "不做了 洗床單"); Click(c.Ask, "已完成 看信"); Click(c.Ask, "開始今天");
        Ok(T("洗床單").Dropped && T("看信").Done && On("交報告", 27)?.Due == null && On("交報告", 27) != null && On("交報告", 26).CarriedTo == "2026-12-27", "延續／完成／不做了"); Ok(c.Engine.Leftovers().Count == 0, "昨天的都處理了");

        // 歷史與日期
        c.ShowAsk(); Pump(); Ok(Has(c.Ask, "12/27 週日") && Has(c.Widget, "12/27 週日"), "時間旁邊有日期"); Ok(Find(c.Ask, "回今天") == null, "看今天時不顯示回今天");
        Click(c.Ask, "前一天"); Ok(Has(c.Ask, "12/26 週六") && Find(c.Ask, "‹ 昨天 todo") != null, "左箭頭看昨天"); Ok(Has(c.Ask, "延續到 12/27") && Has(c.Ask, "不做了") && Has(c.Ask, "開會"), "昨天的紀錄完整"); Ok(!c.Ask.Entry.IsVisible, "過去的日子不能新增"); Shot(c.Ask, "17-yesterday");
        Click(c.Ask, "移到今天「洗床單」"); Ok(On("洗床單", 27) != null && Has(c.Ask, "延續到 12/27"), "從昨天移到今天"); Click(c.Ask, "前一天"); Ok(Has(c.Ask, "12/26"), "到最早一天就停"); Click(c.Ask, "回今天"); Ok(Has(c.Ask, "12/27") && Has(c.Ask, "洗床單"), "回今天");
        Click(c.Ask, "後一天"); Ok(Find(c.Ask, "‹ 明天 todo") != null, "右箭頭看明天"); Type(c.Ask.Entry, "9點 看牙醫"); Ok(On("看牙醫", 28)?.Due == new DateTime(2026, 12, 28, 9, 0, 0) && Has(c.Ask, "看牙醫"), "加到明天"); Shot(c.Ask, "18-tomorrow"); Click(c.Ask, "‹ 明天 todo"); Ok(!c.Ask.ListOpen && Has(c.Ask, "12/27"), "點標題回到今天"); Click(c.Ask, "關閉"); Ok(c.Ask == null, "關閉");
        // 選單外觀
        c.ShowAsk(); Pump(); var mm = c.BuildMenu(c.Ask); TaskRows.Open(mm, Find(c.Ask, "選單")); Pump(); Ok(mm.Items.OfType<MenuItem>().Any(i => (string)i.Header == "目前版本：v1.8.0"), "選單顯示版本"); Ok(mm.IsOpen && mm.ActualWidth > 100, "選單打開"); ShotMenu(mm, "19-menu"); mm.IsOpen = false;
        mm = TaskRows.Menu(c, On("洗床單", 27)); TaskRows.Open(mm, Find(c.Ask, "選單")); Pump(); ShotMenu(mm, "20-taskmenu"); mm.IsOpen = false; mm = c.Ask.Entry.WhenMenu(); c.Ask.Entry.PickInterval(30); mm = c.Ask.Entry.WhenMenu(); TaskRows.Open(mm, c.Ask.Entry.When); Pump(); ShotMenu(mm, "21-when"); mm.IsOpen = false; Pick(c.Ask.Entry.WhenMenu(), "清除選擇"); Click(c.Ask, "關閉");

        c.Do(() => c.Engine.Delete(On("看牙醫", 28)));
        // 開著跨日
        c.Idle = () => 9999; while (now < new DateTime(2026, 12, 28, 7, 0, 0)) { now = now.AddMinutes(1.5); c.Tick(); } Ok(c.Ask == null, "整夜開著、沒人用時不問"); c.Idle = () => 0; Go(0.1); Go(0.1); Ok(c.Ask != null && !c.Ask.Brief, "人回來就問新的一天");
        c.Ask.Close(); Pump(); Ok(c.Ask == null && !c.Engine.PlannedToday, "沒填就關，等於稍後再問"); c.ShowAsk(); Pump(); Pick(c.BuildMenu(c.Ask), "今天不用再問"); Ok(c.Ask == null && c.Engine.PlannedToday, "今天不用再問");

        ThunderbirdScenario(dir);

        // 極端內容
        c.ShowAsk(); Type(c.Ask.Entry, string.Concat(Enumerable.Repeat("很長的任務名稱", 20))); for (var i = 0; i < 30; i++) c.Engine.Add("任務" + i); c.Ask.OpenList(); Pump();
        Ok(c.Ask.ActualHeight <= a.Height && c.Ask.Top >= a.Top - 1, "30 件任務不超出螢幕"); Shot(c.Ask, "15-many"); c.Ask.Close(); Pump(); foreach (var t in c.Engine.TodayTasks()) t.NextRemind = now; Go(0.1); Ok(c.Reminder.ActualHeight <= a.Height, "30 件一起提醒不超出螢幕"); Shot(c.Reminder, "16-many"); c.Reminder.Close(); Pump();
        c.Do(() => { throw new IOException("disk full"); }); Ok(File.Exists(Path.Combine(dir, "error.log")), "存檔失敗有記錄、不當掉");
        var again = new Store(Path.Combine(dir, "data.json")); again.Load(); Ok(again.Data.Tasks.Count == c.Store.Data.Tasks.Count, "重開後資料都在");
    }
}
