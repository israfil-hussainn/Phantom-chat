using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ChatBotApp;

public class KeyboardHook
{
    const int WH_KEYBOARD_LL = 13;
    const int WM_KEYDOWN = 0x0100;
    const int WM_SYSKEYDOWN = 0x0104;
    const int WM_KEYUP = 0x0101;
    const int WM_SYSKEYUP = 0x0105;

    delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWindowsHookEx(int id, LowLevelProc cb, IntPtr hMod, uint tid);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")]
    static extern IntPtr CallNextHookEx(IntPtr h, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
    static extern IntPtr GetModuleHandle(string? name);

    IntPtr _id = IntPtr.Zero;
    LowLevelProc _proc = null!;
    public bool IsInstalled => _id != IntPtr.Zero;

    /// <summary>Return true from handler = block key from site.</summary>
    public event Func<int, bool, bool>? OnKeyPressed;

    public void Install()
    {
        _proc = Callback;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule!;
        var hMod = GetModuleHandle(curModule.ModuleName);
        _id = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, hMod, 0);
        if (_id == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            throw new Exception($"SetWindowsHookEx failed. Win32Error={err}");
        }
    }

    public void Uninstall()
    {
        if (_id != IntPtr.Zero) { UnhookWindowsHookEx(_id); _id = IntPtr.Zero; }
    }

    IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0)
            {
                int vk = Marshal.ReadInt32(lParam);
                int wp = wParam.ToInt32();
                bool down = wp == WM_KEYDOWN || wp == WM_SYSKEYDOWN;
                var handler = OnKeyPressed;
                if (handler != null)
                {
                    bool block = false;
                    foreach (Func<int, bool, bool> h in handler.GetInvocationList())
                    {
                        try { if (h(vk, down)) block = true; }
                        catch { }
                    }
                    if (block) return (IntPtr)1;
                }
            }
        }
        catch { }
        return CallNextHookEx(_id, nCode, wParam, lParam);
    }
}