using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Dorost;

internal static unsafe class Native
{
    public delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint count, INPUT[] inputs, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder s, int max);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
    [DllImport("user32.dll")] public static extern int GetKeyboardLayoutList(int n, IntPtr[]? list);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, [Out] char[] buffer, int size, uint flags, IntPtr hkl);
    [DllImport("user32.dll")] public static extern uint MapVirtualKeyEx(uint code, uint type, IntPtr hkl);
    [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);
    [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] public struct KBDLLHOOKSTRUCT { public int vkCode, scanCode, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public InputUnion u; }
    [StructLayout(LayoutKind.Explicit)] public struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mouse; [FieldOffset(0)] public KEYBDINPUT key; }
    [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; }

    public static string ClassName(IntPtr hwnd) { var sb = new StringBuilder(256); GetClassName(hwnd, sb, 256); return sb.ToString(); }

    public static RECT WorkArea(IntPtr hwnd)
    {
        var m = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref m);
        return m.Work;
    }

    public static bool ModifierDown()
    {
        foreach (int key in new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }) if ((GetAsyncKeyState(key) & 0x8000) != 0) return true;
        return false;
    }

    /// <summary>Presses the keys in order and releases them in reverse.</summary>
    public static void Press(params ushort[] keys)
    {
        var list = new List<INPUT>();
        // Insert, Home, Right are "extended" keys: without the flag Shift+Home reads as the number pad
        static uint Ext(ushort k) => k is >= 0x21 and <= 0x2E ? 1u : 0u;
        foreach (ushort k in keys) list.Add(Key(k, Ext(k)));
        for (int i = keys.Length - 1; i >= 0; i--) list.Add(Key(keys[i], 2 | Ext(keys[i])));
        SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf<INPUT>());
    }

    private static INPUT Key(ushort vk, uint flags) => new() { type = 1, u = new InputUnion { key = new KEYBDINPUT { vk = vk, scan = (ushort)MapVirtualKeyEx(vk, 0, IntPtr.Zero), flags = flags } } };

    /// <summary>Persian letters by Latin key, read from the installed keyboards.</summary>
    public static List<(char, char)>? PersianKeys()
    {
        int n = GetKeyboardLayoutList(0, null);
        var all = new IntPtr[n]; GetKeyboardLayoutList(n, all);
        IntPtr fa = Array.Find(all, h => ((long)h & 0x3FF) == 0x29), en = Array.Find(all, h => ((long)h & 0x3FF) == 0x09);
        if (fa == IntPtr.Zero || en == IntPtr.Zero) return null;
        var list = new List<(char, char)>();
        foreach (bool shift in new[] { false, true })
        {
            var state = new byte[256]; if (shift) state[0x10] = 0x80;
            for (uint vk = 0x30; vk < 0xE0; vk++)
            {
                char? a = One(vk, state, en), b = One(vk, state, fa);
                if (a is char x && b is char y && !char.IsDigit(x) && Persian.Letter(y)) list.Add((x, y switch { 'ي' => 'ی', 'ك' => 'ک', _ => y }));
            }
        }
        return list.Count > 25 ? list : null;
    }

    private static char? One(uint vk, byte[] state, IntPtr hkl)
    {
        var buffer = new char[8];
        return ToUnicodeEx(vk, MapVirtualKeyEx(vk, 0, hkl), state, buffer, 8, 4, hkl) == 1 && buffer[0] > ' ' ? buffer[0] : null;
    }

    // ---------- clipboard ----------

    [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern uint EnumClipboardFormats(uint format);
    [DllImport("user32.dll")] private static extern IntPtr GetClipboardData(uint format);
    [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format, IntPtr data);
    [DllImport("user32.dll")] public static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterClipboardFormat(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClipboardFormatName(uint format, StringBuilder name, int max);
    [DllImport("user32.dll")] public static extern bool AddClipboardFormatListener(IntPtr hwnd);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, nuint size);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr h);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr h);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr h);
    [DllImport("kernel32.dll")] private static extern nuint GlobalSize(IntPtr h);

    public static readonly uint Private = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
    public static readonly uint Editor = RegisterClipboardFormat("vscode-editor-data");
    private static readonly uint History = RegisterClipboardFormat("CanIncludeInClipboardHistory"), Cloud = RegisterClipboardFormat("CanUploadToCloudClipboard");

    private static bool Open(IntPtr owner)
    {
        for (int i = 0; i < 20; i++) { if (OpenClipboard(owner)) return true; System.Threading.Thread.Sleep(10); }
        return false;
    }

    private static byte[]? Bytes(uint format)
    {
        IntPtr h = GetClipboardData(format); if (h == IntPtr.Zero) return null;
        nuint size = GlobalSize(h); IntPtr p = size == 0 || size > 64_000_000 ? IntPtr.Zero : GlobalLock(h);
        if (p == IntPtr.Zero) return null;
        var b = new byte[size]; Marshal.Copy(p, b, 0, b.Length); GlobalUnlock(h); return b;
    }

    private static void Put(uint format, byte[] data)
    {
        IntPtr h = GlobalAlloc(2, (nuint)data.Length); if (h == IntPtr.Zero) return;
        IntPtr p = GlobalLock(h); Marshal.Copy(data, 0, p, data.Length); GlobalUnlock(h);
        if (SetClipboardData(format, h) == IntPtr.Zero) GlobalFree(h);
    }

    /// <summary>A real copy of everything that can be copied, so the user's clipboard comes back untouched.</summary>
    public static List<(uint, byte[])>? Backup(IntPtr owner)
    {
        if (!Open(owner)) return null;
        var list = new List<(uint, byte[])>(); var name = new StringBuilder(200); long total = 0;
        try
        {
            for (uint f = EnumClipboardFormats(0); f != 0; f = EnumClipboardFormats(f))
            {
                if (f is 2 or 3 or 9 or 14 or (>= 0x80 and <= 0x8F) or (>= 0x300 and <= 0x3FF)) continue;      // handles that are not memory; DIB covers bitmaps
                if (f >= 0xC000) { name.Clear(); GetClipboardFormatName(f, name, 200); if (name.ToString() is "DataObject" or "Ole Private Data") continue; }
                if (Bytes(f) is { } b && (total += b.Length) < 128_000_000) list.Add((f, b));
            }
        }
        finally { CloseClipboard(); }
        return list;
    }

    public static void Restore(IntPtr owner, List<(uint Format, byte[] Data)>? saved)
    {
        if (saved == null || !Open(owner)) return;
        try
        {
            EmptyClipboard();
            foreach (var (f, d) in saved) Put(f, d);
            if (saved.Count > 0) Put(History, new byte[4]);                                     // already in Win+V once
        }
        finally { CloseClipboard(); }
    }

    public static string? GetText(IntPtr owner)
    {
        if (!IsClipboardFormatAvailable(13) || !Open(owner)) return null;
        try { if (Bytes(13) is not { } b) return null; string s = Encoding.Unicode.GetString(b); int z = s.IndexOf('\0'); return z < 0 ? s : s[..z]; }
        finally { CloseClipboard(); }
    }

    public static string? GetEditorData(IntPtr owner)
    {
        if (!IsClipboardFormatAvailable(Editor) || !Open(owner)) return null;
        try { return Bytes(Editor) is { } b ? Encoding.UTF8.GetString(b) + Encoding.Unicode.GetString(b) : null; }
        finally { CloseClipboard(); }
    }

    public static bool SetText(IntPtr owner, string text, bool hidden)
    {
        if (!Open(owner)) return false;
        try
        {
            EmptyClipboard(); Put(13, Encoding.Unicode.GetBytes(text + "\0"));
            if (hidden) { Put(Private, new byte[4]); Put(History, new byte[4]); Put(Cloud, new byte[4]); }
            return true;
        }
        finally { CloseClipboard(); }
    }

    /// <summary>Password managers mark their copies; those are never remembered.</summary>
    public static bool ClipboardIsPrivate(IntPtr owner)
    {
        if (IsClipboardFormatAvailable(Private)) return true;
        if (!IsClipboardFormatAvailable(History) || !Open(owner)) return false;
        try { return Bytes(History) is { Length: >= 4 } b && BitConverter.ToInt32(b, 0) == 0; }
        finally { CloseClipboard(); }
    }

    // ---------- tray icon ----------

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NOTIFYICONDATA
    {
        public int cbSize; public IntPtr hWnd; public uint uID, uFlags, uCallbackMessage; public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip; public uint dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo; public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle; public uint dwInfoFlags; public Guid guidItem; public IntPtr hBalloonIcon;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern bool Shell_NotifyIcon(uint message, ref NOTIFYICONDATA data);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern uint ExtractIconEx(string file, int index, IntPtr[]? large, IntPtr[]? small, uint n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] public static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool AppendMenu(IntPtr menu, uint flags, nuint id, string? text);
    [DllImport("user32.dll")] public static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr hwnd, IntPtr rect);
    [DllImport("user32.dll")] public static extern bool DestroyMenu(IntPtr menu);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
}
