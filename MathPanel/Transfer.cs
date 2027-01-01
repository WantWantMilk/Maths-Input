using System.Runtime.InteropServices;
using System.Text;

namespace MathPanel;

internal static class Transfer
{
    public static async Task<uint> CopyAsync(nint owner, string math, string? text = null, string? rich = null)
    {

        uint rtf = rich == null ? 0 : RegisterClipboardFormat("Rich Text Format");
        List<uint> formats = [RegisterClipboardFormat("MathML"), RegisterClipboardFormat("MathML Presentation")];
        if (rtf != 0) formats.Add(rtf);
        formats.Add(13);
        for (int i = 0; !OpenClipboard(owner); i++)
        {
            if (i == 8) throw new InvalidOperationException("剪贴板忙，请重试。");
            await Task.Delay(25);
        }
        try
        {
            if (!EmptyClipboard()) throw new InvalidOperationException("无法打开剪贴板。");
            foreach (var format in formats)
            {
                var bytes = format == rtf && rtf != 0 ? Encoding.ASCII.GetBytes(rich + "\0") :
                    Encoding.Unicode.GetBytes((format == 13 ? text ?? math : math) + "\0");
                var handle = GlobalAlloc(2, (nuint)bytes.Length);
                if (handle == 0) throw new OutOfMemoryException();
                try
                {
                    var ptr = GlobalLock(handle);
                    if (ptr == 0) throw new OutOfMemoryException();
                    try { Marshal.Copy(bytes, 0, ptr, bytes.Length); }
                    finally { GlobalUnlock(handle); }
                    if (format == 0 || SetClipboardData(format, handle) == 0)
                        throw new InvalidOperationException("复制失败，请重试。");
                    handle = 0;
                }
                finally { if (handle != 0) GlobalFree(handle); }
            }
        }
        finally { CloseClipboard(); }
        uint sequence = GetClipboardSequenceNumber(); return GetClipboardOwner() == owner ? sequence : 0;
    }
    public static uint TargetId(nint hwnd)
    {
        if (hwnd == 0 || !IsWindowVisible(hwnd) || IsIconic(hwnd)) return 0;
        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == Environment.ProcessId) return 0;
        var b = new StringBuilder(128);
        GetClassName(hwnd, b, 128);
        return b.ToString() is "Shell_TrayWnd" or "Progman" or "WorkerW" or "Shell_SecondaryTrayWnd" ? 0 : pid;
    }
    public static string TargetName(nint hwnd)
    {
        var title = new StringBuilder(90);
        GetWindowText(hwnd, title, 90);
        return title.ToString();
    }
    [StructLayout(LayoutKind.Sequential)]
    struct GuiInfo
    {
        public int Size, Flags;
        public nint Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public int Left, Top, Right, Bottom;
    }
    [DllImport("user32")] static extern bool GetGUIThreadInfo(uint tid, ref GuiInfo info);
    public readonly record struct Destination(nint Window, nint Focus, uint Pid);
    public enum Editor { General, Word, OfficeRich }
    public static Editor FormatFor(Destination d)
    {
        if (d == default) return Editor.General;
        var name = new StringBuilder(128);
        GetClassName(d.Focus, name, name.Capacity);
        if (name.ToString() == "_WwG") return Editor.Word;
        if (name.ToString().StartsWith("Edit", StringComparison.OrdinalIgnoreCase)) return Editor.General;
        GetClassName(d.Window, name, name.Capacity);
        if (name.ToString() == "PPTFrameClass") return Editor.OfficeRich;
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById((int)d.Pid);
            if (process.ProcessName.ToUpperInvariant() is "ONENOTE" or "POWERPNT") return Editor.OfficeRich;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
        return Editor.General;
    }
    public static Destination Current()
    {
        nint window = GetForegroundWindow();
        uint pid = TargetId(window);
        var info = new GuiInfo { Size = Marshal.SizeOf<GuiInfo>() };
        if (pid == 0 || !GetGUIThreadInfo(0, ref info) || info.Active != window || info.Focus == 0 ||
            info.MenuOwner != 0 || info.MoveSize != 0 || GetForegroundWindow() != window) return default;
        return new(window, info.Focus, pid);
    }
    public static async Task<bool> PasteAsync(Destination destination, uint sequence)
    {
        if (destination == default || sequence == 0) return false;
        for (int i = 0; i < 24; i++)
        {
            if (GetClipboardSequenceNumber() != sequence || Current() != destination) return false;
            if (new[] { 16, 17, 18, 91, 92, 13 }.Any(k => GetAsyncKeyState(k) < 0))
            {
                await Task.Delay(20); continue;
            }
            Input[] keys = [new(17, false), new(86, false), new(86, true), new(17, true)];
            return Current() == destination && GetClipboardSequenceNumber() == sequence && SendInput(4, keys, Marshal.SizeOf<Input>()) == 4;
        }
        return false;
    }
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input
    {
        [FieldOffset(0)] public uint Kind;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(12)] public uint Flags;
        internal Input(ushort key, bool up) { Kind = 1; Key = key; Flags = up ? 2u : 0u; }
    }
    [DllImport("user32")] static extern uint SendInput(uint n, Input[] data, int size);
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] static extern bool IsIconic(nint h);
    [DllImport("user32")] static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder b, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint h, StringBuilder b, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string s);
    [DllImport("user32")] static extern bool OpenClipboard(nint owner);
    [DllImport("user32")] static extern bool EmptyClipboard();
    [DllImport("user32")] static extern bool CloseClipboard();
    [DllImport("user32")] static extern uint GetClipboardSequenceNumber(); [DllImport("user32")] static extern nint GetClipboardOwner();
    [DllImport("user32")] static extern nint SetClipboardData(uint f, nint ptr);
    [DllImport("kernel32")] static extern nint GlobalAlloc(uint f, nuint count);
    [DllImport("kernel32")] static extern nint GlobalLock(nint h);
    [DllImport("kernel32")] static extern bool GlobalUnlock(nint h);
    [DllImport("kernel32")] static extern nint GlobalFree(nint h);
}



