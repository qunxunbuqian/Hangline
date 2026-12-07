using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Hangline.Interop;

/// <summary>
/// Alt+CapsLock through a low-level keyboard hook. RegisterHotKey can claim the
/// chord, but Windows still toggles Caps Lock while doing it, so the chord is
/// intercepted before the system sees the Caps Lock key.
/// </summary>
internal sealed class CapsLockHotKey : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int VK_CAPITAL = 0x14;
    private const int VK_MENU = 0x12;
    private const int VK_LMENU = 0xA4;
    private const int VK_RMENU = 0xA5;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(
        int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(
        IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern void keybd_event(
        byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VkCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr DwExtraInfo;
    }

    private readonly LowLevelKeyboardProc _proc;
    private readonly Action _onPressed;
    private IntPtr _hook;
    private bool _altDown;
    private bool _suppressCapsLockUp;
    private volatile bool _restoringCapsLock;
    private long _lastFired;
    private bool _disposed;

    public CapsLockHotKey(Action onPressed)
    {
        _onPressed = onPressed;
        _proc = HookCallback;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
            Shell.Log.Write($"hotkey Alt+CapsLock hook failed (win32 {Marshal.GetLastWin32Error()})");
    }

    public bool IsInstalled => _hook != IntPtr.Zero;

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int message = wParam.ToInt32();
            var data = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
            int vk = (int)data.VkCode;
            bool isDown = message is WM_KEYDOWN or WM_SYSKEYDOWN;
            bool isUp = message is WM_KEYUP or WM_SYSKEYUP;

            if (_restoringCapsLock)
                return CallNextHookEx(_hook, nCode, wParam, lParam);

            if (isDown && IsAlt(vk)) _altDown = true;
            bool altDown = _altDown || (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;

            // If focus changed before the shortcut's key-up arrived, a later
            // ordinary Caps Lock press starts a clean cycle instead of having
            // its release swallowed by stale state from the shortcut.
            if (vk == VK_CAPITAL && isDown && !altDown)
                _suppressCapsLockUp = false;

            if (vk == VK_CAPITAL && isDown && altDown)
            {
                _suppressCapsLockUp = true;
                long now = Stopwatch.GetTimestamp();
                double since = _lastFired == 0
                    ? double.MaxValue
                    : (now - _lastFired) / (double)Stopwatch.Frequency;
                if (since >= 0.25)
                {
                    _lastFired = now;
                    bool wasOn = CapsLockOn();
                    ScheduleCapsLockRestore(wasOn);
                    Shell.Log.Write("hotkey Alt+CapsLock fired via hook");
                    try { _onPressed(); }
                    catch (Exception ex) { Shell.Log.Error("hotkey Alt+CapsLock", ex); }
                }
                return new IntPtr(1);
            }

            if (vk == VK_CAPITAL && isUp && _suppressCapsLockUp)
            {
                _suppressCapsLockUp = false;
                return new IntPtr(1);
            }

            if (isUp && IsAlt(vk))
            {
                _altDown = false;
                _suppressCapsLockUp = false;
            }
        }

        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private static bool IsAlt(int vk) => vk is VK_MENU or VK_LMENU or VK_RMENU;

    private static bool CapsLockOn() => (GetAsyncKeyState(VK_CAPITAL) & 1) != 0;

    /// <summary>
    /// Some Windows builds update the Caps Lock toggle before a low-level hook
    /// can veto the key. Put it back only when the shortcut actually changed it.
    /// </summary>
    private void ScheduleCapsLockRestore(bool wasOn) => _ = Task.Run(async () =>
    {
        try
        {
            await Task.Delay(180);
            if (CapsLockOn() == wasOn) return;

            _restoringCapsLock = true;
            keybd_event(VK_CAPITAL, 0, 0, UIntPtr.Zero);
            keybd_event(VK_CAPITAL, 0, 2, UIntPtr.Zero);
            await Task.Delay(80);
        }
        catch (Exception ex)
        {
            Shell.Log.Error("restore Caps Lock", ex);
        }
        finally
        {
            _restoringCapsLock = false;
        }
    });

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }
}
