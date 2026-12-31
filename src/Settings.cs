using System;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Dorost;

public sealed class Settings : Options
{
    public int Key { get; set; } = Shortcut.Default.Key;
    public int Mods { get; set; }
    public bool Clipboard { get; set; } = true;
    public int Seconds { get; set; } = 6;
    public long Total { get; set; }
    public bool Welcomed { get; set; }

    private static readonly string Folder = Environment.GetEnvironmentVariable("DOROST_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dorost");
    private static string Name => Path.Combine(Folder, "settings.json");

    public static Settings Load()
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(Name)) ?? new Settings();
            s.Words = new(s.Words, StringComparer.OrdinalIgnoreCase);
            return s;
        }
        catch { return new Settings(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string t = Name + ".tmp"; File.WriteAllText(t, JsonSerializer.Serialize(this)); File.Move(t, Name, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static void Log(Exception e) { try { Directory.CreateDirectory(Folder); File.AppendAllText(Path.Combine(Folder, "error.log"), $"{DateTime.Now:s} {e}\n"); } catch { } }

    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool AtStartup
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(Run); return k?.GetValue("Dorost") is string; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(Run);
            if (value) k.SetValue("Dorost", $"\"{Environment.ProcessPath}\" --startup"); else k.DeleteValue("Dorost", false);
        }
    }
}
