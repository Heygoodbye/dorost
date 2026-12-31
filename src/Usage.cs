using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Dorost;

/// <summary>One grammar change and the reason shown to the user.</summary>
public readonly record struct Note(string Old, string New, string Why);

/// <summary>Grammar rules that know the forms of English verbs and nouns: tense, agreement, number, articles, prepositions, question order.</summary>
public static partial class Usage
{
    private sealed record Verb(string Base, string S, string Past, string Done, string Ing, bool Noun);
    private static readonly Dictionary<string, Verb> Bases = new(), Ss = new(), Pasts = new(), Dones = new(), Ings = new();
    private static readonly Dictionary<string, string> Plural = new(), Single = new();
    private static readonly HashSet<string> Adjectives = new();
    private static readonly List<(Regex Rx, Func<Match, string?> With, string Why)> Rules = new();
    [ThreadStatic] private static string _text;

    static Usage()
    {
        using var r = new StreamReader(typeof(Usage).Assembly.GetManifestResourceStream("forms.tsv")!);
        while (r.ReadLine() is { } l)
        {
            var p = l.Split('\t');
            if (p[0] == "v") { var v = new Verb(p[1], p[2], p[3], p[4], p[5], p[6] == "n"); Bases.TryAdd(v.Base, v); Ss.TryAdd(v.S, v); Pasts.TryAdd(v.Past, v); Dones.TryAdd(v.Done, v); Ings.TryAdd(v.Ing, v); }
            else if (p[0] == "n") { Plural.TryAdd(p[1], p[2]); Single.TryAdd(p[2], p[1]); }
            else Adjectives.Add(p[1]);
        }
        _text = ""; Build();
    }

    // ---------- helpers ----------

