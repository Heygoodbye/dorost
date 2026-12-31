using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Dorost;

public class Options
{
    public bool Layout { get; set; } = true;
    public bool Finglish { get; set; } = true;
    /// <summary>Off: Finglish stays in Latin letters and only its spelling is fixed.</summary>
    public bool FinglishToPersian { get; set; }
    public bool Spelling { get; set; } = true;
    public bool Grammar { get; set; } = true;
    public bool Shorthand { get; set; } = true;
    public bool Capitals { get; set; } = true;
    public bool HalfSpace { get; set; } = true;
    public HashSet<string> Words { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool Ignored(string word) => Words.Contains(word);
}

public enum Kind { Spelling, Grammar, Layout, Finglish, HalfSpace, Punctuation }

/// <summary>One change, with the text before and after. Start is its place in the corrected text.</summary>
public sealed record Fix(string Old, string New, Kind Kind, int Start, string? Why = null);

public sealed record Result(string Before, string After, IReadOnlyList<Fix> Fixes)
{
    /// <summary>The corrected text with one change taken back.</summary>
    public Result Without(Fix fix)
    {
        string text = After[..fix.Start] + fix.Old + After[(fix.Start + fix.New.Length)..];
        int shift = fix.Old.Length - fix.New.Length;
        return new Result(Before, text, Fixes.Where(f => f != fix).Select(f => f.Start > fix.Start ? f with { Start = f.Start + shift } : f).ToList());
    }
}

public sealed class Engine
{
    private readonly English _en;
    private readonly Persian _fa;
    private readonly Finglish _fing;
    private readonly Options _o;
    private Dictionary<char, char> _toFa, _toEn;

    public Engine(Words words, Finglish finglish, Options o)
    {
        _fing = finglish;
        _o = o; _en = new English(words, o); _fa = new Persian(words, o);
        _toFa = new(); _toEn = new();
        SetLayout(StandardKeys());
    }

    /// <summary>The Persian letter on each Latin key.</summary>
    public void SetLayout(IEnumerable<(char En, char Fa)> keys)
    {
        _toFa = new(); _toEn = new();
        foreach (var (e, f) in keys) { _toFa.TryAdd(e, f); _toEn.TryAdd(f, e); }
    }

    public static IEnumerable<(char, char)> StandardKeys()
    {
        const string en = "qwertyuiop[]asdfghjkl;'zxcvbnm,\\HB", fa = "ضصثقفغعهخحجچشسیبلاتنمکگظطزرذدپوژآ\u200c";
        return en.Zip(fa).Append(('.', '.'));
    }

    private enum Lang { None, En, Fa, FaKeys, EnKeys, Fing }
    private sealed record Piece(string Text, Lang Lang);

    private static readonly Regex Shield = new(
        "[\uE000-\uF8FF]+|" + @"(?m:^[ \t>$]*(?:(?:npm|npx|yarn|pnpm|pip3?|sudo|cd|mkdir|apt|brew|winget|choco|dotnet|docker|kubectl|git|cargo|curl|wget|ssh|scp|adb|gh)[ \t]+(?:install|i|run|add|build|push|pull|commit|clone|checkout|init|start|stop|test|publish|remove|update|upgrade|status|log|merge|rebase|fetch|branch|exec|compose|ps|get|apt|-)\b.*)$)|`[^`\n]+`|(?:https?|ftp|file)://\S+|\bwww\.\S+|[\w.+-]+@[\w-]+\.[\w.-]+|(?<![\w])[@#][\w\u0600-\u06FF\u200c]+|\b[A-Za-z]:[\\/]\S*|(?<!\S)[~.]{0,2}/[\w./-]+|(?<!\S)--?[a-z][\w-]*|" +
        @"\b[\w-]+\.(?:com|ir|org|net|io|dev|app|ai|co|me|exe|txt|json|js|ts|tsx|jsx|cs|py|md|html|css|cpp|h|kt|java|zip|png|jpg|pdf|docx|xlsx|sh|bat|ps1|yml|yaml|toml|xml|sql|dll|log|cfg|conf|ini)\b(?:/\S*)?|" +
        @"\b(?=\w*_)(?=\w*[A-Za-z])\w+\b|\b(?=[A-Za-z]*\d)(?=\d*[A-Za-z])(?!\d+(?:am|pm)\b)[A-Za-z\d]+(?:[.-][A-Za-z\d]+)*\b|\b[A-Za-z_]\w*\(\)?", RegexOptions.Compiled);

