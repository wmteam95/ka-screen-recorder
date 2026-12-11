using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Drawing = System.Drawing;

namespace KAScreenRecorder.Ui;

/// <summary>Yozuvga tushmaydigan yordamchi oynalar uchun umumiy asos.</summary>
public abstract class HelperWindow : Window
{
    protected HelperWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
    }

    protected IntPtr Hwnd => new WindowInteropHelper(this).Handle;

    /// <summary>Oynani haqiqiy piksellardagi to'rtburchakka joylaydi (DPI dan qat'i nazar).</summary>
    protected void PlacePhysical(Drawing.Rectangle r)
    {
        Native.SetWindowPos(Hwnd, new IntPtr(-1), r.X, r.Y, r.Width, r.Height, 0x0010 /*NOACTIVATE*/);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Native.ExcludeFromCapture(Hwnd);
    }
}

/// <summary>3-2-1 sanoq. Videoga tushmaydi.</summary>
public sealed class CountdownWindow : HelperWindow
{
    private readonly TextBlock _num;
    private readonly Drawing.Rectangle _monitor;

    public CountdownWindow(Drawing.Rectangle monitor)
    {
        _monitor = monitor;
        _num = new TextBlock
        {
            Text = "3", FontSize = 96, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("Segoe UI"),
        };
        var circle = new Grid { Width = 200, Height = 200 };
        circle.Children.Add(new Ellipse
        {
            Fill = new SolidColorBrush(Color.FromArgb(220, 20, 22, 27)),
            Stroke = new SolidColorBrush(Color.FromRgb(229, 72, 77)), StrokeThickness = 8,
        });
        circle.Children.Add(_num);
        var hint = new TextBlock
        {
            Text = "Bekor qilish: Esc", Foreground = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
            FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0),
        };
        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(circle);
        stack.Children.Add(hint);
        Content = stack;
        ShowActivated = true;
        Cancelled = false;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { Cancelled = true; Close(); } };
    }

    public bool Cancelled { get; private set; }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var w = 320; var h = 320;
        PlacePhysical(new Drawing.Rectangle(_monitor.X + (_monitor.Width - w) / 2, _monitor.Y + (_monitor.Height - h) / 2, w, h));
    }

    /// <summary>Sanoqni ko'rsatadi. Bekor qilinsa false.</summary>
    public async Task<bool> RunAsync(int seconds = 3)
    {
        Show();
        Activate();
        for (var i = seconds; i >= 1 && !Cancelled; i--)
        {
            _num.Text = i.ToString();
            await Task.Delay(1000);
        }
        var ok = !Cancelled;
        if (IsVisible) Close();
        await Task.Delay(120); // oyna ekrandan to'liq ketsin
        return ok;
    }
}

/// <summary>Qisqa xabar (masalan "Marker #3"). Videoga tushmaydi.</summary>
public sealed class ToastWindow : HelperWindow
{
    private readonly Drawing.Rectangle _monitor;

    private ToastWindow(string text, Drawing.Rectangle monitor)
    {
        _monitor = monitor;
        var border = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(235, 17, 19, 24)),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 10, 16, 10),
            Child = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 15, FontFamily = new FontFamily("Segoe UI Semibold") },
        };
        Content = border;
        SizeToContent = SizeToContent.WidthAndHeight;
        IsHitTestVisible = false;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var ex = Native.GetWindowLong(Hwnd, Native.GWL_EXSTYLE);
        Native.SetWindowLong(Hwnd, Native.GWL_EXSTYLE, ex | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        var dpi = VisualTreeHelper.GetDpi(this);
        var w = (int)(ActualWidth * dpi.DpiScaleX);
        var h = (int)(ActualHeight * dpi.DpiScaleY);
        Native.SetWindowPos(Hwnd, new IntPtr(-1), _monitor.Right - w - 24, _monitor.Top + 24, 0, 0, 0x0001 | 0x0010);
    }

    public static void Show(string text, Drawing.Rectangle monitor, int ms = 1600)
    {
        var t = new ToastWindow(text, monitor);
        t.Show();
        _ = Task.Delay(ms).ContinueWith(_ => t.Dispatcher.Invoke(t.Close));
    }
}

