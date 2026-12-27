using System;
using System.IO;
using System.Linq;
using TodayReminder;

int fail = 0, total = 0;
void Eq(object got, object want, string name) { total++; if (!Equals(got, want)) { fail++; Console.WriteLine($"FAIL {name}: got [{got}] want [{want}]"); } }
var now = new DateTime(2026, 12, 26, 14, 0, 0);
void P(string s, string title, string due, DateTime? at = null)
{
    var r = TaskParser.Parse(s, at ?? now);
    Eq(r.Title, title, s + " title");
    Eq(r.Due?.ToString("MM-dd HH:mm") ?? (r.WasPast ? "past" : "none"), due, s + " due");
}
P("15:00 交報告", "交報告", "12-26 15:00");
P("交報告 １５：３０", "交報告", "12-26 15:30");
P("下午3點半開會", "開會", "12-26 15:30");
P("3點開會", "開會", "12-26 15:00");
P("三點十分 開會", "開會", "12-26 15:10");
P("9點 倒垃圾", "倒垃圾", "12-26 21:00");
P("9點 倒垃圾", "倒垃圾", "12-26 09:00", new DateTime(2026, 12, 26, 8, 0, 0));
P("3點 開會", "開會", "12-26 15:00", new DateTime(2026, 12, 26, 8, 0, 0));
P("晚上8點 運動", "運動", "12-26 20:00");
P("晚上十二點 睡覺", "睡覺", "12-27 00:00");
P("晚上1點 睡覺", "睡覺", "12-27 01:00");
P("凌晨2點 看球", "看球", "12-27 02:00");
P("5pm call mom", "call mom", "12-26 17:00");
P("5:30 PM 打電話", "打電話", "12-26 17:30");
P("30分鐘後 收衣服", "收衣服", "12-26 14:30");
P("半小時後收衣服", "收衣服", "12-26 14:30");
P("兩小時後收衣服", "收衣服", "12-26 16:00");
P("1個半小時後 收衣服", "收衣服", "12-26 15:30");
P("明天 10:00 看牙醫", "看牙醫", "12-27 10:00");
P("明天下午2點看牙醫", "看牙醫", "12-27 14:00");
P("準備明天的會議", "準備明天的會議", "none");
P("明天的報告", "明天的報告", "none");
P("上午9點 開會", "開會", "past");
P("13:00 午休", "午休", "past");
P("整理3點建議", "整理3點建議", "none");
P("完成第3點", "完成第3點", "none");
P("寫作業", "寫作業", "none");
P("買 3 分鐘泡麵", "買 3 分鐘泡麵", "none");
P("中午12點 吃飯", "吃飯", "12-26 12:00", new DateTime(2026, 12, 26, 8, 0, 0));
P("下午四點一刻 接小孩", "接小孩", "12-26 16:15");
P("16:00", "16:00", "12-26 16:00");
P("25:00 xx", "25:00 xx", "none");
P("23:30 睡覺", "睡覺", "12-27 23:30", new DateTime(2026, 12, 27, 5, 0, 0));
P("2:30 收工", "收工", "12-27 02:30", new DateTime(2026, 12, 27, 1, 0, 0));
Eq(TaskParser.Parse("   ", now), null, "blank");
void I(string s, string title, int? iv) { var r = TaskParser.Parse(s, now); Eq(r.Title, title, s + " title"); Eq(r.Interval, iv, s + " interval"); Eq(r.Due, null, s + " no due"); }
I("每30分鐘 喝水", "喝水", 30); I("喝水 每隔兩小時提醒一次", "喝水", 120); I("每小時站起來", "站起來", 60); I("每半小時喝水", "喝水", 30);
I("每1個半小時 伸展", "伸展", 90); I("每天寫日記", "每天寫日記", null); I("每0分鐘 x", "每0分鐘 x", null);

