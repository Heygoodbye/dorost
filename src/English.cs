using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Dorost;

/// <summary>English spelling (noisy channel + word pairs), common grammar slips, capitals and punctuation.</summary>
public sealed class English
{
    private readonly Words _w;
    private readonly Lexicon _lex;
    private readonly Options _o;
    /// <summary>Grammar changes made since the list was last cleared.</summary>
    public List<Note> Notes { get; } = new();

    public English(Words w, Options o) { _w = w; _lex = w.En; _o = o; }

    private static readonly Dictionary<string, string> Shorts = Table(
        "dont don't|doesnt doesn't|didnt didn't|isnt isn't|wasnt wasn't|arent aren't|werent weren't|wouldnt wouldn't|couldnt couldn't|shouldnt shouldn't|" +
        "havent haven't|hasnt hasn't|hadnt hadn't|cant can't|wont won't|aint ain't|im I'm|ive I've|youre you're|youve you've|youll you'll|youd you'd|" +
        "theyre they're|theyve they've|theyll they'll|weve we've|hes he's|shes she's|thats that's|whats what's|heres here's|theres there's|wheres where's|" +
        "lets let's|couldve could've|shouldve should've|wouldve would've|itll it'll|thatll that'll|whos who's|hows how's|mustnt mustn't|yall y'all|oclock o'clock|" +
        "dosent doesn't|dosnt doesn't|doesent doesn't|dident didn't|didint didn't|woudnt wouldn't|coudnt couldn't|shoudnt shouldn't|" +
        "alot a_lot|atleast at_least|aswell as_well|infact in_fact|incase in_case|eachother each_other|noone no_one|ofcourse of_course|inspite in_spite|" +
        "highschool high_school|thankyou thank_you|abit a_bit|allright all_right|everytime every_time|nevermind never_mind|upto up_to|goodmorning good_morning|goodnight good_night|" +
        "teh the|hte the|cuz cuz|becuase because|becouse because|becasue because|cuase cause|definately definitely|definatly definitely|defiantly definitely|" +
        "wich which|whitch which|wat what|waht what|taht that|adn and|nad and|thier their|recieve receive|freind friend|freinds friends|untill until|seperate separate|" +
        "wierd weird|beleive believe|occured occurred|tommorow tomorrow|tommorrow tomorrow|tomorow tomorrow|pronounciation pronunciation|wensday Wednesday|" +
        "enviroment environment|goverment government|grammer grammar|speach speech|exept except|allways always|allready already|realy really|finaly finally|usualy usually|" +
        "probly probably|prolly probably|probaly probably|intresting interesting|intrested interested|excersise exercise|exersice exercise|shedule schedule|skedule schedule|" +
        "writting writing|writen written|begining beginning|comming coming|runing running|stoped stopped|geting getting|useing using|makeing making|" +
        "langauge language|languge language|nessecary necessary|neccessary necessary|necesary necessary|succesful successful|successfull successful|sucess success|" +
        "adress address|appartment apartment|calender calendar|collegue colleague|commitee committee|concious conscious|dissapear disappear|dissapoint disappoint|" +
        "embarass embarrass|embarassing embarrassing|foriegn foreign|foward forward|gaurd guard|happend happened|immediatly immediately|independant independent|" +
        "knowlege knowledge|libary library|maintainance maintenance|millenium millennium|noticable noticeable|ocasion occasion|persistant persistent|posession possession|" +
        "prefered preferred|publically publicly|reccomend recommend|recomend recommend|refered referred|restaraunt restaurant|rythm rhythm|sincerly sincerely|" +
        "suprise surprise|suprised surprised|thru through|truely truly|vaccum vacuum|vegtable vegetable|yestarday yesterday|yesturday yesterday|wether whether|wheather weather|" +
        "buyed bought|goed went|eated ate|teached taught|catched caught|thinked thought|maked made|runned ran|writed wrote|comed came|knowed knew|speaked spoke|gived gave|taked took|leaved left|finded found|feeled felt|sleeped slept|keeped kept|breaked broke|drived drove|falled fell|choosed chose|drinked drank|swimmed swam|sended sent|spended spent|losed lost|meeted met|winned won|forgeted forgot|standed stood|holded held|understanded understood|builded built|throwed threw|growed grew|flied flew|hurted hurt|cutted cut|readed read|sitted sat|heared heard|sayed said|selled sold|bringed brought|weared wore|begined began|gotted got|payed paid|childs children|childrens children|womans women|foots feet|tooths teeth|sheeps sheep|fishs fish|forgoted forgot|forgotted forgot|telled told|tolded told|stealed stole|waked woke|hitted hit|letted let|setted set|costed cost|earlyer earlier|moust most|beatiful beautiful|beautifull beautiful|diffrent different|diferent different|importent important|intelegent intelligent|tomarrow tomorrow|alway always|somthing something|nothin nothing|evry every|evrything everything|exellent excellent|necessery necessary|freindly friendly|oportunity opportunity|experiance experience|profesional professional");

