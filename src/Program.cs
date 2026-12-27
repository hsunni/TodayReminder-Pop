using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;

namespace TodayReminder
{
    static class Program
    {
        /// <summary>
        /// 執行中的是更新前的舊版就結束它。資料每次變更都立刻完整寫入，所以直接結束不會遺失。
        /// </summary>
        static bool ReplaceOlder()
        {
            var replaced = false;
            using (var me = Process.GetCurrentProcess())
            {
                var written = File.GetLastWriteTime(me.MainModule.FileName);
                foreach (var p in Process.GetProcessesByName(me.ProcessName))
                    using (p)
                        try
                        {
                            if (p.Id == me.Id || p.SessionId != me.SessionId || p.StartTime >= written) continue;
                            p.Kill(); p.WaitForExit(5000); replaced = true;
                        }
                        catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
            }
            return replaced;
        }

        [STAThread]
        static void Main(string[] args)
        {
            if (Thunderbird.IsHost(args)) { Thunderbird.Host(); return; }
            bool first;
            using (var mutex = new Mutex(true, Thunderbird.MutexName, out first))
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\TodayReminder.Show"))
            {
                // 已經在執行時再點一次，就叫出原本那個的新增視窗。
                // 如果這個檔案比較新（剛更新過），就換掉舊的那個。
                if (!first)
                {
                    if (!ReplaceOlder()) { wake.Set(); return; }
                    try { first = mutex.WaitOne(5000); } catch (AbandonedMutexException) { first = true; }
                    if (!first) return;
                }
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var c = new Controller(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TodayReminder"), () => DateTime.Now);
                app.DispatcherUnhandledException += (s, e) => { c.Log(e.Exception); e.Handled = true; };
                app.Startup += (s, e) =>
                {
                    try
                    {
                        // 第一次執行就開啟開機自動啟動；之後尊重使用者的設定，只在程式搬家時更新路徑。
                        if (!c.Engine.Settings.FirstRunDone) { Autostart.Set(true); c.Engine.Settings.FirstRunDone = true; c.Store.Save(); }
                        else if (Autostart.Enabled) Autostart.Set(true);
                        if (c.Thunderbird.Prepared) c.Thunderbird.Prepare();
                    }
                    catch (Exception ex) { c.Log(ex); }
                    c.Start();
                };
                var reg = ThreadPool.RegisterWaitForSingleObject(wake, (s, t) => app.Dispatcher.BeginInvoke(new Action(c.ShowAsk)), null, -1, false);
                app.Run();
                reg.Unregister(null);
            }
        }
    }
}
