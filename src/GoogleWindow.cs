using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TodayReminder
{
    public class GoogleWindow : Window
    {
        readonly Controller c;
        readonly GoogleSync g;
        readonly StackPanel body = new StackPanel();
        readonly StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        string fileError;
        /// <summary>選檔案；測試時換掉。</summary>
        public Func<string> ChooseFile;

        public GoogleWindow(Controller c)
        {
            this.c = c; g = c.Google; ChooseFile = Browse;
            Title = "Google 日曆"; Width = 488; SizeToContent = SizeToContent.Height; Topmost = true;
            var p = new StackPanel(); p.Children.Add(Theme.Header(Theme.Label("Google 日曆", 20, bold: true), Close)); p.Children.Add(body); p.Children.Add(buttons);
            Theme.Card(this, p); Theme.KeepCentered(this);
            Loaded += (s, e) => Activate();
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            g.StateChanged += Refresh; Closed += (s, e) => g.StateChanged -= Refresh;
            Refresh();
        }

        void Text(string s, System.Windows.Media.Brush color = null) { var l = Theme.Label(s, 14, color); l.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(l); }
        void Button(string text, string style, Action a) { var b = Theme.Button(text, style, a); b.Margin = new Thickness(8, 0, 0, 0); buttons.Children.Add(b); }

        public void Refresh()
        {
            body.Children.Clear(); buttons.Children.Clear();
            // 登入時讓開，不要蓋住瀏覽器。
            Topmost = !g.LoggingIn;
            if (g.LoggingIn)
            {
                Text("請在瀏覽器登入 Google 並允許存取。完成後這裡會自動更新。");
                Text("要用建立 Google Cloud 專案的那個帳號登入。如果 Google 顯示 client_user_mismatch，就是帳號不對：按下面的「取消」，再登入一次並換成那個帳號。", Theme.Muted);
                Button("取消", "Soft", g.CancelLogin);
                return;
            }
            if (g.Connected)
            {
                Text(g.Busy ? "同步中…" : g.LastSync == null ? "已連結，還沒同步過。" : "已連結，上次同步 " + g.LastSync.Value.ToString("M/d HH:mm") + "。");
                Text("任務會存到你 Google 帳號裡的「今日提醒」日曆。在手機改時間、改名稱或刪除，這裡會跟著變；在名稱最前面加上「✓」就是完成。", Theme.Muted);
                if (g.Error != null) Text(g.Error, Theme.Danger);
                if (g.ApiDisabled) Button("去啟用", "Soft", () => g.OpenBrowser(GoogleSync.ApiPage));
                Button("中斷連結", "Soft", async () => await g.Disconnect());
                Button("打開日曆", "Soft", () => g.OpenBrowser("https://calendar.google.com/"));
                if (!g.Busy) Button("立即同步", "Primary", async () => await g.Sync());
                return;
            }
            Text("連結後，任務會存到你 Google 帳號裡另外建立的「今日提醒」日曆，手機的 Google 日曆也看得到。這個程式看不到你其他的日曆。");
            if (!g.HasClient) Text("第一次需要一個 Google Cloud「個人」模式的 JSON 檔，檔名是 client_secret 開頭。還沒有的話，按「去建立」。如果下載了好幾個，選最新的那個。", Theme.Muted);
            else if (g.ProjectId != null) Text("目前用的 JSON 檔屬於專案「" + g.ProjectId + "」。", Theme.Muted);
            if (fileError != null || g.Error != null) Text(fileError ?? g.Error, Theme.Danger);
            Button("關閉", "Soft", Close);
            if (g.HasClient) { Button("換一個 JSON 檔", "Soft", Choose); Button(g.NeedsLogin ? "重新登入" : "登入 Google", "Primary", Login); }
            else { Button("去建立", "Soft", () => g.OpenBrowser(GoogleSync.SetupPage)); Button("選擇 JSON 檔並登入", "Primary", Choose); }
        }

        async void Login() { fileError = null; await g.Login(); if (IsLoaded) { Activate(); Refresh(); } }

        void Choose()
        {
            var path = ChooseFile(); if (path == null) return;
            fileError = null;
            try { g.UseClientFile(path); }
            catch (Exception e) when (e is GoogleException || e is IOException || e is UnauthorizedAccessException) { fileError = e is GoogleException ? e.Message : "讀不到這個檔案。"; Refresh(); return; }
            Login();
        }

        string Browse()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "選擇 Google Cloud 下載的 JSON 檔", Filter = "JSON 檔 (*.json)|*.json" };
            var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (Directory.Exists(downloads))
            {
                d.InitialDirectory = downloads;
                var newest = new DirectoryInfo(downloads).GetFiles("client_secret*.json").OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
                if (newest != null) d.FileName = newest.Name;
            }
            return d.ShowDialog(this) == true ? d.FileName : null;
        }
    }
}
