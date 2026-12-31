using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Dorost;

public partial class MainWindow : Window
{
    private readonly Controller _c;
    private int _try;

    public MainWindow(Controller c)
    {
        _c = c;
        InitializeComponent();
        SourceInitialized += (_, _) => { int on = 1; Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, 4); };
        Closed += (_, _) => { _c.Changed -= Refresh; _c.Hotkey.Capture = null; };
        Deactivated += (_, _) => { if (_c.Hotkey.Capture is { } waiting) { _c.Hotkey.Capture = null; waiting(null); } };   // never swallow keys meant for another window
        _c.Changed += Refresh;
        BuildOptions(); Refresh();
        Try.Text = "i dont know waht hapened yesterday\nsalam chetori?\nsghl o,fd\nنمی دونم چرا کتاب ها گم شدن";
    }

    private Brush B(string key) => (Brush)FindResource(key);

    internal void Show(object sender, RoutedEventArgs e)
    {
        if (PageHome == null || PageWords == null) return;
        foreach (var (tab, page) in new (RadioButton, FrameworkElement)[] { (TabHome, PageHome), (TabOptions, PageOptions), (TabFixes, PageFixes), (TabClips, PageClips), (TabWords, PageWords) })
            page.Visibility = tab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Refresh()
    {
        HowTo.Text = $"متن رو انتخاب کن و {_c.Settings.Keys()} بزن. اگه چیزی انتخاب نکنی، همون خطی که توش هستی درست می‌شه.";
        Total.Text = _c.Settings.Total > 0 ? $"تا حالا {Popup.Digits(_c.Settings.Total)} مورد درست شده" : "";
        FixList.Children.Clear();
        foreach (var r in _c.Recent)
        {
            var copy = new Button { Content = "کپی متن اصلی", VerticalAlignment = VerticalAlignment.Top, FontSize = 12 };
            copy.Click += (_, _) => _c.Copy(r.Before);
            FixList.Children.Add(Row(r.After, string.Join("،  ", r.Fixes.Take(8).Select(f => Popup.Pair(f.Old, f.New))), copy));
        }
        if (_c.Recent.Count == 0) FixList.Children.Add(Empty("هنوز چیزی درست نکردی."));
        ClipList.Children.Clear();
        foreach (string t in _c.Clips)
        {
            var b = new Button { HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = B("Card"), Margin = new Thickness(0, 0, 0, 8), Content = Line(t, 3) };
            b.Click += (_, _) => _c.Copy(t);
            ClipList.Children.Add(b);
        }
        if (_c.Clips.Count == 0) ClipList.Children.Add(Empty(_c.Settings.Clipboard ? "هنوز متنی کپی نشده." : "تاریخچه‌ی کلیپ‌بورد خاموشه؛ از تنظیمات روشنش کن."));
        WordList.Children.Clear();
        foreach (string w in _c.Settings.Words.OrderBy(x => x))
        {
            var b = new Button { Content = w + "   ✕", Margin = new Thickness(0, 0, 8, 8), ToolTip = "حذف", FlowDirection = Popup.Direction(w) };
            b.Click += (_, _) => { _c.Settings.Forget(w); _c.SettingsChanged(); };
            WordList.Children.Add(b);
        }
    }

    private TextBlock Empty(string s) => new() { Text = s, Foreground = B("Mute"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 60, 0, 0) };
    private TextBlock Line(string t, int lines) => new() { Text = t.Length > 400 ? t[..400] : t, FlowDirection = Popup.Direction(t), TextAlignment = TextAlignment.Left, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, LineHeight = 22, MaxHeight = 22 * lines };

    private Border Row(string title, string? note, UIElement? side)
    {
        var text = new StackPanel { Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(Line(title, 3));
        if (note != null) text.Children.Add(new TextBlock { Text = note, Foreground = B("Mute"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        var d = new DockPanel();
        if (side != null) { DockPanel.SetDock(side, Dock.Right); d.Children.Add(side); }
        d.Children.Add(text);
        return new Border { Background = B("Card"), CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 11, 16, 11), Margin = new Thickness(0, 0, 0, 8), Child = d };
    }

    private void BuildOptions()
    {
        var s = _c.Settings;
        var key = new Button { Content = s.Keys().ToString(), MinWidth = 150, VerticalAlignment = VerticalAlignment.Center };
        key.Click += (_, _) =>
        {
            key.Content = "کلید رو بزن… (Esc لغو)";
            _c.Hotkey.Capture = k => { if (k is { } x) { s.Key = x.Key; s.Mods = x.Mods; _c.Hotkey.Keys = x; _c.SettingsChanged(); } key.Content = s.Keys().ToString(); };
        };
        Options.Children.Add(Row("میانبر", "یه ترکیب مثل Ctrl + Alt + D، یا یه Shift یا Ctrl یا Alt تنها (که دو بار پشت‌سرهم زده می‌شه)", key));
        void Add(string title, string note, Func<bool> get, Action<bool> set)
        {
            var t = new ToggleButton { Style = (Style)FindResource("Switch"), IsChecked = get() };
            System.Windows.Automation.AutomationProperties.SetName(t, title);
            t.Click += (_, _) => { set(t.IsChecked == true); _c.SettingsChanged(); TryChanged(null, null); };
            Options.Children.Add(Row(title, note, t));
        }
        Add("اجرا با ویندوز", "بی‌صدا کنار ساعت بالا میاد", () => Settings.AtStartup, v => Settings.AtStartup = v);
        Add("غلط املایی", "انگلیسی و فارسی", () => s.Spelling, v => s.Spelling = v);
        Add("گرامر انگلیسی، با دلیل", "مثل " + Popup.Pair("he dont", "he doesn't") + " و " + Popup.Pair("I am agree", "I agree"), () => s.Grammar, v => s.Grammar = v);
        Add("کامل کردن مخفف‌ها", "مثل " + Popup.Pair("u", "you") + " و " + Popup.Pair("pls", "please"), () => s.Shorthand, v => s.Shorthand = v);
        Add("حرف بزرگ انگلیسی", "اول جمله و اسم‌ها", () => s.Capitals, v => s.Capitals = v);
        Add("کیبورد اشتباه", "مثل " + Popup.Pair("sghl", "سلام"), () => s.Layout, v => s.Layout = v);
        Add("املای فینگلیش", "مثل " + Popup.Pair("salm chtri", "salam chetori"), () => s.Finglish, v => s.Finglish = v);
        Add("تبدیل فینگلیش به فارسی", "مثل " + Popup.Pair("chetori", "چطوری") + "؛ خاموش باشه فینگلیش همون فینگلیش می‌مونه", () => s.FinglishToPersian, v => s.FinglishToPersian = v);
        Add("نیم‌فاصله", "مثل می خوام ← می‌خوام", () => s.HalfSpace, v => s.HalfSpace = v);
        Add("تاریخچه‌ی کلیپ‌بورد", "فقط متن، فقط توی حافظه؛ رمزهای برنامه‌های مدیریت رمز نگه داشته نمی‌شن", () => s.Clipboard, v => { s.Clipboard = v; if (!v) _c.Clips.Clear(); });
    }

    private async void TryChanged(object? sender, TextChangedEventArgs? e)
    {
        int turn = ++_try; string text = Try.Text;
        await Task.Delay(150);
        if (turn != _try) return;
        var r = await _c.Correct(text);
        if (turn != _try) return;
        TryOut.Text = r.After; int n = Popup.Count(r);
        TryOut.FlowDirection = Popup.Direction(r.After); Try.FlowDirection = Popup.Direction(text);
        TryInfo.Text = text.Trim().Length == 0 ? "" : n == 0 ? "چیزی برای درست کردن نبود" : $"{Popup.Digits(n)} مورد درست شد";
    }

    private void ClipsClear(object s, RoutedEventArgs e) { _c.Clips.Clear(); Refresh(); }
    private void WordKey(object s, KeyEventArgs e) { if (e.Key == Key.Enter) WordAdd(s, e); }
    private void WordAdd(object s, RoutedEventArgs e)
    {
        foreach (string w in NewWord.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)) _c.Settings.Learn(w);
        NewWord.Clear(); _c.SettingsChanged();
    }
}

internal static class SettingsKeys { public static Shortcut Keys(this Settings s) => new(s.Key, s.Mods); }
