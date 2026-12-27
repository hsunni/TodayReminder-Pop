using System;
using System.Text;
using System.Text.RegularExpressions;

namespace TodayReminder
{
    public class Parsed
    {
        public string Title;
        public DateTime Day;
        public DateTime? Due;
        /// <summary>輸入的時間已經過了，所以改成沒有時間的任務。</summary>
        public bool WasPast;
        /// <summary>「每30分鐘 喝水」指定的提醒間隔。</summary>
        public int? Interval;
    }

    /// <summary>把「15:00 交報告」「下午3點半開會」「30分鐘後 收衣服」拆成任務名稱和時間。</summary>
    public static class TaskParser
    {
        const string Num = @"(?:\d{1,3}|[一二兩三四五六七八九十]{1,3})";
        const string Period = @"(?<p>凌晨|清晨|早上|上午|中午|下午|傍晚|晚上|今晚|晚間|半夜)";
        static readonly Regex Relative = new Regex(
            @"(?:(?<half>半)\s*(?:個)?\s*小時|(?<n>" + Num + @")\s*(?<and>個半)?\s*(?:個)?\s*(?<u>小時|分鐘|分))\s*(?:後|之後|以後)");
        static readonly Regex Every = new Regex(
            @"每(?:隔)?\s*(?:(?<half>半)\s*(?:個)?\s*小時|(?<n>" + Num + @")?\s*(?<and>個半)?\s*(?:個)?\s*(?<u>小時|分鐘))(?:\s*(?:提醒)?一次)?");
        static readonly Regex Colon = new Regex(
            Period + @"?\s*(?<![\d:.])(?<h>\d{1,2}):(?<m>[0-5]\d)(?![\d:])\s*(?<ap>[aApP]\.?[mM]\.?(?![A-Za-z]))?");
        static readonly Regex AmPm = new Regex(@"(?<![\w.])(?<h>\d{1,2})\s*(?<ap>[aApP]\.?[mM]\.?)(?![A-Za-z])");
        static readonly Regex Dian = new Regex(
            Period + @"?\s*(?<![第\d一二三四五六七八九十])(?<h>" + Num + @")\s*[點点](?:鐘|整)?(?:\s*(?<half>半)|\s*(?<q>[一三])刻|\s*(?<m>" + Num + @")\s*分(?!鐘))?");
        static readonly Regex DayWord = new Regex(@"^(?<d>今天|明天|後天)(?=\s|" + Period + @"|\d|[一二兩三四五六七八九十]+[點点])");

        /// <param name="on">正在看哪一天的清單；文字裡沒寫今天／明天時，就算那一天。</param>
        public static Parsed Parse(string raw, DateTime now, DateTime? on = null)
        {
            var s = Normalize(raw).Trim();
            if (s.Length == 0) return null;
            var today = Days.Of(now);
            var offset = on == null ? 0 : Math.Max(0, (on.Value - today).Days);
            var r = new Parsed { Day = today.AddDays(offset) };

            var dm = DayWord.Match(s);
            var rest = s;
            if (dm.Success)
            {
                offset = dm.Groups["d"].Value == "明天" ? 1 : dm.Groups["d"].Value == "後天" ? 2 : 0;
                rest = s.Substring(dm.Length);
                r.Day = today.AddDays(offset);
            }

            Match used = null;
            var m = Every.Match(rest);
            if (m.Success)
            {
                var every = Minutes(m);
                if (every >= 1 && every <= 1440) { r.Interval = (int)every; used = m; }
            }
            m = Relative.Match(rest);
            if (used == null && m.Success && offset == 0)
            {
                var mins = Minutes(m);
                if (mins > 0)
                {
                    var t = now.AddMinutes(mins);
                    r.Due = new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0);
                    r.Day = Days.Of(r.Due.Value);
                    used = m;
                }
            }
            if (used == null)
            {
                foreach (var rx in new[] { Colon, AmPm, Dian })
                {
                    m = rx.Match(rest);
                    if (!m.Success) continue;
                    // 「整理3點建議」這種夾在句子中間、又沒說上午下午的，不當成時間。
                    if (rx == Dian && !m.Groups["p"].Success && !AtEdge(rest, m)) continue;
                    var t = Resolve(m, now, today.AddDays(offset), offset > 0);
                    if (t == null) continue;
                    used = m;
                    if (t.Value <= now) r.WasPast = true; else r.Due = t;
                    break;
                }
            }

