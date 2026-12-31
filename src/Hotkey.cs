using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Threading;

namespace Dorost;

/// <summary>Mods: 1 Ctrl, 2 Alt, 4 Shift, 8 Win. A modifier key alone means "tap it twice".</summary>
public readonly record struct Shortcut(int Key, int Mods)
{
    public static readonly Shortcut Default = new(0xA1, 0);                                    // right Shift, twice
    public bool Tap => Flag(Key) != 0;
    public static int Flag(int vk) => vk switch { 0xA2 or 0xA3 => 1, 0xA4 or 0xA5 => 2, 0xA0 or 0xA1 => 4, 0x5B or 0x5C => 8, _ => 0 };

    private static string Name(int k) => k switch
    {
        0xA0 => "Shift چپ", 0xA1 => "Shift راست", 0xA2 => "Ctrl چپ", 0xA3 => "Ctrl راست", 0xA4 => "Alt چپ", 0xA5 => "Alt راست", 0x5B => "Win چپ", 0x5C => "Win راست",
        >= 0x30 and <= 0x5A => ((char)k).ToString(), 0x20 => "Space", _ => KeyInterop.KeyFromVirtualKey(k).ToString(),
    };
    public override string ToString() => Tap ? "دو بار " + Name(Key)
        : string.Join(" + ", new[] { (Mods & 1) != 0 ? "Ctrl" : null, (Mods & 2) != 0 ? "Alt" : null, (Mods & 4) != 0 ? "Shift" : null, (Mods & 8) != 0 ? "Win" : null, Name(Key) }.Where(x => x != null));
}

/// <summary>Global keyboard hook. It only compares key codes with the shortcut: nothing typed is stored.</summary>
public sealed class Hotkey : IDisposable
{
    private readonly Native.HookProc _proc;
    private readonly IntPtr _hook;
    private readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
    private readonly HashSet<int> _down = new();
    private long _pressed, _tapped; private bool _clean; private int _candidate;

    public Shortcut Keys { get; set; }
    public Action<Shortcut?>? Capture { get; set; }
    public bool Paused { get; set; }
    public event Action? Fired;
    /// <summary>Some other key was pressed: the last fix can no longer be undone safely.</summary>
    public event Action? Typed;

    public Hotkey(Shortcut keys, bool hook = true)
    {
        Keys = keys; _proc = Hook;
        if (hook && (_hook = Native.SetWindowsHookEx(13, _proc, Native.GetModuleHandle(null), 0)) == IntPtr.Zero) throw new InvalidOperationException("keyboard hook");
    }

    private IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var k = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
            if ((k.flags & 0x10) == 0 && Handle(k.vkCode, (int)wParam is 0x100 or 0x104, Environment.TickCount64, true)) return 1;
        }
        return Native.CallNextHookEx(_hook, code, wParam, lParam);
    }

    /// <returns>true to swallow the key</returns>
    internal bool Handle(int vk, bool down, long now, bool real = false)
    {
        // forget keys whose release was never seen (lock screen, UAC)
        if (real) _down.RemoveWhere(k => k != vk && (Native.GetAsyncKeyState(k) & 0x8000) == 0);
        bool repeat = down && !_down.Add(vk);
        if (!down) _down.Remove(vk);
        int mods = 0; foreach (int k in _down) mods |= Shortcut.Flag(k);

        if (Capture is { } done)
        {
            void Finish(Shortcut? s) { Capture = null; _candidate = 0; _ui.BeginInvoke(() => done(s)); }
            if (down && Shortcut.Flag(vk) != 0) { _candidate = _down.Count == 1 ? vk : 0; return false; }
            if (down) { if (vk == 0x1B) { Finish(null); return true; } if (mods == 1 && "ACVXZYSF".Contains((char)vk)) return true; if ((mods & 11) != 0 || vk is >= 0x70 and <= 0x87) { Finish(new Shortcut(vk, mods)); return true; } return true; }
            if (vk == _candidate) Finish(new Shortcut(vk, 0));
            return false;
        }

        if (down && !repeat && Shortcut.Flag(vk) == 0) _ui.BeginInvoke(() => Typed?.Invoke());
        if (Paused) return false;
        var s = Keys;
        if (!s.Tap)
        {
            if (vk != s.Key || !down || mods != s.Mods) return false;
            if (!repeat) _ui.BeginInvoke(() => Fired?.Invoke());
            return true;
        }
        if (vk != s.Key) { if (down) { _clean = false; _tapped = 0; } return false; }
        if (down) { if (!repeat) { _pressed = now; _clean = _down.Count == 1; if (real) Clicked(); } return false; }
        if (real && Clicked()) _clean = false;                                              // Shift+click is not a tap
        if (!_clean || now - _pressed > 300) { _tapped = 0; return false; }
        if (_tapped != 0 && now - _tapped < 420) { _tapped = 0; _ui.BeginInvoke(() => Fired?.Invoke()); }
        else _tapped = now;
        return false;
    }

    /// <summary>A mouse button is down, or went down since the last call.</summary>
    private static bool Clicked() { bool any = false; foreach (int b in new[] { 1, 2, 4 }) any |= Native.GetAsyncKeyState(b) != 0; return any; }

    public void Dispose() { if (_hook != IntPtr.Zero) Native.UnhookWindowsHookEx(_hook); }
}
