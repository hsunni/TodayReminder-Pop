using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace TodayReminder
{
    /// <summary>主視窗：輸入今天要做的事；點「今天 todo」進入清單。</summary>
    public class AskWindow : Window
    {
        readonly Controller c;
        /// <summary>當天已經填過，只簡短問有沒有要新增的。</summary>
        public readonly bool Brief;
        public readonly EntryBar Entry;
        public readonly NumText Clock = Theme.Num("", 40, Theme.OnBand);
        public readonly Button Heading;
        readonly TextBlock question = Theme.Label("", 14, Theme.Muted);
        readonly StackPanel list = new StackPanel(), main = new StackPanel();
        readonly ScrollViewer listPage;
        readonly Dictionary<TaskItem, string> leftovers = new Dictionary<TaskItem, string>();
        readonly Button close;
        readonly double normalWidth = 588;
        readonly FrameworkElement[] page;
        int added;
        bool finished;
        readonly NumText date = Theme.Num("", 23, Theme.OnBand);
        readonly Button prev, next, today;
        readonly Dictionary<TaskItem, FrameworkElement> leftoverRows = new Dictionary<TaskItem, FrameworkElement>();
        FrameworkElement leftoverBox;
        /// <summary>正在看哪一天；null = 今天（跨日會自動跟著走）。</summary>
        public DateTime? Viewing { get; private set; }
        public bool ListOpen { get; private set; }
        public bool Large { get; private set; }
        public DateTime LastActivity;

        public AskWindow(Controller c, bool brief)
        {
            this.c = c; Brief = brief; LastActivity = c.Now;
            Title = "今天 todo"; Width = normalWidth; SizeToContent = SizeToContent.Height; Topmost = true;
            var root = new DockPanel();

            // 標題列：縮小、放大、關閉
            var bar = new DockPanel { LastChildFill = false, Background = System.Windows.Media.Brushes.Transparent };
            foreach (var b in new[] { Theme.Button("✕", "Band", Close, "關閉"), Theme.Button("□", "Band", ToggleLarge, "放大或還原"), Theme.Button("–", "Band", () => WindowState = WindowState.Minimized, "縮小") })
            {
                b.MinWidth = 36; b.FontSize = 15; DockPanel.SetDock(b, Dock.Right); bar.Children.Add(b);
            }
            var band = new StackPanel(); band.Children.Add(bar);

            // 左上時間、日期，右上選單
            var info = new DockPanel { LastChildFill = false, Margin = new Thickness(18, -8, 4, 0) };
            info.Children.Add(Clock);
            var nav = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 5, 0, 0) };
            prev = Theme.Button("‹", "Band", () => Step(-1), "前一天"); next = Theme.Button("›", "Band", () => Step(1), "後一天");
            foreach (var b in new[] { prev, next }) { b.MinWidth = 34; b.VerticalAlignment = VerticalAlignment.Center; }
            today = Theme.Button("回今天", "BandChip", () => View(null)); today.VerticalAlignment = VerticalAlignment.Center; today.Margin = new Thickness(6, 0, 0, 0);
            nav.Children.Add(prev); nav.Children.Add(date); nav.Children.Add(next); nav.Children.Add(today); info.Children.Add(nav);
            Button menu = null;
            menu = Theme.Button("☰", "Band", () => TaskRows.Open(c.BuildMenu(this), menu), "選單"); menu.FontSize = 20;
            DockPanel.SetDock(menu, Dock.Right); info.Children.Add(menu);
            menu.VerticalAlignment = VerticalAlignment.Center;
            band.Children.Add(info);
            var top = Theme.Band(band, new Thickness(6, 6, 6, 12)); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);

            var head = new StackPanel { Margin = new Thickness(40, 18, 40, 0) };
            Heading = Theme.Button("", "Icon", ToggleList, "進入或離開清單"); Heading.FontSize = 30; Heading.FontWeight = FontWeights.Bold; Heading.Foreground = Theme.Text; Heading.HorizontalAlignment = HorizontalAlignment.Center;
            head.Children.Add(Heading);
            question.HorizontalAlignment = HorizontalAlignment.Center; question.Margin = new Thickness(0, 2, 0, 0); head.Children.Add(question);
            DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);

            var foot = new DockPanel { Margin = new Thickness(28, 16, 28, 22), LastChildFill = false, MaxWidth = 720 }; DockPanel.SetDock(foot, Dock.Bottom);
            close = Theme.Button("", "Primary", Finish); DockPanel.SetDock(close, Dock.Right); foot.Children.Add(close);
            if (!brief)
            {
                var later = Theme.Button("10 分鐘後再問", "Soft", Later); later.Margin = new Thickness(0, 0, 8, 0); DockPanel.SetDock(later, Dock.Right); foot.Children.Add(later);
            }
            root.Children.Add(foot);

            Entry = new EntryBar(c, false) { Margin = new Thickness(0, 18, 0, 0) };
            Entry.Activity += () => LastActivity = c.Now;
            Entry.Added += t => { added++; Refresh(); };
            var body = new StackPanel { Margin = new Thickness(28, 0, 28, 0), MaxWidth = 720 };
            body.Children.Add(Entry);
            if (!brief) BuildLeftovers(main);
            var max = Math.Max(120, SystemParameters.WorkArea.Height - 430);
            body.Children.Add(new ScrollViewer { Content = main, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = max, Focusable = false });
            listPage = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = max, MinHeight = 90, Focusable = false, Margin = new Thickness(0, 12, 0, 0) };
            body.Children.Add(listPage);
            root.Children.Add(body); page = new FrameworkElement[] { head, body };

            Theme.Card(this, root, 0); Theme.KeepCentered(this);
            ShowInTaskbar = true;
            PreviewKeyDown += (s, e) => { LastActivity = c.Now; if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
            PreviewMouseDown += (s, e) => LastActivity = c.Now;
            Loaded += (s, e) => { Activate(); Entry.Box.Focus(); Keyboard.Focus(Entry.Box); };
            Closing += (s, e) => { if (!finished) CloseDefault(); };
            Refresh();
        }

        string Question()
        {
            if (Brief) return "有要新增的嗎？";
            var h = c.Now.Hour;
            return (h < 4 ? "夜深了" : h < 11 ? "早安" : h < 14 ? "午安" : h < 18 ? "下午好" : "晚安") + "，今天要完成哪些事？";
        }

        public void ToggleList()
        {
            if (Viewing != null) { ListOpen = false; View(null); return; }
            ListOpen = !ListOpen; LastActivity = c.Now; Refresh();
        }

        public void Step(int days)
        {
            var first = c.Engine.FirstDay();
            var d = (Viewing ?? Days.Of(c.Now)).AddDays(days);
            if (d < first) return;
            ListOpen = true; View(d); Turn(days);
        }

        /// <summary>翻頁：新的一天從箭頭的方向滑進來。</summary>
        void Turn(int days)
        {
            if (!Theme.Motion) return;
            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut }; var time = TimeSpan.FromMilliseconds(180);
            foreach (var p in page)
            {
                var move = new System.Windows.Media.TranslateTransform(); p.RenderTransform = move;
                move.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, new DoubleAnimation(days > 0 ? 28 : -28, 0, time) { EasingFunction = ease });
                p.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, time) { EasingFunction = ease });
            }
        }

        public void View(DateTime? day)
        {
            Viewing = day == Days.Of(c.Now) ? null : day;
            LastActivity = c.Now; Entry.On = Viewing; Entry.ClearHint(); Refresh();
        }

        public void OpenList() { ListOpen = true; View(null); }

        public void ToggleLarge()
        {
            Large = !Large;
            if (Large)
            {
                SizeToContent = SizeToContent.Manual;
                var a = SystemParameters.WorkArea;
                Left = a.Left; Top = a.Top; Width = a.Width; Height = a.Height;
            }
            else { Width = normalWidth; SizeToContent = SizeToContent.Height; Theme.Center(this); }
        }

        void BuildLeftovers(Panel body)
        {
            var old = c.Engine.Leftovers();
            if (old.Count == 0) return;
            var box = new StackPanel();
            box.Children.Add(Theme.Label("之前沒做完的，要延續到今天嗎？", 15, bold: true));
            foreach (var t in old)
            {
                leftovers[t] = "延續";
                var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
                var choices = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(choices, Dock.Right);
                var buttons = new List<Button>();
                foreach (var name in new[] { "延續", "已完成", "不做了" })
                {
                    Button b = null;
                    b = Theme.Button(name, name == "延續" ? "Primary" : "Quiet", () =>
                    {
                        leftovers[t] = name;
                        foreach (var x in buttons) x.Style = (Style)Theme.Dict[x == b ? "Primary" : "Quiet"];
                    });
                    b.FontSize = 12; b.Padding = new Thickness(9, 4, 9, 4); b.Margin = new Thickness(4, 0, 0, 0);
                    System.Windows.Automation.AutomationProperties.SetName(b, name + " " + t.Title);
                    buttons.Add(b); choices.Children.Add(b);
                }
                row.Children.Add(choices);
                var title = Theme.Label(t.Title + (t.Started ? "（進行中）" : "")); title.TextWrapping = TextWrapping.NoWrap; title.TextTrimming = TextTrimming.CharacterEllipsis; title.ToolTip = t.Title;
                row.Children.Add(title); box.Children.Add(row); leftoverRows[t] = row;
            }
            body.Children.Add(leftoverBox = new Border { Background = Theme.Surface, CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 14, 0, 0), Child = box });
        }

        public void UpdateClock() => Clock.Text = c.Now.ToString("HH:mm");

        static readonly System.Globalization.CultureInfo Zh = new System.Globalization.CultureInfo("zh-TW");
        public static string DateText(DateTime d) => d.ToString("M/d ddd", Zh);

        static string DayName(int offset, DateTime d) => offset == 0 ? "今天" : offset == -1 ? "昨天" : offset == 1 ? "明天" : d.ToString("M/d");

        public void Refresh()
        {
            UpdateClock();
            var now = Days.Of(c.Now);
            if (Viewing == now) { Viewing = null; Entry.On = null; }
            var day = Viewing ?? now; var offset = (day - now).Days;
            var tasks = c.Engine.TasksOn(day);
            var open = tasks.Count(t => !t.Done && !t.Dropped && t.CarriedTo == null); var done = tasks.Count(t => t.Done); var doing = tasks.Count(t => t.InProgress);
            date.Text = DateText(day); Theme.SetDay(Resources, day);
            prev.IsEnabled = day > c.Engine.FirstDay(); prev.Opacity = prev.IsEnabled ? 1 : 0.3;
            today.Visibility = offset == 0 ? Visibility.Collapsed : Visibility.Visible;
            Heading.Content = (ListOpen ? "‹ " : "") + DayName(offset, day) + " todo" + (ListOpen ? "" : " ›");
            question.Text = offset < 0 ? (tasks.Count == 0 ? "這天沒有紀錄" : "共 " + tasks.Count + " 件，完成 " + done + " 件")
                : ListOpen || Brief && open > 0 || added > 0
                ? (tasks.Count == 0 ? "還沒有任務" : open == 0 ? "全部完成了" : "還有 " + open + " 件" + (doing > 0 ? "（" + doing + " 件進行中）" : "") + "，完成 " + done + " 件") + (Brief && !ListOpen && added == 0 ? "，有要新增的嗎？" : "")
                : Question();
            Entry.Visibility = offset < 0 ? Visibility.Collapsed : Visibility.Visible;
            main.Visibility = ListOpen ? Visibility.Collapsed : Visibility.Visible;
            listPage.Visibility = ListOpen ? Visibility.Visible : Visibility.Collapsed;
            if (leftoverBox != null)
            {
                var still = c.Engine.Leftovers();
                foreach (var kv in leftoverRows) kv.Value.Visibility = still.Contains(kv.Key) ? Visibility.Visible : Visibility.Collapsed;
                leftoverBox.Visibility = leftoverRows.Keys.Any(still.Contains) ? Visibility.Visible : Visibility.Collapsed;
            }
            list.Children.Clear();
            if (ListOpen)
            {
                foreach (var t in tasks) list.Children.Add(offset < 0 ? TaskRows.HistoryRow(c, t) : TaskRows.Row(c, t, 15, true));
                if (tasks.Count == 0 && offset >= 0) list.Children.Add(Theme.Label("在上面輸入，按 Enter 就會出現在這裡。", 14, Theme.Muted));
            }
            close.Content = !Brief ? "開始今天" : added > 0 ? "完成" : ListOpen ? "關閉" : "沒有，關閉";
        }

        void End(AskResult r)
        {
            // 打到一半、還沒按 Enter 的內容也一起存，不要弄丟。
            Entry.Submit();
            finished = true;
            c.AskClosed(r);
        }

        /// <summary>按 ✕ 或 Esc：已經有任務就當作填好了，一件都沒有就等一下再問。</summary>
        void CloseDefault()
        {
            Entry.Submit();
            if (Brief) End(AskResult.Done);
            else if (c.Engine.TodayTasks().Count > 0) { ApplyLeftovers(); End(AskResult.Done); }
            else End(AskResult.Later);
        }

        void ApplyLeftovers()
        {
            // 填寫途中可能已經從昨天的清單處理掉了，只套用還沒決定的。
            var still = c.Engine.Leftovers();
            foreach (var kv in leftovers.Where(x => still.Contains(x.Key)).ToList())
                c.Do(() =>
                {
                    if (kv.Value == "延續") c.Engine.CarryOver(kv.Key);
                    else if (kv.Value == "已完成") c.Engine.SetDone(kv.Key, true);
                    else c.Engine.Drop(kv.Key);
                });
            leftovers.Clear();
        }

        public void Finish() { ApplyLeftovers(); End(AskResult.Done); Close(); }
        public void Later() { End(AskResult.Later); Close(); }
        public void Skip() { End(AskResult.Done); Close(); }
    }

    public enum AskResult { Done, Later }
}
