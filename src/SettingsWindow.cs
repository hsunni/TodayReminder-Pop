using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TodayReminder
{
    public class SettingsWindow : Window
    {
        readonly Controller c;
        public readonly TextBox Untimed = new TextBox(), Snooze = new TextBox(), Reask = new TextBox(), Factor = new TextBox();
        public readonly CheckBox Sound, OnTop, Auto;
        public readonly TextBlock Error = Theme.Label("", 13, Theme.Danger);

        public SettingsWindow(Controller c)
        {
            this.c = c; var s = c.Engine.Settings;
            Title = "今日提醒設定"; Width = 468; SizeToContent = SizeToContent.Height; Topmost = true;
            var p = new StackPanel();
            p.Children.Add(Theme.Header(Theme.Label("設定", 20, bold: true), Close));
            Number(p, "沒時間的任務，預設多久提醒一次", Untimed, s.UntimedMinutes);
            Number(p, "進行中的任務，提醒間隔變成幾倍", Factor, s.StartedFactor, " 倍　");
            Number(p, "延後按鈕要延後多久", Snooze, s.SnoozeMinutes);
            Number(p, "喚醒或解鎖時，至少隔多久才再問（0 = 每次都問）", Reask, s.ReaskMinutes);
            Sound = Check(p, "提醒時播放音效", s.Sound);
            OnTop = Check(p, "小工具保持在其他視窗上面", s.WidgetTopmost);
            Auto = Check(p, "開機時自動啟動", Autostart.Enabled);
            var data = new DockPanel { Margin = new Thickness(0, 18, 0, 0) };
            var open = Theme.Button("開啟資料夾", "Chip", c.OpenDataFolder); DockPanel.SetDock(open, Dock.Right); data.Children.Add(open);
            data.Children.Add(Theme.Label("任務資料存在這台電腦", 14)); p.Children.Add(data);
            Error.Margin = new Thickness(0, 10, 0, 0); Error.Visibility = Visibility.Collapsed; p.Children.Add(Error);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            row.Children.Add(Theme.Button("取消", "Soft", Close));
            var ok = Theme.Button("儲存", "Primary", Save); ok.Margin = new Thickness(8, 0, 0, 0); row.Children.Add(ok); p.Children.Add(row);
            Theme.Card(this, p); Theme.KeepCentered(this);
            Loaded += (o, e) => Activate();
            PreviewKeyDown += (o, e) => { if (e.Key == Key.Escape) Close(); };
        }

        static void Number(Panel p, string label, TextBox box, int value, string unitText = " 分鐘")
        {
            var row = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            var unit = Theme.Label(unitText); DockPanel.SetDock(unit, Dock.Right); row.Children.Add(unit);
            var input = Theme.Input(box, "", 14); input.Width = 76; DockPanel.SetDock(input, Dock.Right); row.Children.Add(input);
            var l = Theme.Label(label); l.Margin = new Thickness(0, 0, 12, 0); row.Children.Add(l);
            box.Text = value.ToString(); box.MaxLength = 4;
            System.Windows.Automation.AutomationProperties.SetName(box, label);
            p.Children.Add(row);
        }

        static CheckBox Check(Panel p, string label, bool value)
        {
            var b = new CheckBox { Content = Theme.Label(label), IsChecked = value, Margin = new Thickness(0, 14, 0, 0) };
            p.Children.Add(b); return b;
        }

        public void Save()
        {
            int u, z, r, f;
            if (!int.TryParse(Untimed.Text, out u) || u < 1 || u > 1440 || !int.TryParse(Snooze.Text, out z) || z < 1 || z > 1440
                || !int.TryParse(Reask.Text, out r) || r < 0 || r > 1440)
            {
                Error.Text = "請輸入 1 到 1440 之間的整數（再次詢問的間隔可以是 0）。"; Error.Visibility = Visibility.Visible; return;
            }
            if (!int.TryParse(Factor.Text, out f) || f < 1 || f > 10)
            {
                Error.Text = "進行中的倍數請輸入 1 到 10 之間的整數。"; Error.Visibility = Visibility.Visible; return;
            }
            c.Do(() =>
            {
                var s = c.Engine.Settings; bool changed = s.UntimedMinutes != u, factor = s.StartedFactor != f;
                s.UntimedMinutes = u; s.SnoozeMinutes = z; s.ReaskMinutes = r; s.StartedFactor = f;
                s.Sound = Sound.IsChecked == true; s.WidgetTopmost = OnTop.IsChecked == true;
                Autostart.Set(Auto.IsChecked == true);
                if (changed || factor) c.Engine.RescheduleDefaults(changed, factor); else c.Store.Save();
            });
            Close();
        }
    }
}
