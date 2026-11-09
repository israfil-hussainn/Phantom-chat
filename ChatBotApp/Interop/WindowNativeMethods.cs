using System;
using System.Runtime.InteropServices;

namespace ChatBotApp;

internal static class WindowNativeMethods
{
    internal const int GWL_EXSTYLE = -20;
    internal const int WS_EX_NOACTIVATE = 0x08000000;
    internal const int WS_EX_TOOLWINDOW = 0x00000080;
    internal const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

    [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr hwnd, int idx);
    [DllImport("user32.dll")] internal static extern int SetWindowLong(IntPtr hwnd, int idx, int val);
    [DllImport("user32.dll")] internal static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int vKey);
}