    private static Dictionary<string, string> Table(string s) =>
        s.Split('|').Select(p => p.Split(' ')).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.First()[1].Replace('_', ' '));

    /// <summary>Correct words that are often typed for one another. They change only on strong evidence from the neighbours.</summary>
    private static readonly Dictionary<string, string[]> Confused = Sets(
        "their there they're|your you're|its it's|then than|to too|loose lose|affect effect|where were|whose who's|form from|quite quiet|breath breathe|" +
        "advice advise|think thing|an and|of off|weather whether|accept except|passed past|peace piece|brake break|know now|new knew|no know|" +
        "right write|week weak|bored board|hole whole|wear where|hear here|son sun|meat meet|plane plain|lead led|lives leaves|live leave|desert dessert|were we're|well we'll|" +
        "though through thought|threw through|principal principle|bean been|sea see|hi high|wait weight|ones once|steal steel|tired tried|" +
        "fell feel|felt left|trail trial|angel angle|diary dairy|bear beer|sweet sweat|choose chose|chose choose|life live|message massage|word world|" +
        "we're where|now not|then them|them then|cloths clothes|safe save|save safe|replay reply|prize price|price prize");

    private static Dictionary<string, string[]> Sets(string s)
    {
        var d = new Dictionary<string, HashSet<string>>();
        foreach (var set in s.Split('|').Select(x => x.Split(' ')))
            foreach (var a in set)
                foreach (var b in set)
                    if (a != b) { if (!d.TryGetValue(a, out var h)) d[a] = h = new(); h.Add(b); }
        return d.ToDictionary(p => p.Key, p => p.Value.ToArray());
    }

    private static readonly Regex Token = new(@"[A-Za-z]+(?:['’][A-Za-z]+)*", RegexOptions.Compiled);

    private readonly record struct Cand(string Text, int First, int Last, double Score);

    public bool Known(string word)
    {
        word = word.ToLowerInvariant().Replace('’', '\'');
        if (_lex.Has(word) || _o.Ignored(word)) return true;
        if (word.EndsWith("'s")) return _lex.Has(word.AsSpan(0, word.Length - 2));
        return word.EndsWith("s'") && _lex.Has(word.AsSpan(0, word.Length - 1));
    }

    private static readonly string[] Prefixes = "re un sub pre non multi anti auto super micro over under de inter co mis".Split(' ');
    /// <summary>rebase, unstash, submodule: a prefix on an everyday word.</summary>
    private bool Derived(string w)
    {
        foreach (string p in Prefixes)
            if (w.Length - p.Length >= 4 && w.StartsWith(p, StringComparison.Ordinal) && _lex.Find(w.AsSpan(p.Length)) is >= 0 and var id && _lex.Log(id) > -5.7 && (_lex.Flags(id) & 1) == 0) return true;
        return false;
    }

    /// <summary>How plausible a single word is as English (log10), used to tell the languages apart.</summary>
    public double Plausible(string word)
    {
        word = word.ToLowerInvariant().Replace('’', '\'');
        int id = _lex.Find(word);
        if (id >= 0) return word.Length == 1 && word is not ("a" or "i") ? -7 : Math.Max(-8, _lex.Log(id));
        if (Known(word)) return -5;
        if (word is "u" or "r" or "n" or "k" or "x") return -5;
        if (word.Length < 2) return -9;
        if (Derived(word)) return -6;
        if (Shorts.ContainsKey(word)) return -4.5;
        double best = -12;
        foreach (var h in _lex.Near(word, word.Length > 4 ? 2 : 1)) best = Math.Max(best, _lex.Log(h.Id) - Cost(word, h.Word));
        return Math.Max(-12, best - 0.5);
    }

    // ---------- spelling ----------

    public string Fix(string s)
    {
        if (_o.Shorthand) s = Grammar.Expand(s);
        if (_o.Spelling) s = Spell(s);
        if (_o.Grammar) s = Grammar.Apply(Usage.Apply(s, Notes), Notes);
        s = Shape(s);
        return s;
    }

    private string Spell(string s)
    {
        var tokens = Token.Matches(s).ToList();
        if (tokens.Count == 0) return s;
        bool shouting = s.Count(char.IsUpper) > 0.7 * s.Count(char.IsLetter) && tokens.Count > 1;
        var options = new List<List<Cand>>(tokens.Count);
        for (int i = 0; i < tokens.Count; i++)
        {
            bool start = i == 0 || Regex.IsMatch(s[(tokens[i - 1].Index + tokens[i - 1].Length)..tokens[i].Index], @"[.!?\n:]");
            // a;b, a\b, a[b: code or keys, not a word
            int a = tokens[i].Index, z = a + tokens[i].Length;
            if (z + 1 < s.Length && s[z] == '.' && char.IsLetter(s[z + 1]) && tokens[i].Length == 1) { options.Add(new() { new(tokens[i].Value, -1, -1, 0) }); continue; }   // i.e.
            if (a > 1 && (s[a - 1] is ';' or '\\' or '[' or '=') && !char.IsWhiteSpace(s[a - 2]) || z + 1 < s.Length && (s[z] is ';' or '\\' or '[' or '=') && !char.IsWhiteSpace(s[z + 1]))
            { options.Add(new() { new(tokens[i].Value, -1, -1, 0) }); continue; }
            options.Add(Candidates(tokens[i].Value, start, shouting));
        }

        // best path; the word pair is ignored across sentence punctuation
        var score = new double[tokens.Count][]; var back = new int[tokens.Count][];
        for (int i = 0; i < tokens.Count; i++)
        {
            var here = options[i];
            score[i] = new double[here.Count]; back[i] = new int[here.Count];
            bool joined = i > 0 && string.IsNullOrWhiteSpace(s[(tokens[i - 1].Index + tokens[i - 1].Length)..tokens[i].Index]);
            for (int c = 0; c < here.Count; c++)
            {
                double word = here[c].First >= 0 ? _lex.Log(here[c].First) : -9;
                if (i == 0) { score[i][c] = here[c].Score + word; continue; }
                double best = double.NegativeInfinity;
                for (int p = 0; p < options[i - 1].Count; p++)
                {
                    int prev = options[i - 1][p].Last;
                    double link = joined ? Link(prev, here[c].First, word) : word;
                    double v = score[i - 1][p] + link;
                    if (v > best) { best = v; back[i][c] = p; }
                }
                score[i][c] = best + here[c].Score;
            }
        }
        int at = Array.IndexOf(score[^1], score[^1].Max());
        var pick = new string[tokens.Count];
        for (int i = tokens.Count - 1; i >= 0; i--) { pick[i] = options[i][at].Text; at = back[i][at]; }

        var sb = new StringBuilder(); int pos = 0;
        for (int i = 0; i < tokens.Count; i++)
        {
            sb.Append(s, pos, tokens[i].Index - pos).Append(pick[i]);
            pos = tokens[i].Index + tokens[i].Length;
        }
        return sb.Append(s, pos, s.Length - pos).ToString();
    }

    private double Link(int a, int b, double word)
    {
        double fallback = word - 0.9;
        return _w.Pair(a, b) is double p ? Math.Max(fallback, Math.Min(-0.05, p - _lex.Log(a))) : fallback;
    }

    private List<Cand> Candidates(string raw, bool start, bool shouting)
    {
        string w = raw.ToLowerInvariant().Replace('’', '\'');
        int id = _lex.Find(w);
        var list = new List<Cand>();
        bool upper = raw.Length > 1 && raw.All(c => !char.IsLower(c)), cap = char.IsUpper(raw[0]);
        bool mixed = !upper && raw.Skip(1).Any(char.IsUpper);

        if (_o.Ignored(w)) return new() { new(raw, id, id, 0) };
        // possessives: check the noun, keep the ending
        if (id < 0 && w.EndsWith("'s") && w.Length > 3)
        {
            string noun = raw[..^2];
            if (_lex.Has(w.AsSpan(0, w.Length - 2)))
            {
                int n = _lex.Find(w.AsSpan(0, w.Length - 2));
                return new() { new(Case(noun, n, w[..^2]) + raw[^2..], n, n, 0) };
            }
            return Candidates(noun, start, shouting).Select(c => c with { Text = c.Text + raw[^2..] }).ToList();
        }
        if (mixed && id < 0) return new() { new(raw, -1, -1, 0) };                      // camelCase
        if (Shorts.TryGetValue(w, out var fixedForm) && !(upper && raw.Length <= 3))
        {
            var parts = fixedForm.Split(' ');
            // "wont", "wells" and friends are real words too: leave them when the table and the dictionary disagree only if rare
            string text = parts.Length == 1 && !char.IsUpper(parts[0][0]) ? Like(raw, fixedForm) : cap && !upper ? Capital(fixedForm) : fixedForm;
            int a = _lex.Find(parts[0].ToLowerInvariant()), b = _lex.Find(parts[^1].ToLowerInvariant());
            if (w is "lets" or "whos" or "defiantly" or "goodnight" or "highschool" or "prefered" && id >= 0) list.Add(new(raw, id, id, -1.5));
            list.Add(new(text, a, b, 0));
            return list;
        }

        if (id >= 0)
        {
            list.Add(new(Case(raw, id, w), id, id, 0));
            if (cap && !start && !upper) return list;                                    // probably a name
            if (upper && !shouting) return list;
            if (Confused.TryGetValue(w, out var others))
                foreach (string o in others)
                {
                    int k = _lex.Find(o);
                    if (k >= 0) list.Add(new(Like(raw, o), k, k, w.Length <= 3 && o.Length <= 3 ? -4.2 : -3.6));
                }
            // a rare word next to a very common look-alike is suspicious
            if (w.Length >= 4 && !w.Contains('\'') && _lex.Log(id) < -6.9 && (_lex.Flags(id) & 1) == 0)
                foreach (var h in _lex.Near(w, 1))
                    if (h.Id != id && _lex.Log(h.Id) > -5) list.Add(new(Like(raw, h.Word), h.Id, h.Id, -Cost(w, h.Word) - 1.2));
            return list;
        }

        // unknown word
        double keep = -1.6;                                                             // on top of the -9 for an unknown word
        if (upper && !shouting) return new() { new(raw, -1, -1, 0) };                    // acronym
        if (cap && !start) keep = 3.4;                                                  // likely a name
        if (w.Length == 2) keep = 3;
        if (w.Length == 1) return new() { new(raw, -1, -1, 0) };
        if (Derived(w)) keep = 2.9;
        list.Add(new(raw, -1, -1, keep));
        int reach = w.Length <= 4 ? 1 : w.Length <= 6 ? 2 : 3;
        foreach (var h in _lex.Near(w, reach))
        {
            if (h.Word.Length == 1) continue;
            double cost = Cost(w, h.Word);
            // three unrelated slips in one word is a different word, not a typo
            if (cost > (h.Distance >= 3 ? w.Length >= 9 ? 7.1 : w.Length == 8 ? 6.0 : 5.2 : 6.6)) continue;
            if (h.Distance >= 2 && w.Length <= 7 && cost > 5.0) cost += 0.8;
            if ((_lex.Flags(h.Id) & 1) != 0) cost += 0.7;
            list.Add(new(Case(Like(raw, h.Word), h.Id, h.Word), h.Id, h.Id, -cost));
        }
        // re+ching: a very common word one small slip away beats a made-up compound
        if (keep == 2.9 && list.Any(c => c.First >= 0 && c.Score >= -2.3 && _lex.Log(c.First) > -5.2)) list[0] = list[0] with { Score = 0.5 };
        // imidatly: many letters missing, but it sounds the same
        if (list.Count == 1 && w.Length >= 8 && keep < 0)
            foreach (var h in _lex.Near(w, 4))
                if (_lex.Log(h.Id) > -5.6 && (_lex.Flags(h.Id) & 1) == 0 && h.Word[0] == w[0] && h.Word.Length > w.Length && Phonetic(w) == Phonetic(h.Word)) list.Add(new(Like(raw, h.Word), h.Id, h.Id, -4));
        // localy, familys
        if (w.Length > 4 && w.EndsWith("ly")) Ending(w[..^2] + "lly"); else if (w.Length > 4 && w.EndsWith("y")) Ending(w[..^1] + "ly");
        if (w.Length > 4 && w.EndsWith("ys")) Ending(w[..^2] + "ies");
        void Ending(string x) { if (_lex.Find(x) is >= 0 and var k) list.Add(new(Like(raw, x), k, k, -0.3)); }
        // two words run together
        for (int i = 1; i < w.Length; i++)
        {
            int a = _lex.Find(w.AsSpan(0, i)), b = _lex.Find(w.AsSpan(i));
            if (a < 0 || b < 0 || i == 1 && w[0] is not ('a' or 'i') || w.Length - i == 1) continue;
            if (_w.Pair(a, b) is not double p) continue;
            list.Add(new(Like(raw, w[..i]) + " " + w[i..], a, b, p - _lex.Log(a) - 2.9));
        }
        return list.OrderByDescending(c => c.Score + (c.First >= 0 ? _lex.Log(c.First) : -9)).Take(14).ToList();
    }

    // ---------- error model ----------

    private const string Rows = "qwertyuiop|asdfghjkl;|zxcvbnm,./";
    private static readonly bool[,] Near = Adjacent();
    private static bool[,] Adjacent()
    {
        var t = new bool[128, 128]; var rows = Rows.Split('|');
        for (int r = 0; r < 3; r++) for (int c = 0; c < rows[r].Length; c++)
                for (int r2 = Math.Max(0, r - 1); r2 <= Math.Min(2, r + 1); r2++) for (int c2 = 0; c2 < rows[r2].Length; c2++)
                    {
                        double dx = c + r * 0.4 - (c2 + r2 * 0.4);
                        if (Math.Abs(dx) <= 1.05 && (r != r2 || c != c2)) t[rows[r][c], rows[r2][c2]] = true;
                    }
        return t;
    }
    private static bool Vowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u' or 'y';
    private static bool Sound(char a, char b) => (a, b) is ('c', 's') or ('s', 'c') or ('c', 'k') or ('k', 'c') or ('s', 'z') or ('z', 's') or ('f', 'v') or ('v', 'f')
        or ('g', 'j') or ('j', 'g') or ('q', 'k') or ('k', 'q') or ('d', 't') or ('t', 'd') or ('m', 'n') or ('n', 'm') or ('w', 'v') or ('v', 'w') or ('x', 'c') or ('c', 'x');

    /// <summary>-log10 of the chance that the intended word is typed this way.</summary>
    internal static double Cost(string typed, string meant)
    {
        int n = typed.Length, m = meant.Length;
        var d = new double[n + 1, m + 1];
        for (int i = 1; i <= n; i++) d[i, 0] = d[i - 1, 0] + 3.0;
        for (int j = 1; j <= m; j++) d[0, j] = d[0, j - 1] + 3.0;
        for (int i = 1; i <= n; i++)
            for (int j = 1; j <= m; j++)
            {
                char a = typed[i - 1], b = meant[j - 1];
                double sub = a == b ? 0 : Vowel(a) && Vowel(b) ? 2.0 : Sound(a, b) ? 2.3 : a < 128 && b < 128 && Near[a, b] ? 2.6 : 3.5;
                double extra = i > 1 && typed[i - 2] == a ? 1.6 : Vowel(a) ? 2.5 : 2.8;                 // a letter too many
                double miss = b == '\'' ? 0.6 : j > 1 && meant[j - 2] == b ? 1.5 : Vowel(b) ? 2.2 : b == 'h' ? 2.1 : 2.6;   // a letter left out
                double v = Math.Min(d[i - 1, j - 1] + sub, Math.Min(d[i - 1, j] + extra, d[i, j - 1] + miss));
                if (i > 1 && j > 1 && a == meant[j - 2] && typed[i - 2] == b && a != b) v = Math.Min(v, d[i - 2, j - 2] + 1.9);
                d[i, j] = v;
            }
        double cost = d[n, m];
        if (typed[0] != meant[0]) cost += 0.9;
        if (cost > 3 && Phonetic(typed) == Phonetic(meant)) cost = 1.8 + (cost - 1.8) * 0.55;
        return cost;
    }

    /// <summary>A rough "sounds like" key.</summary>
    private static string Phonetic(string w)
    {
        w = w.Replace("tion", "Sn").Replace("sion", "Sn").Replace("cian", "Sn").Replace("ph", "f").Replace("ght", "t").Replace("gh", "").Replace("ck", "k").Replace("sch", "sk")
             .Replace("sh", "S").Replace("ch", "C").Replace("tch", "C").Replace("dge", "j").Replace("kn", "n").Replace("wr", "r").Replace("wh", "w").Replace("qu", "kw").Replace("x", "ks");
        var sb = new StringBuilder();
        for (int i = 0; i < w.Length; i++)
        {
            char c = w[i];
            if (c == 'c') c = i + 1 < w.Length && w[i + 1] is 'e' or 'i' or 'y' ? 's' : 'k';
            if (c == 'z') c = 's';
            if (c == 'q') c = 'k';
            if (Vowel(c) || c == 'h') { if (i == 0) sb.Append('a'); continue; }
            if (sb.Length == 0 || sb[^1] != c) sb.Append(c);
        }
        return sb.ToString();
    }

    // ---------- capitals ----------

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Gives the replacement the capitals of what was typed.</summary>
    private static string Like(string raw, string word) =>
        raw.Length > 1 && raw.All(c => !char.IsLower(c)) ? word.ToUpperInvariant() : char.IsUpper(raw[0]) ? Capital(word) : word;

    // the word list only knows these as abbreviations
    private static readonly HashSet<string> Initial = new("sam ira dec apr".Split(' ')), Plain = new("hm et de dat se di un ot od aa bo bs gi ie pe nd ap rv ing ko ba va wa wi il ri ar bb mc sa ss bp br ma la ps bc".Split(' '));

    /// <summary>The dictionary's own capitals (London, GitHub), when the text has none.</summary>
    private string Case(string raw, int id, string lower)
    {
        if (lower == "i" || lower.StartsWith("i'")) return Capital(raw);
        if (Initial.Contains(lower)) return _o.Capitals ? Capital(raw) : raw;
        if (Plain.Contains(lower)) return raw;
        int f = _lex.Flags(id);
        if ((f & 3) == 0 || !_o.Capitals) return raw;
        if (raw.Length > 1 && raw.All(c => !char.IsLower(c))) return raw;
        return (f & 2) != 0 ? _lex.Display(id) ?? raw : Capital(raw);
    }

    private static readonly Regex SentenceStart = new(@"(?<=^[\s""'“(\-•*]*|(?<!\b(?:e\.g|i\.e|etc|vs|mr|mrs|ms|dr|no|st|approx)|\.\.)[.!?][""'”)]*\s+[""'“(]?)[a-z][a-z']*(?![A-Za-z'’]|[-.(\[=\\/@_][\w(\[])", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Multiline);

    private string Shape(string s)
    {
        s = Regex.Replace(s, @"(?<=[A-Za-z0-9\uE000-\uF8FF)])[ \t]+(?=[,;!?](?:\s|$)|[.:](?:\s|$))", "");       // hello , world
        s = Regex.Replace(s, @"(?<=[a-z]),(?=[A-Za-z])", ", ");
        s = Regex.Replace(s, @"(?<=[a-z]{2})([!?])(?=[A-Za-z])", "$1 ");
        s = Regex.Replace(s, @"(?<=\S) {2,}(?=\S)", " ");
        s = Regex.Replace(s, @"\bi\b(?=['’](?:m|ve|ll|d)\b|\s|[,!?]|$)(?<![.\-]i)(?!\.e)", "I");
        if (_o.Capitals) s = SentenceStart.Replace(s, m => m.Value.Any(char.IsUpper) ? m.Value : Capital(m.Value));
        return s;
    }
}