    private static string G(Match m, int i) => m.Groups[i].Value;
    private static string L(Match m, int i) => m.Groups[i].Value.ToLowerInvariant();
    private static bool Before(Match m, string p) => Regex.IsMatch(_text[..m.Index], "(?:" + p + @")\s*$", RegexOptions.IgnoreCase);
    private static string Rest(Match m) => _text[(m.Index + m.Length)..];
    private static void Add(string why, string p, Func<Match, string?> with) => Rules.Add((new Regex(@"\b(?:" + p + @")(?![\w'’-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), with, why));
    private static void Add(string why, string p, string with) => Add(why, p, m => m.Result(with));

    private const string Adv = @"((?:always |never |often |usually |sometimes |also |really |still |just |only |already |almost |probably |actually |even )?)";
    /// <summary>The subject opens a clause, so the verb after it is its own.</summary>
    private const string Clause = @"(?<=^|\n|[.!?,;:(""“]\s*|\b(?:because|but|so|and|when|if|while|think|know|hope|believe|say|said|says|sure|since|although|though|where|why|how|yesterday|today|now|then|that|which|maybe|sometimes|usually|week|month|year|night|morning|evening|ago) )";
    private const string Function = @"(?=\s*$|\s*[.,!?;:)\n]| (?:in|on|at|and|or|but|to|for|from|with|that|who|which|is|are|was|were|have|has|will|can|i|you|we|they|he|she|it|here|there|now|today|yesterday|tomorrow|by|because|when|before|after|ago|about|near|every|so|if|of|per|this|last|next|since|during|left|then|than|without|where|into|only|too|also|again|together|please|each)\b)";
    private const string People = "brother|sister|mother|father|mom|dad|friend|boss|teacher|wife|husband|son|daughter|cousin|uncle|aunt|neighbor|neighbour|colleague|manager|roommate|girlfriend|boyfriend|doctor|student";
    private const string Jobs = "student|teacher|doctor|engineer|programmer|developer|designer|nurse|lawyer|driver|manager|freelancer|writer|artist|accountant|architect|dentist|chef|cook|waiter|musician|singer|actor|actress|athlete|coach|trainer|journalist|scientist|photographer|beginner|gamer|streamer|youtuber|web developer|software engineer|software developer|graphic designer|student too|farmer|pilot|mechanic|electrician|soldier|businessman|vegetarian|vegan|foreigner|tourist|liar|genius|human";
    private const string Numbers = "two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|twenty|thirty|fifty|many|several|these|those|a few|few|so many|too many|how many";
    private const string Days = "monday|tuesday|wednesday|thursday|friday|saturday|sunday";
    private const string Months = "january|february|april|june|july|august|september|october|november|december";
    private const string PastTime = @"\b(?:yesterday|last (?:night|week|month|year|summer|winter|weekend|" + Days + @")|(?:\d+|a|an|two|three|four|five|six|few|many|several) (?:minutes?|hours?|days?|weeks?|months?|years?) ago)\b";
    private const string Aux = @"(?:can|could|will|would|should|must|might)";
    private const string Neg = @"(?:ca|could|wo|would|should|must|might|do|does|did)n['’]t|cannot|(?:can|could|will|would|should|must|might|may|do|does|did) not";

    private static readonly HashSet<string> Mass = new("money information water time work music love help fun food homework traffic advice knowledge news stuff sugar milk coffee tea rice bread experience research progress".Split(' '));
    private static readonly HashSet<string> Same = new("are am is was were familiar percent million billion thousand hundred dozen pm am px gb mb kb kg km cm mm ms fps hz more other others people fish sheep series species aircraft data half third quarter first second last such way kind sort type much different good new old big small".Split(' '));
    private static readonly HashSet<string> Mind = new("think know believe hope guess remember want mean like love need see hear say feel wonder suppose understand have agree read put let cut hit set cost hurt shut quit thank swear bet promise wish appreciate recommend suggest".Split(' '));

    private static string An(string w) => Regex.IsMatch(w, @"^(?:hour|honest|honou?r|heir|sms|mp|[aeiou](?!ni[^mn]|se|ne\b|nce\b|ur|uro))", RegexOptions.IgnoreCase) ? "an" : "a";

    /// <summary>The bare form of a verb typed in another form, or null if it is bare or not clearly a verb.</summary>
    private static string? Bare(string w, bool nounsToo = false)
    {
        if (Pasts.TryGetValue(w, out var p) && p.Past != p.Base && (!Bases.ContainsKey(w) || w is "saw" or "left" or "found" or "felt") && w is not ("left" or "lit") | nounsToo) return p.Base;
        if (Ss.TryGetValue(w, out var s) && (!s.Noun || nounsToo) && !Bases.ContainsKey(w)) return s.Base;
        return Dones.TryGetValue(w, out var d) && d.Done != d.Base && !Bases.ContainsKey(w) && nounsToo ? d.Base : null;
    }

    private static bool PlainVerb(string w, out Verb v) => Bases.TryGetValue(w, out v!) && !(Pasts.TryGetValue(w, out var q) && q.Base != w);

    /// <summary>An object follows, so the word is a verb and not a noun.</summary>
    private static bool Object(Match m) => Regex.IsMatch(Rest(m), @"^ (?:me|you|him|her|it|us|them|the|a|an|my|your|his|our|their|this|that|all)\b", RegexOptions.IgnoreCase);

    private static void Build()
    {
        First();
        // ---------- verb forms ----------
        Add("بعد از فعل کمکی منفی، شکل ساده‌ی فعل میاد", "(" + Neg + ") " + Adv + "([a-z]+)", m => Bare(L(m, 3), true) is { } b ? $"{G(m, 1)} {G(m, 2)}{b}" : null);
        Add("بعد از can، will و مثل این‌ها شکل ساده‌ی فعل میاد", "(i|you|he|she|it|we|they) (" + Aux + ") " + Adv + "([a-z]+)", m => Bare(L(m, 4), true) is { } b ? $"{G(m, 1)} {G(m, 2)} {G(m, 3)}{b}" : null);
        Add("با did و does خود فعل ساده می‌مونه", "(did|does|do) (i|you|he|she|it|we|they|your [a-z]+|his [a-z]+|her [a-z]+|my [a-z]+) ([a-z]+)", m => !Before(m, @"\b(?:i|you|we|they|he|she|it|to|not)") && Bare(L(m, 3), L(m, 1) != "do" && Regex.IsMatch(L(m, 2), "^(?:i|you|he|she|it|we|they)$")) is { } b && L(m, 3) is not "left" ? $"{G(m, 1)} {G(m, 2)} {b}" : null);
        Add("بعد از to شکل ساده‌ی فعل میاد", "(want|wants|wanted|need|needs|needed|have|has|had|going|like|likes|try|tried|trying|decided|able|forgot|plan|planning|hope|ready|used|how|learn|started|love|loves) to ([a-z]+)", m => Bare(L(m, 2), L(m, 1) is "how" or "want" or "wants" or "wanted" or "try" or "able") is { } b && b != "leave" ? $"{G(m, 1)} to {b}" : null);
        Add("بعد از have و has شکل سوم فعل میاد", @"(i|you|he|she|it|we|they|you['’]ve|i['’]ve|we['’]ve|they['’]ve|never|ever|already) ?(have|has|haven['’]t|hasn['’]t|had|hadn['’]t|) ?((?:never |ever |already |just |not |always |recently )?)([a-z]+)", m =>
        {
            string a = L(m, 2), subject = L(m, 1), w = L(m, 4);
            if (a == "" && !subject.EndsWith("ve") || w.Length < 2) return null;
            if (a == "" && !(subject.Contains('\'') || subject.Contains('’'))) return null;
            string done;
            if (Pasts.TryGetValue(w, out var p) && p.Done != p.Past && !(Bases.TryGetValue(w, out _) && w != "saw")) done = p.Done;
            else if (PlainVerb(w, out var v) && v.Done != w && (!v.Noun && !Adjectives.Contains(w) && !Plural.ContainsKey(w) || a != "" && Object(m) && w is not ("help" or "need" or "lunch"))) done = v.Done;
            else return null;
            if (a.StartsWith("had") && w == "better") return null;
            return m.Value[..^w.Length] + done;
        });
        Add("بعد از am، is و are فعل ing می‌گیره", @"(i am|i['’]m|he is|he['’]s|she is|she['’]s|we are|we['’]re|they are|they['’]re|you are|you['’]re) ((?:not |now |still |just |always )?)([a-z]+)", m =>
        {
            string w = L(m, 3);
            if (!PlainVerb(w, out var v) || v.Done == w || w is "live" or "agree") { if (w != "live") return null; string who = Regex.Match(G(m, 1), "^[A-Za-z]+").Value; return L(m, 2) != "" ? null : who + (who.ToLowerInvariant() is "he" or "she" ? " lives" : " live"); }
            return v.Noun && !(w is "work" or "study" or "talk" or "cook" or "watch" or "wait" or "look" or "play") || Adjectives.Contains(w) && w is not "study" ? null : $"{G(m, 1)} {G(m, 2)}{v.Ing}";
        });

        // ---------- past time ----------
        Add("زمان جمله گذشته‌ست، پس فعل هم گذشته می‌شه", Clause + "(i|you|he|she|we|they|it) " + Adv + "([a-z]+)", m =>
        {
            string w = L(m, 3); string sentence = Sentence(m);
            if (!Regex.IsMatch(sentence, PastTime, RegexOptions.IgnoreCase) || Regex.IsMatch(sentence, @"\b(?:since|used to|every)\b", RegexOptions.IgnoreCase)) return null;
            if (w is "am" or "is") return $"{G(m, 1)} {G(m, 2)}was"; if (w == "are") return $"{G(m, 1)} {G(m, 2)}were";
            if (w is "have" or "has") return Regex.IsMatch(Rest(m), @"^ (?:a|an|the|no|some|to|lunch|dinner|breakfast|fun)\b", RegexOptions.IgnoreCase) ? $"{G(m, 1)} {G(m, 2)}had" : null;
            if (Mind.Contains(w)) return null;
            if (PlainVerb(w, out var v) || Ss.TryGetValue(w, out v!)) return v.Past != w ? $"{G(m, 1)} {G(m, 2)}{v.Past}" : null;
            return null;
        });
        Add("کاری که از قبل شروع شده و ادامه داره با have میاد", "(i|we|they|you) (live|work|study|know)( [^.!?\n]{0,30}?)? since", m => $"{G(m, 1)} have {Dones2(L(m, 2))}{G(m, 3)} since");

        Add("زمان جمله گذشته‌ست، پس did میاد", "(i|you|he|she|it|we|they|(?:my|your|his|her|our|their) (?:" + People + ")s?) (don['’]t|doesn['’]t) ([a-z]+)", m => Regex.IsMatch(Sentence(m), PastTime, RegexOptions.IgnoreCase) && Bases.TryGetValue(L(m, 3), out var v) && !Mind.Contains(v.Base) ? $"{G(m, 1)} didn't {v.Base}" : null);
        Add("با he و she، فعل is میاد", Clause + "(he|she) are", "$1 is");

        // ---------- agreement ----------
        Add("فاعل سوم‌شخص مفرده، پس فعل s می‌گیره", Clause + "(he|she|it) " + Adv + "([a-z]+)", m => Bases.TryGetValue(L(m, 3), out var v) && v.Past != v.Base && !(Pasts.TryGetValue(L(m, 3), out _)) && !(Dones.TryGetValue(L(m, 3), out _)) && !Regex.IsMatch(Sentence(m), @"\b(?:suggest|recommend|insist|demand|require|important|essential|necessary|did|does|let|make|makes|made|help)\b", RegexOptions.IgnoreCase) ? $"{G(m, 1)} {G(m, 2)}{v.S}" : null);
        Add("فاعل جمعه یا I/you، پس فعل s نمی‌گیره", Clause + "(i|you|we|they) " + Adv + "([a-z]+)", m => Ss.TryGetValue(L(m, 3), out var v) && !Bases.ContainsKey(L(m, 3)) && !Folk.Contains(L(m, 3)) && !(Single.ContainsKey(L(m, 3)) && Regex.IsMatch(Rest(m), @"^ (?:are|were|should|can|could|will|would|have|need|want|must|do|don|did|always|never|all|who|really|know|like)\b", RegexOptions.IgnoreCase)) ? $"{G(m, 1)} {G(m, 2)}{v.Base}" : null);
        Add("فاعل مفرده، پس فعل s می‌گیره", "(my|his|her|your|our|their) (" + People + ") " + Adv + "(do|don['’]t|have|are|were|[a-z]+)", m =>
        {
            string w = L(m, 4); if (Before(m, @"(?-i:\b[A-Z][a-z]+) and|\b(?:does|did|do|can|could|will|would|should|must|let|make|made|(?:my|your|his|her|our|their) [a-z]+ and|i and|help|see|saw|hear|heard|of|if|to|with|for)")) return null;
            string? s = w switch { "are" => "is", "were" => "was", "have" => "has", "do" => "does", "don't" or "don’t" => "doesn't", _ => PlainVerb(w, out var v) && !Dones.ContainsKey(w) && w is not ("like" or "back" or "name" or "well" or "party" or "place" or "present") && (!v.Noun || w is "cook" or "watch" or "visit" or "drink" or "travel" or "walk" or "talk" or "call" or "smoke" or "run" or "work" or "live" or "want" or "need" or "love" or "study" or "play" or "help") ? v.S : null };
            return s == null ? null : $"{G(m, 1)} {G(m, 2)} {G(m, 3)}{s}";
        });
        Add("people جمعه", "(people|children) (is|was|has|does|doesn['’]t|goes|thinks|wants|likes|says|needs|knows)", m => Before(m, @"\b(?:of|one|for|with|the number of)") ? null : G(m, 1) + " " + (L(m, 2) switch { "is" => "are", "was" => "were", "has" => "have", "does" => "do", "doesn't" or "doesn’t" => "don't", var x => Ss.TryGetValue(x, out var v) ? v.Base : x }));
        Add("بعدش جمعه، پس are میاد", @"there (is|was|['’]s) (many|several|two|three|four|five|six|seven|eight|nine|ten|some [a-z]+s|a lot of [a-z]+s|lots of [a-z]+s|\d+ [a-z]+s)", m => L(m, 2).EndsWith("ss") || L(m, 2).EndsWith("news") ? null : $"there {(L(m, 1) == "was" ? "were" : "are")} {G(m, 2)}");
        Add("بعدش مفرده، پس is میاد", "there (are|were) (a|an|one) (?!lot|few|number|couple|bunch|variety|range|hundred|million|thousand|dozen|series|total|ton|handful)([a-z]+)", m => $"there {(L(m, 1) == "were" ? "was" : "is")} {G(m, 2)} {G(m, 3)}");
        Add("فاعل مفرده، پس was میاد", Clause + "(i|he|she|it) were", m => Before(m, @"\b(?:if|wish|as|though|unless|suppose|imagine|than|only)") ? null : Who(m, 1) + " was");
        Add("بعدش جمعه، پس are میاد", "(where|who|how|what) (is|was) ((?:my|your|his|her|our|their|the|these|those) ([a-z]+s|children|people))" + End, m => Single.ContainsKey(L(m, 4)) && L(m, 4) is not "news" || L(m, 4) == "people" ? $"{G(m, 1)} {(L(m, 2) == "is" ? "are" : "were")} {G(m, 3)}" : null);
        Add("برای فرض با if، were درسته", "if i was you", "if I were you");

        // ---------- number ----------
        Add("بعد از عدد و many، اسم جمع میاد", "(" + Numbers + ") ([a-z]+)" + Function, m => L(m, 2) is var w && Plural.TryGetValue(w, out var p) && !Same.Contains(w) && !(Adjectives.Contains(w) && w != "friend") && !Before(m, @"\b(?:part|step|chapter|section|version)") && !(Before(m, @"\b(?:one|of|part|step|chapter|version|to|or|section)") && L(m, 1).Length < 6) ? Mass.Contains(w) ? L(m, 1).EndsWith("many") ? G(m, 1)[..^4] + "much " + G(m, 2) : null : $"{G(m, 1)} {p}" : null);
        Add("بعد از عدد، اسم جمع میاد", @"([2-9]|\d{2,}) (day|week|month|year|hour|minute|second|person|friend|time|dollar|book|car|kid|child|kilometer|question|page|step|word|line|item|file|user)" + Function, m => Before(m, @"[\w.-]+-|\b(?:page|step|line|chapter|version|windows|of)") ? null : $"{G(m, 1)} {Plural.GetValueOrDefault(L(m, 2), G(m, 2) + "s")}");
        Add("بعد از one of، اسم جمع میاد", "(one of (?:my|the|his|her|our|your|their|these|those)(?: best| good| old| close)?) ([a-z]+)", m => (Regex.IsMatch(_text[(m.Index + m.Length)..], "^" + Function, RegexOptions.IgnoreCase) || Regex.Match(Rest(m), "^ ([a-z]+)").Groups[1].Value is { Length: > 0 } nx && !Plural.ContainsKey(nx) && (!Single.ContainsKey(nx) || nx is "lives" or "works" or "needs" or "wants") && (Bases.ContainsKey(nx) || Ss.ContainsKey(nx) || Pasts.ContainsKey(nx) || Aux.Contains(nx))) && !Before(m, @"\b(?:part|step|section|chapter)") && Plural.TryGetValue(L(m, 2), out var p) && !Same.Contains(L(m, 2)) && !Mass.Contains(L(m, 2)) ? $"{G(m, 1)} {p}" : null);
        Add("بعد از every اسم مفرد میاد", "every ([a-z]+s|children|people)", m => L(m, 1) == "people" ? "everyone" : Single.TryGetValue(L(m, 1), out var s) && s != L(m, 1) && L(m, 1) is not ("others" or "news") ? "every " + s : null);
        Add("بعد از a، every و another اسم مفرد میاد", "(a|an|every|another) ([a-z]+s)" + Function, m => Single.TryGetValue(L(m, 2), out var s) && !Bases.ContainsKey(L(m, 2)) && L(m, 2) is not ("news" or "means" or "series" or "species" or "lives" or "leaves" or "times" or "ways" or "hours" or "days" or "weeks" or "months" or "years") | L(m, 1) is "every" ? $"{G(m, 1)} {s}" : null);
        Add("برای جمع these میاد", "this ([a-z]+s|people|children|men|women)" + Function, m => Single.ContainsKey(L(m, 1)) && !Ss.ContainsKey(L(m, 1)) ? "these " + G(m, 1) : null);
        Add("شمارش‌ناپذیره، پس much", "(how |so |too )?many (money|information|water|homework|traffic|advice|knowledge|furniture|work|music|food|sugar|milk|coffee)", m => G(m, 1) + (G(m, 1) == "" && char.IsUpper(m.Value[0]) ? "Much " : "much ") + G(m, 2));
        Add("قابل شمارشه، پس many", "much ([a-z]+)" + Function, m => (Single.ContainsKey(L(m, 1)) || L(m, 1) == "people") && !Ss.ContainsKey(L(m, 1)) && L(m, 1) != "news" ? "many " + G(m, 1) : null);
        Add("این اسم جمع نامنظم داره", "(childs|childrens|mans|womans|peoples|foots|tooths|mouses|sheeps|fishs|persons)(?! ['’])", m => L(m, 1) switch { "childs" or "childrens" => "children", "mans" => "men", "womans" => "women", "peoples" or "persons" => "people", "foots" => "feet", "tooths" => "teeth", "mouses" => "mice", "sheeps" => "sheep", _ => "fish" });
        Add("a lot of درسته", "a lots of", "a lot of");
        Add("every با people نمیاد", "every people", "everyone");

        // ---------- articles ----------
        Add("قبل از شغل و نقش، a یا an لازمه", @"(i am|i['’]m|he is|he['’]s|she is|she['’]s|you are|you['’]re|(?:my|his|her|your|our) (?:" + People + "|name) (?:is|was)|(?:i|he|she) was) (not )?((?:good |bad |great |new |young |professional |university |high school |medical |english )?)(" + Jobs + ")" + Function, m => { string w = G(m, 3) + G(m, 4); return $"{G(m, 1)} {G(m, 2)}{An(w)} {w}"; });
        Add("اسم مفرد قابل شمارش، a یا an می‌خواد", "(i don['’]t have|i didn['’]t have|he doesn['’]t have|she doesn['’]t have|i have|we have|he has|she has|you have|i need|i want|i bought|i got|do you have) ((?:big |small |new |good |bad |nice |quick |little |old )?)(car|dog|cat|question|problem|meeting|job|brother|sister|headache|fever|laptop|house|phone|friend|girlfriend|boyfriend|plan|suggestion|request|idea|exam|appointment|son|daughter|ticket|bike|umbrella|passport|pen|chance|reason|meeting|test)" + Function, m => { string w = G(m, 2) + G(m, 3); return $"{G(m, 1)} {An(w)} {w}"; });
        Add("next و last برای زمان، the نمی‌خواد", "(?<=(?:^|[.!?,] ?|see you |it |him |her |here |there |home |done |work ))the (next|last) (week|month|year|" + Days + ")(?=\\s*[.!?]|\\s*$)", "$1 $2");

        // ---------- prepositions ----------
        Add("با روزهای هفته on میاد", "(?:in|at) ((?:next |last )?)(" + Days + ")(?! (?:morning|night)s? of)", m => G(m, 1) != "" ? G(m, 1) + G(m, 2) : "on " + G(m, 2));
        Add("با next و last حرف اضافه نمیاد", "(?:on|in|at) (next|last) (" + Days + "|week|month|year|night)", m => L(m, 1) == "last" && L(m, 2) == "year" ? null : $"{G(m, 1)} {G(m, 2)}");
        Add("با ماه و سال in میاد", "(?:on|at) (" + Months + @"|(?:19|20)\d\d)(?! \d| ?(?:st|nd|rd|th))" + Function, "in $1");
        Add("با ساعت at میاد", "(?:in|on) (\\d{1,2}(?::\\d\\d)? ?(?:o['’]clock|am|pm))", "at $1");
        Add("at night درسته", "in the night", "at night");
        Add("این فعل حرف اضافه لازم داره", "(listen|listens|listened|listening) (music|me|him|her|them|us|this|that|the|a|my|your|podcasts?|songs?)", "$1 to $2");
        Add("wait for درسته", "(wait|waits|waited|waiting) (me|him|her|them|us|you|my|your|the bus|the)", "$1 for $2");
        Add("arrive با at یا in میاد", "(arrive|arrives|arrived|arriving) to", m => $"{G(m, 1)} {(Regex.IsMatch(Rest(m), "^ (?:[A-Z]|the city|the country)") ? "in" : "at")}");
        Add("good at درسته", "(good|bad|great|better|excellent|terrible) in (english|math|maths|cooking|football|sports?|programming|coding|chess|drawing|singing|swimming|writing|speaking|playing|this|it)", "$1 at $2");
        Add("interested in درسته", "interested (?:to|on|at|about|for)", m => "interested in" + "");
        Add("afraid of درسته", "(afraid|scared|proud|tired|jealous|capable) (?:from|by)", "$1 of");
        Add("این فعل حرف اضافه نمی‌خواد", "(enter|entered|reach|reached|contact|contacted|attend|attended|marry|married|discuss|discussed|mention|mentioned|answer|answered|visit|visited) (?:to|with|about)(?= (?:me|him|her|them|us|you|the|my|his|your|it|this|a)\\b)", m => L(m, 1) == "married" ? null : L(m, 1) is "answer" or "answered" && Before(m, @"\b(?:the|an|my|your|no|correct)") ? null : G(m, 1));
        Add("home بدون to میاد", "(go|goes|went|going|come|comes|came|coming|get|got|back|return|returned) to home", "$1 home");
        Add("ask حرف اضافه نمی‌خواد", "(ask|asked|asks|asking) (?:from|of|to) (me|him|her|them|us|you|my|your|his)", "$1 $2");
        Add("tell بدون to میاد", "(tell|tells|told|telling|call|called|calls) to (me|him|her|them|us|you)", "$1 $2");
        Add("say با to میاد؛ برای شخص tell بهتره", "(say|says|said) (me|him|her|them|us)", m => (L(m, 1) switch { "say" => "tell", "says" => "tells", _ => "told" }) + " " + G(m, 2));
        Add("depend on درسته", "(depend|depends|depended|depending) (?:to|of|from)", "$1 on");
        Add("participate in درسته", "(participate|participated|participating|participates) (?:to|at|on)", "$1 in");
        Add("consist of درسته", "(consist|consists|consisted) (?:from|by|in)", "$1 of");
        Add("on my own درسته", "by (my|your|his|her|our|their) own(?= *(?:[.!?,]|$))", "on $1 own");
        Add("despite بدون of میاد", "despite of", "despite");
        Add("شکل درستش اینه", "(?:in|with|on) (?:the )?other hand", "on the other hand");
        Add("شکل درستش اینه", "according with", "according to");
        Add("شکل درستش اینه", "in the same time", "at the same time");
        Add("شکل درستش اینه", "in my idea", "in my opinion");

        // ---------- to / ing ----------
        Add("بعد از این فعل ing میاد", "(enjoy|enjoys|enjoyed|avoid|avoided|finish|finished|keep|kept|suggest|suggested|quit|mind|miss|practice) (?:to )([a-z]+)", m => Bases.TryGetValue(L(m, 2), out var v) ? $"{G(m, 1)} {v.Ing}" : null);
        Add("بعد از حرف اضافه، فعل ing می‌گیره", "(interested in|good at|bad at|tired of|afraid of|thinking about|think about|thanks for|thank you for|sorry for|instead of|without|looking forward to|look forward to|used to be good at|excited about|talk about) ((?:not )?)([a-z]+)", m => L(m, 3) is "wait" or "live" && L(m, 2) == "" ? $"{G(m, 1)} {Bases[L(m, 3)].Ing}" : PlainVerb(L(m, 3), out var v) && !v.Noun && !Adjectives.Contains(v.Base) && !Plural.ContainsKey(v.Base) || PlainVerb(L(m, 3), out v!) && Object(m) || L(m, 1).StartsWith("look") && Bases.TryGetValue(L(m, 3), out v!) && v.Base is "work" or "talk" or "visit" ? $"{G(m, 1)} {G(m, 2)}{v.Ing}" : null);
        Add("بعد از want و need، to لازمه", "(want|wants|wanted|need|needs|needed|decided|hope|plan|try|tried|would like) ([a-z]+)", m => PlainVerb(L(m, 2), out var v) && !Before(m, @"\b(?:the|a|no|any|my|your|his|her)") && (!v.Noun && !Adjectives.Contains(v.Base) && !Plural.ContainsKey(v.Base) || v.Base is "go") && v.Base is not ("let" or "please" or "make" or "further") ? $"{G(m, 1)} to {G(m, 2)}" : null);
        Add("بعد از let و make، فعل بدون to میاد", "(let|let['’]s|lets|make|makes|made) (me|him|her|us|them|it|you) to ([a-z]+)", m => Bases.ContainsKey(L(m, 3)) ? $"{G(m, 1)} {G(m, 2)} {G(m, 3)}" : null);
        Add("بعد از want، شخص و to میاد", "(want|wants|wanted) that (you|he|she|they|we) ([a-z]+)", m => (Bases.TryGetValue(L(m, 3), out var v) || Ss.TryGetValue(L(m, 3), out v!)) ? $"{G(m, 1)} {(L(m, 2) switch { "he" => "him", "she" => "her", "they" => "them", "we" => "us", var x => x })} to {v.Base}" : null);
        Add("بعد از for، to نمیاد", "for to ([a-z]+)", m => Bases.ContainsKey(L(m, 1)) ? "to " + G(m, 1) : null);

        // ---------- question order ----------
        Add("توی سؤال، فعل کمکی قبل از فاعل میاد", @"(?<=^|\n|[.!?] )(what|where|when|why|who|how) (you|they|we|he|she|it|i) (are|is|am|were|was|can|will|should)((?: not)?(?: [\w']+){0,8}) ?\?", m => L(m, 4).Contains(" is ") || L(m, 4).Contains(" are ") ? null : $"{G(m, 1)} {(L(m, 3) == "am" ? "am" : L(m, 3))} {(L(m, 2) == "i" ? "I" : L(m, 2))}{G(m, 4)}?");
        Add("سؤال با do و does و did ساخته می‌شه", @"(?<=^|\n|[.!?] )(what|where|when|why|how) (you|they|we|i|he|she|it) ([a-z]+)((?: [\w']+){0,8}) ?\?", m =>
        {
            string w = L(m, 3), who = L(m, 2) == "i" ? "I" : L(m, 2);
            if (w is "are" or "is" or "can" or "will" || Aux.Contains(w)) return null;
            if (Pasts.TryGetValue(w, out var p) && p.Past != p.Base) return $"{G(m, 1)} did {who} {p.Base}{G(m, 4)}?";
            if (Ss.TryGetValue(w, out var s)) return $"{G(m, 1)} does {who} {s.Base}{G(m, 4)}?";
            return Bases.ContainsKey(w) && !Regex.IsMatch(G(m, 4), @"\b(?:is|are|do|does)\b") ? $"{G(m, 1)} {(who is "he" or "she" or "it" ? "does" : "do")} {who} {w}{G(m, 4)}?" : null;
        });
        Add("توی سؤال، don't قبل از فاعل میاد", @"(?<=^|\n|[.!?] )why (you|they|we|he|she|i) (don['’]t|didn['’]t|doesn['’]t|can['’]t|aren['’]t|isn['’]t)", m => $"why {L(m, 2)} {(L(m, 1) == "i" ? "I" : L(m, 1))}");
        Add("سؤالِ معنی این‌طوری ساخته می‌شه", @"(?<=^|\n|[.!?] )what (?:does )?means? ([\w' ]{2,30}?) ?\?", "what does $1 mean?");
        Add("بعد از know و tell، ترتیب جمله عادیه", "(know|tell me|understand|remember|wonder|sure) (what|where|when|why|who|how) (is|are|was|were) (he|she|it|they|you|this|that)(?= *[.,!?]|$)", "$1 $2 $4 $3");

        Add("بعد از to شکل ساده‌ی فعل میاد", "(want|wants|wanted|need|needs|needed|decided|have|has|had|hope|hopes|plan|try|tried|like|love|able|ready|how|supposed) to ([a-z]+ing)", m => Ings.TryGetValue(L(m, 2), out var v) && v.Base != L(m, 2) && !Bases.ContainsKey(L(m, 2)) ? $"{G(m, 1)} to {v.Base}" : null);
        Add("nobody و everyone مفردن، پس فعل s می‌گیره", Clause + "(nobody|everybody|everyone|somebody|someone|no one) " + Adv + "([a-z]+)", m => PlainVerb(L(m, 3), out var v) && v.Past != v.Base && !Dones.ContainsKey(L(m, 3)) ? $"{G(m, 1)} {G(m, 2)}{v.S}" : null);
        Add("فاعل جمعه", Clause + "(my|his|her|your|our|their|these|those) ([a-z]+s) (is|was|has|isn['’]t|wasn['’]t|doesn['’]t)", m => Single.TryGetValue(L(m, 2), out var one) && one != L(m, 2) && L(m, 2) is not ("news" or "boss") && !Before(m, @"\b(?:one of|and)") ? $"{G(m, 1)} {G(m, 2)} " + (L(m, 3).Replace('’', '\'') switch { "is" => "are", "was" => "were", "has" => "have", "isn't" => "aren't", "wasn't" => "weren't", _ => "don't" }) : null);
        Add("think با about میاد", "(thinking|think) to ([a-z]+)", m => Bases.TryGetValue(L(m, 2), out var v) && Before(m, @"\b(?:am|is|are|was|were|['’]m|['’]s|['’]re|been)") ? $"{G(m, 1)} about {v.Ing}" : null);
        Add("اسم مفرد قابل شمارش، a می‌خواد", "when (i|he|she) was (child|kid|teenager|baby|student)", "when $1 was a $2");
        Add("فاعل باید I باشه و آخر بیاد", @"(?<=^|\n|[.!?] )(?:me|him|her|them) and (my [a-z]+|[A-Za-z]+) (am|is|are|was|were|go|went|have|want|will|can|do)", m => { string first = Regex.Match(m.Value.ToLowerInvariant(), "^[a-z]+").Value switch { "him" => "he", "her" => "she", "them" => "they", _ => "I" }; string who = L(m, 1) switch { "him" => "he", "her" => "she", "them" => "they", "me" => "I", var x when x.StartsWith("my ") => x, _ => G(m, 1) }; if (who == "I") (who, first) = (first, who); return $"{who} and {first} {(L(m, 2) switch { "am" or "is" => "are", "was" => "were", var x => x })}"; });
        Add("با روزهای هفته on میاد", "(?:in|on|at) the (" + Days + ")(?=\\s*(?:[.,!?]|$))", "on $1");
        Add("برای توصیف فعل، well میاد", "(sleep|slept|speak|speaks|spoke|play|plays|played|work|works|worked|write|writes|sing|sings|drive|drives|cook|cooks|know|understand) ((?:very |really |so |english |french |football |it )*)good(?=\\s*(?:[.,!?]|$| last| yesterday| today| but| and))", "$1 $2well");
        Add("کاری که هنوز ادامه داره با have been میاد", "(i am|i['’]m|we are|we['’]re|they are|he is|she is) ([a-z]+ing)( [^.!?\n]{0,25}?)? (since|for) (\\d+|two|three|four|five|six|many|several) (days|weeks|months|years|hours)(?! ago)", m => { string who = Regex.Match(G(m, 1), "^[A-Za-z]+").Value; return $"{who} {(who.ToLowerInvariant() is "he" or "she" ? "has" : "have")} been {G(m, 2)}{G(m, 3)} for {G(m, 5)} {G(m, 6)}"; });

        // ---------- comparison, doubles, set phrases ----------
        Add("شکل مقایسه‌ایش یه کلمه‌ست", "more (?:(hotter|warmer|taller|shorter|higher|lower|nicer|harder|richer|longer|slower|warmer|colder|safer)|(good|bad|big|small|fast|cheap|old|young|strong|easy|happy|tall|short|high|low|nice|hard|hot|cold|warm|long|slow|smart|rich|light|thin))(?= (?:than|then|and)|\\s*[.,!?]|$)", m => Before(m, @"\b(?:no|some|any|many|much|one|two)") ? null : m.Groups[1].Success ? G(m, 1) : L(m, 2) switch { "good" => "better", "bad" => "worse", "big" => "bigger", "easy" => "easier", "happy" => "happier", "nice" => "nicer", "hot" => "hotter", "thin" => "thinner", var x => x + "er" });
        Add("شکل عالیش یه کلمه‌ست", "the most (good|bad|big|small|fast|cheap|old|young|strong|easy|happy|tall|high|low|nice|smart|short|long|hot|cold|rich|hard|close|great|warm|funny)", m => "the " + (L(m, 1) switch { "good" => "best", "bad" => "worst", "big" => "biggest", "easy" => "easiest", "happy" => "happiest", "nice" => "nicest", "hot" => "hottest", "close" => "closest", "funny" => "funniest", var x => x + "est" }));
        Add("than بعد از مقایسه میاد", "(better|worse|bigger|smaller|faster|cheaper|older|younger|easier|harder|stronger|taller|longer) (?:from|of|that)(?= (?:me|him|her|them|us|you|my|your|his|this|the other)\\b)", "$1 than");
        Add("دو تا منفی پشت‌سرهم معنی رو برعکس می‌کنه", @"((?:do|does|did|ca|wo|have|has|is|was)n['’]t ((?:[a-z]+ ){0,2}))(nothing|nobody|nowhere|no one|never)", m => Regex.IsMatch(G(m, 2), @"\b(?:is|that|but|and|if)\b") ? null : G(m, 1) + (L(m, 3) switch { "nothing" => "anything", "nobody" => "anybody", "nowhere" => "anywhere", "no one" => "anyone", _ => "ever" }));
        Add("با if و when برای آینده، زمان حال میاد", "(if|when) (i|you|we|they|he|she|it) will (?!you|not|be able)([a-z]+)", m => L(m, 3) == "have" && Regex.IsMatch(Rest(m), @"^ (?:been|done|\w+ed)\b") || Before(m, @"\b(?:know|wonder|sure|see|tell|say|ask|asked|me|remember|care|matter|matters|doubt|even|question|check)") ? null : m.Value.Contains(" be", StringComparison.OrdinalIgnoreCase) && L(m, 3) == "be" ? $"{G(m, 1)} {G(m, 2)} {(L(m, 2) == "i" ? "am" : L(m, 2) is "he" or "she" or "it" ? "is" : "are")}" : Bases.TryGetValue(L(m, 3), out var v) ? $"{G(m, 1)} {G(m, 2)} {(L(m, 2) is "he" or "she" or "it" ? v.S : v.Base)}" : null);
        Add("متولد شدن مجهوله: was born", "(i|he|she) (?:am |is |have )?born(?= (?:in|on|at))", m => $"{G(m, 1)} was born");
        Add("thank you درسته", "thanks you", "thank you"); Add("thanks for درسته", "thank for", "thanks for"); Add("شکل درستش اینه", "so much thanks", "thanks so much");
        Add("can و able با هم نمیان", "(can|could) able to", m => G(m, 1)); Add("شکل درستش اینه", "(will|should|might) able to", "$1 be able to");
        Add("effect اسمه؛ فعلش affect می‌شه", "(will|would|can|could|may|might|doesn['’]t|didn['’]t|to|not) effect (the|my|your|his|her|our|their|you|me|it|us|them)", "$1 affect $2");
        Add("بعد از این کلمه ویرگول میاد", @"(?<=^|\n|[.!?] )(however|therefore|unfortunately|moreover|furthermore|finally|actually|honestly|in my opinion|for example|on the other hand)(?= (?:i|you|he|she|it|we|they|the|this|that|there|my)\b)", m => G(m, 1) + ",");
        Add("بعد از if و when دوم جمله ویرگول می‌خواد", @"(?<=^|\n|[.!?] )(if you (?:want|need|have|like) [\w ]{2,25}?) (please|let me know|tell me|call me)", "$1, $2");
        Add("جمله‌ی سؤالی علامت سؤال می‌خواد", @"(?<=^|\n|[.!?] )((?:what|where|when|why|how|who) (?:is|are|do|does|did|can|could|will|would|should|was|were|have|has) (?:you|he|she|it|we|they|i|this|that|your|my)(?: [\w'’]+){0,9})(?=\s*(?:\n|$))", m => Regex.IsMatch(G(m, 1), @" i (?:was|am|had)\b", RegexOptions.IgnoreCase) ? null : G(m, 1) + "?");
        Add("جمله‌ی سؤالی علامت سؤال می‌خواد", @"(?<=^|\n|[.!?] )((?:are|do|does|did|can|could|would|have|is|will) (?:you|he|she|they|we|it)(?: [\w'’]+){1,10})(?=\s*(?:\n|$))", m => G(m, 1) + "?");
        Last();
    }

    private static string Dones2(string v) => v switch { "live" => "lived", "work" => "worked", "study" => "studied", _ => "known" };

    private static string Sentence(Match m)
    {
        int a = _text.LastIndexOfAny(new[] { '.', '!', '?', '\n' }, Math.Max(0, m.Index - 1)) + 1, b = _text.IndexOfAny(new[] { '.', '!', '?', '\n' }, m.Index);
        return _text[Math.Min(a, m.Index)..(b < 0 ? _text.Length : b)];
    }

    public static string Apply(string s, List<Note> notes)
    {
        foreach (var (rx, with, why) in Rules)
        {
            _text = s;
            s = rx.Replace(s, m =>
            {
                if (with(m) is not { } n || n == m.Value) return m.Value;
                if (m.Value.Length > 0 && char.IsUpper(m.Value[0]) && n.Length > 0) n = char.ToUpperInvariant(n[0]) + n[1..];
                if (n == m.Value) return n;
                notes.Add(new Note(m.Value, n, why));
                return n;
            });
        }
        return s;
    }
}
