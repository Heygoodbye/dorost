using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Dorost;

/// <summary>Finglish that stays Finglish: "salm chtri" becomes "salam chetori". Spellings that are only a matter of taste (diruz, dirooz, diroz) are left alone.</summary>
public sealed class Finglish
{
    /// <summary>Chat short forms the sounds alone cannot tell apart.</summary>
    private static readonly Dictionary<string, string> Short = ("khli kheyli|khly kheyli|khyli kheyli|khili kheyli|khbra khabara|khbr khabar|slm salam|slam salam|mrsi mersi|mrc mersi|mn man|frda farda|emrz emruz|dsham dadasham|dsh dadash|azzm azizam|azizm azizam|ghrbnt ghorbanet|brm beram|bgu begu|bgo bego|hlt halet|chtr chetor|khstm khastam|khstam khastam|nmd nemidunam|bshe bashe|bsh bashe|chkar chikar|chikr chikar|gshi gushi|bbkhshid bebakhshid|bbkhsid bebakhshid|khdafz khodafez|khdahafez khodahafez")
        .Split('|').Select(p => p.Split(' ')).ToDictionary(p => p[0], p => p[1]);
    private readonly record struct Entry(string Latin, string Fa, double Log, string Loose, string Bones);
    private readonly List<Entry> _all = new();
    private readonly Dictionary<string, Entry> _exact = new(), _loose = new();
    private readonly Dictionary<string, (Entry, double)?> _seen = new();

    public Finglish(Stream s)
    {
        using var r = new StreamReader(s);
        while (r.ReadLine() is { } l)
        {
            var p = l.Split('\t');
            var e = new Entry(p[0], p[1], double.Parse(p[2], CultureInfo.InvariantCulture), Loose(p[0]), Bones(Loose(p[0])));
            _all.Add(e); _exact.TryAdd(e.Latin, e);
            string k = e.Loose;
            if (!_loose.TryGetValue(k, out var old) || old.Log < e.Log) _loose[k] = e;
        }
    }

    private static bool Vowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u';

    /// <summary>One form for all accepted ways to write the same sounds.</summary>
    internal static string Loose(string w)
    {
        w = w.Replace("'", "").Replace("oo", "u").Replace("ou", "u").Replace("ow", "u").Replace("ee", "i").Replace("aa", "a").Replace("kh", "X").Replace("x", "X").Replace("gh", "Q").Replace("q", "Q")
             .Replace("sh", "S").Replace("ch", "C").Replace("zh", "J").Replace("ei", "ey").Replace("ai", "ay").Replace("iy", "i").Replace("w", "v").Replace("o", "u").Replace("ye", "ie");
        if (!w.Any(Vowel)) return w;                                                        // dstt: both t's count
        var sb = new StringBuilder();
        foreach (char c in w) if (sb.Length == 0 || sb[^1] != c) sb.Append(c);
        if (sb.Length > 2 && sb[^1] == 'h' && Vowel(sb[^2])) sb.Length--;
        return sb.ToString();
    }

    private static string Bones(string loose) => string.Concat(loose.Where(c => !Vowel(c)));

    /// <summary>Written in an accepted way already.</summary>
    public bool Known(string w) { w = w.ToLowerInvariant(); return !Short.ContainsKey(w) && (_exact.ContainsKey(w)) || !Short.ContainsKey(w) && _loose.ContainsKey(Loose(w)); }

    private (Entry Entry, double Cost)? Look(string raw, bool guess = true)
    {
        string w = raw.ToLowerInvariant().Replace('’', '\'');
        if (Short.TryGetValue(w, out var full) && _exact.TryGetValue(full, out var s)) return (s, 0.6);
        if (_exact.TryGetValue(w, out var e)) return (e, 0);
        string k = Loose(w);
        if (k.Length == 0) return null;
        if (_loose.TryGetValue(k, out e)) return (e, 0.2);
        if (!guess) return null;
        if (_seen.TryGetValue(w, out var hit)) return hit;
        (Entry, double)? best = null; double top = double.NegativeInfinity;
        if (k.Length >= 2)
        {
            string bones = Bones(k);
            foreach (var x in _all)
            {
                // the same consonants with vowels left out, or a single slip
                if (Math.Abs(x.Bones.Length - bones.Length) > 1 || x.Bones != bones && k.Length < 4) continue;
                double c = Cost(k, x.Loose);
                double limit = x.Bones == bones ? 3.2 : 3.4;
                if (c > limit) continue;
                double v = x.Log - c;
                if (v > top) { top = v; best = (x, c); }
            }
        }
        if (_seen.Count > 5000) _seen.Clear();
        return _seen[w] = best;
    }

    public double Score(string w, bool guess) => Look(w, guess) is { } h ? h.Entry.Log - h.Cost - (h.Cost > 0.5 ? 0.8 : 0) : -14;
    public string? Persian(string w) => Look(w)?.Entry.Fa is { Length: > 0 } f ? f : null;

    public string Fix(string raw)
    {
        if (Look(raw) is not { } h || h.Cost < 0.5) return raw;
        string n = h.Entry.Latin;
        return raw.Length > 1 && raw.All(c => !char.IsLower(c)) ? n.ToUpperInvariant() : char.IsUpper(raw[0]) ? char.ToUpperInvariant(n[0]) + n[1..] : n;
    }

    private static double Cost(string typed, string meant)
    {
        int n = typed.Length, m = meant.Length; var d = new double[n + 1, m + 1];
        for (int i = 1; i <= n; i++) d[i, 0] = d[i - 1, 0] + 2.8;
        for (int j = 1; j <= m; j++) d[0, j] = d[0, j - 1] + (Vowel(meant[j - 1]) ? 1.2 : 2.8);
        for (int i = 1; i <= n; i++) for (int j = 1; j <= m; j++)
            {
                char a = typed[i - 1], b = meant[j - 1];
                double v = d[i - 1, j - 1] + (a == b ? 0 : Vowel(a) && Vowel(b) ? 2.2 : (a, b) is ('X', 'Q') or ('Q', 'X') or ('g', 'Q') or ('k', 'X') or ('s', 'S') or ('c', 'C') or ('y', 'i') or ('i', 'y') ? 1.4 : 3.2);
                v = Math.Min(v, d[i - 1, j] + (Vowel(a) ? 2.2 : 2.8));
                v = Math.Min(v, d[i, j - 1] + (Vowel(b) ? 0.7 : b == 'h' ? 1.8 : 2.7));                   // short vowels are what people skip
                if (i > 1 && j > 1 && a != b && a == meant[j - 2] && typed[i - 2] == b) v = Math.Min(v, d[i - 2, j - 2] + 1.8);
                d[i, j] = v;
            }
        return d[n, m];
    }
}
