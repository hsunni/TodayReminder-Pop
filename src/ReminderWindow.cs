using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace TodayReminder
{
    /// <summary>螢幕正中間的提醒。內容永遠等於「現在該提醒的任務」，處理完就自動關閉。</summary>
    public class ReminderWindow : Window
    {
        readonly Controller c;
        readonly StackPanel rows = new StackPanel();
        readonly TextBlock title = Theme.Label("", 16, Theme.OnBand, true);
        readonly Button all;
        List<TaskItem> shown = new List<TaskItem>();
        string signature;
        bool closing;

        public ReminderWindow(Controller c)
        {
            this.c = c;
            Title = "今日提醒"; Width = 508; SizeToContent = SizeToContent.Height; Topmost = true;
            // 不搶鍵盤焦點，避免你正在打字時誤按到按鈕。
            ShowActivated = false;
            var root = new DockPanel();
            var head = Theme.Band(Theme.Header(title, Close, "稍後再提醒", "Band"), new Thickness(24, 12, 20, 15));
            DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);
            all = Theme.Button("全部稍後再提醒", "Soft", Later); all.HorizontalAlignment = HorizontalAlignment.Right; all.Margin = new Thickness(24, 16, 24, 0);
            DockPanel.SetDock(all, Dock.Bottom); root.Children.Add(all);
            root.Children.Add(new ScrollViewer { Margin = new Thickness(24, 4, 24, 0), Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = Math.Max(200, SystemParameters.WorkArea.Height - 220), Focusable = false });
            root.Margin = new Thickness(0, 0, 0, 24); Theme.Card(this, root, 0); Theme.KeepCentered(this);
            Closing += (s, e) => { if (!closing) { closing = true; c.ReminderClosing(this); if (shown.Count > 0) c.Do(() => c.Engine.Later(shown)); } };
        }

        void Later() => c.Do(() => c.Engine.Later(shown));

        public void CloseQuietly() { closing = true; Close(); }

        /// <summary>更新內容；有新的任務加入時回傳 true。</summary>
        public bool Show(List<TaskItem> due)
        {
            var isNew = due.Any(t => !shown.Contains(t));
            var sig = string.Join("|", due.Select(t => t.Id + t.Title + t.NextRemind + t.Due + c.Engine.IntervalOf(t) + t.Started + Sub(t)));
            shown = due;
            if (sig == signature) return isNew;
            signature = sig;
            title.Text = due.Any(t => t.Due != null) ? "時間到了" : due.Count > 1 ? "這 " + due.Count + " 件還沒完成" : "這件還沒完成";
            all.Visibility = due.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            rows.Children.Clear();
            foreach (var t in due) rows.Children.Add(Row(t, due.Count == 1));
            return isNew;
        }

        string Sub(TaskItem t)
        {
            var doing = t.Started ? "進行中，" : "";
            if (t.Due == null) return doing + TaskRows.Every(c.Engine.IntervalOf(t)) + "提醒一次";
            var late = (int)(c.Now - t.Due.Value).TotalMinutes;
            return doing + (late < 1 ? "現在" : late < 60 ? "已過 " + late + " 分鐘" : "已過 " + late / 60 + " 小時" + (late % 60 > 0 ? " " + late % 60 + " 分鐘" : ""));
        }

        FrameworkElement Row(TaskItem t, bool single)
        {
            var p = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            var top = new DockPanel { Margin = new Thickness(0, 4, 0, 12) };
            if (t.Due != null)
            {
                var time = Theme.Num(t.Due.Value.ToString("HH:mm"), single ? 52 : 32).Use(NumText.ForegroundProperty, Theme.Accent);
                time.Margin = new Thickness(0, 0, single ? 18 : 14, 0); top.Children.Add(time);
            }
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(Theme.Label(t.Title, single ? 24 : 17, bold: true));
            var sub = Theme.Label(Sub(t), 13, Theme.Muted); sub.Margin = new Thickness(0, 3, 0, 0); words.Children.Add(sub);
            top.Children.Add(words); p.Children.Add(top);
            var b = new WrapPanel();
            Action<string, string, Action> add = (text, style, act) =>
            {
                var x = Theme.Button(text, style, act); x.Margin = new Thickness(0, 0, 8, 0);
                System.Windows.Automation.AutomationProperties.SetName(x, text + " " + t.Title);
                b.Children.Add(x);
            };
            add("完成", "Primary", () => c.Do(() => c.Engine.SetDone(t, true)));
            if (!t.Started) add("開始做了", "Soft", () => c.Do(() => c.Engine.SetStarted(t, true)));
            if (t.Due != null)
            {
                var n = c.Engine.Settings.SnoozeMinutes;
                add("延後 " + n + " 分鐘", "Soft", () => c.Do(() => c.Engine.Snooze(new[] { t }, n)));
                if (n != 60) add("延後 1 小時", "Soft", () => c.Do(() => c.Engine.Snooze(new[] { t }, 60)));
            }
            else
            {
                add("知道了", "Soft", () => c.Do(() => c.Engine.Later(new[] { t })));
                Button chip = null;
                chip = Theme.Button("調整間隔", "Soft", () => TaskRows.Open(TaskRows.Menu(c, t), chip));
                b.Children.Add(chip);
            }
            p.Children.Add(b);
            return p;
        }
    }
}
