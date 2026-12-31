using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;

namespace Dorost;

/// <summary>Ties it together: shortcut → take the text → correct → put it back → card.</summary>
public sealed class Controller : IDisposable
{
    private const int TrayMessage = 0x8001;
    private readonly HwndSource _window;
    private readonly Task<Engine> _engine;
    private readonly Popup _popup;
    private readonly uint _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    private IntPtr _icon; private MainWindow? _main; private bool _busy, _typed;
    private uint _own;                                                                      // last clipboard change made by us

    private Result? _last; private IntPtr _target; private bool _line;

    public Settings Settings { get; }
    public Hotkey Hotkey { get; }
    public List<Result> Recent { get; } = new();
    public List<string> Clips { get; } = new();
    public event Action? Changed;

    public Controller(Settings settings, bool live = true)
    {
        Settings = settings;
        _window = new HwndSource(new HwndSourceParameters("Dorost") { WindowStyle = 0, Width = 0, Height = 0 });
        _window.AddHook(Message);
        _engine = Task.Run(() =>
        {
            using var s = typeof(Controller).Assembly.GetManifestResourceStream("words.bin")!;
            using var f = typeof(Controller).Assembly.GetManifestResourceStream("finglish.tsv")!;
            var e = new Engine(new Words(s), new Finglish(f), Settings);
            if (Native.PersianKeys() is { } keys) e.SetLayout(keys);
            e.Correct("helo wrld, salam chetori sghl نمی دونم");                              // warm up: the first real use is instant
            return e;
        });
        _engine.ContinueWith(t => { if (t.Exception != null) Settings.Log(t.Exception); });
        _popup = new Popup();
        _popup.UndoAll += () => _ = Back(null);
        _popup.UndoOne += f => _ = Back(f);
        _popup.Gone += Trim;
        Hotkey = new Hotkey(settings.Keys(), live);
        Hotkey.Fired += () => _ = Fix();
        Hotkey.Typed += () => { if (_typed) return; _typed = true; _popup.Lock(); };
        if (!live) return;
        Native.AddClipboardFormatListener(_window.Handle);
        Tray(0);
        _engine.ContinueWith(_ => Application.Current?.Dispatcher.BeginInvoke(Trim));
    }

    public async Task<Result> Correct(string text) { var e = await _engine; return await Task.Run(() => { lock (e) return e.Correct(text); }); }

    /// <summary>Give memory back while idle.</summary>
    private void Trim()
    {
        if (_main != null) return;
        GC.Collect(2, GCCollectionMode.Aggressive, true, true);
        Native.SetProcessWorkingSetSize(Native.GetCurrentProcess(), -1, -1);
    }

    // ---------- the fix ----------

    private const ushort Shift = 0x10, Ctrl = 0x11, Home = 0x24, Right = 0x27, Insert = 0x2D;
    private static readonly string[] Consoles = { "ConsoleWindowClass", "CASCADIA_HOSTING_WINDOW_CLASS", "mintty", "PuTTY", "Alacritty", "org.wezfurlong.wezterm", "VirtualConsoleClass", "kitty" };

    public async Task Fix()
    {
        if (_busy) return;
        _busy = true; _typed = false; _last = null;
        List<(uint, byte[])>? saved = null; bool touched = false;
        try
        {
            IntPtr hwnd = Native.GetForegroundWindow(); string cls = Native.ClassName(hwnd);
            if (hwnd == IntPtr.Zero || cls is "Progman" or "WorkerW" or "Shell_TrayWnd") { _popup.ShowMessage("متنی پیدا نکردم", "روی نوشته کلیک کن و دوباره بزن", false); return; }
            if (Consoles.Contains(cls)) { _popup.ShowMessage("توی ترمینال کار نمی‌کنم", "تا دستوری ناخواسته عوض نشه", false); return; }
            if (!await Released()) return;

            _at = hwnd; saved = Native.Backup(_window.Handle);
            if (saved == null) { _popup.ShowMessage("کلیپ‌بورد در دسترس نیست", "یه بار دیگه بزن", false); return; }
            touched = true; _before = Native.GetClipboardSequenceNumber();
            string? text = await Take(); bool line = false;
            if (string.IsNullOrWhiteSpace(text))
            {
                Press(Shift, Home); await Task.Delay(40);
                text = await Take(); line = true;
            }
            if (string.IsNullOrWhiteSpace(text)) { if (line && text != null) Press(Right); _popup.ShowMessage("متنی پیدا نکردم", "روی نوشته کلیک کن یا انتخابش کن", false); return; }
            if (text.Length > 50_000) { if (line) Press(Right); _popup.ShowMessage("متن خیلی بلنده", "یه تیکه‌ی کوچیک‌تر انتخاب کن", false); return; }

            var r = await Correct(text);
            if (Native.GetForegroundWindow() != hwnd) return;
            if (_typed) { _popup.ShowMessage("وسط کار تایپ کردی", "به متنت دست نزدم؛ یه بار دیگه بزن", false); return; }
            if (r.Fixes.Count == 0) { if (line) Press(Right); _popup.ShowMessage("همه‌چیز درست بود", null, true); return; }
            if (!await Paste(r.After)) { _popup.ShowMessage("کلیپ‌بورد در دسترس نیست", "یه بار دیگه بزن", false); return; }
            (_last, _target, _line) = (r, hwnd, line);
            Recent.Insert(0, r); if (Recent.Count > 30) Recent.RemoveAt(30);
            Settings.Total += Popup.Count(r); Settings.Save();
            _popup.ShowFixes(r, Settings.Seconds); Changed?.Invoke();
        }
        catch (OperationCanceledException) { _popup.ShowMessage("پنجره عوض شد", "برگرد روی متن و دوباره بزن", false); }
        catch (Exception e) { Settings.Log(e); _popup.ShowMessage("یه مشکلی پیش اومد", "دوباره امتحان کن", false); }
        finally { if (touched) await PutBack(saved); _busy = false; }
    }