            var title = used == null ? rest : rest.Substring(0, used.Index) + " " + rest.Substring(used.Index + used.Length);
            title = Regex.Replace(title, @"\s+", " ").Trim(' ', ',', '，', '、', '-', ':', '。');
            r.Title = title.Length > 0 ? title : raw.Trim();
            return r;
        }

        static double Minutes(Match m)
        {
            if (m.Groups["half"].Success) return 30;
            var n = m.Groups["n"].Success ? ToInt(m.Groups["n"].Value) : 1;
            if (n < 0) return -1;
            var v = n + (m.Groups["and"].Success ? 0.5 : 0);
            return m.Groups["u"].Value == "小時" ? v * 60 : v;
        }

        static bool AtEdge(string s, Match m)
        {
            if (s.Substring(0, m.Index).Trim().Length == 0) return true;
            var end = m.Index + m.Length;
            if (s.Substring(end).Trim().Length == 0) return true;
            return char.IsWhiteSpace(s[m.Index - 1]) && char.IsWhiteSpace(s[end]);
        }

        static DateTime? Resolve(Match m, DateTime now, DateTime day, bool future)
        {
            var hText = m.Groups["h"].Value;
            var h = ToInt(hText);
            var min = 0;
            if (m.Groups["half"].Success) min = 30;
            else if (m.Groups["q"].Success) min = m.Groups["q"].Value == "一" ? 15 : 45;
            else if (m.Groups["m"].Success) min = ToInt(m.Groups["m"].Value);
            if (h < 0 || h > 24 || min < 0 || min > 59 || (h == 24 && min > 0)) return null;

            var p = m.Groups["p"].Value;
            var ap = m.Groups["ap"].Value.ToLowerInvariant();
            var explicitHalf = p.Length > 0 || ap.Length > 0;
            if (ap.StartsWith("p")) { if (h < 12) h += 12; }
            else if (ap.StartsWith("a")) { if (h == 12) h = 0; }
            else if (p == "下午" || p == "傍晚") { if (h < 12) h += 12; }
            else if (p == "晚上" || p == "今晚" || p == "晚間") { if (h == 12) h = 24; else if (h >= 4 && h < 12) h += 12; }
            else if (p == "中午") { if (h < 4) h += 12; }
            else if ((p == "凌晨" || p == "半夜" || p == "清晨") && h == 12) h = 0;

            // 一天從凌晨 4 點開始，所以 0 到 3 點屬於這一天的深夜。
            Func<int, DateTime> at = hh => (hh < Days.StartHour ? day.AddDays(1) : day).AddHours(hh).AddMinutes(min);
            var t = at(h);
            // 只寫「3點」時，挑還沒過的那個；寫成 03:00 就照字面。
            if (!explicitHalf && h >= 1 && h <= 11 && !hText.StartsWith("0"))
            {
                var pm = at(h + 12);
                if (h < 7 && pm > now) return pm;
                if (!future && t <= now) return pm;
            }
            return t;
        }

        static int ToInt(string s)
        {
            int n;
            if (int.TryParse(s, out n)) return n;
            const string d = "零一二三四五六七八九";
            s = s.Replace('兩', '二');
            var i = s.IndexOf('十');
            if (i < 0) return s.Length == 1 ? d.IndexOf(s[0]) : -1;
            var tens = i == 0 ? 1 : d.IndexOf(s[0]);
            var ones = i == s.Length - 1 ? 0 : d.IndexOf(s[s.Length - 1]);
            return tens < 0 || ones < 0 || i > 1 || s.Length > i + 2 ? -1 : tens * 10 + ones;
        }

        static string Normalize(string s)
        {
            var b = new StringBuilder(s.Length);
            foreach (var c in s)
            {
                if (c >= '０' && c <= '９') b.Append((char)(c - '０' + '0'));
                else if (c == '：') b.Append(':');
                else if (c == '　' || c == '\t') b.Append(' ');
                else b.Append(c);
            }
            return b.ToString();
        }
    }
}
