using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace TodayReminder
{
    /// <summary>各視窗共用的任務列，以及調整時間、提醒間隔的選單。</summary>
    public static class TaskRows
    {
        public static string Every(int minutes) =>
            minutes <= 0 ? "不提醒" : minutes % 60 == 0 ? "每 " + minutes / 60 + " 小時" : minutes == 90 ? "每 1.5 小時" : "每 " + minutes + " 分鐘";

        public static string Badge(Engine e, TaskItem t)
        {
            if (t.Day == e.Today) return t.Due?.ToString("HH:mm") ?? Every(e.IntervalOf(t));
            return Days.Parse(t.Day).ToString("M/d") + (t.Due == null ? "" : " " + t.Due.Value.ToString("HH:mm"));
        }

        /// <summary>打勾框。空的是還沒開始，左半邊填滿是進行中，打勾是完成；按一下一律是完成或取消完成。</summary>
        static CheckBox Box(Controller c, TaskItem t)
        {
            var cb = new CheckBox { IsChecked = t.Done ? true : t.InProgress ? (bool?)null : false, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(cb, "完成 " + t.Title);
            cb.Click += (s, e) => c.Do(() => c.Engine.SetDone(t, !t.Done));
            return cb;
        }

        public static FrameworkElement Row(Controller c, TaskItem t, double size, bool delete)
        {
            var g = new Grid { Margin = new Thickness(0, 5, 0, 5), Background = Brushes.Transparent, Tag = t };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var cb = Box(c, t);
            g.Children.Add(cb);
            var title = Theme.Label(t.Title, size, t.Done ? Theme.Muted : Theme.Text);
            title.TextWrapping = TextWrapping.NoWrap; title.TextTrimming = TextTrimming.CharacterEllipsis; title.ToolTip = t.Title;
            title.Margin = new Thickness(2, 0, 8, 0);
            if (t.Done) title.TextDecorations = TextDecorations.Strikethrough;
            Grid.SetColumn(title, 1); g.Children.Add(title);
            if (!t.Done)
            {
                Button chip = null;
                chip = Theme.Button(t.Due?.ToString("HH:mm") ?? Every(c.Engine.IntervalOf(t)), t.Due != null ? "Time" : "Quiet", () => Open(Menu(c, t), chip), "調整「" + t.Title + "」的提醒時間");
                if (t.Due != null) chip.Content = Theme.Num(t.Due.Value.ToString("HH:mm"), 16);
                chip.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(chip, 3); g.Children.Add(chip);
                var start = Theme.Button(t.Started ? "進行中" : "開始", t.Started ? "Started" : "Start", () => c.Do(() => c.Engine.SetStarted(t, !t.Started)), (t.Started ? "取消進行中「" : "標記為進行中「") + t.Title + "」");
                start.VerticalAlignment = VerticalAlignment.Center; start.Margin = new Thickness(0, 0, 4, 0);
                Grid.SetColumn(start, 2); g.Children.Add(start);
            }
            if (delete)
            {
                var x = Theme.Button("✕", "Icon", () => c.Do(() => c.Engine.Delete(t)), "刪除「" + t.Title + "」");
                // 平常退到背景，滑到這一列才明顯。
                x.Opacity = 0.45; g.MouseEnter += (s, e) => x.Opacity = 1; g.MouseLeave += (s, e) => x.Opacity = 0.45;
                Grid.SetColumn(x, 4); g.Children.Add(x);
            }
            g.ContextMenu = Menu(c, t);
            return g;
        }

        /// <summary>過去某一天的紀錄。沒完成的可以移到今天，也可以補勾完成。</summary>
        public static FrameworkElement HistoryRow(Controller c, TaskItem t)
        {
            var g = new DockPanel { Margin = new Thickness(0, 5, 0, 5), Tag = t };
            var cb = Box(c, t); cb.IsEnabled = t.CarriedTo == null;
            if (t.CarriedTo != null) cb.Opacity = 0.4;
            g.Children.Add(cb);
            FrameworkElement right;
            if (t.Done) right = Theme.Label(t.DoneAt == null ? "已完成" : (Days.KeyOf(t.DoneAt.Value) == t.Day ? "" : t.DoneAt.Value.ToString("M/d ")) + t.DoneAt.Value.ToString("HH:mm") + " 完成", 12, Theme.Muted);
            else if (t.CarriedTo != null) right = Theme.Label("延續到 " + Days.Parse(t.CarriedTo).ToString("M/d"), 12, Theme.Muted);
            else
            {
                var p = new StackPanel { Orientation = Orientation.Horizontal };
                if (t.Dropped || t.Started) { var l = Theme.Label(t.Dropped ? "不做了" : "進行中", 12, Theme.Muted); l.Margin = new Thickness(0, 0, 8, 0); p.Children.Add(l); }
                p.Children.Add(Theme.Button("移到今天", "Chip", () => c.Do(() => c.Engine.CarryOver(t)), "移到今天「" + t.Title + "」"));
                right = p;
            }
            DockPanel.SetDock(right, Dock.Right); g.Children.Add(right);
            var title = Theme.Label((t.Due == null ? "" : t.Due.Value.ToString("HH:mm") + "　") + t.Title, 15, t.Done || t.Dropped || t.CarriedTo != null ? Theme.Muted : Theme.Text);
            title.TextWrapping = TextWrapping.NoWrap; title.TextTrimming = TextTrimming.CharacterEllipsis; title.ToolTip = t.Title; title.Margin = new Thickness(2, 0, 8, 0);
            if (t.Done) title.TextDecorations = TextDecorations.Strikethrough;
            g.Children.Add(title);
            return g;
        }

        public static void Open(ContextMenu m, UIElement target)
        {
            // 右邊對齊按鈕，往下展開；選單自己有 12px 的陰影邊。
            m.PlacementTarget = target; m.Placement = PlacementMode.Custom;
            m.CustomPopupPlacementCallback = (popup, t, offset) => new[]
            {
                new CustomPopupPlacement(new Point(t.Width - popup.Width + 12, t.Height - 6), PopupPrimaryAxis.Vertical),
                new CustomPopupPlacement(new Point(t.Width - popup.Width + 12, 6 - popup.Height), PopupPrimaryAxis.Vertical),
            };
            m.IsOpen = true;
        }

        public static MenuItem Item(string text, Action click, bool isChecked = false, string icon = null)
        {
            var i = new MenuItem { Header = text, IsChecked = isChecked, Icon = icon == null ? null : Theme.MenuIcon(icon) };
            i.Click += (s, e) => click();
            return i;
        }

        public static ContextMenu Menu(Controller c, TaskItem t)
        {
            var e = c.Engine;
            var m = Theme.Menu();
            if (!t.Done)
            {
                m.Items.Add(Item(t.Started ? "取消進行中" : "標記為進行中", () => c.Do(() => e.SetStarted(t, !t.Started))));
                m.Items.Add(new Separator());
            }
            m.Items.Add(new MenuItem { Header = "多久提醒一次" + (t.Started && e.Settings.StartedFactor > 1 ? "（進行中會變 " + e.Settings.StartedFactor + " 倍）" : ""), IsEnabled = false });
            foreach (var n in new[] { 15, 30, 60, 90, 120, 180 })
                m.Items.Add(Item(Every(n), () => c.Do(() => e.SetInterval(t, n)), t.Due == null && t.IntervalMinutes == n));
            m.Items.Add(Item("用預設值（" + Every(e.Settings.UntimedMinutes) + "）", () => c.Do(() => e.SetInterval(t, null)), t.Due == null && t.IntervalMinutes == null));
            m.Items.Add(Item("自訂分鐘數…", () => InputWindow.Ask(c, "多久提醒一次？", "輸入分鐘數，1 到 1440", t.Due == null ? e.BaseInterval(t).ToString() : "", s =>
            {
                int n;
                if (!int.TryParse(s.Trim(), out n) || n < 1 || n > 1440) return "請輸入 1 到 1440 之間的整數。";
                c.Do(() => e.SetInterval(t, n));
                return null;
            })));
            m.Items.Add(Item("不提醒", () => c.Do(() => e.SetInterval(t, 0)), t.Due == null && t.IntervalMinutes == 0));
            m.Items.Add(new Separator());
            m.Items.Add(Item(t.Due == null ? "改成指定時間…" : "修改時間…", () => InputWindow.Ask(c, "幾點提醒？", "例如 15:00、下午3點半、30分鐘後", t.Due?.ToString("HH:mm") ?? "", s =>
            {
                var ok = false;
                c.Do(() => ok = e.SetTime(t, s));
                return ok ? null : "看不懂這個時間，或是時間已經過了。";
            })));
            if (t.MailId != null) m.Items.Add(Item("在 Thunderbird 打開這封信", () => c.OpenMail(t)));
            m.Items.Add(Item("修改名稱…", () => InputWindow.Ask(c, "修改任務名稱", "任務名稱", t.Title, s =>
            {
                if (string.IsNullOrWhiteSpace(s)) return "名稱不能是空白。";
                c.Do(() => e.Rename(t, s));
                return null;
            })));
            m.Items.Add(Item("刪除", () => c.Do(() => e.Delete(t))));
            return m;
        }
    }

    public class InputWindow : Window
    {
        public readonly TextBox Box = new TextBox();
        public readonly TextBlock Error = Theme.Label("", 13, Theme.Danger);
        readonly Func<string, string> accept;

        InputWindow(string title, string hint, string value, Func<string, string> accept)
        {
            this.accept = accept;
            Title = title; Width = 388; SizeToContent = SizeToContent.Height; Topmost = true;
            var p = new StackPanel();
            p.Children.Add(Theme.Header(Theme.Label(title, 17, bold: true), Close));
            var input = Theme.Input(Box, hint, 15); input.Margin = new Thickness(0, 12, 0, 0); p.Children.Add(input);
            Error.Margin = new Thickness(0, 8, 0, 0); Error.Visibility = Visibility.Collapsed; p.Children.Add(Error);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            row.Children.Add(Theme.Button("取消", "Soft", Close));
            var ok = Theme.Button("確定", "Primary", Accept); ok.Margin = new Thickness(8, 0, 0, 0); row.Children.Add(ok);
            p.Children.Add(row);
            Theme.Card(this, p, 20); Theme.KeepCentered(this);
            Box.Text = value; Box.SelectAll();
            Loaded += (s, e) => { Activate(); Box.Focus(); };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; Close(); }
                else if (e.Key == Key.Enter && Box.IsKeyboardFocused) { e.Handled = true; Accept(); }
            };
        }

        public void Accept()
        {
            var err = accept(Box.Text);
            if (err == null) { Close(); return; }
            Error.Text = err; Error.Visibility = Visibility.Visible;
        }

        public static InputWindow Current;
        public static void Ask(Controller c, string title, string hint, string value, Func<string, string> accept)
        {
            Current?.Close();
            var w = new InputWindow(title, hint, value, accept);
            w.Closed += (s, e) => { if (Current == w) Current = null; };
            Current = w;
            w.Show();
        }
    }
}
