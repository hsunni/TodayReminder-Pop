using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;

namespace TodayReminder
{
    /// <summary>平常待在右上角的小工具。</summary>
    public class WidgetWindow : Window
    {
        readonly Controller c;
        readonly NumText count = Theme.Num("", 18, Theme.OnBand);
        readonly Button countButton;
        readonly StackPanel list = new StackPanel();
        public readonly NumText Clock = Theme.Num("", 26, Theme.OnBand);
        readonly Button head;
        readonly TextBlock next = Theme.Label("", 13, Theme.Muted);
        readonly NumText date = Theme.Num("", 18, Theme.OnBand);
        readonly DockPanel body = new DockPanel();
        readonly Button fold;
        public readonly EntryBar Entry;
        static readonly Thickness BandPadding = new Thickness(14, 4, 6, 9);
        bool placing, resizing;
        string shown;
        // 視窗寬度含左右各 14 的陰影。最窄還放得下任務名稱開頭、「進行中」和間隔。
        const double DefaultWidth = 308, MinimumWidth = 280, MaximumWidth = 900;
        public readonly Thumb LeftGrip, RightGrip;
        // 有多少任務就多長，超過 30 個才捲動。
        const int MaxRows = 30;
        const double RowGap = 5, TightGap = 0.5, Shadow = 14, BelowClose = 36;
        public readonly ScrollViewer Scroller;
        readonly FrameworkElement second;
        readonly Grid band;