var dir = Path.Combine(Path.GetTempPath(), "tr-" + Guid.NewGuid().ToString("N"));
var file = Path.Combine(dir, "data.json");
var t0 = new DateTime(2026, 12, 26, 9, 0, 0); var clock = t0;
var st = new Store(file); st.Load(); var e = new Engine(st, () => clock);
Eq(e.ShouldAsk(), true, "ask on fresh day");
var a = e.Add("10:00 開會"); var b = e.Add("寫作業"); clock = t0.AddMinutes(20); var c = e.Add("洗衣服");
Eq(c.NextRemind, b.NextRemind, "untimed aligned");
Eq(e.ShouldAsk(), true, "still asks until planned"); e.MarkPlanned();
clock = t0.AddMinutes(40); Eq(e.ShouldAsk(), false, "quiet within 30 min");
clock = t0.AddMinutes(50); Eq(e.ShouldAsk(), true, "re-ask after 30 min");
e.Settings.ReaskMinutes = 0; Eq(e.ShouldAsk(), true, "0 = always"); e.Settings.ReaskMinutes = 30;
clock = t0.AddMinutes(59); Eq(e.DueNow().Count, 0, "nothing early");
clock = t0.AddMinutes(60); Eq(e.DueNow().Count, 3, "timed+untimed at 10:00"); Eq(e.DueNow()[0], a, "timed first");
e.SetDone(a, true); e.Snooze(new[] { b, c }, 60); Eq(e.DueNow().Count, 0, "after actions");
clock = t0.AddMinutes(120); Eq(e.DueNow().Count, 2, "untimed repeats");
e.PausedUntil = clock.AddHours(1); Eq(e.DueNow().Count, 0, "paused"); clock = clock.AddHours(1); Eq(e.DueNow().Count, 2, "pause ends");
var st2 = new Store(file); st2.Load(); Eq(st2.Data.Tasks.Count, 3, "persist"); Eq(st2.Data.Tasks[0].Due, a.Due, "due round trip"); Eq(st2.Data.Tasks[1].Title, "寫作業", "utf8");
var w = e.Add("每15分鐘 喝水"); Eq(w.NextRemind, clock.AddMinutes(15), "own interval");
var other = e.Add("澆花"); e.SetInterval(other, 25); Eq(other.NextRemind, clock.AddMinutes(25), "set interval");
e.SetInterval(other, 0); Eq(other.NextRemind, null, "0 = never"); 
clock = clock.AddMinutes(15); Eq(e.DueNow().Contains(w), true, "own interval fires"); e.Later(new[] { w, b, c }); Eq(w.NextRemind, clock.AddMinutes(15), "later own"); Eq(b.NextRemind, clock.AddMinutes(60), "later default");
Eq(e.SetTime(other, "23:00"), true, "set time"); Eq(other.Due, new DateTime(2026, 12, 26, 23, 0, 0), "time set"); Eq(e.SetTime(other, "上午9點"), false, "past refused"); Eq(e.SetTime(other, "abc"), false, "junk refused");
e.Settings.UntimedMinutes = 45; e.RescheduleDefaults(); Eq(b.NextRemind, clock.AddMinutes(45), "default changed"); Eq(w.NextRemind, clock.AddMinutes(15), "own kept"); e.Settings.UntimedMinutes = 60;
e.SetDone(b, true); e.SetDone(b, false); Eq(b.NextRemind > clock, true, "undo done reschedules");
st = new Store(file); st.Load(); Eq(st.Data.Tasks[3].IntervalMinutes, 15, "interval persisted"); st = null;
e.Delete(w); e.Delete(other);
clock = new DateTime(2026, 12, 27, 2, 0, 0); Eq(e.PlannedToday, true, "2am is same day"); Eq(e.Leftovers().Count, 0, "no leftovers 2am");
clock = new DateTime(2026, 12, 27, 8, 0, 0); Eq(e.PlannedToday, false, "new day"); Eq(e.ShouldAsk(), true, "new day asks");
Eq(e.Leftovers().Count, 2, "leftovers"); Eq(e.DueNow().Count, 0, "old tasks silent until carried");
Eq(e.TasksOn(new DateTime(2026,12,26)).Count, 3, "yesterday viewable"); Eq(e.FirstDay(), new DateTime(2026,12,26), "first day");
var b2 = e.CarryOver(b); Eq(b.Day, "2026-12-26", "original stays"); Eq(b.CarriedTo, "2026-12-27", "marked carried"); Eq(b2.Title, b.Title, "copy title"); Eq(b2.NextRemind, clock.AddMinutes(60), "copy reminds"); e.Drop(c);
Eq(e.TasksOn(new DateTime(2026,12,26)).Count, 3, "history keeps carried and dropped"); Eq(e.Leftovers().Count, 0, "resolved"); Eq(e.TodayTasks().Count, 1, "carried");
File.WriteAllText(file, "{broken"); var st3 = new Store(file); st3.Load(); Eq(st3.Data.Tasks.Count, 6, "bak recovery");
Eq(Directory.GetFiles(dir, "*.broken-*").Length, 1, "broken kept");
// 1.0 版的資料檔
File.WriteAllText(file, @"{""LastAsked"":""2026-12-27T08:00:00"",""PlannedDay"":""2026-12-27"",""Settings"":{""FirstRunDone"":true,""ReaskMinutes"":0,""SnoozeMinutes"":10,""Sound"":false,""UntimedMinutes"":45,""WidgetCollapsed"":false,""WidgetRight"":200,""WidgetTop"":218,""WidgetTopmost"":true},""Tasks"":[
{""CreatedAt"":""2026-12-26T16:58:51"",""Day"":""2026-12-27"",""Deleted"":false,""Done"":false,""DoneAt"":null,""Due"":null,""ExternalId"":null,""Id"":""a"",""IntervalMinutes"":null,""NextRemind"":""2026-12-27T17:58:51"",""Title"":""carried"",""UpdatedAt"":""2026-12-27T08:00:00""},
{""CreatedAt"":""2026-12-26T16:58:51"",""Day"":""2026-12-27"",""Deleted"":false,""Done"":false,""DoneAt"":null,""Due"":null,""ExternalId"":null,""Id"":""b"",""IntervalMinutes"":null,""NextRemind"":null,""Title"":""planned"",""UpdatedAt"":""2026-12-26T16:58:51""},
{""CreatedAt"":""2026-12-26T16:58:53"",""Day"":""2026-12-26"",""Deleted"":false,""Done"":true,""DoneAt"":""2026-12-26T17:00:00"",""Due"":""2026-12-26T16:59:00"",""ExternalId"":null,""Id"":""c"",""IntervalMinutes"":null,""NextRemind"":""2026-12-26T16:59:00"",""Title"":""done"",""UpdatedAt"":""2026-12-26T17:00:00""}],""Version"":1}");
var v1 = new Store(file); v1.Load(); clock = new DateTime(2026,12,27,11,0,0); var e1 = new Engine(v1, () => clock);
Eq(v1.Data.Settings.UntimedMinutes, 45, "v1 settings"); Eq(v1.Data.Settings.WidgetRight, 200.0, "v1 position"); Eq(e1.TodayTasks().Count, 2, "v1 today"); Eq(e1.TasksOn(new DateTime(2026,12,26)).Count, 2, "v1 yesterday rebuilt"); Eq(e1.Leftovers().Count, 0, "rebuilt not asked again");
v1.Save(); var v2 = new Store(file); v2.Load(); Eq(v2.Data.Tasks.Count, 4, "upgrade once");
var tm = e1.Add("9點 開會", on: new DateTime(2026,12,28)); Eq(tm.Due, new DateTime(2026,12,28,9,0,0), "add on viewed day"); var tm2 = e1.Add("寫作業", on: new DateTime(2026,12,30)); Eq(tm2.Day, "2026-12-30", "untimed on viewed day"); Eq(e1.Add("明天 10:00 x", on: new DateTime(2026,12,30)).Day, "2026-12-28", "explicit word wins");
Eq(e1.SetTime(tm, "14:00"), true, "retime future"); Eq(tm.Due, new DateTime(2026,12,28,14,0,0), "stays on its day");
Directory.Delete(dir, true);
// 信件變任務
clock = new DateTime(2026,12,28,9,0,0); var ms = new Store(Path.Combine(dir, "m.json")); var me = new Engine(ms, () => clock);
Eq(new Settings().MailStar, true, "star on by default"); Eq(v1.Data.Settings.MailStar, true, "star on for old files");
var a1 = me.AddMail("明天 15:00 會議通知", "a@x"); Eq(a1.Title, "明天 15:00 會議通知", "subject kept as is"); Eq(a1.Due, null, "subject time not parsed"); Eq(a1.Day, "2026-12-28", "mail goes to today"); Eq(a1.NextRemind, clock.AddMinutes(60), "mail reminds");
Eq(me.AddMail("again", "a@x"), null, "same mail once"); me.SetDone(a1, true); Eq(me.AddMail("again", "a@x") != null, true, "after done, again ok");
Eq(me.AddMail("✓ → 已出貨 🚚\r\n\t 下一行", "b@x").Title, "已出貨 🚚 下一行", "marks and newlines cleaned"); Eq(me.AddMail("", "c@x").Title, "（沒有主旨的信）", "no subject"); Eq(me.AddMail(null, null).MailId, null, "no id"); Eq(me.AddMail(null, "") != null, true, "no id never a duplicate");
Eq(me.AddMail(new string('字', 199) + "🚚🚚", "d@x").Title.Length, 199, "long subject cut between characters");
clock = clock.AddDays(1); var b1 = ms.Data.Tasks.First(t => t.MailId == "b@x"); var b3 = me.CarryOver(b1); Eq(b3.MailId, "b@x", "carry keeps mail"); Eq(me.AddMail("x", "b@x"), null, "carried mail not added twice"); me.SetDone(b3, true); Eq(me.AddMail("x", "b@x") != null, true, "carried then done, again ok");
// 進行中
clock = new DateTime(2026,12,28,9,0,0); var sf = Path.Combine(dir, "s.json"); var s4 = new Store(sf); var e4 = new Engine(s4, () => clock); e4.MarkPlanned();
Eq(v1.Data.Settings.StartedFactor, 2, "old file: factor default"); Eq(v1.Data.Tasks.Any(t => t.Started), false, "old file: nothing started");
var p1 = e4.Add("寫報告"); var p2 = e4.Add("15:00 開會"); var p3 = e4.Add("每15分鐘 喝水"); var p4 = e4.Add("不吵"); e4.SetInterval(p4, 0);
clock = clock.AddMinutes(30); e4.SetStarted(p1, true); Eq(e4.IntervalOf(p1), 120, "started: double"); Eq(p1.NextRemind, clock.AddMinutes(120), "started: from now"); Eq(p1.Done, false, "started is not done");
e4.SetStarted(p2, true); Eq(p2.NextRemind, p2.Due, "timed still on time"); e4.SetStarted(p3, true); Eq(p3.NextRemind, clock.AddMinutes(30), "own interval doubles"); e4.SetStarted(p4, true); Eq(p4.NextRemind, null, "never stays never");
var np = e4.Add("新的"); Eq(np.NextRemind, clock.AddMinutes(60), "others keep pace");
e4.SetStarted(p3, false); Eq(p3.IntervalMinutes, 15, "own interval kept"); Eq(p3.NextRemind, clock.AddMinutes(15), "cancel restores");
e4.SetInterval(p1, 45); Eq(p1.NextRemind, clock.AddMinutes(90), "interval change while started"); e4.SetInterval(p1, null); e4.Later(new[] { p1 }); Eq(p1.NextRemind, clock.AddMinutes(120), "later doubles");
e4.Settings.StartedFactor = 3; e4.RescheduleDefaults(false, true); Eq(p1.NextRemind, clock.AddMinutes(180), "factor change"); Eq(np.NextRemind, clock.AddMinutes(60), "factor leaves others"); Eq(p4.NextRemind, null, "factor leaves never");
e4.Settings.StartedFactor = 1; Eq(e4.IntervalOf(p1), 60, "factor 1 = normal"); e4.Settings.StartedFactor = 0; Eq(e4.IntervalOf(p1), 60, "bad factor harmless"); e4.Settings.StartedFactor = 2;
e4.SetDone(p1, true); Eq(p1.InProgress, false, "done wins"); e4.SetDone(p1, false); Eq(p1.InProgress, true, "undo done returns"); Eq(p1.NextRemind, clock.AddMinutes(120), "undo done: double");
clock = new DateTime(2026,12,28,15,0,0); Eq(e4.DueNow().Contains(p2), true, "timed fires"); e4.Later(new[] { p2 }); Eq(p2.NextRemind, clock.AddMinutes(20), "timed later doubles");
e4.SetStarted(p2, false); p2.NextRemind = clock; e4.SetStarted(p2, true); Eq(p2.NextRemind, clock.AddMinutes(20), "start from reminder quiets it");
var s5 = new Store(sf); s5.Load(); Eq(s5.Data.Tasks[0].Started, true, "started persisted"); Eq(s5.Data.Settings.StartedFactor, 2, "factor persisted");
clock = new DateTime(2026,12,29,9,0,0); Eq(e4.Leftovers().Contains(p1), true, "started is a leftover"); var p5 = e4.CarryOver(p1); Eq(p5.Started, true, "carry keeps started"); Eq(p5.NextRemind, clock.AddMinutes(120), "carry keeps pace"); Eq(p1.InProgress, false, "original no longer active");
e4.ApplyRemote(p5, "寫報告", new DateTime(2026,12,29), null, false, false); Eq(p5.Started, false, "remote cancel"); Eq(p5.NextRemind, clock.AddMinutes(60), "remote cancel restores");
e4.ApplyRemote(p5, "寫報告", new DateTime(2026,12,29), null, false, true); Eq(p5.NextRemind, clock.AddMinutes(120), "remote start"); e4.ApplyRemote(p5, "寫報告", new DateTime(2026,12,29), null, true); Eq(p5.Started, true, "remote done keeps started");
Directory.Delete(dir, true);
Console.WriteLine($"{total - fail}/{total} passed"); return fail == 0 ? 0 : 1;