    private uint _before;                                                                   // clipboard state when the job started
    private IntPtr _at;                                                                     // the window this job started in
    /// <summary>Keys go only to the window the job started in, never to one that came to the front meanwhile.</summary>
    private void Press(params ushort[] keys)
    {
        if (Native.GetForegroundWindow() != _at) throw new OperationCanceledException();
        Native.Press(keys);
    }

    private static async Task<bool> Released() { for (int i = 0; i < 100; i++) { if (!Native.ModifierDown()) return true; await Task.Delay(15); } return false; }

    /// <summary>Copies the selection. Ctrl+Insert, not Ctrl+C: in a terminal inside an editor Ctrl+C would stop the running program.</summary>
    private async Task<string?> Take()
    {
        uint before = Native.GetClipboardSequenceNumber();
        Press(Ctrl, Insert);
        for (int i = 0; i < 30 && Native.GetClipboardSequenceNumber() == before; i++) await Task.Delay(12);
        if (Native.GetClipboardSequenceNumber() == before) return null;
        await Task.Delay(15); _own = Native.GetClipboardSequenceNumber();
        // VS Code copies the whole line when nothing is selected; pasting over that would double it
        if (Native.GetEditorData(_window.Handle)?.Contains("\"isFromEmptySelection\":true") == true) return null;
        return Native.GetText(_window.Handle);
    }

    private async Task<bool> Paste(string text)
    {
        if (!Native.SetText(_window.Handle, text, true)) return false;
        _own = Native.GetClipboardSequenceNumber();
        Press(Ctrl, 0x56); await Task.Delay(60);
        return true;
    }

    private async Task PutBack(List<(uint, byte[])>? saved)
    {
        await Task.Delay(350);                                                              // slow apps read the clipboard late
        if (Native.GetClipboardSequenceNumber() == _before) return;                         // nothing was copied: the user's clipboard is still there
        // somebody copied something meanwhile: theirs wins
        if (_own != 0 && Native.GetClipboardSequenceNumber() != _own) return;
        Native.Restore(_window.Handle, saved); _own = Native.GetClipboardSequenceNumber();
    }

    // ---------- taking changes back ----------

