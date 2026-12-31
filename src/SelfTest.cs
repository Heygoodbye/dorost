using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace Dorost;

/// <summary>The whole trip (copy, correct, paste, undo, clipboard) in a window of our own. Stops at once if another window comes to the front.</summary>
internal static class SelfTest
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr process);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool AttachThreadInput(uint from, uint to, bool attach);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

    public static async Task<int> Run(string report)
    {
        var log = new List<string>(); int bad = 0;
        void Check(string what, string got, string want) { bool ok = got == want; if (!ok) bad++; log.Add($"{(ok ? "ok  " : "FAIL")} {what}{(ok ? "" : $"\n     got  {got}\n     want {want}")}"); }

        // shortcut state machine
        int fired = 0; var h = new Hotkey(Shortcut.Default, false); h.Fired += () => fired++;
        async Task<int> Keys(params (int, bool, int)[] k) { fired = 0; foreach (var (vk, down, t) in k) h.Handle(vk, down, t); await Task.Delay(30); return fired; }
        Check("double tap", $"{await Keys((0xA1, true, 1000), (0xA1, false, 1060), (0xA1, true, 1200), (0xA1, false, 1260))}", "1");
        Check("one tap", $"{await Keys((0xA1, true, 5000), (0xA1, false, 5060))}", "0");
        Check("two slow taps", $"{await Keys((0xA1, true, 9000), (0xA1, false, 9060), (0xA1, true, 9900), (0xA1, false, 9960))}", "0");
        Check("typing capitals", $"{await Keys((0xA1, true, 20000), (65, true, 20030), (65, false, 20050), (0xA1, false, 20060), (0xA1, true, 20150), (66, true, 20170), (66, false, 20180), (0xA1, false, 20200))}", "0");
        h.Keys = new Shortcut(0x44, 3);
        Check("Ctrl+Alt+D", $"{await Keys((0xA2, true, 1), (0xA4, true, 2), (0x44, true, 3), (0x44, false, 4), (0xA4, false, 5), (0xA2, false, 6))}", "1");

        var settings = new Settings(); var c = new Controller(settings, false);
        await c.Correct("warm");
        var box = new TextBox { AcceptsReturn = true, FontSize = 18, TextWrapping = TextWrapping.NoWrap };
        var w = new Window { Title = "Dorost self test", Width = 620, Height = 260, Content = box, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        w.Show(); w.Activate(); box.Focus(); await Task.Delay(400);
        IntPtr me = new WindowInteropHelper(w).Handle;
        if (Native.GetForegroundWindow() is var front && front != me)
        {
            // Windows only lets the thread that has the input hand it over
            uint other = GetWindowThreadProcessId(front, IntPtr.Zero), mine = GetCurrentThreadId();
            bool joined = AttachThreadInput(mine, other, true); Native.SetForegroundWindow(me); if (joined) AttachThreadInput(mine, other, false);
            w.Activate(); box.Focus();
        }
        await Task.Delay(200);
        async Task<bool> Go(string text, Action select) { if (Native.GetForegroundWindow() != me) { log.Add("SKIP the test window is not in front"); bad++; return false; } box.Text = text; select(); await Task.Delay(60); await c.Fix(); await Task.Delay(120); return true; }
        var saved = Native.Backup(me);
        try
        {
            Native.SetText(me, "my clipboard", true);
            var t = System.Diagnostics.Stopwatch.StartNew();
            if (!await Go("keep waht\ni dont know waht", () => { box.CaretIndex = box.Text.Length; })) return bad;
            log.Add($"     one trip {t.ElapsedMilliseconds} ms including 350 ms waiting before the clipboard comes back");
            Check("no selection: only the current line", box.Text, "keep waht\nI don't know what");
            Check("clipboard comes back", Native.GetText(me) ?? "", "my clipboard");
            var back = typeof(Controller).GetMethod("Back", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            await (Task)back.Invoke(c, new object?[] { null })!; await Task.Delay(150);
            Check("undo everything", box.Text, "keep waht\ni dont know waht");
            await Go("salm chtri? sghl", () => box.SelectAll()); Check("selection", box.Text, "salam chetori? سلام");
            await Go("teh frobnix recieved it", () => box.SelectAll()); Check("two fixes", box.Text, "The frobnix received it");
            await (Task)back.Invoke(c, new object?[] { c.Recent[0].Fixes[1] })!; await Task.Delay(150);
            Check("take one back", box.Text, "The frobnix recieved it"); Check("and remember it", $"{settings.Words.Contains("recieved")}", "True");
            await Go("All good here.", () => box.CaretIndex = box.Text.Length); Check("correct text stays", box.Text, "All good here."); Check("nothing left selected", $"{box.SelectionLength} {box.CaretIndex}", "0 14");
            await Go("abc\nhello", () => box.CaretIndex = 4); Check("caret stays at the start of a line", $"{box.SelectionLength} {box.CaretIndex}", "0 4");
            await Go("", () => { }); Check("empty box", box.Text, "");
            Check("clipboard at the end", Native.GetText(me) ?? "", "my clipboard");
        }
        finally { Native.Restore(me, saved); w.Close(); File.WriteAllLines(report, log); }
        return bad;
    }
}
