using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Dorost;

/// <summary>Persian letters, half-spaces, spelling and punctuation, plus Finglish to Persian.</summary>
public sealed class Persian
{
    private const char Z = '\u200c';
    private readonly Lexicon _lex;
    private readonly Options _o;
    public Persian(Words w, Options o) { _lex = w.Fa; _o = o; }

    private static readonly Dictionary<string, string> Slips = (
        "خاهش خواهش|خاهشا خواهشاً|خاستم خواستم|میخاستم می‌خواستم|میخام می‌خوام|میخاد می‌خواد|میخای می‌خوای|میخان می‌خوان|نمیخام نمی‌خوام|نمیخاد نمی‌خواد|خاهر خواهر|خاب خواب|" +
        "گزاشتم گذاشتم|گزاشته گذاشته|گزاشت گذاشت|میزارم می‌ذارم|میزاره می‌ذاره|میزارن می‌ذارن|نمیزاره نمی‌ذاره|نمیزارم نمی‌ذارم|بزارم بذارم|بزارید بذارید|بزارین بذارین|بزار بذار|بزاری بذاری|بزاره بذاره|" +
        "لطفن لطفاً|واقن واقعاً|واقعا_ واقعاً|حتما_ حتماً|دوس دوست|امیدوارمم امیدوارم|برنامه‌نویسیی برنامه‌نویسی|محسول محصول|مسعولیت مسئولیت|حتمن حتماً|واقعن واقعاً|مثلن مثلاً|اصلن اصلاً|قبلن قبلاً|فعلن فعلاً|کاملن کاملاً|دقیقن دقیقاً|معمولن معمولاً|تقریبن تقریباً|احتمالن احتمالاً|اتفاقن اتفاقاً|راجبه راجع_به|راجب راجع_به|راجبش راجع_بهش|" +
        "انشالله ان‌شاءالله|انشاالله ان‌شاءالله|ایشالله ایشالا|ماشالله ماشاءالله|متاسفانه متأسفانه|توجیح توجیه|ترجیه ترجیح|حظور حضور|حزور حضور|منتضر منتظر|منتزر منتظر|نضر نظر|نظرو نظر_رو|" +
        "عضیم عظیم|مضخرف مزخرف|مذخرف مزخرف|ضبت ثبت|سبت_نام ثبت‌نام|سپاسگذار سپاسگزار|سپاسگذارم سپاسگزارم|خدمتگذار خدمتگزار|قانونگزار قانون‌گذار|برگذار برگزار|سرمایه‌گزاری سرمایه‌گذاری|" +
        "زرب ضرب|عزیت اذیت|ازیت اذیت|اضیت اذیت|عصبانیی عصبانی|موضف موظف|مواضب مواظب|موازب مواظب|هوصله حوصله|حوسله حوصله|سلاح_دید صلاحدید|صلاحدید صلاحدید|مسلن مثلاً|مصلا مثلاً|طلفظ تلفظ|" +
        "هدف_گزاری هدف‌گذاری|پیشنهات پیشنهاد|پیشنهادد پیشنهاد|اینترنتت اینترنتت|خوشهال خوشحال|خوشحالل خوشحال|ناراهت ناراحت|راهت راحت|صاحبت صحبت|سحبت صحبت|صهبت صحبت|احصاص احساس|احصاس احساس|" +
        "عکث عکس|پیغمبرر پیغمبر|وغتی وقتی|وختی وقتی|وقطی وقتی|هیچ_وقط هیچ‌وقت|اسطفاده استفاده|استفادع استفاده|اصتفاده استفاده|تصادوف تصادف|تصمیمم تصمیمم|قزا غذا|غزا غذا|غضا غذا|قذا غذا|آقای آقای|" +
        "اطاق اتاق|بلیط بلیت|طهران تهران|باطری باتری|مسول مسئول|مسولیت مسئولیت|مسئله مسئله|سوال سؤال")
        .Split('|').Select(p => p.Split(' ')).Where(p => p[0] != p[1] && !p[0].Contains('_')).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.First()[1].Replace('_', ' '));

    static Persian() { Slips.Remove("سوال"); Slips.Remove("راهت"); Slips.Remove("صاحبت"); Slips.Remove("متاسفانه"); Slips.Remove("نظرو"); }

    private const string L = "[ءآأؤإئا-غف-يپچژکگیۀ\u064B-\u0652\u0670\u200c]";
    private static readonly Regex Word = new(L + "+", RegexOptions.Compiled);
    private static readonly Regex Gap = new("(?<a>" + L + "+) +(?<b>" + L + "+)(?!" + L + ")", RegexOptions.Compiled);

    public static bool Letter(char c) => c is >= '\u0620' and <= '\u065F' or >= '\u066E' and <= '\u06D3' or Z or >= '\uFB50' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFC';

    public static string Letters(string s)
    {
        if (s.Any(c => c is >= '\uFB50' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFC')) s = Regex.Replace(s, "[\uFB50-\uFDFF\uFE70-\uFEFC]+", m => m.Value.Normalize(NormalizationForm.FormKC));
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
            sb.Append(c switch { 'ي' or 'ى' => 'ی', 'ك' => 'ک', 'ہ' or 'ە' => 'ه', '\u0640' => '\0', >= '٠' and <= '٩' => (char)(c - '٠' + '۰'), _ => c });
        return sb.Replace("\0", "").ToString();
    }

    /// <summary>The form used as a key in the dictionary.</summary>
    private static string Key(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
            if (c is 'أ' or 'إ') sb.Append('ا'); else if (c is 'ۀ' or 'ة') sb.Append('ه'); else if (c == 'ؤ') sb.Append('و');
            else if (c != Z && c is not (>= '\u064B' and <= '\u0652') and not '\u0670' and not '\u0654') sb.Append(c);
        return sb.ToString();
    }

    private static readonly string[] Endings = "هایمان هایتان هایشان هامون هاتون هاشون هایی هایم هایت هایش های هام هات هاش هاشو هامو هاتو ها ترین تر مان تان شان مون تون شون یم ید ند ام ات اش ای اند ایم اید ان م ت ش ی و ه ن رو س مو تو شو".Split(' ').OrderByDescending(x => x.Length).ToArray();
    private static readonly string[] Plurals = "هایمان هایتان هایشان هامون هاتون هاشون هایی هایم هایت هایش های هاشو هامو هاتو هام هات هاش ها".Split(' ');

    public double Plausible(string word, bool exact = false)
    {
        string k = Key(Letters(word));
        if (k.Length == 0) return -14;
        int id = _lex.Find(k);
        if (id >= 0) return Math.Max(-8, _lex.Log(id));
        if (k.Length == 1) return k == "و" ? -2 : -9;
        double stem = Stem(k);
        if (stem > -99) return Math.Max(-9, stem - 2);
        if (exact) return -14;
        if (Slips.ContainsKey(k)) return -5;
        double near = -12;
        if (k.Length > 3) foreach (var h in _lex.Near(k, 1)) near = Math.Max(near, _lex.Log(h.Id) - Cost(k, h.Word) - 0.5);
        return near;
    }

    private double Stem(string k)
    {
        double best = -100;
        foreach (string e in Endings)
            if (k.Length - e.Length >= 3 && k.EndsWith(e, StringComparison.Ordinal) && _lex.Find(k.AsSpan(0, k.Length - e.Length)) is >= 0 and var id) best = Math.Max(best, _lex.Log(id));
        return best;
    }

    public string Fix(string s)
    {
        s = Letters(s);
        s = Word.Replace(s, m => FixWord(m.Value));
        if (_o.Spelling) s = Regex.Replace(s, "(?<!" + L + ")(امید|سپاس|شرم|خوش) +(وارم|واریم|وار|گزارم|گزار|نده|حالم|حال)(?!" + L + ")", m => (m.Groups[1].Value, m.Groups[2].Value) is ("امید", "وارم" or "واریم" or "وار") or ("سپاس", "گزارم" or "گزار") or ("شرم", "نده") or ("خوش", "حالم" or "حال") ? m.Groups[1].Value + m.Groups[2].Value : m.Value);
        if (_o.HalfSpace)
        {
            s = Regex.Replace(s, "(?<!" + L + ")برنامه +(نویسی|نویس|ریزی)(?!" + L + ")", "برنامه" + Z + "$1");
            // each join can enable the next one: "کتاب های م", "نمی خواهم"
            for (int i = 0; i < 2; i++)
                s = Regex.Replace(s, "(?<!" + L + ")(" + L + "+) +(?=(" + L + "+))", m => Join(m.Groups[1].Value, m.Groups[2].Value) ? m.Groups[1].Value.TrimEnd(Z) + Z : m.Value);
        }
        return Punctuation(s);
    }

    private bool Join(string a, string b)
    {
        string x = Key(a), y = Key(b);
        if (x is "می" or "نمی") return y.Length >= 2 && Verb(y);
        if (x.Length < 2 || a.EndsWith(Z)) return false;
        if (Plurals.Contains(y) && y is not ("هام" or "هات" or "هاش")) return _lex.Has(x) && x is not ("این" or "و" or "یا" or "به" or "از" or "با" or "که");
        if (y is "ترین") return _lex.Has(x);
        if (y is "تر") return _lex.Find(x + "تر") is >= 0 and var t && (_lex.Flags(t) & 1) != 0 && x is not ("با" or "دخ" or "چشم" or "هوا" or "لباس" or "موهای" or "خیس");
        if (y is "ی") return x.EndsWith('ه') && _lex.Has(x);
        if (y is "ام" or "ات" or "اش" or "ای" or "اند" or "ایم" or "اید") return x.EndsWith('ه') && (_lex.Find(x + y) is >= 0 and var p && (_lex.Flags(p) & 2) != 0 || _lex.Find(x) is >= 0 and var q && (_lex.Flags(q) & 16) != 0);
        return false;
    }

    private bool Verb(string rest)
    {
        if (rest[0] is 'ا' or 'ی') return false;                                          // میام، میاد
        int id = _lex.Find("می" + rest);
        if (id >= 0 && (_lex.Flags(id) & 3) == 1) return false;                         // میهن، میدان
        int r = _lex.Find(rest);
        if (r >= 0 && (_lex.Flags(r) & 8) != 0) return true;
        if (id >= 0 && (_lex.Flags(id) & 2) != 0) return true;
        return "مهدینی".Contains(rest[^1]) && _lex.Has("نمی" + rest) && (id >= 0 || r >= 0);
    }

    private string FixWord(string raw)
    {
        string k = Key(raw);
        if (k.Length < 2 || _o.Ignored(k)) return raw;
        if (raw.Contains(Z)) return raw.Trim(Z).Length == 0 ? "" : raw;                  // someone cared about it already
        if (_o.Spelling && Slips.TryGetValue(k, out var slip)) return slip;

        int id = _lex.Find(k);
        int f = id >= 0 ? _lex.Flags(id) : 0;
        if ((f & 3) == 1) return raw;
        if (_o.HalfSpace)
        {
            foreach (string p in new[] { "نمی", "می" })
                if (k.Length >= p.Length + 2 && k.StartsWith(p, StringComparison.Ordinal))
                {
                    string rest = k[p.Length..];
                    if (Verb(rest)) return p + Z + rest;
                    break;
                }
            foreach (string e in Plurals)
                if (k.EndsWith(e, StringComparison.Ordinal) && k.Length - e.Length >= 2)
                {
                    string stem = k[..^e.Length]; int n = _lex.Find(stem);
                    if (n >= 0 && (_lex.Flags(n) & 5) == 5 && (stem.Length > 2 || _lex.Log(n) > -4.5)) return raw[..^e.Length] + Z + e;
                }
            if ((f & 2) != 0 && _lex.Display(id) is { } d && raw.Length == k.Length && k.Length > 3) return d;
        }
        if (id >= 0 && (_lex.Log(id) > -6.3 || k.Length < 4) || !_o.Spelling || k.Length < 4 || Stem(k) > -99) return raw;

        // unknown (or suspiciously rare) word: only one clear and common answer is accepted
        double keep = (id >= 0 ? _lex.Log(id) - 0.6 : -9.0) , best = double.NegativeInfinity, second = best; string? word = null;
        foreach (var h in _lex.Near(k, k.Length >= 6 ? 2 : 1))
        {
            if (h.Id == id || h.Word.Length < 3 || (_lex.Flags(h.Id) & 1) == 0 && _lex.Log(h.Id) < -5.3) continue;
            double v = _lex.Log(h.Id) - Cost(k, h.Word);
            if (v > best) { second = best; best = v; word = h.Word; } else if (v > second) second = v;
        }
        if (word == null || best < keep || best - second < 0.5) return raw;
        int w = _lex.Find(word);
        return _lex.Display(w) ?? (word.StartsWith("نمی") && Verb(word[3..]) ? "نمی" + Z + word[3..] : word.StartsWith("می") && word.Length > 4 && Verb(word[2..]) ? "می" + Z + word[2..] : word);
    }

    private static readonly string[] SameSound = { "سصث", "زذضظ", "تط", "حه", "قغ", "اعآ" };
    private static readonly string Keys = "ضصثقفغعهخحجچ|شسیبلاتنمکگ|ظطزرذدپو";
    private static double Cost(string typed, string meant)
    {
        int n = typed.Length, m = meant.Length;
        var d = new double[n + 1, m + 1];
        for (int i = 1; i <= n; i++) d[i, 0] = i * 3.4;
        for (int j = 1; j <= m; j++) d[0, j] = j * 3.4;
        for (int i = 1; i <= n; i++)
            for (int j = 1; j <= m; j++)
            {
                char a = typed[i - 1], b = meant[j - 1];
                double v = d[i - 1, j - 1] + (a == b ? 0 : SameSound.Any(g => g.Contains(a) && g.Contains(b)) ? 1.0 : Side(a, b) ? 2.7 : 3.9);
                v = Math.Min(v, d[i - 1, j] + (i > 1 && typed[i - 2] == a ? 1.4 : 3.2));
                v = Math.Min(v, d[i, j - 1] + (b == 'و' && j > 1 && meant[j - 2] == 'خ' ? 1.2 : 3.0));
                if (i > 1 && j > 1 && a == meant[j - 2] && typed[i - 2] == b && a != b) v = Math.Min(v, d[i - 2, j - 2] + 2.0);
                d[i, j] = v;
            }
        return d[n, m];
    }
    private static bool Side(char a, char b) { int i = Keys.IndexOf(a), j = Keys.IndexOf(b); return i >= 0 && j >= 0 && Math.Abs(i - j) == 1; }

    private static readonly string P = "[" + "ء-غف-يپچژکگی\u200c۰-۹" + "]";
    private static string Punctuation(string s)
    {
        s = Regex.Replace(s, "(?<=" + P + @"[""»)\s]*)\?", "؟");
        s = Regex.Replace(s, "(?<=" + P + @"[""»)]* *),(?!\d)", "،");
        s = Regex.Replace(s, "(?<=" + P + @"[""»)]* *);", "؛");
        s = Regex.Replace(s, "(?<=" + P + @"[»)]?) +(?=[،؛؟!:](?:\s|$|" + P + @")|\.(?:\s|$))", "");
        s = Regex.Replace(s, "(?<=" + P + ")([،؛؟!])(?=" + P + ")", "$1 ");
        s = Regex.Replace(s, @"(?<=\S) {2,}(?=\S)", " ");
        return s;
    }

    // ---------- Finglish ----------

    private static readonly Dictionary<string, string> Common = (
        "salam سلام|slm سلام|mersi مرسی|merc مرسی|merci مرسی|mrc مرسی|khoobi خوبی|khubi خوبی|chetori چطوری|chtori چطوری|chetorin چطورین|chikar چیکار|chika چیکا|che چه|chi چی|ye یه|yek یک|do دو|se سه|" +
        "man من|to تو|reza رضا|ali علی|mohammad محمد|mamad ممد|hossein حسین|hosein حسین|hasan حسن|hassan حسن|mehdi مهدی|amir امیر|sara سارا|zahra زهرا|fateme فاطمه|fatemeh فاطمه|maryam مریم|arash آرش|arshia عرشیا|saeed سعید|saeid سعید|milad میلاد|javad جواد|abbas عباس|mahdi مهدی|nima نیما|sina سینا|pouya پویا|parsa پارسا|kourosh کوروش|dariush داریوش|navid نوید|omid امید|hamed حامد|hamid حمید|majid مجید|masoud مسعود|mina مینا|neda ندا|nazanin نازنین|negar نگار|elham الهام|leila لیلا|shirin شیرین|behnam بهنام|farhad فرهاد|sadegh صادق|iman ایمان|ehsan احسان|alireza علیرضا|tehran تهران|iran ایران|shiraz شیراز|esfahan اصفهان|isfahan اصفهان|mashhad مشهد|karaj کرج|tabriz تبریز|rasht رشت|miay میای|miyay میای|miai میای|mian میان|fadat فدات|ghorbanet قربانت|ghorbunet قربونت|beram برم|beri بری|berim بریم|bere بره|berin برین|miam میام|miyam میام|miad میاد|miyad میاد|biam بیام|biad بیاد|mige میگه|migam میگم|migi میگی|bego بگو|begam بگم|mishe میشه|nemishe نمیشه|beshe بشه|shod شد|shode شده|kon کن|konam کنم|kard کرد|kardam کردم|mikonam میکنم|mikoni میکنی|mikone میکنه|midoonam میدونم|midunam میدونم|nemidoonam نمیدونم|nemidunam نمیدونم|midooni میدونی|u او|oon اون|un اون|in این|ina اینا|una اونا|oona اونا|ma ما|shoma شما|ishoon ایشون|ke که|k که|va و|o و|ro رو|ra را|az از|be به|b به|ba با|bi بی|dar در|bara برا|baraye برای|baram برام|barat برات|barash براش|" +
        "are آره|areh آره|na نه|nah نه|bale بله|baleh بله|kheyli خیلی|kheili خیلی|khayli خیلی|kheily خیلی|khob خب|khoob خوب|khub خوب|age اگه|ageh اگه|vali ولی|ama اما|amma اما|ya یا|ham هم|hamin همین|hamoon همون|hame همه|hameh همه|" +
        "chera چرا|koja کجا|kojaei کجایی|kojayi کجایی|key کی|kei کی|ki کی|kie کیه|chie چیه|chiye چیه|chieh چیه|chand چند|chanta چندتا|chandta چندتا|emrooz امروز|emruz امروز|farda فردا|dirooz دیروز|diruz دیروز|emshab امشب|dishab دیشب|" +
        "alan الان|hala حالا|baad بعد|bad بد|badan بعدا|ghabl قبل|inja اینجا|onja اونجا|oonja اونجا|unja اونجا|khoda خدا|khodahafez خداحافظ|khodafez خدافظ|bebakhshid ببخشید|bebakhshin ببخشین|lotfan لطفا|doost دوست|dost دوست|dust دوست|doosam دوستم|" +
        "daram دارم|dari داری|dare داره|darim داریم|darid دارید|darin دارین|daran دارن|nadaram ندارم|nadari نداری|nadare نداره|hast هست|hastam هستم|hasti هستی|nist نیست|nistam نیستم|nisti نیستی|bood بود|bud بود|boodam بودم|budam بودم|boodi بودی|" +
        "mikham میخوام|mikhay میخوای|mikhai میخوای|mikhad میخواد|mikhaym میخوایم|mikhaim میخوایم|mikhan میخوان|nemikham نمیخوام|nemikhad نمیخواد|mikhastam میخواستم|bezar بذار|bezaram بذارم|mizaram میذارم|mizare میذاره|" +
        "sob صبح|sobh صبح|zohr ظهر|shab شب|rooz روز|ruz روز|khoone خونه|khune خونه|khooneh خونه|khune خونه|kar کار|kare کاره|kari کاری|mashin ماشین|gooshi گوشی|goshi گوشی|pool پول|pul پول|ghaza غذا|nahar ناهار|nahar ناهار|sham شام|sobhane صبحانه|" +
        "aslan اصلا|vaghean واقعا|vaqean واقعا|hatman حتما|masalan مثلا|faghat فقط|faqat فقط|chon چون|shayad شاید|bayad باید|dige دیگه|digeh دیگه|hanooz هنوز|hanuz هنوز|zood زود|zud زود|dir دیر|khaste خسته|khasteh خسته|khastam خسته‌ام|delam دلم|" +
        "eshgham عشقم|azizam عزیزم|joon جون|jan جان|dadash داداش|baba بابا|maman مامان|chize چیزه|chiz چیز|chizi چیزی|kheir خیر|vaght وقت|vaqt وقت|ghashang قشنگ|qashang قشنگ|bazi بازی|bache بچه|bacheha بچه‌ها|bachehaa بچه‌ها|baceha بچه‌ها|harchi هرچی|hichi هیچی|" +
        "maloom معلوم|moshkel مشکل|moshkeli مشکلی|barname برنامه|site سایت|etelaat اطلاعات|ettelaat اطلاعات|motmaen مطمئن|motmaenam مطمئنم|manzooram منظورم|manzoor منظور|zang زنگ|bezan بزن|bezanam بزنم|raje راجع|taze تازه|yani یعنی|yaani یعنی|enghad انقد|enghadr انقدر|engadr انقدر|cheghad چقد|cheghadr چقدر|chegadr چقدر|cheqadr چقدر")
        .Split('|').Select(p => p.Split(' ')).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.First()[1]);

    // latin piece, Persian spellings with their cost; position rules are in Expand
    private static readonly (string Latin, (string Fa, double Cost)[] To)[] Map = Build(
        "kha خا:0 خوا:0.3 خ:1|sh ش:0|ch چ:0|kh خ:0|gh ق:0.1 غ:0.1|zh ژ:0|ph ف:0.3|ck ک:0|oo و:0|ou و:0.2|ow و:0.5|ee ی:0|ei ی:0.3 ی:0.3|ey ی:0.2|ay ای:0.2 ی:0.6|ai ای:0.3|aa ا:0 آ:0|" +
        "ie یه:0.3|ia یا:0.2|iy ی:0.3|ue وه:0.5|" +
        "b ب:0|p پ:0|t ت:0 ط:0.6|j ج:0|d د:0|r ر:0|z ز:0 ذ:0.5 ض:0.5 ظ:0.6|s س:0 ص:0.5 ث:0.7|c ک:0.8 س:0.8|f ف:0|q ق:0 غ:0.3|k ک:0|g گ:0|l ل:0|m م:0|n ن:0|v و:0|w و:0.2|h ه:0.1 ح:0.3|y ی:0|x کس:0.2 خ:0.3|' ع:0 :0.2|" +
        "a :0.2 ا:0 ع:0.8 عا:0.8 ه:1.6|e :0.1 ه:1.2 ی:1.6 ع:0.9|o :0.3 و:0.4 ع:1.2|u و:0.1 :0.8|i ی:0 :1.4 ئی:1 عی:1");

    private static (string, (string, double)[])[] Build(string s) => s.Split('|').Select(p =>
    {
        int i = p.IndexOf(' ');
        return (p[..i], p[(i + 1)..].Split(' ').Select(x => { var q = x.Split(':'); return (q[0], double.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture)); }).ToArray());
    }).ToArray();

    private static readonly (string Latin, string Fa)[] Tails = { ("hashoon", "هاشون"), ("hamoon", "هامون"), ("hatoon", "هاتون"), ("haye", "های"), ("ham", "هام"), ("hash", "هاش"), ("hat", "هات"), ("haa", "ها"), ("ha", "ها"),
        ("eshoon", "شون"), ("emoon", "مون"), ("etoon", "تون"), ("eshun", "شون"), ("emun", "مون"), ("etun", "تون"), ("tarin", "ترین"), ("tar", "تر"), ("esh", "ش"), ("am", "م"), ("et", "ت"), ("i", "ی"), ("o", "و") };

    /// <summary>The Persian word a Latin spelling stands for, with its log10 score.</summary>
    public (string Word, double Score)? FromLatin(string latin)
    {
        string s = Regex.Replace(latin.ToLowerInvariant().Replace('’', '\''), @"([b-df-hj-np-tv-z])\1", "$1");
        if (s.Length == 0 || s.Any(c => c is not (>= 'a' and <= 'z') and not '\'')) return null;
        if (Common.TryGetValue(latin.ToLowerInvariant(), out var w)) return (w, -2.6);
        var best = Search(s);
        if (best is null || best.Value.Score < -7.5)
            foreach (var (tail, fa) in Tails)
                if (s.Length - tail.Length >= 3 && s.EndsWith(tail) && Search(s[..^tail.Length]) is { } stem && stem.Score > -5.5 && (best is null || stem.Score - 2 > best.Value.Score))
                    best = (stem.Word + (fa.StartsWith("ها") || fa.StartsWith("تر") ? Z : "") + fa, stem.Score - 2);
        return best;
    }

    private (string Word, double Score)? Search(string s)
    {
        string? word = null; double top = double.NegativeInfinity;
        var path = new StringBuilder();
        void Go(int i, int node, double cost)
        {
            if (cost > 4.5) return;
            if (i == s.Length)
            {
                int id = _lex.WordAt(node);
                if (id < 0 || path.Length < 2) return;
                double v = _lex.Log(id) - cost;
                if (v > top) { top = v; word = path.ToString(); }
                return;
            }
            void Step(int len, string fa, double c)
            {
                int n = node;
                foreach (char ch in fa) if ((n = _lex.Child(n, ch)) < 0) return;
                path.Append(fa); Go(i + len, n, cost + c); path.Length -= fa.Length;
            }
            char x = s[i];
            if (i == 0 && x is 'a' or 'e' or 'o' or 'u' or 'i' && i == 0)
            {
                int two = s.Length > 1 && s[1] is 'a' or 'o' or 'e' or 'u' && s.Length > 1 && s[0] == s[1] ? 2 : 1;
                if (x == 'a') { Step(two, "آ", 0.1); Step(two, "ا", two == 2 ? 0.8 : 0.1); Step(1, "ع", 0.4); Step(1, "عا", 0.5); }
                else if (x == 'e') { Step(two, "ا", 0.1); Step(two, "ای", two == 2 ? 0 : 1); Step(1, "ع", 0.4); }
                else if (x == 'i') { Step(1, "ای", 0); Step(1, "عی", 0.8); }
                else { Step(two, "او", 0.1); Step(1, "ا", 0.4); Step(1, "ع", 0.6); if (s.StartsWith("ou")) Step(2, "او", 0.1); }
                return;
            }
            foreach (var (latinPiece, to) in Map)
            {
                if (string.CompareOrdinal(s, i, latinPiece, 0, latinPiece.Length) != 0) continue;
                bool end = i + latinPiece.Length == s.Length;
                foreach (var (fa, c) in to)
                {
                    double cost2 = c;
                    if (end && latinPiece is "e" or "a" or "o" && end) cost2 = (latinPiece, fa) switch { ("e", "ه") => 0, ("e", "") => 1.6, ("a", "") => 3, ("a", "ا") => 0, ("o", "و") => 0.2, ("o", "") => 3, _ => c };
                    Step(latinPiece.Length, fa, cost2);
                }
            }
        }
        Go(0, 0, 0);
        return word is null ? null : (word, top);
    }
}
