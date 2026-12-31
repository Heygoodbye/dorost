using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Dorost;

/// <summary>The card that says what was fixed. It never takes focus, so the caret stays in the user's text.</summary>
public sealed class Popup : Window
{
    private const double W = 500, H = 470;
    private readonly Border _card = new();
    private readonly TranslateTransform _move = new(0, 40);
    private readonly ScaleTransform _scale = new(0.94, 0.94), _time = new(1, 1);
    private readonly System.Windows.Threading.DispatcherTimer _life = new();
    private DateTime _until; private TimeSpan _left; private bool _shown; private int _generation;
    private readonly List<Button> _actions = new();

    public event Action? UndoAll;
    public event Action<Fix>? UndoOne;

    private Brush B(string k) => (Brush)Application.Current.FindResource(k);

    public Popup()
    {
        Width = W; Height = H; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
        ShowInTaskbar = false; ShowActivated = false; Focusable = false; ResizeMode = ResizeMode.NoResize; Title = "درست‌نویس";
        FontFamily = (FontFamily)Application.Current.FindResource("Font"); FontSize = 14; FlowDirection = FlowDirection.RightToLeft; UseLayoutRounding = true;
        _card.Background = new SolidColorBrush(Color.FromArgb(0xFA, 0x15, 0x19, 0x20)); _card.BorderBrush = new SolidColorBrush(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF)); _card.BorderThickness = new Thickness(1);
        _card.CornerRadius = new CornerRadius(20); _card.HorizontalAlignment = HorizontalAlignment.Center; _card.VerticalAlignment = VerticalAlignment.Bottom; _card.Margin = new Thickness(26);
        _card.Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 5, Opacity = 0.5, Direction = 270 };
        _card.RenderTransformOrigin = new Point(0.5, 1); _card.RenderTransform = new TransformGroup { Children = { _scale, _move } }; _card.Opacity = 0;
        Content = _card;
        _life.Tick += (_, _) => Disappear();
        _card.MouseEnter += (_, _) => { if (!_life.IsEnabled) return; _life.Stop(); _left = _until - DateTime.UtcNow; _time.BeginAnimation(ScaleTransform.ScaleXProperty, null); _time.ScaleX = 1; };
        _card.MouseLeave += (_, _) => { if (_shown) Live(TimeSpan.FromSeconds(Math.Max(1.5, _left.TotalSeconds))); };
        SourceInitialized += (_, _) =>
        {
            var source = (HwndSource)PresentationSource.FromVisual(this)!;
            Native.SetWindowLong(source.Handle, -20, Native.GetWindowLong(source.Handle, -20) | 0x08000000 | 0x80);      // NOACTIVATE | TOOLWINDOW
            source.AddHook((IntPtr h, int msg, IntPtr wp, IntPtr lp, ref bool handled) => { if (msg != 0x21) return IntPtr.Zero; handled = true; return 3; });
        };
    }

    // ---------- texts ----------

    public static string Digits(long n) => string.Concat(n.ToString().Select(c => (char)(c - '0' + '۰')));
    /// <summary>A sentence that changed language counts by its words.</summary>
    public static int Count(Result r) => r.Fixes.Sum(f => f.Kind is Kind.Layout or Kind.Finglish ? f.New.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length : 1);
    public static FlowDirection Direction(string s) { foreach (char c in s) if (char.IsLetter(c)) return Persian.Letter(c) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; return FlowDirection.RightToLeft; }
    public static string Visible(string s) => s.Length == 0 ? "حذف شد" : string.IsNullOrWhiteSpace(s) ? "فاصله‌ی اضافه" : s.ReplaceLineEndings(" ").Trim();
    /// <summary>before ← after, isolated so mixed directions stay in order.</summary>
    public static string Pair(string a, string b) => $"\u2068{Visible(a)}\u2069 ← \u2068{Visible(b)}\u2069";
    private static string Label(Kind k) => k switch { Kind.Spelling => "املا", Kind.Grammar => "گرامر", Kind.Layout => "کیبورد اشتباه", Kind.Finglish => "فینگلیش", Kind.HalfSpace => "نیم‌فاصله", _ => "نقطه‌گذاری" };

    public void ShowFixes(Result r, int seconds)
    {
        _actions.Clear();
        var undo = new Button { Content = "برگردون", FontSize = 13, VerticalAlignment = VerticalAlignment.Center }; undo.Click += (_, _) => UndoAll?.Invoke(); _actions.Add(undo);
        var head = Head($"{Digits(Count(r))} مورد درست شد", string.Join("  ·  ", r.Fixes.GroupBy(f => f.Kind).OrderBy(g => g.Key).Select(g => $"{Label(g.Key)} {Digits(Count(r with { Fixes = g.ToList() }))}")), undo, true);
        var rows = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        foreach (var f in r.Fixes.Take(60)) rows.Children.Add(Row(f));
        Fill(new ScrollViewer { Content = rows, MaxHeight = 230, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }, head, 420, seconds);
    }

    public void ShowMessage(string title, string? note, bool good, double seconds = 2.4) { _actions.Clear(); Fill(null, Head(title, note, null, good), 0, seconds); }

    private UIElement Head(string title, string? note, UIElement? side, bool good)
    {
        var mark = new Path
        {
            Data = Geometry.Parse(good ? "M 5,12.5 L 10.5,18 L 20,7" : "M 12.5,6 L 12.5,14 M 12.5,18.4 L 12.5,18.6"), Stroke = Brushes.White, StrokeThickness = 2.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            Width = 25, Height = 25, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, StrokeDashArray = good ? new DoubleCollection { 9, 9 } : null, StrokeDashOffset = 0,
        };
        if (good) mark.BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(9, 0, TimeSpan.FromMilliseconds(420)) { BeginTime = TimeSpan.FromMilliseconds(140), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        var disc = new Border
        {
            Width = 42, Height = 42, CornerRadius = new CornerRadius(21), Child = mark, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center,
            Background = good ? new LinearGradientBrush(Color.FromRgb(0x2B, 0xC4, 0x8C), Color.FromRgb(0x06, 0x7A, 0x58), 60) : new SolidColorBrush(Color.FromRgb(0x56, 0x62, 0x75)),
        };
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        text.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.Bold, Foreground = B("Text") });
        if (!string.IsNullOrEmpty(note)) text.Children.Add(new TextBlock { Text = note, FontSize = 12, Foreground = B("Mute"), TextWrapping = TextWrapping.Wrap, MaxWidth = 300, Margin = new Thickness(0, 1, 0, 0) });
        var d = new DockPanel();
        DockPanel.SetDock(disc, Dock.Left); d.Children.Add(disc);
        if (side != null) { DockPanel.SetDock(side, Dock.Right); d.Children.Add(side); }
        d.Children.Add(text);
        return d;
    }

    private UIElement Row(Fix f)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        g.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) }); g.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) }); g.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        TextBlock T(string s, string brush) => new() { Text = Visible(s), Foreground = B(brush), FlowDirection = Direction(s), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, FontSize = 14, ToolTip = s.Length > 24 ? s : null };
        var old = T(f.Old, "Bad"); old.TextDecorations = TextDecorations.Strikethrough; old.Opacity = 0.9;
        var now = T(f.New, "Accent"); now.FontWeight = FontWeights.Bold;
        // the arrow is drawn, so right-to-left text cannot flip it
        var arrow = new Path { Data = Geometry.Parse("M 14,5 L 1,5 M 5,1 L 1,5 L 5,9"), Stroke = B("Mute"), StrokeThickness = 1.5, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        var back = new Button { Padding = new Thickness(7, 5, 7, 5), Background = Brushes.Transparent, ToolTip = f.Kind is Kind.Spelling or Kind.Finglish or Kind.Layout ? "این یکی رو برگردون و یادت بمونه" : "این یکی رو برگردون", Margin = new Thickness(8, 0, 0, 0),
            Content = new Path { Data = Geometry.Parse("M 1,4.5 L 8.5,4.5 A 3.6,3.6 0 0 1 8.5,11.7 L 4,11.7 M 4.2,1 L 1,4.5 L 4.2,8"), Stroke = B("Mute"), StrokeThickness = 1.5, FlowDirection = FlowDirection.LeftToRight } };
        System.Windows.Automation.AutomationProperties.SetName(back, "برگردوندن " + f.Old);
        back.Click += (_, _) => UndoOne?.Invoke(f); _actions.Add(back);
        Grid.SetColumn(arrow, 1); Grid.SetColumn(now, 2); Grid.SetColumn(back, 3);
        g.Children.Add(old); g.Children.Add(arrow); g.Children.Add(now); g.Children.Add(back);
        return new Border { Background = new SolidColorBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 5, 6, f.Why == null ? 5 : 8), Margin = new Thickness(0, 0, 0, 5), Child = Explained(g) };
        UIElement Explained(Grid x)
        {
            Reset(x); if (f.Why == null) return x;
            return new StackPanel { Children = { x, new TextBlock { Text = f.Why, Foreground = B("Mute"), FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 2, 6, 0) } } };
        }
        static Grid Reset(Grid x) { x.Margin = new Thickness(0); return x; }
    }

    private void Fill(UIElement? body, UIElement head, double width, double seconds)
    {
        var bar = new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = B("Accent"), Opacity = 0.75, RenderTransform = _time, Margin = new Thickness(0, 12, 0, 0) };
        var stack = new StackPanel { Children = { head } };
        if (body != null) { stack.Children.Add(body); stack.Children.Add(bar); }
        _card.Padding = body != null ? new Thickness(18, 16, 18, 14) : new Thickness(16, 12, 18, 12);
        _card.Width = width > 0 ? width : double.NaN; _card.MaxWidth = 440; _card.Child = stack;
        Appear(TimeSpan.FromSeconds(seconds));
    }

    /// <summary>The user went on typing: taking changes back would now hit the wrong text.</summary>
    public void Lock() { foreach (var b in _actions) b.IsEnabled = false; if (_shown && _life.IsEnabled && _until - DateTime.UtcNow > TimeSpan.FromSeconds(1.5)) Live(TimeSpan.FromSeconds(1.5)); }

    // ---------- showing ----------

    private void Live(TimeSpan t)
    {
        _life.Stop(); _life.Interval = t; _until = DateTime.UtcNow + t; _life.Start();
        _time.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0, t));
    }

    private void Appear(TimeSpan life)
    {
        _generation++;
        bool again = _shown; _shown = true;
        if (!IsVisible) Show();
        Place(); Live(life);
        if (_card.IsMouseOver) { _life.Stop(); _left = life; }
        bool calm = !SystemParameters.ClientAreaAnimation;
        var spring = new BackEase { Amplitude = 0.45, EasingMode = EasingMode.EaseOut };
        if (again) { _scale.BeginAnimation(ScaleTransform.ScaleXProperty, To(1, 1)); _scale.BeginAnimation(ScaleTransform.ScaleYProperty, To(1, 1)); _card.BeginAnimation(OpacityProperty, To(1, 60)); _move.BeginAnimation(TranslateTransform.YProperty, To(0, 60)); return; }
        _move.BeginAnimation(TranslateTransform.YProperty, To(0, calm ? 1 : 380, spring)); _scale.BeginAnimation(ScaleTransform.ScaleXProperty, To(1, calm ? 1 : 380, spring)); _scale.BeginAnimation(ScaleTransform.ScaleYProperty, To(1, calm ? 1 : 380, spring));
        _card.BeginAnimation(OpacityProperty, To(1, 160));
    }

    public void Disappear()
    {
        if (!_shown) return;
        _shown = false; _life.Stop(); int g = ++_generation;
        _move.BeginAnimation(TranslateTransform.YProperty, To(30, 200)); _scale.BeginAnimation(ScaleTransform.ScaleXProperty, To(0.95, 200)); _scale.BeginAnimation(ScaleTransform.ScaleYProperty, To(0.95, 200));
        var fade = To(0, 200); fade.Completed += (_, _) => { if (g != _generation) return; Hide(); _card.Child = null; Gone?.Invoke(); };
        _card.BeginAnimation(OpacityProperty, fade);
    }
    public event Action? Gone;

    private static DoubleAnimation To(double v, int ms, IEasingFunction? e = null) => new(v, TimeSpan.FromMilliseconds(ms)) { EasingFunction = e ?? new CubicEase { EasingMode = EasingMode.EaseOut } };

    /// <summary>Bottom centre of the screen the user is working on.</summary>
    private void Place()
    {
        var hwnd = new WindowInteropHelper(this).Handle; var a = Native.WorkArea(Native.GetForegroundWindow());
        Native.SetWindowPos(hwnd, IntPtr.Zero, (a.Left + a.Right) / 2, (a.Top + a.Bottom) / 2, 0, 0, 0x15);          // first move there, so the right DPI applies
        double k = Native.GetDpiForWindow(hwnd) / 96.0;
        Native.SetWindowPos(hwnd, IntPtr.Zero, (a.Left + a.Right - (int)(W * k)) / 2, a.Bottom - (int)(H * k), 0, 0, 0x15);
    }

    /// <summary>For pictures of the card without showing it.</summary>
    internal FrameworkElement Still() { _card.BeginAnimation(OpacityProperty, null); _card.Opacity = 1; _move.BeginAnimation(TranslateTransform.YProperty, null); _move.Y = 0; _scale.BeginAnimation(ScaleTransform.ScaleXProperty, null); _scale.BeginAnimation(ScaleTransform.ScaleYProperty, null); _scale.ScaleX = _scale.ScaleY = 1; return (FrameworkElement)Content; }
}
