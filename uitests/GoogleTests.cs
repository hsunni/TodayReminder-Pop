using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Threading;
using TodayReminder;

static partial class UiTests
{
    static readonly HttpClient web = new HttpClient();
    static string fake;
    static Dictionary<string, object> Http(string path, object arg = null)
    {
        var url = fake + path + (arg == null ? "" : "?" + Uri.EscapeDataString(new JavaScriptSerializer().Serialize(arg)));
        return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(Task.Run(() => web.GetStringAsync(url)).Result);
    }
    static object O(params object[] kv) { var d = new Dictionary<string, object>(); for (var i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
    static void Await(Func<bool> done, string what)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (!done() && DateTime.UtcNow < until) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) }; t.Tick += (s, e) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        if (!done()) Ok(false, "等不到：" + what);
    }
    static void Sync() { Clock(); Await(() => !c.Google.Busy, "閒置"); var t = c.Google.Sync(); Await(() => t.IsCompleted, "同步"); }
    static void Clock() => Http("/_set", O("now", now.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")));
    static List<Dictionary<string, object>> Remote() => ((Dictionary<string, object>)Http("/_state")["cals"]).Values.Cast<Dictionary<string, object>>().SelectMany(x => x.Values).Cast<Dictionary<string, object>>().ToList();
    static Dictionary<string, object> R(string summary) => Remote().FirstOrDefault(e => (string)e["summary"] == summary && (string)e["status"] != "cancelled");
    static object Sub(Dictionary<string, object> e, string a, string b) { object v = null; ((Dictionary<string, object>)e[a]).TryGetValue(b, out v); return v; }
    static int Writes() => ((object[])Http("/_state")["log"]).Length;

    static void GoogleScenario(string dir, string server)
    {
        fake = server; now = new DateTime(2026, 12, 27, 9, 0, 0);
        c = new Controller(dir, () => now) { Idle = () => 0 };
        var g = c.Google; g.AuthUrl = fake + "/auth"; g.TokenUrl = fake + "/token"; g.RevokeUrl = fake + "/revoke"; g.Api = fake + "/api";
        g.OpenBrowser = url => Task.Run(() => web.GetAsync(url));
        c.Start(false); Pump(); c.Engine.Add("15:00 交報告"); c.Engine.Add("寫作業"); c.Engine.Add("深夜 凌晨1點");
        c.ShowGoogle(); Pump(); Shot(c.GoogleUi, "30-google-off"); Ok(Find(c.GoogleUi, "選擇 JSON 檔並登入") != null, "未連結時的說明");
        var json = Path.Combine(dir, "client.json"); c.GoogleUi.ChooseFile = () => json;
        File.WriteAllText(json, "not json"); Click(c.GoogleUi, "選擇 JSON 檔並登入"); Ok(Has(c.GoogleUi, "不是 Google 下載的"), "選錯檔案");
        File.WriteAllText(json, "{\"web\":{\"client_id\":\"x\"}}"); Click(c.GoogleUi, "選擇 JSON 檔並登入"); Ok(Has(c.GoogleUi, "電腦版應用程式"), "用戶端類型錯誤有說明");
        Http("/_set", O("deny", "access_denied")); File.WriteAllText(json, "{\"installed\":{\"client_id\":\"cid\",\"project_id\":\"proj-1\",\"client_secret\":\"sec\"}}"); Click(c.GoogleUi, "選擇 JSON 檔並登入"); Await(() => !g.LoggingIn, "拒絕"); Ok(Has(c.GoogleUi, "取消了授權"), "在 Google 頁面按取消"); Http("/_set", O("deny", "client_user_mismatch")); Click(c.GoogleUi, "登入 Google"); Await(() => !g.LoggingIn, "帳號不對"); Ok(Has(c.GoogleUi, "建立 Google Cloud 專案的那個帳號"), "登入錯帳號有說明"); Ok(Has(c.GoogleUi, "proj-1"), "顯示目前的專案");
        Http("/_set", O("deny", false)); g.OpenBrowser = url => { }; Click(c.GoogleUi, "登入 Google"); Ok(g.LoggingIn && !c.GoogleUi.Topmost, "等待登入，不蓋住瀏覽器"); Shot(c.GoogleUi, "31-google-wait"); Click(c.GoogleUi, "關閉"); Ok(c.GoogleUi == null && g.LoggingIn, "登入中也能關，登入繼續等"); c.ShowGoogle(); Pump(); Click(c.GoogleUi, "取消"); Await(() => !g.LoggingIn, "取消"); Ok(g.Error.Contains("取消") && c.GoogleUi.Topmost, "取消登入");
        g.OpenBrowser = url => Task.Run(() => web.GetAsync(url)); Clock(); Click(c.GoogleUi, "登入 Google"); Await(() => g.LastSync != null && !g.Busy, "登入並同步"); Ok(g.Connected && g.Error == null, "登入成功 " + g.Error); Shot(c.GoogleUi, "32-google-on"); Click(c.GoogleUi, "關閉"); Ok(c.GoogleUi == null, "已連結時可以按 ✕ 關閉"); c.ShowGoogle(); Pump(); Ok(c.GoogleUi != null, "可以再打開"); Click(c.GoogleUi, "關閉");
        Ok(!File.ReadAllText(Path.Combine(dir, "google.dat")).Contains("cid"), "憑證有加密");

        // Thunderbird 說明會跟著 Google 連結狀態變
        c.Thunderbird.RegistryKey += "_test"; c.Thunderbird.Disconnect(); c.ShowThunderbird(); Pump(); Ok(Has(c.ThunderbirdUi, "主旨也會上傳到你的「今日提醒」日曆"), "已連結 Google 時說明主旨會上傳"); c.Thunderbird.Run = (f, x) => { }; Click(c.ThunderbirdUi, "開始連結"); Native(dir, O("type", "list")); Go(0.1); Click(c.ThunderbirdUi, "放進行事曆"); Ok(Has(c.ThunderbirdUi, "尋找行事曆"), "行事曆步驟"); Shot(c.ThunderbirdUi, "43-tb-calendar"); Click(c.ThunderbirdUi, "返回"); Shot(c.ThunderbirdUi, "42-tb-on"); c.ThunderbirdUi.Close(); Pump();

        // 上傳
        Ok(Remote().Count == 3, "三件都上傳"); Ok(((string)Sub(R("交報告"), "start", "dateTime")).StartsWith("2026-12-27T15:00:00"), "時間正確"); Ok((string)Sub(R("寫作業"), "start", "date") == "2026-12-27" && (string)Sub(R("寫作業"), "end", "date") == "2026-12-28", "沒時間的變全天");
        Ok(((object[])Sub(R("交報告"), "reminders", "overrides")).Length == 1 && ((object[])Sub(R("寫作業"), "reminders", "overrides")).Length == 0, "有時間的手機會準時提醒");
        var w = Writes(); Sync(); Ok(Writes() == w, "沒變更就不重送"); c.Engine.Snooze(new[] { T("交報告") }, 10); Sync(); Ok(Writes() == w, "延後不觸發上傳");
        now = now.AddMinutes(1); c.Do(() => c.Engine.SetDone(T("寫作業"), true)); Await(() => R("✓ 寫作業") != null, "自動上傳"); Ok(R("✓ 寫作業") != null, "完成後自動同步");
        now = now.AddMinutes(1); c.Engine.SetInterval(T("交報告"), 30); Sync(); Ok((string)Sub(R("交報告"), "start", "date") == "2026-12-27", "改成沒時間"); now = now.AddMinutes(1); c.Engine.SetTime(T("交報告"), "16:00"); Sync(); Ok(((string)Sub(R("交報告"), "start", "dateTime")).Contains("T16:00"), "改回有時間");

        // 手機那邊改
        now = now.AddMinutes(1); Clock(); Http("/_phone", O("id", T("交報告").Id, "summary", "交期末報告", "start", O("dateTime", "2026-12-27T09:30:00Z"), "end", O("dateTime", "2026-12-27T10:00:00Z"), "location", "學校")); Sync();
        Ok(T("交期末報告").Due == new DateTime(2026, 12, 27, 17, 30, 0) && T("交期末報告").NextRemind == T("交期末報告").Due, "手機改名、改時間（含時區換算）");
        Http("/_phone", O("id", "phone1", "summary", "手機新增", "start", O("date", "2026-12-28"), "end", O("date", "2026-12-29"))); Sync(); Ok(T("手機新增").Day == "2026-12-28" && T("手機新增").ExternalId == "phone1", "手機新增"); 
        now = now.AddMinutes(1); Clock(); Http("/_phone", O("id", "phone1", "summary", "✓手機新增")); Sync(); Ok(T("手機新增").Done, "手機加 ✓ 就完成"); 
        Http("/_phone", O("id", T("深夜").Id, "status", "cancelled")); Sync(); Ok(T("深夜").Deleted, "手機刪除");
        now = now.AddMinutes(1); c.Engine.Rename(T("交期末報告"), "電腦改的"); Sync(); Ok(R("電腦改的") != null && (string)R("電腦改的")["location"] == "學校", "電腦改名，手機填的地點還在"); 
        w = Writes(); Http("/_phone", O("id", "rec1", "summary", "每週會議", "recurrence", new[] { "RRULE:FREQ=WEEKLY" }, "start", O("date", "2026-12-28"))); Sync(); Ok(Writes() == w && c.Store.Data.Tasks.All(t => t.Title != "每週會議"), "重複活動不動它");

        // 進行中
        now = now.AddMinutes(1); var pid = T("電腦改的").Id; c.Engine.SetStarted(T("電腦改的"), true); Sync(); Ok(R("進行中：電腦改的") != null, "進行中同步到日曆"); w = Writes(); Sync(); Ok(Writes() == w && T("電腦改的").Started, "進行中不重送、名稱不變");
        now = now.AddMinutes(1); c.Engine.SetDone(T("電腦改的"), true); Sync(); Ok(R("✓ 電腦改的") != null, "進行中變完成"); now = now.AddMinutes(1); c.Engine.SetDone(T("電腦改的"), false); Sync(); Ok(R("進行中：電腦改的") != null, "取消完成回到進行中");
        now = now.AddMinutes(1); Clock(); Http("/_phone", O("id", pid, "summary", "電腦改的")); Sync(); Ok(!T("電腦改的").Started, "手機刪掉「進行中：」就取消"); now = now.AddMinutes(1); Clock(); Http("/_phone", O("id", pid, "summary", "進行中: 電腦改的")); Sync(); Ok(T("電腦改的").Started, "手機加上就是進行中（半形冒號也行）");
        now = now.AddMinutes(1); c.Engine.SetStarted(T("電腦改的"), false); Sync(); Ok(R("電腦改的") != null, "電腦取消，日曆跟著改");

        // 信件任務：日曆上只有主旨
        now = now.AddMinutes(1); c.Do(() => c.Engine.AddMail("✓ 您的訂單已出貨", "secret-id@shop")); Sync(); Sync(); var mail = R("您的訂單已出貨"); Ok(mail != null && !T("您的訂單已出貨").Done, "信件任務同步後不會誤判成完成"); Ok(!new JavaScriptSerializer().Serialize(mail).Contains("secret-id"), "信件編號不上傳");

        // 兩邊都改：後改的贏
        now = now.AddMinutes(5); Clock(); Http("/_phone", O("id", T("電腦改的").Id, "summary", "手機先改")); now = now.AddMinutes(1); c.Engine.Rename(T("電腦改的"), "電腦後改"); Sync(); Ok(T("電腦後改") != null && R("電腦後改") != null, "電腦後改，電腦贏");
        now = now.AddMinutes(1); c.Engine.Rename(T("電腦後改"), "電腦先改"); now = now.AddMinutes(1); Clock(); Http("/_phone", O("id", T("電腦先改").Id, "summary", "手機後改")); Sync(); Ok(T("手機後改") != null && R("手機後改") != null, "手機後改，手機贏");

        // 延續與刪除
        now = new DateTime(2026, 12, 28, 9, 0, 0); c.Do(() => c.Engine.CarryOver(T("手機後改"))); Sync(); Ok(R("→ 手機後改") != null && R("手機後改") != null, "延續：昨天的紀錄和今天的任務都在");
        c.Engine.Delete(c.Store.Data.Tasks.Last(t => t.Title == "手機後改" && t.CarriedTo == null)); Sync(); Ok(R("手機後改") == null, "電腦刪除");

        // 出錯
        Http("/_set", O("fail", 403)); Sync(); c.ShowGoogle(); Pump(); Ok(g.Error.Contains("啟用") && Find(c.GoogleUi, "去啟用") != null, "沒啟用 API 有說明"); Shot(c.GoogleUi, "33-google-api"); c.GoogleUi.Close(); Pump();
        Http("/_set", O("fail", 503)); now = now.AddMinutes(1); c.Engine.Add("斷線時新增"); Sync(); Ok(g.Error != null && g.Connected, "伺服器出錯會說明"); Http("/_set", O("fail", 0)); Sync(); Ok(g.Error == null && R("斷線時新增") != null, "恢復後補上傳");
        Http("/_set", O("access", "a2")); now = now.AddMinutes(1); c.Engine.Add("換權杖"); Sync(); Ok(R("換權杖") != null, "短期權杖過期自動更新");
        Http("/_set", O("floor", 99999)); w = Writes(); Sync(); Ok(g.Error == null && Writes() == w, "同步進度過期，重新完整同步，不重複"); Http("/_set", O("floor", 0));
        var live = c.Store.Data.Tasks.Count(t => !t.Deleted); Http("/_dropcal"); Sync(); Ok(g.Error == null && Remote().Count == live, "日曆被刪掉，自動重建並上傳全部 " + Remote().Count + "/" + live);
        var again = new Controller(dir, () => now); Ok(again.Google.Connected, "重開後還是連結狀態");
        Http("/_set", O("refresh", "r2", "access", "a3")); Sync(); Ok(g.NeedsLogin && !g.Connected, "登入失效"); Ok(c.BuildMenu(null).Items.OfType<System.Windows.Controls.MenuItem>().Any(i => (string)i.Header == "重新連結 Google 日曆"), "選單提示重新連結");
        var n = Remote().Count; var last = g.LastSync; now = now.AddMinutes(1); c.ShowGoogle(); Pump(); Clock(); Click(c.GoogleUi, "重新登入"); Await(() => g.Connected && !g.Busy && g.LastSync != last, "重新登入"); Ok(Remote().Count == n && g.Error == null, "重新連結不會重複");
        Click(c.GoogleUi, "中斷連結"); Await(() => ((object[])Http("/_state")["log"]).Contains("revoke"), "撤銷"); Ok(!g.Connected && Remote().Count == n, "中斷連結，日曆保留"); w = Writes(); c.Engine.Add("離線"); Sync(); Ok(Writes() == w, "中斷後不再上傳");
        fake = "http://127.0.0.1:1"; 
        g.AuthUrl = server + "/auth"; g.Api = "http://127.0.0.1:1"; Click(c.GoogleUi, "登入 Google"); Await(() => g.Error != null && !g.Busy, "斷網"); Ok(g.Error.Contains("連不上"), "沒有網路時的說明 " + g.Error); Ok(T("離線") != null, "沒網路時任務照常在本機");
    }
}
