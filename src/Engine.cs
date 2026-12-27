using System;
using System.Collections.Generic;
using System.Linq;

namespace TodayReminder
{
    /// <summary>所有「什麼時候該問、該提醒」的規則，不碰畫面，方便測試。</summary>
    public class Engine
    {
        readonly Store store;
        readonly Func<DateTime> clock;
        public DateTime? PausedUntil;

        public Engine(Store store, Func<DateTime> clock) { this.store = store; this.clock = clock; }

        public DateTime Now => clock();
        public Settings Settings => store.Data.Settings;
        public string Today => Days.KeyOf(Now);
        IEnumerable<TaskItem> Live => store.Data.Tasks.Where(t => !t.Deleted);

        public List<TaskItem> TodayTasks() => TasksOn(Days.Of(Now));

        public List<TaskItem> TasksOn(DateTime day) => Live.Where(t => t.Day == Days.Key(day))
            .OrderBy(t => t.Done).ThenBy(t => t.Due ?? DateTime.MaxValue).ThenBy(t => t.CreatedAt).ToList();

        /// <summary>最早有紀錄的那天；沒有更早的紀錄就是今天。</summary>
        public DateTime FirstDay()
        {
            var first = Live.Select(t => t.Day).Where(d => string.CompareOrdinal(d, Today) < 0).OrderBy(d => d, StringComparer.Ordinal).FirstOrDefault();
            return first == null ? Days.Of(Now) : Days.Parse(first);
        }

        /// <summary>以前沒做完、還沒決定要不要延續的任務。</summary>
        public List<TaskItem> Leftovers() => Live.Where(t => !t.Done && !t.Dropped && t.CarriedTo == null && string.CompareOrdinal(t.Day, Today) < 0)
            .OrderBy(t => t.Day).ThenBy(t => t.CreatedAt).ToList();

        public bool PlannedToday => store.Data.PlannedDay == Today;

        /// <summary>開機、喚醒、解鎖時要不要跳出詢問。今天還沒填就一定問；填過了就看間隔。</summary>
        public bool ShouldAsk()
        {
            if (!PlannedToday) return true;
            var last = store.Data.LastAsked;
            return last == null || last > Now || Now - last.Value >= TimeSpan.FromMinutes(Settings.ReaskMinutes);
        }

        public void MarkAsked() { store.Data.LastAsked = Now; store.Save(); }

        public void MarkPlanned()
        {
            store.Data.PlannedDay = Today;
            store.Data.LastAsked = Now;
            store.Save();
        }

        /// <summary>新增任務。小方框選的時間或間隔（time / interval）優先於文字裡寫的。</summary>
        public TaskItem Add(string text, DateTime? time = null, int? interval = null, DateTime? on = null)
        {
            var p = TaskParser.Parse(text, Now, on);
            if (p == null) return null;
            if (interval != null) { p.Due = null; p.Interval = interval; }
            if (time != null) { p.Due = time; p.Day = Days.Of(time.Value); p.Interval = null; }
            var t = new TaskItem { Title = p.Title, Day = Days.Key(p.Day), Due = p.Due, CreatedAt = Now, IntervalMinutes = p.Interval };
            t.NextRemind = p.Due ?? FirstUntimed(t);
            store.Data.Tasks.Add(t);
            Touch(t);
            return t;
        }

        /// <summary>任務自己設定的間隔，不管是不是進行中。</summary>
        public int BaseInterval(TaskItem t) => t.IntervalMinutes ?? Settings.UntimedMinutes;

        /// <summary>把一封信變成今天的任務。主旨照原樣當名稱，不解讀裡面的時間；同一封信還沒處理完就不重複加。</summary>
        public TaskItem AddMail(string subject, string mailId)
        {
            if (!string.IsNullOrEmpty(mailId) && Live.Any(x => x.MailId == mailId && !x.Done && !x.Dropped && x.CarriedTo == null)) return null;
            // 開頭的 ✓ → ✗ 在日曆上有特別的意思，廣告信常用，拿掉才不會一同步就變成已完成。
            var title = System.Text.RegularExpressions.Regex.Replace(subject ?? "", @"[\s\p{Cc}]+", " ").Trim().TrimStart('✓', '→', '✗', ' ');
            if (title.Length > 200) title = title.Substring(0, char.IsHighSurrogate(title[199]) ? 199 : 200);
            var t = new TaskItem { Title = title.Length == 0 ? "（沒有主旨的信）" : title, Day = Today, CreatedAt = Now, MailId = string.IsNullOrEmpty(mailId) ? null : mailId };
            t.NextRemind = FirstUntimed(t);
            store.Data.Tasks.Add(t);
            Touch(t);
            return t;
        }

        /// <summary>實際的提醒間隔；進行中的任務提醒得少一點。</summary>
        public int IntervalOf(TaskItem t) => BaseInterval(t) * Factor(t);

        int Factor(TaskItem t) => t.Started ? Math.Max(1, Settings.StartedFactor) : 1;

        DateTime? FirstUntimed(TaskItem t)
        {
            var interval = IntervalOf(t);
            if (interval <= 0) return null;
            if (t.Day != Today) return Days.Parse(t.Day).AddHours(9);
            // 間隔相同的任務對齊到同一個提醒時間，一次一起跳，不會一直被打斷。
            var next = Live.Where(x => x != t && !x.Done && x.Due == null && x.Day == t.Day && IntervalOf(x) == interval
                    && x.NextRemind > Now && x.NextRemind <= Now.AddMinutes(interval))
                .Select(x => x.NextRemind).Min();
            return next ?? Now.AddMinutes(interval);
        }