    public Result Correct(string text)
    {
        // things that must never be touched become single private characters
        var kept = new List<string>(); _en.Notes.Clear();
        bool full = false;
        string s = Shield.Replace(text, m => { if (kept.Count >= 6000) { full = true; return m.Value; } kept.Add(m.Value); return ((char)('\uE000' + kept.Count - 1)).ToString(); });
        if (full) return new Result(text, text, Array.Empty<Fix>());
        var lines = Regex.Split(s, @"(\r\n|\r|\n)");
        var sb = new StringBuilder(); var switched = new List<(string Old, string New, Kind Kind)>();
        foreach (string line in lines) sb.Append(line.Length == 0 || line[0] is '\r' or '\n' ? line : Line(line, switched));
        string Open(string x) => Regex.Replace(x, "[\uE000-\uF8FF]", m => m.Value[0] - '\uE000' < kept.Count ? kept[m.Value[0] - '\uE000'] : m.Value);
        string after = Open(sb.ToString());
        return new Result(text, after, Compare(text, after).Select(Explain).ToList());
    }

    private static readonly Regex Words = new(@"[\w'’]+|[?,]", RegexOptions.Compiled);

    /// <summary>Finds the grammar rule behind a change: the one that put these words there.</summary>
    private Fix Explain(Fix f)
    {
        if (f.Kind is not (Kind.Spelling or Kind.Punctuation)) return f;
        var now = Words.Matches(f.New).Select(m => m.Value.ToLowerInvariant()).ToHashSet(); var old = Words.Matches(f.Old).Select(m => m.Value.ToLowerInvariant()).ToHashSet();
        foreach (var n in _en.Notes)
        {
            var added = Words.Matches(n.New).Select(m => m.Value.ToLowerInvariant()).ToHashSet(); var gone = Words.Matches(n.Old).Select(m => m.Value.ToLowerInvariant()).ToHashSet();
            var plus = added.Except(gone).ToList(); var minus = gone.Except(added).ToList();
            bool hit = plus.Count > 0 ? plus.Any(x => now.Contains(x) && !old.Contains(x)) : minus.Count > 0 ? minus.Any(x => old.Contains(x) && !now.Contains(x)) : now.SetEquals(added) || now.IsSubsetOf(added) && now.Count > 0 && now.SetEquals(old);
            if (hit) return f with { Kind = Kind.Grammar, Why = n.Why == "گرامر" ? null : n.Why };
        }
        return f;
    }

    private string Line(string line, List<(string, string, Kind)> switched)
    {
        var parts = Regex.Matches(line, @"\s+|\S+").Select(m => m.Value).ToList();
        var chunk = parts.Where(p => !char.IsWhiteSpace(p[0])).ToList();
        if (chunk.Count == 0) return line;
        var langs = Decide(chunk);
        var sb = new StringBuilder(); var run = new StringBuilder(); Lang? now = null; int i = 0;
        void Flush()
        {
            if (run.Length == 0) return;
            string t = run.ToString();
            string lead = t[..^t.TrimStart().Length], tail = t[t.TrimEnd().Length..], body = t.Trim();
            sb.Append(lead).Append(body.Length == 0 ? "" : now == Lang.Fing ? body : now == Lang.Fa ? _fa.Fix(body) : _en.Fix(body)).Append(tail);
            run.Clear();
        }
        foreach (string p in parts)
        {
            if (char.IsWhiteSpace(p[0])) { run.Append(p); continue; }
            var (c, l) = (p, langs[i++]);
            if (l != Lang.None)
            {
                Lang f = l is Lang.Fing && !_o.FinglishToPersian ? Lang.Fing : l is Lang.Fa or Lang.FaKeys or Lang.Fing ? Lang.Fa : Lang.En;
                if (now != null && now != f) { string t = run.ToString(); string ws = t[t.TrimEnd().Length..]; run.Length -= ws.Length; Flush(); sb.Append(ws); }
                now = f;
            }
            run.Append(l switch { Lang.FaKeys => ToPersianKeys(c), Lang.EnKeys => ToEnglishKeys(c), Lang.Fing => FromFinglish(c), _ => c });
        }
        Flush();
        return sb.ToString();
    }

