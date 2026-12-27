using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TodayReminder
{
    /// <summary>輸入框（右端有 Enter）加上旁邊選「時間或多久提醒」的小方框。</summary>
    public class EntryBar : StackPanel
    {
        readonly Controller c;
        readonly bool small;
        public readonly TextBox Box = new TextBox();
        public readonly TextBlock Hint;
        public readonly Button Enter, When;
        readonly TextBlock whenText;
        public int? Interval;
        /// <summary>正在看哪一天；null = 今天。新增的任務會加到那一天。</summary>
        public DateTime? On;
        public DateTime? Time;
        public event Action<TaskItem> Added;
        public event Action Activity;

        public EntryBar(Controller c, bool small)
        {
            this.c = c; this.small = small;
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var input = Theme.Input(Box, small ? "新增任務" : "輸入要做的事，例如 15:00 交報告", small ? 13 : 16);
            Box.Margin = new Thickness(0, 0, small ? 24 : 34, 0);
            Enter = Theme.Button("↵", "Icon", Submit, "加入任務（Enter）");
            Enter.FontSize = small ? 14 : 20; Enter.HorizontalAlignment = HorizontalAlignment.Right; Enter.VerticalAlignment = VerticalAlignment.Center;
            Enter.Margin = new Thickness(0, 0, 4, 0); Enter.Use(Control.ForegroundProperty, Theme.Accent);
            input.Children.Add(Enter); g.Children.Add(input);

            var icon = new Grid { Width = 17, Height = 17, HorizontalAlignment = HorizontalAlignment.Center };
            icon.Children.Add(new Ellipse { StrokeThickness = 1.7 }.Use(Shape.StrokeProperty, Theme.TintText));
            icon.Children.Add(new Path { Data = Geometry.Parse("M 8.5,4.2 L 8.5,8.8 L 11.6,10.6"), StrokeThickness = 1.7 }.Use(Shape.StrokeProperty, Theme.TintText));
            whenText = Theme.Label("", small ? 11 : 12).Use(TextBlock.ForegroundProperty, Theme.TintText); whenText.TextWrapping = TextWrapping.NoWrap; whenText.HorizontalAlignment = HorizontalAlignment.Center;
            var inside = new StackPanel { Orientation = small ? Orientation.Horizontal : Orientation.Vertical, VerticalAlignment = VerticalAlignment.Center };
            whenText.Margin = small ? new Thickness(4, 0, 0, 0) : new Thickness(0, 2, 0, 0);
            inside.Children.Add(icon); inside.Children.Add(whenText);
            When = Theme.Button("", "Soft", () => TaskRows.Open(WhenMenu(), When), "選擇時間，或多久提醒一次");
            When.Content = inside; When.Padding = new Thickness(6, 3, 6, 3); When.Margin = new Thickness(8, 0, 0, 0); When.MinWidth = small ? 0 : 82;
            Grid.SetColumn(When, 1); g.Children.Add(When);
            Children.Add(g);
            Hint = Theme.Label("", 13, Theme.Muted); Hint.Margin = new Thickness(3, 7, 0, 0); Hint.TextWrapping = TextWrapping.NoWrap; Hint.TextTrimming = TextTrimming.CharacterEllipsis;
            Children.Add(Hint);
            Box.TextChanged += (s, e) => { Activity?.Invoke(); Update(); };
            Box.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Submit(); } };
            DataObject.AddPastingHandler(Box, OnPaste);
            Update();
        }

        public ContextMenu WhenMenu()
        {
            var m = Theme.Menu();
            m.Items.Add(TaskRows.Item("指定時間…", () => InputWindow.Ask(c, "幾點提醒？", "例如 15:00、下午3點半、30分鐘後", Time?.ToString("HH:mm") ?? "", PickTime), Time != null));
            m.Items.Add(new Separator());
            foreach (var n in new[] { 15, 30, 60, 90, 120, 180 }) m.Items.Add(TaskRows.Item(TaskRows.Every(n) + "提醒", () => PickInterval(n), Interval == n));
            m.Items.Add(TaskRows.Item("自訂分鐘數…", () => InputWindow.Ask(c, "多久提醒一次？", "輸入分鐘數，1 到 1440", Interval?.ToString() ?? "", s =>
            {
                int n;
                if (!int.TryParse(s.Trim(), out n) || n < 1 || n > 1440) return "請輸入 1 到 1440 之間的整數。";
                PickInterval(n); return null;
            })));
            m.Items.Add(TaskRows.Item("不提醒", () => PickInterval(0), Interval == 0));
            m.Items.Add(new Separator());
            m.Items.Add(TaskRows.Item("清除選擇", Clear));
            return m;
        }

        public void PickInterval(int n) { Interval = n; Time = null; Picked(); }

        public string PickTime(string s)
        {
            var p = TaskParser.Parse(s, c.Now, On);
            if (p?.Due == null) return "看不懂這個時間，或是時間已經過了。";
            Time = p.Due; Interval = null; Picked();
            return null;
        }

        void Clear() { Time = null; Interval = null; Picked(); }

        void Picked() { Activity?.Invoke(); Update(); Window.GetWindow(this)?.Activate(); Box.Focus(); }

        public void Update()
        {
            var p = TaskParser.Parse(Box.Text, c.Now, On);
            whenText.Text = Time != null ? Time.Value.ToString("HH:mm") : Interval != null ? TaskRows.Every(Interval.Value) : small ? "" : "時間／間隔";
            whenText.Visibility = whenText.Text == "" ? Visibility.Collapsed : Visibility.Visible;
            var today = Days.Of(c.Now);
            if (p == null) Hint.Text = small ? "" : "可以直接打「下午3點半 開會」或「每30分鐘 喝水」。";
            else
            {
                var due = Time ?? (Interval == null ? p.Due : null);
                var day = due != null ? Days.Of(due.Value) : p.Day;
                var prefix = day == today ? "" : day == today.AddDays(1) ? "明天 " : day.ToString("M/d ");
                Hint.Text = due != null ? prefix + due.Value.ToString("HH:mm") + " 提醒「" + p.Title + "」"
                    : p.WasPast && Interval == null ? "這個時間已經過了，會改成" + TaskRows.Every(c.Engine.Settings.UntimedMinutes) + "提醒。"
                    : Interval == 0 ? prefix + "「" + p.Title + "」不會跳提醒"
                    : prefix + TaskRows.Every(Interval ?? p.Interval ?? c.Engine.Settings.UntimedMinutes) + "提醒「" + p.Title + "」";
            }
            Hint.Visibility = Hint.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        }

        public void ClearHint() { if (Box.Text.Length == 0) Update(); }

        void OnPaste(object s, DataObjectPastingEventArgs e)
        {
            var text = e.DataObject.GetData(DataFormats.UnicodeText) as string;
            if (text == null || text.Trim().IndexOf('\n') < 0) return;
            e.CancelCommand();
            AddLines(text);
        }

        /// <summary>貼上多行時，一行一件任務。</summary>
        public void AddLines(string text)
        {
            foreach (var line in text.Split('\n')) AddOne(line);
        }

        TaskItem AddOne(string text)
        {
            TaskItem t = null;
            c.Do(() => t = c.Engine.Add(text, Time, Interval, On));
            if (t != null) Added?.Invoke(t);
            return t;
        }

        public void Submit()
        {
            if (Box.Text.Trim().Length == 0) return;
            var t = AddOne(Box.Text);
            Time = null; Interval = null;
            Box.Clear(); Update();
            if (t != null && !small) Hint.Text = "已加入「" + t.Title + "」，" + (t.Due != null || c.Engine.IntervalOf(t) > 0 ? TaskRows.Badge(c.Engine, t) + (t.Due != null ? " " : "") + "提醒。" : "不提醒。");
        }
    }
}
