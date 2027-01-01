using System.Runtime.InteropServices;
using System.Text;


namespace MathPanel;

// Owns one Windows Math Input Control. The native result and ink panes are kept
// together so that the system also handles lasso selection and candidate menus.
internal sealed class NativeMath : IDisposable
{
    const string User = "user32.dll";
    const int Style = -16;
    const int Child = 0x40000000;
    const int Offscreen = -24000;
    const int NoActivate = 0x10;
    const int KeepSize = 1;

    readonly nint owner;
    readonly Subclass anchor;
    dynamic mic = null!, root = null!, buttons = null!, result = null!;
    nint surface, frame, viewport;
    int oldStyle, left, top, inkY, previewHeight, diameter;
    int visibleWidth, visibleHeight, frameX, frameY;
    public event Action? SizeChanged;
    bool paperVisible = true;
    long lastDown;
    public int InkTop => inkY;
    public bool PaperVisible => paperVisible;
    public void ShowInk(bool show)
    {
        if (!Ready || paperVisible == show) return;
        if (!show && (Environment.TickCount64 - lastDown < 500 || GetAsyncKeyState(1) < 0)) return;
        // A nonzero alpha keeps the system control as the hit-test target.
        // This lets the first stroke go directly to MIC even on the empty page.
        SetLayeredWindowAttributes(viewport, 0, show ? (byte)255 : (byte)1, 2);
        paperVisible = show;
    }
    bool attached;
    public bool Ready { get; private set; }
    public NativeMath(nint window) { owner = window; anchor = AnchorSurface; }

    internal void Start(int width, int height, double scale, int slotX, int slotY)
    {
        var type = Type.GetTypeFromProgID("micaut.MathInputControl", true)!;
        mic = Activator.CreateInstance(type)!;

        mic.EnableExtendedButtons(true);
        mic.EnableAutoGrow(true);
        mic.SetCaptionText("Windows 数学识别");
        // MIC uses physical pixels. Measure the actual non-client area and
        // internal margins before final positioning, including translated UI.
        mic.SetPosition(Offscreen, 320, Offscreen + width + 60, 320 + height + 200);
        mic.SetPreviewHeight((int)(86 * scale)); mic.Show();
        EnumThreadWindows(GetCurrentThreadId(), (h, _) =>
        {
            var name = new StringBuilder(96);
            GetClassName(h, name, 96);
            if (name.ToString() == "MathInput_Window") surface = h;
            if (name.ToString() == "MathInputControl_Window") frame = h;
            return true;
        }, 0);
        if (frame == 0 || surface == 0) throw new InvalidOperationException("系统未提供数学书写窗口。");
        SetWindowLongW(frame, -20, GetWindowLongW(frame, -20) | 0x08000080);
        int cloak = 1;
        DwmSetWindowAttribute(frame, 13, ref cloak, 4);
        Guid iid = new("618736E0-3C3D-11CF-810C-00AA00389B71");
        Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(surface, -4, ref iid, out object acc));
        root = acc;
        // These children belong only to the MIC created by this instance.
        buttons = root.accChild[2];
        result = root.accChild[3];
        if (root.accChildCount != 4 || buttons.accChildCount != 6 ||
            root.accChild[1].accChildCount != 2 || result.accRole[0] != 16)
            throw new InvalidOperationException("当前系统数学控件的结构不兼容。");
        var first = Bounds((object)result);
        var ink = Bounds((object)root.accChild[4]);
        GetWindowRect(frame, out var outer);
        const int trim = 4;
        int dw = outer.Right - outer.Left - first.W + 2 * trim;
        int dh = outer.Bottom - outer.Top - (ink.Y + ink.H - first.Y) + 2 * trim;
        // Establish the panel size before attaching the ink window.
        frameX = first.X - outer.Left + trim;
        frameY = first.Y - outer.Top + trim;
        var origin = new Point { X = slotX - frameX, Y = slotY - frameY };
        ClientToScreen(owner, ref origin);
        mic.SetPosition(origin.X, origin.Y, origin.X + width + dw, origin.Y + height + dh);


        var area = Bounds((object)root);
        first = Bounds((object)result);
        ink = Bounds((object)root.accChild[4]);
        GetWindowRgnBox(surface, out var region);
        left = region.Left + first.X - area.X + trim;
        top = region.Top + first.Y - area.Y + trim;
        previewHeight = first.H - 2 * trim;
        inkY = ink.Y - first.Y;
        int bottom = inkY + ink.H - 2 * trim;
        int cw = Math.Min(width, first.W - 2 * trim);
        int ch = Math.Min(height, bottom);