    private async Task Back(Fix? one)
    {
        if (_busy || _last is not { } last || _typed) return;
        _busy = true; List<(uint, byte[])>? saved = null; bool touched = false;
        try
        {
            if (Native.GetForegroundWindow() != _target) { _popup.ShowMessage("پنجره عوض شده", "برای برگردوندن از Ctrl+Z استفاده کن", false); return; }
            if (!await Released()) return;
            _at = _target; Press(Ctrl, 0x5A); await Task.Delay(90);
            if (one == null) { _last = null; _popup.ShowMessage("برگشت به حالت اول", null, true); return; }

            if (one.Kind is Kind.Spelling or Kind.Finglish or Kind.Layout) foreach (string w in one.Old.Split(' ', StringSplitOptions.RemoveEmptyEntries)) if (w.Trim('.', ',', '!', '?', ':', ';', '؟', '،') is { Length: > 0 } x) Settings.Learn(x);
            Settings.Save();
            var rest = last.Without(one); _last = rest;
            if (rest.Fixes.Count == 0) { _last = null; _popup.ShowMessage(one.Kind is Kind.Spelling or Kind.Finglish or Kind.Layout ? "برگشت؛ یادم می‌مونه" : "برگشت", null, true); Changed?.Invoke(); return; }
            saved = Native.Backup(_window.Handle); touched = saved != null; _before = Native.GetClipboardSequenceNumber();
            string? now = await Take();
            if (!Same(now, last.Before) && _line) { Press(Right); Press(Shift, Home); await Task.Delay(40); now = await Take(); }
            if (!Same(now, last.Before))
            {
                // the app did not select the old text again: hand the text over instead of guessing
                Native.SetText(_window.Handle, rest.After, false); _own = Native.GetClipboardSequenceNumber(); touched = false; _last = null;
                _popup.ShowMessage("متن کپی شد", "انتخابش کن و Ctrl+V بزن", false, 4); return;
            }
            await Paste(rest.After);
            if (Recent.Count > 0) Recent[0] = rest;
            _popup.ShowFixes(rest, Settings.Seconds); Changed?.Invoke();
        }
        catch (OperationCanceledException) { _last = null; _popup.ShowMessage("پنجره عوض شد", null, false); }
        catch (Exception e) { Settings.Log(e); }
        finally { if (touched) await PutBack(saved); _busy = false; }
    }

    private static bool Same(string? a, string b) => a != null && a.ReplaceLineEndings("\n") == b.ReplaceLineEndings("\n");

    // ---------- clipboard history, tray, window ----------

    public void Copy(string text) { if (Native.SetText(_window.Handle, text, false)) _popup.ShowMessage("کپی شد", null, true, 1.4); }

    private void Copied()
    {
        if (!Settings.Clipboard || _busy || Native.GetClipboardSequenceNumber() == _own || Native.ClipboardIsPrivate(_window.Handle)) return;
        if (Native.GetText(_window.Handle) is not { } t || string.IsNullOrWhiteSpace(t) || t.Length > 20_000) return;
        Clips.Remove(t); Clips.Insert(0, t); if (Clips.Count > 30) Clips.RemoveAt(30);
        if (_main != null) Changed?.Invoke();
    }

    public void SettingsChanged() { Settings.Save(); if (_icon != IntPtr.Zero) Tray(1); Changed?.Invoke(); }

    public void Open()
    {
        if (_main == null) { _main = new MainWindow(this); _main.Closed += (_, _) => { _main = null; Application.Current.Dispatcher.BeginInvoke(Trim, System.Windows.Threading.DispatcherPriority.ApplicationIdle); }; _main.Show(); }
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
    }

    private void Tray(uint what)
    {
        if (_icon == IntPtr.Zero) { var small = new IntPtr[1]; Native.ExtractIconEx(Environment.ProcessPath!, 0, null, small, 1); _icon = small[0]; }
        var d = new Native.NOTIFYICONDATA { cbSize = Marshal.SizeOf<Native.NOTIFYICONDATA>(), hWnd = _window.Handle, uID = 1, uFlags = 7, uCallbackMessage = TrayMessage, hIcon = _icon, szTip = $"درست‌نویس — {Settings.Keys()}", szInfo = "", szInfoTitle = "" };
        Native.Shell_NotifyIcon(what, ref d);
    }

    private IntPtr Message(IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled)
    {
        if (msg == 0x31D) Copied();
        else if (msg == _taskbarCreated) Tray(0);
        else if (msg == TrayMessage && (int)lp == 0x202) Open();
        else if (msg == TrayMessage && (int)lp == 0x205)
        {
            var menu = Native.CreatePopupMenu();
            Native.AppendMenu(menu, 0, 1, "باز کردن درست‌نویس"); Native.AppendMenu(menu, Hotkey.Paused ? 8u : 0u, 2, "فعلاً خاموش"); Native.AppendMenu(menu, 0x800, 0, null); Native.AppendMenu(menu, 0, 3, "خروج");
            Native.GetCursorPos(out var p); Native.SetForegroundWindow(_window.Handle);
            int pick = Native.TrackPopupMenu(menu, 0x100 | 0x80 | 0x2000, p.X, p.Y, 0, _window.Handle, IntPtr.Zero); Native.DestroyMenu(menu);
            if (pick == 1) Open(); else if (pick == 2) Hotkey.Paused = !Hotkey.Paused; else if (pick == 3) Application.Current.Shutdown();
        }
        return IntPtr.Zero;
    }

    public void Dispose() { Hotkey.Dispose(); if (_icon != IntPtr.Zero) Tray(2); _window.Dispose(); }
}