/// <summary>Hudud tanlash: ekran xiralashadi, sichqoncha bilan to'rtburchak chiziladi.</summary>
public sealed class RegionPicker : HelperWindow
{
    private readonly Drawing.Rectangle _monitor;
    private readonly Canvas _canvas = new();
    private readonly Rectangle _box = new() { Stroke = new SolidColorBrush(Color.FromRgb(229, 72, 77)), StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 4, 3 }, Fill = new SolidColorBrush(Color.FromArgb(30, 229, 72, 77)), Visibility = Visibility.Collapsed };
    private readonly Border _label;
    private readonly TextBlock _labelText = new() { Foreground = Brushes.White, FontSize = 13 };
    private Native.POINT _start;
    private bool _dragging;
    private readonly TaskCompletionSource<Drawing.Rectangle?> _tcs = new();

    public RegionPicker(Drawing.Rectangle monitor)
    {
        _monitor = monitor;
        Background = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0));
        Cursor = Cursors.Cross;
        ShowActivated = true;
        _label = new Border { Background = new SolidColorBrush(Color.FromArgb(230, 17, 19, 24)), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 4, 8, 4), Child = _labelText, Visibility = Visibility.Collapsed };
        var hint = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(235, 17, 19, 24)), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 10, 16, 10),
            Child = new TextBlock { Text = "Yoziladigan hududni sichqoncha bilan belgilang  ·  Bekor qilish: Esc", Foreground = Brushes.White, FontSize = 15 },
        };
        Canvas.SetLeft(hint, 24); Canvas.SetTop(hint, 24);
        _canvas.Children.Add(_box);
        _canvas.Children.Add(_label);
        _canvas.Children.Add(hint);
        Content = _canvas;
        MouseLeftButtonDown += (_, _) => { Native.GetCursorPos(out _start); _dragging = true; CaptureMouse(); Update(); };
        MouseMove += (_, _) => { if (_dragging) Update(); };
        MouseLeftButtonUp += (_, _) =>
        {
            if (!_dragging) return;
            _dragging = false;
            ReleaseMouseCapture();
            var r = Current();
            if (r.Width >= 64 && r.Height >= 64) Finish(r);
            else _box.Visibility = Visibility.Collapsed;
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Finish(null); };
        Closed += (_, _) => _tcs.TrySetResult(null);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        PlacePhysical(_monitor);
    }

    private Drawing.Rectangle Current()
    {
        Native.GetCursorPos(out var p);
        int x1 = Math.Clamp(Math.Min(_start.X, p.X), _monitor.Left, _monitor.Right);
        int y1 = Math.Clamp(Math.Min(_start.Y, p.Y), _monitor.Top, _monitor.Bottom);
        int x2 = Math.Clamp(Math.Max(_start.X, p.X), _monitor.Left, _monitor.Right);
        int y2 = Math.Clamp(Math.Max(_start.Y, p.Y), _monitor.Top, _monitor.Bottom);
        return Drawing.Rectangle.FromLTRB(x1, y1, x2, y2);
    }

    private void Update()
    {
        var r = Current();
        var a = PointFromScreen(new Point(r.Left, r.Top));
        var b = PointFromScreen(new Point(r.Right, r.Bottom));
        _box.Visibility = Visibility.Visible;
        Canvas.SetLeft(_box, a.X); Canvas.SetTop(_box, a.Y);
        _box.Width = Math.Max(0, b.X - a.X); _box.Height = Math.Max(0, b.Y - a.Y);
        _labelText.Text = $"{r.Width} × {r.Height}";
        _label.Visibility = Visibility.Visible;
        Canvas.SetLeft(_label, a.X); Canvas.SetTop(_label, Math.Max(0, a.Y - 30));
    }

    private void Finish(Drawing.Rectangle? r)
    {
        _tcs.TrySetResult(r);
        Close();
    }

    public async Task<Drawing.Rectangle?> PickAsync()
    {
        Show();
        Activate();
        Focus();
        var r = await _tcs.Task;
        await Task.Delay(150);
        return r;
    }
}
