using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TodayReminder
{
    static class Native
    {
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("wtsapi32.dll", SetLastError = true)] public static extern bool WTSRegisterSessionNotification(IntPtr h, int flags);
        [DllImport("wtsapi32.dll")] public static extern bool WTSUnRegisterSessionNotification(IntPtr h);
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint size, time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);

        public const int WM_WTSSESSION_CHANGE = 0x2B1, WTS_SESSION_LOCK = 7, WTS_SESSION_UNLOCK = 8;
        public const int WM_POWERBROADCAST = 0x218, PBT_APMRESUMESUSPEND = 7, PBT_APMRESUMEAUTOMATIC = 0x12;

        public static void HideFromAltTab(IntPtr h) => SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80);

        public static double IdleSeconds()
        {
            var i = new LASTINPUTINFO { size = 8 };
            return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.time) / 1000.0 : 0;
        }
    }

    /// <summary>開機自動啟動：只寫入目前使用者的登錄檔，不需要系統管理員權限。</summary>
    public static class Autostart
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "TodayReminder";
        static string Command => "\"" + Process.GetCurrentProcess().MainModule.FileName + "\" --autostart";

        public static bool Enabled { get { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k?.GetValue(Name) != null; } }

        public static void Set(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
                if (on) k.SetValue(Name, Command); else k.DeleteValue(Name, false);
        }
    }
}
