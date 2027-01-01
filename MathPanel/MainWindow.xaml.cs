using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Windowing;
using Windows.Graphics;
using Windows.System;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using Tool = MathPanel.NativeMath.Tool;

namespace MathPanel;

public sealed partial class MainWindow : Window
{
    readonly nint hwnd;
    readonly NativeMath math;
    readonly NativeMath.Subclass watch;
    readonly DispatcherTimer refresh = new() { Interval = TimeSpan.FromMilliseconds(230) };
    readonly List<string> history = new();
    PanelFocus? focus;
    Transfer.Destination destination;
    string previous = "";
    Tool current = Tool.Pen;
    bool busy, closed;
    long until;
    [DllImport("user32")] static extern uint GetDpiForWindow(nint hwnd);

    public MainWindow()
    {
        InitializeComponent();
        hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        math = new(hwnd);
        watch = Track;
        NativeMath.SetWindowSubclass(hwnd, watch, 9, 0);
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(Caption);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "MathsInput.ico"));
        ToolTipService.SetToolTip(Insert, "先在目标应用中放好光标");
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.IsAlwaysOnTop = true;
            Pin.IsChecked = true;
            p.IsResizable = false;
            p.IsMaximizable = false;
        }
        var screen = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var scale = GetDpiForWindow(hwnd) / 96.0;
        int w = Math.Min((int)(760 * scale), screen.Width - 24);
        int h = Math.Min((int)(564 * scale), screen.Height - 36);
        AppWindow.ResizeClient(new SizeInt32(w, h));
        AppWindow.Move(new PointInt32(screen.X + (screen.Width - AppWindow.Size.Width) / 2,
                                      screen.Y + (screen.Height - AppWindow.Size.Height) / 2));
        Root.Loaded += Start;
        Closed += (_, _) =>
        {
            closed = true;
            refresh.Stop();
            NativeMath.RemoveWindowSubclass(hwnd, watch, 9);
            focus?.Dispose();
            math.Dispose();
        };
        refresh.Tick += (_, _) => Refresh();
        Key(VirtualKey.Escape, () => Back(null!, null!));
        Key(VirtualKey.W, () => SelectTool(Tool.Pen));
        Key(VirtualKey.E, () => SelectTool(Tool.Erase));
        Key(VirtualKey.S, () => SelectTool(Tool.Correct));
        Key(VirtualKey.Z, () => Command(Tool.Undo), true);
        Key(VirtualKey.Y, () => Command(Tool.Redo), true);
        Key(VirtualKey.Delete, () => Command(Tool.Clear), true);
        Key(VirtualKey.C, () => Export(Copy, null!), true);
        Key(VirtualKey.Enter, () => Export(Insert, null!), true);
    }
    readonly Dictionary<Microsoft.UI.Xaml.Input.KeyboardAccelerator, Action> shortcuts = new();
    [DllImport("user32")] static extern short GetKeyState(int key);
    void Key(VirtualKey key, Action action, bool control = false)
    {
        var accelerator = new Microsoft.UI.Xaml.Input.KeyboardAccelerator
        {
            Key = key,
            Modifiers = control ? VirtualKeyModifiers.Control : VirtualKeyModifiers.None
        };
        shortcuts[accelerator] = action;
        accelerator.Invoked += (_, e) => { if (math.Ready) { action(); e.Handled = true; } };
        Root.KeyboardAccelerators.Add(accelerator);
    }
    nint Track(nint h, uint m, nint w, nint l, nuint id, nuint data)
    {
        if (m == 0x100 && math.Ready && !closed)
        {
            var key = (VirtualKey)(int)w;
            bool ctrl = (GetKeyState(17) & 0x8000) != 0;
            var action = Root.KeyboardAccelerators.FirstOrDefault(k => k.Key == key && k.Modifiers == (ctrl ? VirtualKeyModifiers.Control : VirtualKeyModifiers.None));
            if (action != null && (GetKeyState(18) & 0x8000) == 0 && (GetKeyState(16) & 0x8000) == 0)
            {
                DispatcherQueue.TryEnqueue(() => { if (!closed) shortcuts[action](); });
                return 0;
            }
        }
        if (m is 0x21 or 0x24B)
        {
            if (m == 0x21 && (l.ToInt64() & 0xffff) == 2) focus?.ActivateTitle();
            return 3;
        }
        if (m == 0xA1 && w == 2) focus?.ActivateTitle();
        return NativeMath.DefSubclassProc(h, m, w, l);
    }
    void Start(object sender, RoutedEventArgs args)
    {
        Root.Loaded -= Start;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (closed) return;
            try
            {
                double dpi = Root.XamlRoot.RasterizationScale;
                var point = Slot.TransformToVisual(Root).TransformPoint(new Windows.Foundation.Point());
                focus = new PanelFocus(hwnd);
                math.Start((int)Math.Round(Slot.ActualWidth * dpi), (int)Math.Round(Slot.ActualHeight * dpi), dpi, (int)Math.Round(point.X * dpi), (int)Math.Round(point.Y * dpi));
                math.SizeChanged += () => DispatcherQueue.TryEnqueue(Refresh);
                AppWindow.Changed += (_, ev) => { if (ev.DidPositionChange && !closed && math.Ready) math.SyncPosition(); };
                PreviewHint.Height = math.InkTop / dpi;
                Position();
                Slot.SizeChanged += (_, _) => Position();

                Refresh();
                refresh.Start();
                if (Environment.GetCommandLineArgs().Contains("--test")) TestRecognition();
            }
            catch (Exception e)
            {
                focus?.Dispose();
                math.Dispose();
                Write.IsEnabled = Eraser.IsEnabled = Correct.IsEnabled = Undo.IsEnabled = Redo.IsEnabled = Clear.IsEnabled = false;
                Status.Text = "";
                Paper.Visibility = Visibility.Collapsed;
                ErrorPanel.Visibility = Visibility.Visible;
                ErrorText.Text = $"请确认 Windows 可选功能中已安装“数学识别器”。\n{e.Message} (0x{e.HResult:X8})";
                if (Environment.GetCommandLineArgs().Contains("--test")) { Log(e.ToString()); Environment.ExitCode = 1; Close(); }
            }
        });
    }
    void Position()
    {
        var point = Slot.TransformToVisual(Root).TransformPoint(new Windows.Foundation.Point());
        double dpi = Root.XamlRoot.RasterizationScale;

        math.Move((int)Math.Round(point.X * dpi), (int)Math.Round(point.Y * dpi));
    }
    void FollowControl()
    {
        var change = math.FollowMic();
        if (change == default || closed) return;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var pos = AppWindow.Position;
        var size = AppWindow.Size;
        int width = Math.Min(area.Width, size.Width + change.Width);
        int height = Math.Min(area.Height, size.Height + change.Height);
        int x = Math.Clamp(pos.X + change.X, area.X, area.X + area.Width - width);
        int y = Math.Clamp(pos.Y + change.Y, area.Y, area.Y + area.Height - height);
        AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
        PreviewHint.Height = math.InkTop / Root.XamlRoot.RasterizationScale;
    }
    void Flash(string s) { Status.Text = s; until = Environment.TickCount64 + 2800; }
    void Refresh()
    {
        if (!math.Ready || closed) return;
        try
        {
            FollowControl();
            var editor = Transfer.Current();
            if (editor != destination)
            {
                destination = editor;
                ToolTipService.SetToolTip(Insert, editor == default ? "请先在目标应用中放好光标" : "插入到 " + Transfer.TargetName(editor.Window));
            }
            if (math.NeedsKeyboardFocus && Recent.Visibility != Visibility.Visible)
            {
                var tool = current == Tool.Pen ? Write : current == Tool.Erase ? Eraser : Correct;
                tool.Focus(FocusState.Programmatic);
            }
            var xml = math.Read();
            if (xml != previous) { previous = xml; until = 0; }
            Undo.IsEnabled = math.Enabled(Tool.Undo);
            math.ShowInk(xml.Length != 0 || Undo.IsEnabled);
            EmptyState.Visibility = math.PaperVisible ? Visibility.Collapsed : Visibility.Visible;
            Redo.IsEnabled = math.Enabled(Tool.Redo);
            Clear.IsEnabled = math.Enabled(Tool.Clear) && (Undo.IsEnabled || xml.Length > 0);
            Copy.IsEnabled = Insert.IsEnabled = Recent.Visibility != Visibility.Visible && xml.Length > 0 && !busy;
            if (Environment.TickCount64 >= until)
                Status.Text = Recent.Visibility == Visibility.Visible ? "" : current switch
                {
                    Tool.Correct => "圈选需要更正的笔迹",
                    Tool.Erase => "划过要擦除的笔迹",
                    _ => xml.Length != 0 ? "" : Undo.IsEnabled ? "请继续书写或更正笔迹" : ""
                };
        }
        catch (COMException) { Copy.IsEnabled = Insert.IsEnabled = false; }
    }
    void TogglePin(object sender, RoutedEventArgs args) { if (AppWindow.Presenter is OverlappedPresenter p) p.IsAlwaysOnTop = Pin.IsChecked == true; }
    void Pick(object sender, RoutedEventArgs args) => SelectTool(ReferenceEquals(sender, Write) ? Tool.Pen : ReferenceEquals(sender, Eraser) ? Tool.Erase : Tool.Correct);
    void SelectTool(Tool mode)
    {
        if (!math.Ready) return;
        if (Recent.Visibility == Visibility.Visible) Back(null!, null!);
        try
        {
            math.Use(mode);
            current = mode;
            Write.IsChecked = mode == Tool.Pen;
            Eraser.IsChecked = mode == Tool.Erase;
            Correct.IsChecked = mode == Tool.Correct;
            until = 0;
            Refresh();
        }
        catch (COMException) { Flash("暂时无法切换工具。"); }
    }
    void Edit(object sender, RoutedEventArgs args) => Command(ReferenceEquals(sender, Undo) ? Tool.Undo : ReferenceEquals(sender, Redo) ? Tool.Redo : Tool.Clear);
    void Command(Tool tool)
    {
        if (Recent.Visibility == Visibility.Visible) Back(null!, null!);
        try
        {
            math.Use(tool);
            if (tool == Tool.Clear) SelectTool(Tool.Pen);
            Refresh();
        }
        catch (COMException) { Flash("暂时无法编辑笔迹。"); }
    }
    async void Export(object sender, RoutedEventArgs args) { if (Recent.Visibility != Visibility.Visible) await Send(math.Read(), ReferenceEquals(sender, Insert)); }
    async Task Send(string xml, bool insert)
    {
        if (busy || xml.Length == 0) return;
        busy = true;
        var to = Transfer.Current();
        try
        {
            Refresh();
            var format = Transfer.FormatFor(to);
            var formula = XElement.Parse(xml);
            string? plain = insert && format != Transfer.Editor.Word ? Label(formula) : null;
            string? rich = insert && format == Transfer.Editor.OfficeRich ? OfficeMath.Rtf(formula) : null;
            uint sequence = await Transfer.CopyAsync(hwnd, xml, plain, rich);
            history.Remove(xml);
            history.Insert(0, xml);
            if (history.Count > 20) history.RemoveAt(20);
            if (!insert) Flash("已复制 MathML");
            else if (await Transfer.PasteAsync(to, sequence)) Flash("已发送粘贴");
            else Flash("已复制，请在目标窗口按 Ctrl+V");
        }
        catch (Exception e) { Flash(e.Message); }
        finally { busy = false; Refresh(); }
    }
    sealed record Entry(string Xml, string Label) { public override string ToString() => Label; }
    static string Label(XElement e)
    {
        var parts = e.Elements().Select(Label).ToArray();
        if (parts.Length == 0) return e.Name.LocalName == "mspace" ? " " : e.Value;
        return (e.Name.LocalName, parts.Length) switch
        {
            ("mfrac", 2) => $"({parts[0]})/({parts[1]})",
            ("msup", 2) => $"{parts[0]}^({parts[1]})",
            ("msub", 2) => $"{parts[0]}_({parts[1]})",
            ("msubsup", 3) => $"{parts[0]}_({parts[1]})^({parts[2]})",
            ("msqrt", _) => "√(" + string.Concat(parts) + ")",
            ("mroot", 2) => $"√[{parts[1]}]({parts[0]})",
            ("mtr", _) => "[" + string.Join(", ", parts) + "]",
            ("mtable", _) => "[" + string.Join(", ", parts) + "]",
            ("munder", 2) => $"{parts[0]}_({parts[1]})",
            ("mover", 2) => $"{parts[0]}^({parts[1]})",
            ("munderover", 3) => $"{parts[0]}_({parts[1]})^({parts[2]})",
            ("mfenced", _) => ((string?)e.Attribute("open") ?? "(") + string.Join((string?)e.Attribute("separators") ?? ",", parts) + ((string?)e.Attribute("close") ?? ")"),
            _ => string.Concat(parts)
        };
    }
    void Back(object sender, RoutedEventArgs args)
    {
        Recent.Visibility = Visibility.Collapsed;
        Paper.Visibility = math.Ready ? Visibility.Visible : Visibility.Collapsed;
        math.Visible(true);
        Refresh();
    }
    void OpenHistory(object sender, RoutedEventArgs args)
    {
        if (Recent.Visibility == Visibility.Visible) { Back(sender, args); return; }
        if (!math.Ready) return;
        math.Visible(false);
        Paper.Visibility = Visibility.Collapsed;
        Recent.Visibility = Visibility.Visible;
        Hint.Text = history.Count > 0 ? "选择一项即可复制" : "本次还没有复制或插入过公式";
        Records.Items.Clear();
        foreach (var xml in history)
        {
            try { Records.Items.Add(new Entry(xml, Label(XElement.Parse(xml)))); }
            catch (System.Xml.XmlException) { Records.Items.Add(new Entry(xml, xml)); }
        }
        Records.Visibility = Forget.Visibility = history.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    void ForgetAll(object sender, RoutedEventArgs args) { history.Clear(); Records.Items.Clear(); Back(null!, null!); }
    async void Recall(object sender, ItemClickEventArgs args)
    {
        Back(null!, null!);
        if (args.ClickedItem is Entry e) await Send(e.Xml, false);
    }
    static void Log(string s) => Console.Error.WriteLine(s + Environment.NewLine);
    async void TestRecognition()
    {
        try
        {
            dynamic ink = Activator.CreateInstance(Type.GetTypeFromProgID("msinkaut.InkObject")!)!;
            ink.CreateStroke(new int[] { 1200, 1200, 1400, 1400, 1600, 1600, 1800, 1800, 2000, 2000 }, null);
            ink.CreateStroke(new int[] { 1200, 2000, 1400, 1800, 1600, 1600, 1800, 1400, 2000, 1200 }, null);
            math.LoadTestInk((object)ink);
            await Task.Delay(1100);
            Log("result " + math.Read());
            if (!math.Read().Contains("<mi>x</mi>")) throw new InvalidOperationException("Symbol recognition failed.");
            Command(Tool.Undo);
            await Task.Delay(440);
            Log($"undo empty {math.Read() == ""}, redo enabled {Redo.IsEnabled}");
            if (math.Read() != "" || !Redo.IsEnabled) throw new InvalidOperationException("Undo failed.");
            Command(Tool.Redo);
            await Task.Delay(600);
            if (!math.Read().Contains("<mi>x</mi>")) throw new InvalidOperationException("Redo failed.");
            Log("redo " + math.Read());
            dynamic fraction = Activator.CreateInstance(Type.GetTypeFromProgID("msinkaut.InkObject")!)!;
            fraction.CreateStroke(new int[] { 1600, 500, 1600, 700, 1600, 900, 1600, 1100, 1600, 1300 }, null);
            fraction.CreateStroke(new int[] { 850, 1600, 1100, 1600, 1400, 1600, 1800, 1600, 2100, 1600, 2300, 1600 }, null);
            fraction.CreateStroke(new int[] { 1200, 2000, 1400, 2200, 1600, 2400, 1800, 2600, 2000, 2800 }, null);
            fraction.CreateStroke(new int[] { 1200, 2800, 1400, 2600, 1600, 2400, 1800, 2200, 2000, 2000 }, null);
            math.LoadTestInk((object)fraction);
            await Task.Delay(1000);
            Log("fraction " + math.Read());
            if (!math.Read().Contains("<mfrac>")) throw new InvalidOperationException("Fraction recognition failed.");
            Log("PASS");
            Close();
        }
        catch (Exception e) { Log(e.ToString()); Environment.ExitCode = 1; if (!closed) Close(); }
    }
}














