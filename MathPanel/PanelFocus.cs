using System.Runtime.InteropServices;

namespace MathPanel;

// A mouse or pen interaction with our input surface must not move the system
// caret. The legacy control also tries to activate its own hidden frame.
internal sealed class PanelFocus : IDisposable
{
    const int ExStyle = -20, NoActivate = 0x08000000, AppWindow = 0x40000;
    readonly nint owner;
    readonly HookProc callback;
    readonly nint handle;
    bool titleRequest;
    public PanelFocus(nint hwnd)
    {
        owner = hwnd;
        SetWindowLongW(hwnd, ExStyle, GetWindowLongW(hwnd, ExStyle) | NoActivate | AppWindow);
        callback = Filter;
        // Only this UI thread. No other application or input queue is hooked.
        handle = SetWindowsHookExW(5, callback, 0, GetCurrentThreadId());
        if (handle == 0) throw new System.ComponentModel.Win32Exception();
    }
    public void ActivateTitle()
    {
        titleRequest = true;
        try { SetForegroundWindow(owner); }
        finally { titleRequest = false; }
    }
    nint Filter(int code, nint w, nint l)
    {
        // HCBT_ACTIVATE, HCBT_SETFOCUS. Leave normal focus traversal intact
        // when the user explicitly activates the title bar.
        if (code is 5 or 9 && w != 0 && !titleRequest)
        {
            if (GetForegroundWindow() != owner && !IsIconic(owner))
                return 1;
            if (code == 5 && w != owner && !IsWindowVisible(w)) return 1;
        }
        return CallNextHookEx(0, code, w, l);
    }
    bool disposed;
    public void Dispose() { if (!disposed && handle != 0) UnhookWindowsHookEx(handle); disposed = true; }
    delegate nint HookProc(int code, nint w, nint l);
    [DllImport("user32", SetLastError = true)] static extern nint SetWindowsHookExW(int id, HookProc cb, nint mod, uint tid);
    [DllImport("user32")] static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32")] static extern nint CallNextHookEx(nint hook, int code, nint w, nint l);
    [DllImport("user32")] static extern int SetWindowLongW(nint h, int index, int value);
    [DllImport("user32")] static extern int GetWindowLongW(nint h, int index);
    [DllImport("user32")] static extern bool IsIconic(nint h);
    [DllImport("user32")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern bool SetForegroundWindow(nint h);
    [DllImport("kernel32")] static extern uint GetCurrentThreadId();
}

