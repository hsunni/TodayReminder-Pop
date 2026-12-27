using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TodayReminder
{
    public class ThunderbirdWindow : Window
    {
        readonly Controller c;
        readonly StackPanel body = new StackPanel();
        readonly StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        string state;
        bool steps, calendar;

        public ThunderbirdWindow(Controller c)
        {
            this.c = c;
            Title = "Thunderbird"; Width = 488; SizeToContent = SizeToContent.Height; Topmost = true;
            var p = new StackPanel(); p.Children.Add(Theme.Header(Theme.Label("Thunderbird", 20, bold: true), Close)); p.Children.Add(body); p.Children.Add(buttons);
            Theme.Card(this, p); Theme.KeepCentered(this);
            Loaded += (s, e) => Activate();
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            Refresh();
        }

        void Text(string s, System.Windows.Media.Brush color = null) { var l = Theme.Label(s, 14, color); l.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(l); }
        void Button(string text, string style, System.Action a) { var b = Theme.Button(text, style, a); b.Margin = new Thickness(8, 0, 0, 0); buttons.Children.Add(b); }

        /// <summary>附加元件裝好的那一刻自動換成「已連結」。</summary>
        public void Poll()
        {
            var s = c.Thunderbird.Prepared + "|" + c.Thunderbird.Connected;
            if (s == state) return;
            if (state != null && c.Thunderbird.Connected) steps = false;
            Refresh();
        }

        void Prepare() { c.Do(c.Thunderbird.Prepare); steps = true; Refresh(); c.Thunderbird.ShowAddon(); }

        public void Refresh()
        {
            var t = c.Thunderbird; state = t.Prepared + "|" + t.Connected;
            body.Children.Clear(); buttons.Children.Clear();
            if (calendar) { Calendar(); return; }
            if (!t.Prepared)
            {
                Text("在 Thunderbird 裝一個附加元件，就可以把信件變成今天的任務，也能在 Thunderbird 裡看今天的任務。");
                Privacy();
                Button("關閉", "Soft", Close); Button("開始連結", "Primary", Prepare);
                return;
            }
            if (steps || !t.Connected)
            {
                Text("附加元件檔準備好了，資料夾應該已經打開。接著在 Thunderbird：");
                Text("1. 按右上角「≡」，選「附加元件與佈景主題」。\n2. 把 TodayReminder-Thunderbird.xpi 拖進那個分頁。\n    也可以按齒輪，選「從檔案安裝附加元件…」。\n3. 按「安裝」。畫面會寫它能「讀取您的電子郵件」，因為要拿到主旨就得有這個權限。");
                Text(t.Connected ? "已經裝過的話，會換成這一版。" : "裝好後這裡會自動變成「已連結」。需要 Thunderbird 128 或更新的版本。", Theme.Muted);
                if (t.Connected) Button("返回", "Soft", () => { steps = false; Refresh(); }); else Button("取消連結", "Soft", Disconnect);
                Button("打開資料夾", "Primary", Prepare);
                return;
            }
            Text("已連結。");
            Text("把信件變成任務：在信件列表按右鍵，或打開信件後按「加入今天 todo」。\n看今天的任務：按 Thunderbird 右上方的「今天 todo」。");
            var star = new CheckBox { Content = Theme.Label("標上星號的信自動加入"), IsChecked = c.Engine.Settings.MailStar, Margin = new Thickness(0, 14, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetName(star, "標上星號的信自動加入");
            star.Click += (s, e) => c.Do(() => { c.Engine.Settings.MailStar = star.IsChecked == true; c.Store.Save(); });
            body.Children.Add(star);
            Privacy();
            Button("中斷連結", "Soft", Disconnect); Button("重裝附加元件", "Soft", Prepare); Button("放進行事曆", "Soft", () => { calendar = true; Refresh(); });
        }

        void Privacy() => Text("只會用到信件的主旨，主旨會變成任務名稱。" + (c.Google.Connected ? "你有連結 Google 日曆，所以主旨也會上傳到你的「今日提醒」日曆。" : "之後連結 Google 日曆的話，主旨也會上傳。") + "寄件人、內文和附件不會離開 Thunderbird。", Theme.Muted);

        void Calendar()
        {
            if (!c.Google.Connected) Text("這要先連結 Google 日曆，Thunderbird 才拿得到任務。請從三條線選單連結後再回來。");
            else
            {
                Text("Thunderbird 的行事曆可以直接加入你的「今日提醒」Google 日曆，手機、電腦和 Thunderbird 會看到同一份。");
                Text("1. 按下面的「Google 同步設定」，勾選「今日提醒」並儲存。\n2. 在 Thunderbird 按「≡」>「新增帳號」>「行事曆」，選「存放於網際網路」。\n3. 使用者名稱填你的 Google 帳號，按「尋找行事曆」並登入。\n4. 只勾選「今日提醒」，按「訂閱」。");
            }
            Button("返回", "Soft", () => { calendar = false; Refresh(); });
            if (c.Google.Connected) Button("Google 同步設定", "Primary", () => c.Google.OpenBrowser(Thunderbird.SyncPage));
        }

        void Disconnect() { c.Do(c.Thunderbird.Disconnect); steps = false; Refresh(); if (!c.Thunderbird.Prepared) Text("已中斷。Thunderbird 裡的附加元件可以自己移除，已加入的任務會留著。", Theme.Muted); }
    }
}