        if (cw < 100 || ch < 100 || previewHeight < 10) throw new InvalidOperationException("无法确定手写区大小。");
        viewport = CreateWindowEx(0x80000, "STATIC", "", 0x56000000, 0, 0, cw, ch, owner, 0, 0, 0);
        if (viewport == 0) throw new InvalidOperationException("无法创建手写区。");
        // Native window clipping only. Windows draws every pixel of the
        // expression, paper, handwriting, selection and correction controls.
        diameter = (int)Math.Round(scale * 12);

        Resize(cw, ch);
        SetLayeredWindowAttributes(viewport, 0, 255, 2);
        oldStyle = GetWindowLongW(surface, Style);
        SetWindowLongW(surface, Style, (oldStyle & int.MaxValue) | Child);
        SetParent(surface, viewport);
        if (GetParent(surface) != viewport || !SetWindowSubclass(surface, anchor, 1, 0))
            throw new InvalidOperationException("系统控件不能嵌入此窗口。");
        attached = true;
        SetWindowPos(surface, 0, -left, -top, 0, 0, KeepSize | NoActivate);
        Ready = true;
    }
    private void Resize(int width, int height)
    {
        int cw = width, ch = height;
        if (viewport == 0 || cw < 100 || ch < 100 || (visibleWidth == cw && visibleHeight == ch)) return;
        visibleWidth = cw; visibleHeight = ch;
        var clip = CreateRoundRectRgn(0, 0, cw + 1, previewHeight + 1, diameter, diameter);
        var lower = CreateRoundRectRgn(0, inkY, cw + 1, ch + 1, diameter, diameter);
        CombineRgn(clip, clip, lower, 2);
        DeleteObject(lower);
        if (SetWindowRgn(viewport, clip, true) == 0) DeleteObject(clip);
        SetWindowPos(viewport, 0, 0, 0, cw, ch, NoActivate | 2);
    }
    [StructLayout(LayoutKind.Sequential)] struct Point { public int X, Y; }
    [DllImport(User)] static extern bool ClientToScreen(nint h, ref Point p);
    // The MIC alone determines when, where and how far to expand. The region
    // origin moves for left/top expansion, preserving screen-space ink positions.
    public (int X, int Y, int Width, int Height) FollowMic()
    {
        if (!Ready) return default;
        var preview = Bounds((object)result);
        var paper = Bounds((object)root.accChild[4]);
        int width = paper.W - 8;
        int height = paper.Y + paper.H - preview.Y - 8;
        if (width == visibleWidth && height == visibleHeight) return default;

        if (width < 100 || height < 100) return default;
        int previousLeft = left, previousTop = top;
        int dw = width - visibleWidth, dh = height - visibleHeight;
        var area = Bounds((object)root);
        GetWindowRgnBox(surface, out var region);
        left = region.Left + preview.X - area.X + 4;
        top = region.Top + preview.Y - area.Y + 4;
        previewHeight = preview.H - 8;
        inkY = paper.Y - preview.Y;
        Resize(width, height);
        SetWindowPos(surface, 0, -left, -top, 0, 0, KeepSize | NoActivate);

        return (left - previousLeft, top - previousTop, dw, dh);
    }
    // Keep MIC in the same monitor work area as the visible host.
    public void SyncPosition()
    {
        if (!Ready || IsIconic(owner)) return;
        GetWindowRect(viewport, out var page);
        GetWindowRect(frame, out var outer);
        if (page.Left - frameX != outer.Left || page.Top - frameY != outer.Top)
            SetWindowPos(frame, 0, page.Left - frameX, page.Top - frameY, 0, 0, KeepSize | NoActivate | 4);
    }
    static (int X, int Y, int W, int H) Bounds(dynamic item)
    {
        int x = 0, y = 0, w = 0, h = 0;
        item.accLocation(out x, out y, out w, out h, 0);
        return (x, y, w, h);
    }
    // MIC normally aligns itself to its floating frame. Keep its child window
    // aligned to the WinUI layout slot when the recognizer refreshes.
    nint AnchorSurface(nint hwnd, uint msg, nint w, nint l, nuint id, nuint data)
    {
        if (attached && msg is 0x21 or 0x24B) return 3; // MA_NOACTIVATE / PA_NOACTIVATE
        if (attached && msg is 0x201 or 0x246)
        {
            lastDown = Environment.TickCount64;
            ShowInk(true);
        }
        var ret = DefSubclassProc(hwnd, msg, w, l);
        if (attached && msg == 0x46 && l != 0)
        {
            Marshal.WriteInt32(l, IntPtr.Size * 2, -left);
            Marshal.WriteInt32(l, IntPtr.Size * 2 + 4, -top);
        }
        if (attached && msg == 5) SizeChanged?.Invoke();
        return ret;
    }
    [DllImport(User)] static extern nint GetFocus();
    [DllImport(User)] static extern bool IsIconic(nint h);
    public bool NeedsKeyboardFocus => Ready && GetForegroundWindow() == owner && GetAsyncKeyState(1) >= 0 &&
        (GetFocus() == owner || GetFocus() == surface || GetFocus() == viewport || GetFocus() == 0);
    [DllImport(User)] static extern nint GetForegroundWindow();
    [DllImport(User)] static extern short GetAsyncKeyState(int key);
    public void Move(int x, int y)
    {
        if (Ready) SetWindowPos(viewport, 0, x, y, 0, 0, KeepSize | NoActivate);
    }
    public void Visible(bool show) { if (Ready) ShowWindow(viewport, show ? 8 : 0); }
    public enum Tool { Pen = 1, Erase, Correct, Clear, Undo, Redo }
    public bool Enabled(Tool t) => Ready && ((int)buttons.accChild[(int)t].accState[0] & 1) == 0;
    public void Use(Tool t)
    {
        if (Enabled(t)) buttons.accChild[(int)t].accDoDefaultAction(0);
    }
    public string Read()
    {
        if (!Ready) return "";
        try
        {
            string s = result.accValue[0] as string ?? "";
            return s.Length > 0 && s.Contains("<math", StringComparison.Ordinal) ? s.Trim() : "";
        }
        catch (COMException) { return ""; }
    }
    internal void LoadTestInk(object ink) => mic.LoadInk((dynamic)ink);
    public void Dispose()
    {
        Ready = false;
        if (attached) RemoveWindowSubclass(surface, anchor, 1);
        attached = false;
        if (surface != 0 && viewport != 0 && GetParent(surface) == viewport)
        {
            ShowWindow(surface, 0);
            SetParent(surface, 0);
            SetWindowLongW(surface, Style, oldStyle);
        }
        if (mic != null)
        {
            try { mic.Hide(); } catch (COMException) { }
            Marshal.FinalReleaseComObject((object)mic);
            mic = null!;
        }
        if (viewport != 0) DestroyWindow(viewport);
        viewport = surface = frame = 0;
    }

    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    delegate bool EnumProc(nint h, nint p);
    internal delegate nint Subclass(nint h, uint m, nint w, nint l, nuint id, nuint data);
    [DllImport("comctl32")] internal static extern bool SetWindowSubclass(nint h, Subclass cb, nuint id, nuint data);
    [DllImport("comctl32")] internal static extern bool RemoveWindowSubclass(nint h, Subclass cb, nuint id);
    [DllImport("comctl32")] internal static extern nint DefSubclassProc(nint h, uint m, nint w, nint l);
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int value, int size);
    [DllImport("oleacc")] static extern int AccessibleObjectFromWindow(nint h, int id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object obj);
    [DllImport(User, CharSet = CharSet.Unicode)] static extern nint CreateWindowEx(int ex, string c, string t, int style, int x, int y, int w, int h, nint par, nint id, nint inst, nint param);
    [DllImport(User)] static extern bool SetLayeredWindowAttributes(nint hwnd, uint color, byte opacity, uint flags);
    [DllImport(User)] static extern bool DestroyWindow(nint h);
    [DllImport(User)] static extern nint SetParent(nint h, nint p);
    [DllImport(User)] static extern nint GetParent(nint h);
    [DllImport(User)] static extern int SetWindowLongW(nint h, int i, int v);
    [DllImport(User)] static extern int GetWindowLongW(nint h, int i);
    [DllImport(User)] static extern bool ShowWindow(nint h, int s);
    [DllImport(User)] static extern bool SetWindowPos(nint h, nint a, int x, int y, int w, int he, int flags);
    [DllImport(User)] static extern bool GetWindowRect(nint h, out Rect a);
    [DllImport(User)] static extern int GetWindowRgnBox(nint h, out Rect a);
    [DllImport(User)] static extern bool EnumThreadWindows(uint id, EnumProc cb, nint l);
    [DllImport("kernel32")] static extern uint GetCurrentThreadId();
    [DllImport(User, CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder b, int n);
    [DllImport("gdi32")] static extern nint CreateRoundRectRgn(int l, int t, int r, int b, int x, int y);
    [DllImport("gdi32")] static extern int CombineRgn(nint dest, nint a, nint b, int op);
    [DllImport("gdi32")] static extern bool DeleteObject(nint obj);
    [DllImport(User)] static extern int SetWindowRgn(nint h, nint r, bool redraw);
}













