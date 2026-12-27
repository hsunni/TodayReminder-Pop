using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace TodayReminder
{
    // 欄位刻意包含穩定的 Id、UpdatedAt、Deleted 和 ExternalId，之後接 Google / 手機同步時不用改資料格式。
    [DataContract]
    public class TaskItem
    {
        [DataMember] public string Id = Guid.NewGuid().ToString("N");
        [DataMember] public string Title = "";
        /// <summary>這件事屬於哪一天（yyyy-MM-dd，一天從凌晨 4 點開始算）。</summary>
        [DataMember] public string Day = "";
        /// <summary>指定時間；null 代表沒有時間，每隔一陣子提醒。</summary>
        [DataMember] public DateTime? Due;
        [DataMember] public DateTime? NextRemind;
        /// <summary>沒有時間的任務多久提醒一次；null = 用預設值，0 = 不提醒。</summary>
        [DataMember] public int? IntervalMinutes;
        /// <summary>已經開始做。完成後仍保留，取消完成時才會回到進行中。</summary>
        [DataMember] public bool Started;
        public bool InProgress => Started && !Done && !Dropped && CarriedTo == null;
        [DataMember] public bool Done;
        [DataMember] public DateTime? DoneAt;
        [DataMember] public bool Deleted;
        /// <summary>延續到哪一天。這筆留在原本那天當紀錄，不再提醒。</summary>
        [DataMember] public string CarriedTo;
        /// <summary>隔天決定「不做了」。留在紀錄裡，不再提醒，也不再詢問。</summary>
        [DataMember] public bool Dropped;
        [DataMember] public DateTime CreatedAt;
        [DataMember] public DateTime UpdatedAt;
        /// <summary>在手機或 Google 日曆新增的任務，對應的活動 ID；電腦上新增的直接用 Id。</summary>
        [DataMember] public string ExternalId;
        /// <summary>從 Thunderbird 信件來的任務，信件的 Message-ID。只留在這台電腦。</summary>
        [DataMember] public string MailId;
        /// <summary>上次和 Google 一致時的內容雜湊；null = 還沒上傳過。</summary>
        [DataMember] public string SyncedHash;
    }

    [DataContract]
    public class Settings
    {
        [DataMember] public int UntimedMinutes = 60;
        [DataMember] public int SnoozeMinutes = 10;
        /// <summary>進行中的任務，提醒間隔變成幾倍。1 = 照常提醒。</summary>
        [DataMember] public int StartedFactor = 2;
        /// <summary>今天已填過時，喚醒或解鎖至少隔多久才再問。0 = 每次都問。</summary>
        [DataMember] public int ReaskMinutes = 30;
        [DataMember] public bool Sound = true;
        [DataMember] public bool WidgetTopmost = true;
        /// <summary>Thunderbird 標上星號的信自動變成任務。</summary>
        [DataMember] public bool MailStar = true;
        [DataMember] public bool WidgetCollapsed;
        /// <summary>使用者拖出來的小工具寬度；null = 預設。</summary>
        [DataMember] public double? WidgetWidth;
        [DataMember] public double? WidgetRight;
        [DataMember] public double? WidgetTop;
        [DataMember] public bool FirstRunDone;

        [OnDeserializing]
        void Defaults(StreamingContext c)
        {
            UntimedMinutes = 60; SnoozeMinutes = 10; StartedFactor = 2; ReaskMinutes = 30; Sound = true; WidgetTopmost = true; MailStar = true;
        }
    }

    [DataContract]
    public class AppData
    {
        public const int CurrentVersion = 2;
        [DataMember] public int Version = CurrentVersion;
        [DataMember] public List<TaskItem> Tasks = new List<TaskItem>();
        [DataMember] public Settings Settings = new Settings();
        /// <summary>最後一次按下「開始今天」是哪一天。</summary>
        [DataMember] public string PlannedDay;
        [DataMember] public DateTime? LastAsked;
    }

    public static class Days
    {
        public const int StartHour = 4;
        public static DateTime Of(DateTime now) => now.AddHours(-StartHour).Date;
        public static string Key(DateTime day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        public static DateTime Parse(string key) => DateTime.ParseExact(key, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        public static string KeyOf(DateTime now) => Key(Of(now));
    }

    public class Store
    {
        readonly string path;
        public AppData Data { get; private set; } = new AppData();
        public event Action Changed;

        public Store(string path) { this.path = path; }

        static DataContractJsonSerializer Json() => new DataContractJsonSerializer(typeof(AppData),
            new DataContractJsonSerializerSettings { DateTimeFormat = new DateTimeFormat("yyyy-MM-dd'T'HH:mm:ss") });

        static AppData Read(string file)
        {
            // 允許別人同時換掉檔案，讀的時候才不會害另一個程序存檔失敗。
            using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var d = (AppData)Json().ReadObject(s);
                if (d == null) throw new InvalidDataException("empty data file");
                d.Tasks = d.Tasks ?? new List<TaskItem>();
                d.Settings = d.Settings ?? new Settings();
                Upgrade(d);
                return d;
            }
        }

        /// <summary>
        /// 1.0 版延續任務時會直接改日期，原本那天就看不到了。用建立日期把那天的紀錄補回來。
        /// </summary>
        static void Upgrade(AppData d)
        {
            if (d.Version >= AppData.CurrentVersion) return;
            foreach (var t in d.Tasks.Where(t => !t.Deleted && t.Due == null && t.CreatedAt != default(DateTime)).ToList())
            {
                var born = Days.KeyOf(t.CreatedAt);
                // 「明天 …」這種預先排的任務，建立後沒再動過，不算延續。
                if (string.CompareOrdinal(born, t.Day) >= 0 || string.CompareOrdinal(Days.KeyOf(t.UpdatedAt), t.Day) < 0) continue;
                d.Tasks.Add(new TaskItem { Title = t.Title, Day = born, IntervalMinutes = t.IntervalMinutes, CreatedAt = t.CreatedAt, UpdatedAt = t.UpdatedAt, CarriedTo = t.Day });
            }
            d.Version = AppData.CurrentVersion;
        }

        /// <summary>只看不改：給另外啟動的程序用，檔案有問題就當作讀不到。</summary>
        public void Peek()
        {
            if (!File.Exists(path)) return;
            try { Data = Read(path); } catch (SerializationException e) { throw new InvalidDataException("data file", e); }
        }

        public void Load()
        {
            if (File.Exists(path))
            {
                try { Data = Read(path); return; }
                catch (Exception)
                {
                    // 主檔壞掉時留一份原檔再改用備份，避免直接覆蓋掉使用者的資料。
                    File.Copy(path, path + ".broken-" + DateTime.Now.ToString("yyyyMMddHHmmss"), true);
                }
            }
            if (File.Exists(path + ".bak"))
            {
                try { Data = Read(path + ".bak"); } catch (Exception) { Data = new AppData(); }
            }
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            using (var s = File.Create(tmp)) { Json().WriteObject(s, Data); s.Flush(true); }
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak"); else File.Move(tmp, path);
            Changed?.Invoke();
        }
    }
}
