using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace TodayReminder
{
    /// <summary>平常待在右上角的小工具。</summary>
    public class WidgetWindow : Window
    {
        readonly Controller c;
        readonly StackPanel list = new StackPanel();
        public readonly NumText Clock = Theme.Num("", 26, Theme.OnBand);
        readonly Button head;
        readonly TextBlock next = Theme.Label("", 13, Theme.Muted);
        readonly NumText date = Theme.Num("", 18, Theme.OnBand);
        readonly StackPanel body = new StackPanel();
        readonly Button fold;
        public readonly EntryBar Entry;
        bool placing;

        public WidgetWindow(Controller c)
        {
            this.c = c;
            Title = "今日提醒小工具"; Width = 308; SizeToContent = SizeToContent.Height; ShowActivated = false;
            var top = new DockPanel();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(buttons, Dock.Right);
            Button more = null;
            more = Theme.Button("☰", "Band", () => TaskRows.Open(c.BuildMenu(null), more), "選單");
            fold = Theme.Button("–", "Band", ToggleFold, "收合或展開");
            buttons.Children.Add(more); buttons.Children.Add(fold); top.Children.Add(buttons); 
            top.Children.Add(Clock);
            head = Theme.Button("", "Icon", () => c.ShowList(), "打開清單"); head.Foreground = Theme.Text; head.FontWeight = FontWeights.SemiBold; head.FontSize = 15; head.Padding = new Thickness(1, 3, 6, 3);
            date.Margin = new Thickness(10, 4, 0, 0); top.Children.Add(date);
            var root = new StackPanel(); root.Children.Add(Theme.Band(top, new Thickness(14, 4, 6, 9)));
            var second = new DockPanel { Margin = new Thickness(14, 8, 14, 10) }; second.Children.Add(head); second.Children.Add(next); root.Children.Add(second);
            next.Margin = new Thickness(4, 0, 0, 0); next.HorizontalAlignment = HorizontalAlignment.Right; next.TextWrapping = TextWrapping.NoWrap; next.TextTrimming = TextTrimming.CharacterEllipsis;
            body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 0, 8), Focusable = false });
            Entry = new EntryBar(c, true); body.Children.Add(Entry);
            body.Margin = new Thickness(14, 0, 14, 14); root.Children.Add(body);
            Theme.Card(this, root, 0);
            SizeChanged += (s, e) => Place();
            LocationChanged += (s, e) => { if (!placing && IsLoaded && Mouse.LeftButton == MouseButtonState.Pressed) Remember(); };
            SourceInitialized += (s, e) => Native.HideFromAltTab(new WindowInteropHelper(this).Handle);
            Closing += (s, e) => { if (!c.Exiting) e.Cancel = true; };
            Refresh();
        }

        public void ToggleFold() { c.Engine.Settings.WidgetCollapsed = !c.Engine.Settings.WidgetCollapsed; c.Do(c.Store.Save); }

        void Remember()
        {
            var a = SystemParameters.WorkArea;
            c.Engine.Settings.WidgetRight = a.Right - (Left + ActualWidth);
            c.Engine.Settings.WidgetTop = Top - a.Top;
            c.PositionDirty = true;
        }

        /// <summary>固定右上角位置；螢幕配置改變時拉回看得到的範圍。</summary>
        public void Place()
        {
            if (ActualWidth <= 0) return;
            placing = true;
            var a = SystemParameters.WorkArea; var s = c.Engine.Settings;
            // 預設往下讓開 36px，最大化視窗的關閉鈕才不會被蓋住。
            var left = a.Right - (s.WidgetRight ?? 0) - ActualWidth; var top = a.Top + (s.WidgetTop ?? 36);
            double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop;
            Left = Math.Max(vl, Math.Min(left, vl + SystemParameters.VirtualScreenWidth - ActualWidth));
            Top = Math.Max(vt, Math.Min(top, vt + SystemParameters.VirtualScreenHeight - ActualHeight));
            placing = false;
        }

        public void Refresh()
        {
            var e = c.Engine; var tasks = e.TodayTasks(); var open = tasks.Where(t => !t.Done).ToList();
            Topmost = e.Settings.WidgetTopmost;
            UpdateClock();
            Theme.SetDay(Theme.Dict, Days.Of(c.Now));
            date.Text = AskWindow.DateText(Days.Of(c.Now));
            head.Content = "今天 todo" + (tasks.Count == 0 ? "" : " " + (tasks.Count - open.Count) + "/" + tasks.Count);
            next.Text = Next(tasks.Count, open);
            next.ToolTip = next.Text;
            body.Visibility = e.Settings.WidgetCollapsed ? Visibility.Collapsed : Visibility.Visible;
            fold.Content = Theme.Glyph(e.Settings.WidgetCollapsed ? "＋" : "–");
            list.Children.Clear();
            foreach (var t in tasks) list.Children.Add(TaskRows.Row(c, t, 14, false));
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
