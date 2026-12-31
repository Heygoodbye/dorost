using System.Collections.Generic; using System; using System.Diagnostics; using System.IO; using System.Linq; using System.Text;
using Dorost;
Console.OutputEncoding = Encoding.UTF8;
var t = Stopwatch.StartNew();
var words = new Words(typeof(Program).Assembly.GetManifestResourceStream("words.bin")!);
var load = t.ElapsedMilliseconds; string mode = args[0];
if (mode == "finglish") {   // conjugate data-src/finglish.txt and look up how common each word is
    var fa = new Persian(words, new Options()); var all = new Dictionary<string, (string Fa, double Log)>();
    void Put(string w, string? given = null, double minus = 0) {
        if (all.ContainsKey(w)) return;
        var hit = given == null ? fa.FromLatin(w) : null; string f = given ?? hit?.Word ?? "";
        double p = given != null ? fa.Plausible(given) : hit is { } h ? Math.Max(-7, h.Score) : -7; all[w] = (f, Math.Max(-7.5, p) - minus); }
    var lines = File.ReadAllLines(args[1]);
    foreach (var l in lines.Where(l => l.StartsWith("w "))) foreach (var x in l[2..].Split(' ')) { var p = x.Split(':'); Put(p[0], p[1]); }
    string[] now = { "am", "i", "e", "im", "in", "id", "an" }, past = { "", "am", "i", "im", "in", "id", "an" };
    foreach (var l in lines.Where(l => l.StartsWith("v "))) { var p = l.Split(' ');
        foreach (var a in new[] { "mi", "nemi", "be", "na", "" }) foreach (var z in now) Put(a + p[1] + z);
        foreach (var a in new[] { "", "na", "mi", "nemi" }) foreach (var z in past) Put(a + p[2] + z);
        Put(p[2] + "e"); Put("na" + p[2] + "e"); if (p[1].Length > 2) Put("be" + p[1]); }
    foreach (var l in lines.Where(l => l.StartsWith("n "))) foreach (var x in l[2..].Split(' ')) { Put(x); if (all[x].Log < -4.5) all[x] = (all[x].Fa, -4.5);
        bool v = "aeiou".Contains(x[^1]); foreach (var z in v ? new[] { "ha", "m", "t", "sh", "ye" } : new[] { "a", "ha", "am", "et", "esh", "emun", "etun", "eshun", "i", "o" }) Put(x + z, null, 0.3); }
    File.WriteAllLines(args[2], all.Select(p => $"{p.Key}\t{p.Value.Fa}\t{p.Value.Log.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}")); Console.WriteLine($"finglish words {all.Count}"); return 0;
}
var options = new Options(); var e = new Engine(words, new Finglish(typeof(Program).Assembly.GetManifestResourceStream("finglish.tsv")!), options);
if (mode == "cases") {
    int bad = 0, n = 0;
    foreach (var l in File.ReadLines(args[1])) {
        if (l.Length == 0 || l[0] == '#') continue; var p = l.Split(" => "); n++; options.FinglishToPersian = p[0].StartsWith("[fa] "); if (options.FinglishToPersian) p[0] = p[0][5..];
        var r = e.Correct(p[0]);
        // taking every change back must give the original text
        var u = r; while (u.Fixes.Count > 0) u = u.Without(u.Fixes[0]);
        if (u.After != p[0]) { bad++; Console.WriteLine($"UNDO  {p[0]} | {u.After}"); }
        if (r.After != p[1]) { bad++; Console.WriteLine($"FAIL  {p[0]}\n   got {r.After}\n  want {p[1]}"); }
    }
    Console.WriteLine($"cases {n}, problems {bad}, dictionary load {load} ms"); return bad == 0 ? 0 : 1;
}
if (mode == "same") {   // correct sentences: nothing may change
    int bad = 0, n = 0; foreach (var l in File.ReadLines(args[1])) { if (l.Length == 0) continue; n++; var g = e.Correct(l).After; if (g != l) { bad++; Console.WriteLine($"CHANGED  {l}\n     got  {g}"); } }
    // options are independent, and private-use characters survive
    var only = new Engine(words, new Finglish(typeof(Program).Assembly.GetManifestResourceStream("finglish.tsv")!), new Options { Spelling = false });
    if (only.Correct("He go home with teh dog.").After != "He goes home with teh dog.") { bad++; Console.WriteLine("FAIL  grammar without spelling: " + only.Correct("He go home with teh dog.").After); }
    if (e.Correct("\uE001 see https://a.com teh \uE000").After != "\uE001 see https://a.com the \uE000") { bad++; Console.WriteLine("FAIL  private-use characters"); }
    Console.WriteLine($"same {n}, problems {bad}"); return bad == 0 ? 0 : 1;
}
if (mode == "spell") {   // norvig format: right: wrong wrong
    int ok = 0, n = 0; var miss = new StringBuilder(); var o = new Options { Capitals = false }; var en = new English(words, o);
    foreach (var l in File.ReadLines(args[1])) { var p = l.Split(": "); foreach (var w in p[1].Split(' ', StringSplitOptions.RemoveEmptyEntries)) { n++; var g = en.Fix(w); if (g.Equals(p[0], StringComparison.OrdinalIgnoreCase)) ok++; else miss.Append($"{w}>{g}({p[0]}) "); } }
    Console.WriteLine($"spell {Path.GetFileName(args[1])}: {ok}/{n} = {100.0 * ok / n:F1}%  {t.ElapsedMilliseconds - load} ms\n{miss}"); return 0;
}
if (mode == "clean") {   // correct text: every change is suspicious
    int fixes = 0, total = 0; var by = new System.Collections.Generic.Dictionary<string, int>();
    foreach (var l in File.ReadLines(args[1])) { total += l.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length; foreach (var f in e.Correct(l).Fixes) { fixes++; var k = (f.Kind == Kind.Grammar ? "G:" : "") + f.Old + ">" + f.New; if (f.Kind == Kind.Grammar) Console.WriteLine($"  G {f.Old}>{f.New} :: {l[..Math.Min(l.Length, Math.Max(0, f.Start) + 60)][Math.Max(0, Math.Min(l.Length, f.Start) - 50)..]}"); by[k] = by.GetValueOrDefault(k) + 1; } }
    Console.WriteLine($"clean {Path.GetFileName(args[1])}: {fixes} changes in {total} words = {100.0 * fixes / total:F2}%  {t.ElapsedMilliseconds - load} ms");
    foreach (var l in File.ReadLines(args[1])) foreach (var f in e.Correct(l).Fixes) if (f.Old.Equals("is") || f.Old=="by") Console.WriteLine("  ctx "+l); Console.WriteLine(string.Join(" | ", by.OrderByDescending(x => x.Value).Take(110).Select(x => $"{x.Key}×{x.Value}"))); return 0;
}
foreach (var l in args.Skip(1)) { var r = e.Correct(l); Console.WriteLine($"{l}\n  -> {r.After}\n     {string.Join(" ; ", r.Fixes.Select(f => $"[{f.Kind}] {f.Old}→{f.New}"))}"); }
return 0;