    // ---------- which language is each word in ----------

    private static bool Latin(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';

    private Lang[] Decide(List<string> chunk)
    {
        int n = chunk.Count; const int K = 6;
        var score = new double[n, K]; var from = new int[n, K];
        double Start(int l) => l is (int)Lang.En or (int)Lang.Fa ? 0 : -1.6;
        double Switch(int a, int b) => a == b ? 0 : (a, b) is ((int)Lang.En, (int)Lang.Fa) or ((int)Lang.Fa, (int)Lang.En) ? -0.5 : -3.2;
        for (int i = 0; i < n; i++)
        {
            var own = new double[K];
            Array.Fill(own, -40);
            string c = chunk[i];
            bool latin = c.Any(Latin), arabic = c.Any(Persian.Letter);
            bool keysOnly = !latin && !arabic && c.Any(x => _toFa.TryGetValue(x, out char f) && Persian.Letter(f)) && c.All(x => x is ',' or ';' or '\'' or '[' or ']' or '\\');
            if (latin && arabic || !latin && !arabic || c.Any(x => x is >= '\uE000' and <= '\uF8FF')) for (int l = 1; l < K; l++) own[l] = 0;
            else if (latin)
            {
                own[(int)Lang.En] = EnglishScore(c);
                if (_o.Layout) own[(int)Lang.FaKeys] = KeysScore(c) - (c.Count(char.IsLetter) == 1 ? 2 : 0);
                if (_o.Finglish) own[(int)Lang.Fing] = FinglishScore(c);
            }
            else
            {
                own[(int)Lang.Fa] = PersianScore(c);
                if (_o.Layout) own[(int)Lang.EnKeys] = Math.Max(-13, EnglishScore(ToEnglishKeys(c))) - (Regex.Matches(ToEnglishKeys(c), "[A-Za-z']+").All(m => _en.Known(m.Value)) ? 0.5 : 3);
            }
            for (int l = 1; l < K; l++)
            {
                if (i == 0) { score[i, l] = own[l] + Start(l); continue; }
                double best = double.NegativeInfinity;
                for (int p = 1; p < K; p++) if (score[i - 1, p] + Switch(p, l) is var v && v > best) { best = v; from[i, l] = p; }
                score[i, l] = best + own[l];
            }
        }
        int at = 1;
        for (int l = 2; l < K; l++) if (score[n - 1, l] > score[n - 1, at]) at = l;
        var result = new Lang[n];
        for (int i = n - 1; i >= 0; i--)
        {
            bool letters = chunk[i].Any(x => Latin(x) || Persian.Letter(x)) && !chunk[i].Any(x => x is >= '\uE000' and <= '\uF8FF');
            result[i] = !letters ? Lang.None : (chunk[i].Any(Latin) && chunk[i].Any(Persian.Letter)) ? Lang.Fa : (Lang)at;
            at = from[i, at];
        }
        // inside English, a few odd words are names and terms: switch only when several of them are clearly not English
        if (result.Any(l => l == Lang.En))
            for (int i = 0; i < n; i++)
            {
                if (result[i] is not (Lang.Fing or Lang.FaKeys)) continue;
                int end = i, odd = 0, size = 0; double gain = 0;
                for (; end < n && (result[end] == result[i] || result[end] == Lang.None); end++)
                {
                    if (result[end] == Lang.None) continue;
                    size++; if (result[i] == Lang.Fing) gain += FinglishScore(chunk[end]) - EnglishScore(chunk[end]);
                    if (EnglishScore(chunk[end]) < (result[i] == Lang.Fing ? -6.5 : -9)) odd++;
                }
                if (size > 1 && gain > 6) odd++;
                if (odd < (result[i] == Lang.Fing ? 2 : 1)) for (int k = i; k < end; k++) if (result[k] != Lang.None) result[k] = Lang.En;
                i = end - 1;
            }
        // "in code kar nemikone": words that are Finglish too belong with the Finglish next to them
        bool Both(int i) => result[i] == Lang.En && _fing.Known(Trim(chunk[i]).Core);
        for (int i = 1; i < n; i++) if (result[i - 1] == Lang.Fing && Both(i)) result[i] = Lang.Fing;
        for (int i = n - 2; i >= 0; i--) if (result[i + 1] == Lang.Fing && Both(i)) result[i] = Lang.Fing;
        return result;
    }

    private static (string Lead, string Core, string Tail) Trim(string c)
    {
        int a = 0, b = c.Length;
        while (a < b && !char.IsLetter(c[a])) a++;
        while (b > a && !char.IsLetter(c[b - 1])) b--;
        return (c[..a], c[a..b], c[b..]);
    }

    private double EnglishScore(string c)
    {
        double worst = 0; bool any = false;
        foreach (string w in Regex.Split(Trim(c).Core, @"[^A-Za-z'’]+")) { string x = w.Trim('\'', '’'); if (x.Length > 0) { any = true; worst = Math.Min(worst, _en.Plausible(x)); } }
        // keys such as ; or [ inside a word do not occur in English
        if (Regex.IsMatch(c, @"[A-Za-z][;\[\]\\][A-Za-z]")) worst = Math.Min(worst, -13);
        return any ? worst : -14;
    }

    private double PersianScore(string c, bool exact = false)
    {
        double worst = 0; bool any = false;
        foreach (Match m in Regex.Matches(c, "[\u0620-\u065F\u066E-\u06D3\u200c]+")) { any = true; worst = Math.Min(worst, _fa.Plausible(m.Value, exact)); }
        return any ? worst : -14;
    }

    private double KeysScore(string c) => PersianScore(ToPersianKeys(c), true) - (char.IsUpper(c[0]) && c.Skip(1).All(char.IsLower) ? 1.5 : 0);

    private double FinglishScore(string c)
    {
        double worst = 0; bool any = false;
        foreach (Match m in Regex.Matches(c, "[A-Za-z'’]+")) { any = true; worst = Math.Min(worst, Math.Max(_fing.Score(m.Value, _en.Plausible(m.Value) < -5.5), _fa.FromLatin(m.Value)?.Score ?? -14)); }
        return any ? worst - 0.4 - (c.Skip(1).Any(char.IsUpper) ? 3 : 0) : -14;
    }

    /// <summary>Each key turned into the other layout. A trailing comma or bracket may be punctuation or a letter: the better word wins.</summary>
    private string ToPersianKeys(string c)
    {
        string Map(string x) => string.Concat(x.Select(k => _toFa.TryGetValue(k, out char f) ? f : _toFa.TryGetValue(char.ToLowerInvariant(k), out f) ? f : k));
        string best = Map(c); double top = PersianScore(best, true);
        int b = c.Length;
        while (b > 1 && c[b - 1] is ',' or ';' or '\'' or ']' or '.' or '?' or '!')
        {
            string t = Map(c[..--b]) + c[b..]; double v = PersianScore(t, true) - 0.7;
            if (v > top) { top = v; best = t; }
        }
        return best;
    }

    private string ToEnglishKeys(string c)
    {
        string Map(string x) => string.Concat(x.Select(k => _toEn.TryGetValue(k, out char e) ? e : k switch { '؟' => '?', '،' => ',', >= '۰' and <= '۹' => (char)(k - '۰' + '0'), 'ي' => _toEn.GetValueOrDefault('ی', 'd'), 'ك' => _toEn.GetValueOrDefault('ک', ';'), _ => k }));
        return Map(c);
    }

    private string FromFinglish(string c) => Regex.Replace(c, "[A-Za-z'’]+", m =>
    {
        if (_o.Ignored(m.Value)) return m.Value;
        if (_o.FinglishToPersian) return (_fing.Known(m.Value) ? _fing.Persian(m.Value) : null) ?? _fa.FromLatin(m.Value)?.Word ?? _fing.Persian(m.Value) ?? m.Value;
        // an English word inside a Finglish sentence stays
        return !_o.Spelling || !_fing.Known(m.Value) && _en.Known(m.Value) && _en.Plausible(m.Value) > -5.2 ? m.Value : _fing.Fix(m.Value);
    });

    // ---------- list of changes ----------

    private static readonly Regex Atom = new(@"\s+|[\p{L}\p{M}\p{N}\u200c]+(?:['’][\p{L}]+)*|[^\s\p{L}\p{M}\p{N}\u200c]", RegexOptions.Compiled);

    private static readonly Regex Spaced = new(@"\S+", RegexOptions.Compiled);

    /// <summary>Line by line: word for word when the count is the same, otherwise by the longest common run.</summary>
    private IReadOnlyList<Fix> Compare(string before, string after)
    {
        var x = before.Split('\n'); var y = after.Split('\n');
        if (before == after) return Array.Empty<Fix>();
        if (x.Length != y.Length) return Runs(before, after);
        var all = new List<Fix>(); int offset = 0;
        for (int i = 0; i < x.Length; offset += y[i++].Length + 1)
            if (x[i] != y[i]) all.AddRange((Pairs(x[i], y[i]) ?? Runs(x[i], y[i])).Select(f => f with { Start = f.Start + offset }));
        return all;
    }

    private List<Fix>? Pairs(string before, string after)
    {
        var a = Spaced.Matches(before); var b = Spaced.Matches(after);
        if (a.Count != b.Count || a.Count == 0) return null;
        for (int i = 0; i <= a.Count; i++)                                                // the blanks must agree too
        {
            string Blank(MatchCollection m, string s) { int from = i == 0 ? 0 : m[i - 1].Index + m[i - 1].Length; return s[from..(i == m.Count ? s.Length : m[i].Index)]; }
            if (Blank(a, before) != Blank(b, after)) return null;
        }
        var fixes = new List<Fix>();
        for (int i = 0; i < a.Count; i++)
        {
            string o = a[i].Value, n = b[i].Value; int s = 0, e = 0;
            if (o == n) continue;
            while (s < o.Length && s < n.Length && o[s] == n[s] && !char.IsLetterOrDigit(o[s])) s++;
            while (e < o.Length - s && e < n.Length - s && o[^(e + 1)] == n[^(e + 1)] && !char.IsLetterOrDigit(o[^(e + 1)])) e++;
            o = o[s..^e]; n = n[s..^e];
            fixes.Add(new Fix(o, n, Classify(o, n), b[i].Index + s));
        }
        return Merge(fixes, after);
    }

    private List<Fix> Runs(string before, string after)
    {
        var a = Atom.Matches(before).Select(m => m.Value).ToArray(); var b = Atom.Matches(after).Select(m => m.Value).ToArray();
        int pre = 0; while (pre < a.Length && pre < b.Length && a[pre] == b[pre]) pre++;
        int post = 0; while (post < a.Length - pre && post < b.Length - pre && a[^(post + 1)] == b[^(post + 1)]) post++;
        int n = a.Length - pre - post, m = b.Length - pre - post;
        var ops = new List<(int A, int B)>();                                             // matched atoms
        if ((long)n * m <= 9_000_000)
        {
            var t = new int[n + 1, m + 1];
            for (int i = n - 1; i >= 0; i--) for (int j = m - 1; j >= 0; j--)
                    t[i, j] = a[pre + i] == b[pre + j] ? t[i + 1, j + 1] + 1 + (char.IsWhiteSpace(a[pre + i][0]) ? 0 : 2) : Math.Max(t[i + 1, j], t[i, j + 1]);
            for (int i = 0, j = 0; i < n && j < m;)
                if (a[pre + i] == b[pre + j] && t[i, j] >= Math.Max(t[i + 1, j], t[i, j + 1])) { ops.Add((pre + i, pre + j)); i++; j++; }
                else if (t[i + 1, j] >= t[i, j + 1]) i++; else j++;
        }
        ops.Add((a.Length - post, b.Length - post));
        var fixes = new List<Fix>();
        var at = new int[b.Length + 1]; for (int k = 0; k < b.Length; k++) at[k + 1] = at[k] + b[k].Length;
        int x = pre, y = pre;
        foreach (var (p, q) in ops)
        {
            // something only added or only removed says little alone: show it with the word before it
            if ((p > x || q > y) && (string.IsNullOrWhiteSpace(string.Concat(a[x..p])) || string.IsNullOrWhiteSpace(string.Concat(b[y..q]))))
                while (x > 0 && y > 0 && a[x - 1] == b[y - 1] && !a[x - 1].Contains('\n') && at[y - 1] >= (fixes.Count > 0 ? fixes[^1].Start + fixes[^1].New.Length : 0)) { x--; y--; if (!char.IsWhiteSpace(a[x][0])) break; }
            if (p > x || q > y) Emit(a[x..p], b[y..q], at[y], fixes);
            x = p + 1; y = q + 1;
        }
        return Merge(fixes, after);
    }

    private static List<Fix> Merge(List<Fix> fixes, string after)
    {
        // neighbouring words that changed language read better as one change
        for (int i = fixes.Count - 1; i > 0; i--)
        {
            var (u, v) = (fixes[i - 1], fixes[i]);
            string gap = after[(u.Start + u.New.Length)..v.Start];
            if (u.Kind == v.Kind && u.Kind is Kind.Layout or Kind.Finglish && u.Kind == v.Kind && gap.Length > 0 && gap.All(c => c == ' ') && u.New.Length < 60)
            { fixes[i - 1] = new Fix(u.Old + gap + v.Old, u.New + gap + v.New, u.Kind, u.Start); fixes.RemoveAt(i); }
        }
        return fixes;
    }

    private void Emit(string[] a, string[] b, int start, List<Fix> fixes)
    {
        // same shape: word for word
        if (a.Length == b.Length && a.Length > 1 && a.Zip(b).All(p => char.IsWhiteSpace(p.First[0]) == char.IsWhiteSpace(p.Second[0])))
        {
            for (int i = 0; i < a.Length; start += b[i++].Length) if (a[i] != b[i]) fixes.Add(new Fix(a[i], b[i], Classify(a[i], b[i]), start));
            return;
        }
        string o = string.Concat(a), n = string.Concat(b);
        fixes.Add(new Fix(o, n, Classify(o, n), start));
    }

    private Kind Classify(string o, string n)
    {
        bool oLatin = o.Any(Latin), nLatin = n.Any(Latin), oFa = o.Any(Persian.Letter), nFa = n.Any(Persian.Letter);
        if (oFa && nLatin && !oLatin) return Kind.Layout;
        if (oLatin && nFa && !oFa) return FromKeys(o, n) ? Kind.Layout : Kind.Finglish;
        static string Bare(string s) => string.Concat(s.Where(char.IsLetterOrDigit)).ToLowerInvariant();
        if (Bare(o) == Bare(n) && o.ToLowerInvariant() != n.ToLowerInvariant()) return n.Contains('\u200c') ? Kind.HalfSpace : n.Contains('\'') ? Kind.Spelling : Kind.Punctuation;
        return Kind.Spelling;
    }

    private bool FromKeys(string o, string n)
    {
        string k = string.Concat(ToPersianKeys(o).Where(char.IsLetter));
        return k.Length > 0 && k.Count(c => n.Contains(c)) >= 0.7 * k.Length;
    }
}