        /// <summary>設定這件任務多久提醒一次。null = 用預設，0 = 不提醒。會取消原本的指定時間。</summary>
        public void SetInterval(TaskItem t, int? minutes)
        {
            t.Due = null;
            t.IntervalMinutes = minutes;
            var i = IntervalOf(t);
            t.NextRemind = i <= 0 ? (DateTime?)null : t.Day == Today ? Now.AddMinutes(i) : FirstUntimed(t);
            Touch(t);
        }

        /// <summary>改成指定時間；看不懂或時間已過就回傳 false，不做更動。</summary>
        public bool SetTime(TaskItem t, string text)
        {
            var p = TaskParser.Parse(text, Now, Days.Parse(t.Day));
            if (p == null || p.Due == null) return false;
            t.Due = p.Due; t.NextRemind = p.Due; t.Day = Days.Key(p.Day);
            Touch(t);
            return true;
        }

        public void Rename(TaskItem t, string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return;
            t.Title = title.Trim();
            Touch(t);
        }

        public void SetDone(TaskItem t, bool done)
        {
            t.Done = done;
            t.DoneAt = done ? Now : (DateTime?)null;
            if (!done) t.NextRemind = t.Due > Now ? t.Due : t.Due != null ? Now.AddMinutes(Settings.SnoozeMinutes) : FirstUntimed(t);
            Touch(t);
        }

        /// <summary>標記或取消「進行中」。沒時間的從現在起照新的間隔提醒；指定時間還沒到的不變，仍準時提醒。</summary>
        public void SetStarted(TaskItem t, bool started)
        {
            if (t.Started == started) return;
            t.Started = started;
            if (t.Due == null) t.NextRemind = IntervalOf(t) <= 0 ? (DateTime?)null : t.Day == Today ? Now.AddMinutes(IntervalOf(t)) : FirstUntimed(t);
            else if (started && t.NextRemind <= Now) t.NextRemind = Now.AddMinutes(Settings.SnoozeMinutes * Factor(t));
            Touch(t);
        }

        public void Delete(TaskItem t) { t.Deleted = true; Touch(t); }

        public void Snooze(IEnumerable<TaskItem> tasks, int minutes)
        {
            foreach (var t in tasks) { t.NextRemind = Now.AddMinutes(minutes); t.UpdatedAt = Now; }
            store.Save();
        }

        /// <summary>「稍後再提醒」：有時間的延後固定分鐘數（進行中也會加倍），沒時間的照各自的間隔。</summary>
        public void Later(IEnumerable<TaskItem> tasks)
        {
            foreach (var t in tasks)
            {
                var m = t.Due != null ? Settings.SnoozeMinutes * Factor(t) : IntervalOf(t);
                t.NextRemind = m <= 0 ? (DateTime?)null : Now.AddMinutes(m);
                t.UpdatedAt = Now;
            }
            store.Save();
        }

        /// <summary>
        /// 把以前的任務延續到今天：原本那筆留在當天的紀錄，今天另外建一筆。
        /// 舊的時間已經沒意義，所以改成無時間。
        /// </summary>
        public TaskItem CarryOver(TaskItem t)
        {
            var copy = new TaskItem { Title = t.Title, Day = Today, IntervalMinutes = t.IntervalMinutes, Started = t.Started, MailId = t.MailId, CreatedAt = Now };
            copy.NextRemind = FirstUntimed(copy);
            t.CarriedTo = Today; t.Dropped = false; t.UpdatedAt = Now;
            store.Data.Tasks.Add(copy);
            Touch(copy);
            return copy;
        }

        public void Drop(TaskItem t) { t.Dropped = true; Touch(t); }

        /// <summary>套用從 Google 日曆來的內容。時間有變才重排提醒；已經過去的時間不補跳。</summary>
        public void ApplyRemote(TaskItem t, string title, DateTime day, DateTime? due, bool done, bool started = false)
        {
            var key = Days.Key(day);
            // 完成的活動名稱只看得到 ✓，看不出之前是不是進行中，所以不動它。
            var switched = !done && t.Started != started;
            if (switched) t.Started = started;
            var moved = t.Due != due || t.Day != key || t.Done && !done || switched && due == null;
            t.Title = title; t.Due = due; t.Day = key;
            if (t.Done != done) t.DoneAt = done ? Now : (DateTime?)null;
            t.Done = done;
            if (moved) t.NextRemind = due == null ? FirstUntimed(t) : due > Now ? due : null;
        }

        /// <summary>現在該跳出來提醒的任務。</summary>
        public List<TaskItem> DueNow()
        {
            if (PausedUntil > Now) return new List<TaskItem>();
            return Live.Where(t => !t.Done && t.Day == Today && t.NextRemind <= Now)
                .OrderBy(t => t.Due ?? DateTime.MaxValue).ThenBy(t => t.CreatedAt).ToList();
        }

        /// <summary>設定改變時重排今天的任務：預設間隔影響用預設值的，倍數影響進行中的。</summary>
        public void RescheduleDefaults(bool defaults = true, bool factor = false)
        {
            foreach (var t in Live.Where(t => !t.Done && t.Due == null && t.Day == Today && IntervalOf(t) > 0
                    && (defaults && t.IntervalMinutes == null || factor && t.Started)))
                t.NextRemind = Now.AddMinutes(IntervalOf(t));
            store.Save();
        }

        void Touch(TaskItem t) { t.UpdatedAt = Now; store.Save(); }
    }
}