        public WidgetWindow(Controller c)
        {
            this.c = c;
            Title = "今日提醒小工具"; Width = Fit(c.Engine.Settings.WidgetWidth ?? DefaultWidth); SizeToContent = SizeToContent.Height; ShowActivated = false;
            var top = new DockPanel();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(buttons, Dock.Right);
            Button more = null;
            more = Theme.Button("☰", "Band", () => TaskRows.Open(c.BuildMenu(null), more), "選單");
            fold = Theme.Button("–", "Band", ToggleFold, "收合或展開");
            buttons.Children.Add(more); buttons.Children.Add(fold); top.Children.Add(buttons); 
            top.Children.Add(Clock);
            head = Theme.Button("", "Icon", () => c.ShowList(), "打開清單"); head.Foreground = Theme.Text; head.FontWeight = FontWeights.SemiBold; head.FontSize = 15; head.Padding = new Thickness(1, 3, 6, 3);
            date.Margin = new Thickness(10, 4, 0, 0); top.Children.Add(date);
            // 收合時「今天 todo」那一列不見了，進度移到日期後面，一樣可以點開清單。
            countButton = Theme.Button("", "Band", () => c.ShowList(), "打開清單"); countButton.Content = count; countButton.Padding = new Thickness(5, 0, 5, 0); countButton.Margin = new Thickness(6, 4, 0, 0); countButton.HorizontalAlignment = HorizontalAlignment.Left; top.Children.Add(countButton);
            // 用 DockPanel：螢幕不夠高時縮的是清單，輸入框一直看得到。
            var root = new DockPanel(); band = Theme.Band(top, BandPadding); DockPanel.SetDock(band, Dock.Top); root.Children.Add(band);
            var second = new DockPanel { Margin = new Thickness(14, 8, 14, 10) }; second.Children.Add(head); second.Children.Add(new FullText(next, second)); DockPanel.SetDock(second, Dock.Top); root.Children.Add(second); this.second = second;
            next.Margin = new Thickness(4, 0, 0, 0); next.HorizontalAlignment = HorizontalAlignment.Right;
            Entry = new EntryBar(c, true); DockPanel.SetDock(Entry, Dock.Bottom); body.Children.Add(Entry);
            Scroller = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 0, 8), Focusable = false }; body.Children.Add(Scroller);
            body.Margin = new Thickness(14, 0, 14, 14); root.Children.Add(body);
            var card = Theme.Card(this, root, 0);
            var layers = new Grid(); Content = layers; layers.Children.Add(card);
            LeftGrip = Grip(true); RightGrip = Grip(false); layers.Children.Add(LeftGrip); layers.Children.Add(RightGrip);
            SizeChanged += (s, e) => Place();
            LocationChanged += (s, e) => { if (!placing && !resizing && IsLoaded && Mouse.LeftButton == MouseButtonState.Pressed) Remember(); };
            SourceInitialized += (s, e) => Native.HideFromAltTab(new WindowInteropHelper(this).Handle);
            Closing += (s, e) => { if (!c.Exiting) e.Cancel = true; };
            Refresh();
        }

        public void ToggleFold() { c.Engine.Settings.WidgetCollapsed = !c.Engine.Settings.WidgetCollapsed; c.Do(c.Store.Save); }

        static double Fit(double width) => Math.Max(MinimumWidth, Math.Min(width, Math.Min(MaximumWidth, SystemParameters.WorkArea.Width)));

        /// <summary>左右邊緣的把手：拖拉調整寬度，按兩下恢復預設。另一邊固定不動。</summary>
        Thumb Grip(bool left)
        {
            var g = new Thumb { Style = (Style)Theme.Dict["Grip"], HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Right, ToolTip = "拖拉調整寬度，按兩下恢復" };
            System.Windows.Automation.AutomationProperties.SetName(g, left ? "調整寬度（左）" : "調整寬度（右）");
            // 視窗自己會跟著動，用控制項座標會抖，所以看滑鼠在螢幕上的位置。
            double from = 0, width = 0;
            g.DragStarted += (s, e) => { resizing = true; from = CursorX(); width = Width; };
            g.DragDelta += (s, e) => { if (resizing) Resize(width + (left ? from - CursorX() : CursorX() - from), left); };
            g.DragCompleted += (s, e) => { if (resizing) SaveWidth(Width); };
            g.MouseDoubleClick += (s, e) => { resizing = false; Resize(DefaultWidth, left); SaveWidth(null); e.Handled = true; };
            return g;
        }

        double CursorX()
        {
            Native.POINT p; Native.GetCursorPos(out p);
            var target = PresentationSource.FromVisual(this)?.CompositionTarget;
            return target == null ? p.X : target.TransformFromDevice.Transform(new Point(p.X, p.Y)).X;
        }

        public void Resize(double width, bool fromLeft)
        {
            var right = Left + Width; double screen = SystemParameters.VirtualScreenLeft;
            // 碰到螢幕邊緣就停，不要推到另一邊。
            width = Fit(Math.Min(width, fromLeft ? right - screen : screen + SystemParameters.VirtualScreenWidth - Left));
            // Place() 靠右邊界定位，拖右邊時要先把新的右邊界記下來。
            if (!fromLeft) right = Left + width;
            c.Engine.Settings.WidgetRight = SystemParameters.WorkArea.Right - right;
            Width = width;
        }

        void SaveWidth(double? width) { resizing = false; c.Engine.Settings.WidgetWidth = width; c.Do(c.Store.Save); }

        void Remember()
        {
            var a = SystemParameters.WorkArea;
            c.Engine.Settings.WidgetRight = a.Right - (Left + ActualWidth);
            c.Engine.Settings.WidgetTop = Top - a.Top;
            c.PositionDirty = true;
        }

        /// <summary>清單高度跟著任務數量。螢幕放不下時先縮小列距，還是放不下才捲動。</summary>
        void FitList()
        {
            var a = SystemParameters.WorkArea;
            // 視窗下緣的陰影可以超出工作區。
            MaxHeight = Math.Max(200, a.Height + Shadow - Math.Max(0, Math.Min(BelowClose, c.Engine.Settings.WidgetTop ?? BelowClose)));
            var rows = list.Children.Cast<FrameworkElement>().Take(MaxRows).ToList();
            if (rows.Count == 0) { Scroller.MaxHeight = double.PositiveInfinity; return; }
            double bare = 0;
            foreach (var r in rows) { r.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); bare += r.DesiredSize.Height - r.Margin.Top - r.Margin.Bottom; }
            var room = MaxHeight - 2 * Shadow - band.DesiredSize.Height - second.DesiredSize.Height - Entry.DesiredSize.Height - Scroller.Margin.Bottom - body.Margin.Bottom - 2;
            var gap = Math.Max(TightGap, Math.Min(RowGap, Math.Floor((room - bare) / rows.Count) / 2));
            foreach (FrameworkElement r in list.Children) if (r.Margin.Top != gap) r.Margin = new Thickness(0, gap, 0, gap);
            Scroller.MaxHeight = list.Children.Count > MaxRows ? bare + 2 * gap * rows.Count : double.PositiveInfinity;
        }

        /// <summary>固定右上角位置；螢幕配置改變時拉回看得到的範圍。</summary>
        public void Place()
        {
            if (ActualWidth <= 0) return;
            FitList();
            placing = true;
            var a = SystemParameters.WorkArea; var s = c.Engine.Settings;
            // 預設往下讓開 36px，最大化視窗的關閉鈕才不會被蓋住。
            var left = a.Right - (s.WidgetRight ?? 0) - ActualWidth; var top = a.Top + (s.WidgetTop ?? BelowClose);
            double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop;
            Left = Math.Max(vl, Math.Min(left, vl + SystemParameters.VirtualScreenWidth - ActualWidth));
            // 清單變長時往上讓，下面的輸入框才不會被工作列蓋住。
            var middle = Left + ActualWidth / 2; var main = middle >= a.Left && middle <= a.Right && top >= a.Top && top < a.Bottom;
            Top = Math.Max(vt, Math.Min(top, (main ? a.Bottom + Shadow : vt + SystemParameters.VirtualScreenHeight) - ActualHeight));
            placing = false;
        }

        public void Refresh()
        {
            var e = c.Engine; var tasks = e.TodayTasks(); var open = tasks.Where(t => !t.Done).ToList();
            Topmost = e.Settings.WidgetTopmost;
            UpdateClock();
            Theme.SetDay(Theme.Dict, Days.Of(c.Now));
            date.Text = AskWindow.DateText(Days.Of(c.Now));
            count.Text = tasks.Count == 0 ? "" : tasks.Count - open.Count + "/" + tasks.Count;
            head.Content = ("今天 todo " + count.Text).TrimEnd();
            next.Text = Next(tasks.Count, open);
            body.Visibility = second.Visibility = e.Settings.WidgetCollapsed ? Visibility.Collapsed : Visibility.Visible;
            // 只剩色帶時，下緣也要圓角，撕線孔就不用了。
            var folded = e.Settings.WidgetCollapsed; var strip = (Border)band.Children[0];
            strip.CornerRadius = folded ? new CornerRadius(12) : new CornerRadius(12, 12, 0, 0); strip.Padding = folded ? new Thickness(14, 5, 6, 6) : BandPadding;
            band.Children[1].Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
            countButton.Visibility = e.Settings.WidgetCollapsed && tasks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            fold.Content = Theme.Glyph(e.Settings.WidgetCollapsed ? "＋" : "–");
            // 定時更新時內容多半沒變，不重建，正在看的提示框才不會消失。
            var sig = e.Settings.UntimedMinutes + "|" + e.Settings.StartedFactor + string.Concat(tasks.Select(t => "\n" + t.Id + t.Done + t.Started + t.Due + "|" + t.IntervalMinutes + "|" + t.Title));
            if (sig == shown) return;
            shown = sig;
            list.Children.Clear();
            foreach (var t in tasks) list.Children.Add(TaskRows.Row(c, t, 14, false));
            FitList();
        }

        public void UpdateClock() => Clock.Text = c.Now.ToString("HH:mm");

        string Next(int total, System.Collections.Generic.List<TaskItem> open)
        {
            if (c.Engine.PausedUntil > c.Now) return "提醒已暫停到 " + c.Engine.PausedUntil.Value.ToString("HH:mm");
            if (total == 0) return "今天還沒有任務";
            if (open.Count == 0) return "今天的事都做完了";
            var t = open.FirstOrDefault(x => x.Due > c.Now);
            if (t == null) return "還有 " + open.Count + " 件要做";
            var m = (int)Math.Ceiling((t.Due.Value - c.Now).TotalMinutes);
            return (m < 60 ? m + " 分鐘後：" : t.Due.Value.ToString("HH:mm") + "：") + t.Title;
        }
    }
}
