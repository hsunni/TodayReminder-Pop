using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Controls;
using Microsoft.Win32;
using TodayReminder;

static partial class UiTests
{
    /// <summary>照 Thunderbird 的格式（4 位元組長度 + JSON）送一則訊息給 host。</summary>
    static Dictionary<string, object> Native(string dir, object message, bool cut = false)
    {
        var b = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(message));
        var i = new MemoryStream(BitConverter.GetBytes(cut ? b.Length + 9 : b.Length).Concat(b).ToArray()); var o = new MemoryStream();
        Thunderbird.Host(dir, i, o, now, true);
        var r = o.ToArray(); if (BitConverter.ToInt32(r, 0) != r.Length - 4) throw new Exception("bad length");
        return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(r, 4, r.Length - 4));
    }
    static object Mail(string id, string subject) => O("id", id, "subject", subject, "body", "不該留下的內文");

    static void ThunderbirdScenario(string dir)
    {
        var t = c.Thunderbird; t.Disconnect(); var ran = new List<string>(); t.Run = (f, a) => ran.Add(f + " " + a); c.Google.OpenBrowser = u => ran.Add(u);
        Pick(c.BuildMenu(null), "連結 Thunderbird"); Ok(c.ThunderbirdUi != null && Has(c.ThunderbirdUi, "主旨也會上傳") && Has(c.ThunderbirdUi, "內文和附件不會離開"), "連結前說明隱私"); Shot(c.ThunderbirdUi, "40-tb-start");
        Click(c.ThunderbirdUi, "開始連結"); Ok(t.Prepared && !t.Connected && Has(c.ThunderbirdUi, "拖進那個分頁"), "安裝步驟"); Shot(c.ThunderbirdUi, "41-tb-steps"); Ok(ran.Last().Contains("TodayReminder-Thunderbird.xpi"), "打開資料夾並選好檔案");
        using (var z = new System.IO.Compression.ZipArchive(File.OpenRead(t.Addon))) Ok(z.Entries.Any(e => e.FullName == "manifest.json") && z.Entries.Any(e => e.FullName == "background.js"), "附加元件檔完整");
        string manifest; using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Mozilla\NativeMessagingHosts\today_reminder")) manifest = (string)k.GetValue("");
        var m = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(manifest)); Ok(File.Exists((string)m["path"]) && ((object[])m["allowed_extensions"]).Single().Equals(Thunderbird.AddonId), "登記的路徑正確，只允許我們的附加元件"); Ok(File.ReadAllBytes(manifest)[0] == (byte)'{', "登記檔沒有 BOM");
        Ok(Thunderbird.IsHost(new[] { manifest, Thunderbird.AddonId }) && !Thunderbird.IsHost(new[] { "--autostart" }), "分得出是誰啟動的");

        // 附加元件第一次聯絡
        c.Engine.Add("18:00 吃晚餐"); c.Engine.SetStarted(c.Store.Data.Tasks.Last(), true);
        var r = Native(dir, O("type", "list")); var list = ((object[])r["tasks"]).Cast<Dictionary<string, object>>().ToList(); Ok((bool)r["ok"] && list.Any(x => (string)x["title"] == "吃晚餐" && (string)x["time"] == "18:00" && (string)x["state"] == "doing"), "Thunderbird 看得到今天的任務"); Ok((string)r["day"] == "12/28 週一" && (string)r["color"] == "", "日期和顏色");
        Go(0.1); Ok(Has(c.ThunderbirdUi, "已連結"), "裝好後自動變成已連結"); Shot(c.ThunderbirdUi, "42-tb-on");

        // 信件進來
        var before = c.Store.Data.Tasks.Count; r = Native(dir, O("type", "add", "by", "star", "mails", new[] { Mail("m1@x", "回覆：報告") })); Ok((bool)r["ok"] && c.Store.Data.Tasks.Count == before, "host 不直接改任務資料");
        Ok(!Directory.GetFiles(Path.Combine(dir, "mail")).Any(f => File.ReadAllText(f).Contains("內文")), "只留下主旨和編號"); Go(0.1); Ok(On("回覆：報告", 28)?.MailId == "m1@x" && Has(c.Widget, "回覆：報告"), "星號變任務"); Ok(Directory.GetFiles(Path.Combine(dir, "mail")).Length == 0, "收完就清掉");
        Native(dir, O("type", "add", "by", "button", "mails", new[] { Mail("m1@x", "回覆：報告"), Mail("m2@x", "繳費通知") })); Go(0.1); Ok(c.Store.Data.Tasks.Count == before + 2, "重複的不加，新的加");
        Native(dir, O("type", "add", "by", "star", "mails", Enumerable.Range(0, 21).Select(i => Mail("s" + i, "大量" + i)).ToArray())); Go(0.1); Ok(c.Store.Data.Tasks.Count == before + 2, "一次標很多星號不會灌爆清單");
        Click(c.ThunderbirdUi, "標上星號的信自動加入"); Ok(!c.Engine.Settings.MailStar, "關掉星號自動加入"); Native(dir, O("type", "add", "by", "star", "mails", new[] { Mail("m3@x", "不要加") })); Native(dir, O("type", "add", "by", "button", "mails", new[] { Mail("m4@x", "手動加") })); Go(0.1); Ok(On("不要加", 28) == null && On("手動加", 28) != null, "關掉後星號不加，按鈕照加");
        File.WriteAllText(Path.Combine(dir, "mail", "0.json"), "{壞掉"); File.WriteAllText(Path.Combine(dir, "mail", "1.json"), "{\"by\":\"star\"}"); Go(0.1); Ok(Directory.GetFiles(Path.Combine(dir, "mail")).Length == 0, "壞掉的檔案略過");
        Ok(!(bool)Native(dir, O("nope", 1))["ok"] && !(bool)Native(dir, O("type", "list"), true)["ok"], "看不懂或不完整的訊息會回報失敗");

        // 打開原信
        Pick(TaskRows.Menu(c, On("繳費通知", 28)), "在 Thunderbird 打開這封信"); Ok(ran.Last().Contains("mid:m2@x"), "從任務打開信"); Ok(TaskRows.Menu(c, On("吃晚餐", 28)).Items.OfType<MenuItem>().All(i => (string)i.Header != "在 Thunderbird 打開這封信"), "一般任務沒有這一項");
        Ok(Thunderbird.MailUri("a+b=1$%@x-y.z") == "mid:a+b=1$%@x-y.z" && Thunderbird.MailUri("a\" -x \\@y") == "mid:a%22%20-x%20%5C@y", "信件編號放進命令列是安全的");

        // 行事曆說明、重裝、中斷
        Click(c.ThunderbirdUi, "放進行事曆"); Ok(Has(c.ThunderbirdUi, "先連結 Google"), "沒連 Google 時的說明"); Click(c.ThunderbirdUi, "返回");
        Click(c.ThunderbirdUi, "重裝附加元件"); Ok(Has(c.ThunderbirdUi, "拖進那個分頁"), "重裝步驟"); Click(c.ThunderbirdUi, "返回"); Ok(c.BuildMenu(null).Items.OfType<MenuItem>().Any(i => (string)i.Header == "Thunderbird"), "已連結時選單文字");
        Click(c.ThunderbirdUi, "中斷連結"); Ok(!t.Prepared && !File.Exists(t.Addon) && On("手動加", 28) != null, "中斷連結，任務留著"); Click(c.ThunderbirdUi, "關閉"); Ok(c.ThunderbirdUi == null, "Thunderbird ✕");
        c.Engine.Settings.MailStar = true;
    }
}
