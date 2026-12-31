using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Dorost;

/// <summary>Rules for whole phrases: word choice, reported questions, stative verbs, fixed expressions.</summary>
public static partial class Usage
{
    private const string End = @"(?=\s*(?:[.!?,;]|\n|$))";
    private const string Soft = @"(?=\s*(?:[.!?,;]|\n|$)| (?:this|last|yesterday|today|so|because|and|but|before|after|when|please|again|now)\b)";
    private const string Subject = "(i|you|he|she|it|we|they)";
    private const string Me = "(me|him|her|them|us|you)";
    private static readonly HashSet<string> State = new("know want need understand believe like prefer agree think have remember own belong mean seem hate love hope wish".Split(' '));
    private static readonly HashSet<string> Folk = new("guys girls boys folks ladies kids men women gentlemen people two three four both all".Split(' '));

    private static bool Third(string s) => s is "he" or "she" or "it";
    private static string Who(Match m, int i) => L(m, i) == "i" ? "I" : L(m, i);
    /// <summary>The verb a word is a form of, or null when it is not clearly a verb.</summary>
    private static Verb? Any(string w) => Bases.TryGetValue(w, out var v) || Ss.TryGetValue(w, out v) || Pasts.TryGetValue(w, out v) || Dones.TryGetValue(w, out v) ? v : null;
    /// <summary>gone, seen, written: never a past tense by itself.</summary>
    private static bool OnlyDone(string w, out Verb v) => Dones.TryGetValue(w, out v!) && v.Done != v.Past && v.Done != v.Base;

    /// <summary>Phrases that later rules would misread.</summary>
    private static void First()
    {
        Add("بعد از can و will، to نمیاد", "(can|could|will|would|should) (you|he|she|we|they|i) to ([a-z]+)", m => Bases.ContainsKey(L(m, 3)) ? $"{G(m, 1)} {Who(m, 2)} {G(m, 3)}" : null);
        Add("can خودش فعل کمکیه و do نمی‌خواد", "(?:do|does) (you|he|she|they|we) (can|could|should|will|must)(?= )", m => $"{G(m, 2).ToLowerInvariant()} {L(m, 1)}");
        Add("برای مدت، how long have you been میاد", @"(?<=^|\n|[.!?] )how long (you|they|we|he|she) (?:are|is)(?= )", m => $"how long {(Third(L(m, 1)) ? "has" : "have")} {L(m, 1)} been");
        Add("توی سؤال، فعل کمکی قبل از فاعل میاد", @"(?<=^|\n)(where|when|why|how) (you|they|we|he|she) (did|do|does|can|will)( (?!not\b)[a-z]+)((?: (?!is\b|are\b|was\b)[\w'’]+){0,7})(?=\s*(?:\?|\n|$))", m => Bases.ContainsKey(L(m, 4).Trim()) ? $"{G(m, 1)} {L(m, 3)} {L(m, 2)}{G(m, 4)}{G(m, 5)}" + (Rest(m).TrimStart().StartsWith('?') ? "" : "?") : null);
        Add("agree با very نمیاد", "(i am|i['’]m|we are|we['’]re|they are) (?:very|really|so) agree", m => Regex.Match(G(m, 1), "^[A-Za-z]+").Value + " really agree");
        Add("وقتی although هست، but لازم نیست", @"(?<=^|\n|[.!?] )(although|though|even though) ([^,.!?\n]{3,60}?),? but(?= )", "$1 $2,");
        Add("بعد از صفت، to با فعل ساده میاد", "(happy|glad|sad|nice|sorry|excited|easy|hard|important|difficult|possible|necessary) to ([a-z]+ing)", m => Ings.TryGetValue(L(m, 2), out var v) && !Bases.ContainsKey(L(m, 2)) ? $"{G(m, 1)} to {v.Base}" : null);
        Add("برای هدف، to با فعل ساده میاد", "(wait|waiting) for (hear|see|get|know|meet)(?= )", "$1 to $2");
        Add("بعد از hope جمله‌ی کامل میاد", "hope (you|he|she|they|we) to ([a-z]+)", m => Bases.TryGetValue(L(m, 2), out var v) || L(m, 2) == "be" ? $"hope {L(m, 1)} {(L(m, 2) == "be" ? Third(L(m, 1)) ? "is" : "are" : Third(L(m, 1)) ? v!.S : v!.Base)}" : null);
        Add("two و three جمع می‌خواد", "(two|three|four|five|six|seven|eight|nine|ten|many|several) time(?= (?:a|per|each|every) )", "$1 times");
        Add("advise فعله؛ اسمش advice ـه", "(an|some|any|your|my|his|her|their|good|bad|the) advise(?=\\s*(?:[.!?,;]|$)| (?:on|about|to|for|and)\\b)", m => (L(m, 1) == "an" ? "some" : G(m, 1)) + " advice");
        Add("سؤال با do ساخته می‌شه", "(where|what|when|why|how) (are|is) (you|they|we|he|she) (live|work|go|come|do|study|eat|say|mean)(?= |[?.!]|$)", m => $"{G(m, 1)} {(Third(L(m, 3)) ? "does" : "do")} {L(m, 3)} {G(m, 4)}");
        Add("سؤال با have و شکل سوم فعل ساخته می‌شه", "(do|does) (you|they|we|he|she) (?:have|has) (finished|done|seen|been|eaten|heard|read|tried|visited|bought|started|received|sent|gone|written)(?= )", m => $"{(Third(L(m, 2)) ? "has" : "have")} {L(m, 2)} {G(m, 3)}");
        Add("برای کاری که هنوز نشده، have not با شکل سوم میاد", "(i|you|he|she|it|we|they) (?:am|is|are) not ([a-z]+)(?= yet)", m => (Pasts.TryGetValue(L(m, 2), out var v) || Bases.TryGetValue(L(m, 2), out v)) && (!v.Noun || v.Past == L(m, 2) && v.Past != v.Done) ? $"{Who(m, 1)} {(Third(L(m, 1)) ? "has" : "have")} not {v.Done}" : null);
        Add("خود آدم interested می‌شه و بعدش in میاد", "(i am|i['’]m|he is|she is|we are|they are|you are) ((?:very |so |really )?)interest(?:ing|ed) to ([a-z]+)", m => Bases.TryGetValue(L(m, 3), out var v) ? $"{G(m, 1)} {G(m, 2)}interested in {v.Ing}" : null);
        Add("فاعل جمعه، پس اسم هم جمع میاد", "(we are|they are|we['’]re|they['’]re|we were|they were) ((?:good |best |close |old |just |both )?)(friend|student|teacher|engineer|brother|sister|child|developer|programmer|doctor)(?=\\s*(?:[.!?,;]|$)| (?:since|in|at|from|and|of|for)\\b)", m => $"{G(m, 1)} {G(m, 2)}{Plural[L(m, 3)]}");
        Add("با فرض غیرواقعی، would میاد", "(if " + Subject + " (?:was|were|had|knew|could) (?:(?!and |that |or )[^.!?\n]){2,40}?,? (?:i|you|he|she|it|we|they)) will(?= )", "$1 would");
        Add("صاحب چیز your ـه", "(thanks|thank you) for you (help|time|support|message|reply|attention|email|answer|advice|patience|work)", "$1 for your $2");
        Add("worried با about میاد", "worried (?:from|of)", "worried about");
        Add("بعد از first time، زمان have میاد", "(this is (?:the |my )?first time(?: that)?) (i|we|you|they) (come|go|see|try|hear|eat|visit|use|play|meet)(?= |[.!?,]|$)", m => $"{G(m, 1)} {Who(m, 2)} have {Bases[L(m, 3)].Done}");
        Add("who مفرد حساب می‌شه، پس فعل s می‌گیره", @"(?<=^|\n|[.!?] )who (want|know|need|like|think|live|work|have|speak|play)(?= )", m => "who " + Bases[L(m, 1)].S);
        Add("اسم مفرد قابل شمارش، a یا an می‌خواد", "((?:it|this|that|he|she) (?:is|was)|it['’]s|he['’]s|she['’]s|that['’]s) ((?:very |really )(?!much)[a-z]+|good|nice|big|beautiful|great|bad|small|new|old|interesting|important|difficult) (place|city|man|woman|person|idea|day|movie|film|book|country|thing|problem|car|job|game|song|girl|boy|phone|question|language|school|house)" + End, m => $"{G(m, 1)} {An(G(m, 2))} {G(m, 2)} {G(m, 3)}");
        Add("اسم مفرد قابل شمارش، a می‌خواد", "ask (you|him|her|them|me) question", "ask $1 a question");
        Add("بعد از explain برای شخص to میاد", "(explain|explained) (you|him|her|them|us)" + End, "$1 to $2");
        Add("its یعنی «مالِ آن»؛ این‌جا it's درسته", "its (raining|snowing|getting|going|working)(?= )", "it's $1");
        Add("با always برای عادت، فعل ساده میاد", "(i am|i['’]m|you are|we are|they are) (always|never|often|usually) ([a-z]+)", m => PlainVerb(L(m, 3), out var v) && !Adjectives.Contains(v.Base) && (!v.Noun || Object(m)) ? $"{Regex.Match(G(m, 1), "^[A-Za-z]+").Value} {G(m, 2)} {v.Base}" : null);
        Add("با he و she، does میاد", @"(?<=^|\n|[.!?,] ?|\b(?:what|where|when|why|how|and|but|so) )do (he|she|it) ([a-z]+)", m => Bases.ContainsKey(L(m, 2)) ? $"does {L(m, 1)} {L(m, 2)}" : null);
        Add("بعد از can't، to نمیاد", "(can['’]t|cannot|couldn['’]t|won['’]t|mustn['’]t|shouldn['’]t) to ([a-z]+)", m => Bases.ContainsKey(L(m, 2)) ? $"{G(m, 1)} {G(m, 2)}" : null);
        Add("دو فاعل با and جمعه، پس فعل s نمی‌گیره", Clause + "((?:my|his|her|your|our|their) (?:" + People + ") and (?:(?:my|his|her|your|our|their) )?(?:" + People + ")) ([a-z]+)", m => L(m, 2) is "is" or "was" or "has" ? $"{G(m, 1)} {(L(m, 2) switch { "is" => "are", "was" => "were", _ => "have" })}" : Ss.TryGetValue(L(m, 2), out var v) && (!Single.ContainsKey(L(m, 2)) || L(m, 2) is "lives" or "works" or "likes" or "wants" or "needs") ? $"{G(m, 1)} {v.Base}" : null);
        Add("فاعل مفرده، پس فعل s می‌گیره", Clause + "the ([a-z]+) (open|close|start|begin|arrive|leave|come|cost|look|don['’]t)(?= (?:at|in|on|to|like|very|every|from|good|bad|a|the|too|about|\\d))", m => Plural.TryGetValue(L(m, 1), out var p) && p != L(m, 1) && !Adjectives.Contains(L(m, 1)) ? $"the {G(m, 1)} {(L(m, 2).StartsWith("don") ? "doesn't" : Bases[L(m, 2)].S)}" : null);
        Add("no و any با هم نمیان", "(is|are|was|were|have|has|had) no any", "$1 no");
        Add("برای شخص tell میاد، نه say", "(say|says|said) you(?= (?:something|that|the|a|this|about|what|how)\\b)", m => (L(m, 1) switch { "say" => "tell", "says" => "tells", _ => "told" }) + " you");
        Add("بعد از is و are صفت میاد، نه قید", "((?:is|are|was|were|am) (?:very|so|too|really)) (difficulty|kindly|cheaply|easily|quickly|slowly|beautifully|carefully|dangerously|happily)" + End, m => $"{G(m, 1)} {(L(m, 2) switch { "difficulty" => "difficult", "easily" => "easy", "happily" => "happy", var x => x[..^2] })}");
        Add("very much آخر جمله میاد", "(like|likes|love|loves|liked|enjoy|enjoyed) very much ((?:this|that|the|your|my|his|her|these|those) [a-z]+(?: [a-z]+)?)" + End, "$1 $2 very much");
        Add("بعد از such، a لازمه", "such (beautiful|good|nice|big|great|bad|small|interesting|lovely|terrible) (place|city|man|woman|person|idea|day|movie|film|book|country|thing|problem|car|job|game|song|girl|boy|phone|question|house|life)" + End, m => $"such {An(G(m, 1))} {G(m, 1)} {G(m, 2)}");
        Add("صفت عالی the most میاد", "(is|was|are|were) the more ([a-z]+) ([a-z]+)(?= (?:of|in) )", m => Adjectives.Contains(L(m, 2)) || Regex.IsMatch(L(m, 2), "(?:ful|ive|ing|ous|ant|ent)$") ? $"{G(m, 1)} the most {G(m, 2)} {G(m, 3)}" : null);
        Add("were یعنی بودند؛ برای «کجا» where میاد", @"(?<=^|\n|[.!?] )were (is|are|did|do|does|can|was)", "where $1");
        Add("بعد از of و to، صاحب چیز their ـه", "(to|of|with) there ([a-z]+)(?= |[.!?,]|$)", m => (Single.ContainsKey(L(m, 2)) || Plural.ContainsKey(L(m, 2))) && L(m, 2) is not ("time" or "times" or "day" or "days" or "way" or "today" or "one" or "ones" or "home") ? $"{G(m, 1)} their {G(m, 2)}" : null);
        Add("با سن فقط be میاد", "(have|has|had) (\\d{1,3}|[a-z]+(?:teen|ty)|ten|eleven|twelve|five|six|seven|eight|nine) years old", m => $"{(L(m, 1) == "had" ? "was" : L(m, 1) == "has" ? "is" : Before(m, @"\bi") ? "am" : "are")} {G(m, 2)} years old");
        Add("بعد از ask، that لازم نیست", "(asked|ask|asks)( (?:me|him|her|them|us|you))? that (where|what|when|why|how|if|who)", "$1$2 $3");
        Add("depend فعله و is نمی‌خواد", "(is|are|was) (depend|belong|consist|contain|exist|happen)", m => Bases.TryGetValue(L(m, 2), out var v) ? L(m, 1) == "is" ? v.S : L(m, 1) == "are" ? v.Base : v.Past : null);
        Add("don't و never با هم دو تا منفیه", "(?:don['’]t|doesn['’]t) never", "never");
        Add("جمله‌ی منفی با don't ساخته می‌شه", "(i|you|we|they|he|she) (?:have|has) not any", m => $"{Who(m, 1)} {(Third(L(m, 1)) ? "doesn't" : "don't")} have any");
        Add("توی سؤال، فعل کمکی قبل از فاعل میاد", @"(?<=^|\n)why (you|they|we|he|she|it) (are|is|was|were)((?: (?!is\b|are\b|was\b|matters\b|does\b)[\w'’]+){0,8})(?=\s*(?:\?|\n|$))", m => $"why {L(m, 2)} {L(m, 1)}{G(m, 3)}" + (Rest(m).TrimStart().StartsWith('?') ? "" : "?"));
        Add("اتفاقِ وسط کار، گذشته‌ی ساده می‌خواد", "((?:was|were) [a-z]+ing(?: [a-z]+){0,4} when) " + Subject + " ([a-z]+)", m => (PlainVerb(L(m, 3), out var v) || Ss.TryGetValue(L(m, 3), out v!)) && v.Past != L(m, 3) && L(m, 3) != "need" ? $"{G(m, 1)} {Who(m, 2)} {v.Past}" : null);
        Add("توی این جمله I باید آخر بیاد", @"(?<=^|\n|[.!?] )i and (my [a-z]+)", m => char.ToUpperInvariant(G(m, 1)[0]) + G(m, 1)[1..] + " and I");
        Add("بعد از suggest شخص و فعل ساده میاد", "(suggest|suggests|suggested|recommend|recommends|recommended) " + Me + " to ([a-z]+)", m => Bases.ContainsKey(L(m, 3)) ? $"{G(m, 1)} that {(L(m, 2) switch { "me" => "I", "him" => "he", "her" => "she", "them" => "they", "us" => "we", var x => x })} {G(m, 3)}" : null);
        Add("اول چیزی که توضیح می‌دی، بعد to و شخص", "(explain|explains|explained|describe|described|introduce|introduced) (me|him|her|them|us) ((?:the|a|this|that|your|my|his|her|their|our) [a-z]+(?: [a-z]+)?)" + End, "$1 $3 to $2");
        Add("بعد از فعل کمکی، شکل ساده‌ی فعل میاد", "(can|could|will|would|should) " + Subject + " (please |also |just )?([a-z]+)", m => Bare(L(m, 4), true) is { } b && L(m, 4) is not ("left" or "found" or "felt" or "is" or "was") && Forms(L(m, 4)) ? $"{G(m, 1)} {Who(m, 2)} {G(m, 3)}{b}" : null);
        Add("با does و did، have ساده می‌مونه", "((?:does|did|doesn['’]t|didn['’]t) (?:(?:he|she|it|they|you|we|i) )?)(?:has|had)(?= )", "$1have");
        // be + a plain or finished verb
        Add("این فعل حالت رو می‌گه و am و is نمی‌خواد", "(i am|i['’]m|you are|you['’]re|we are|we['’]re|they are|they['’]re|he is|he['’]s|she is|she['’]s) (not )?([a-z]+)", m =>
        {
            string who = Regex.Match(G(m, 1), "^[A-Za-z]+").Value, w = L(m, 3); bool third = Third(who.ToLowerInvariant()), not = L(m, 2) != "";
            if (w == "come" && !not && Rest(m).StartsWith(" from ")) return $"{who} {(third ? "comes" : "come")}";
            Verb? v = null;
            if (Bases.TryGetValue(w, out var b) && State.Contains(w) && w is not ("mean" or "own" or "love" or "need")) v = b;
            else if (Ings.TryGetValue(w, out var g) && g.Base is "know" or "understand" or "believe" or "own" or "belong" or "prefer" or "want") v = g;
            else if (third && !not && Ss.TryGetValue(w, out var s) && !Bases.ContainsKey(w) && (!Single.ContainsKey(w) || w is "works" or "wants" or "needs" or "likes")) return $"{who} {w}";
            else if (!not && Pasts.TryGetValue(w, out var p) && p.Done != p.Past && !Bases.ContainsKey(w)) return $"{who} {w}";
            if (v == null) return null;
            return not ? $"{who} {(third ? "doesn't" : "don't")} {v.Base}" : $"{who} {(third ? v.S : v.Base)}";
        });
        Add("سؤال با do ساخته می‌شه", @"(?<=^|\n|[.!?,] ?|\bso |\bbut |\band )(are|is) (you|they|we|he|she) (agree|want|need|know|think|have|understand|remember|speak|believe|prefer)(?= |[?.!]|$)", m => $"{(Third(L(m, 2)) ? "does" : "do")} {L(m, 2)} {G(m, 3)}");
        Add("قبل از صفت و فعل ing، are و is میاد", @"(?<=^|\n|[.!?,] ?|\bso |\bbut |\band |\bwhy |\bwhen |\bwhere )(do|does) (you|they|we|he|she) (interested|ready|sure|busy|tired|hungry|happy|sick|married|afraid|okay|ok|coming|going|working|doing|available|angry|sad)(?= |[?.!]|$)", m => $"{(Third(L(m, 2)) ? "is" : "are")} {L(m, 2)} {G(m, 3)}");
        // have + participle
        Add("بعد از would have و could have، شکل سوم فعل میاد", @"((?:would|could|should|might|must|may|will|wouldn['’]t|couldn['’]t|shouldn['’]t)(?: not)? have |to have |having )(?=[a-z])([a-z]+)", m => Pasts.TryGetValue(L(m, 2), out var v) && v.Done != v.Past && !Bases.ContainsKey(L(m, 2)) ? G(m, 1) + v.Done : null);
        Add("شرط گذشته با had ساخته می‌شه", "if " + Subject + " would have", m => Before(m, @"\beven") || Regex.IsMatch(Rest(m), @"^ (?:otherwise|to|a|an|the|been) ") && !Regex.IsMatch(Rest(m), @"^ been [a-z]+ I ") ? null : $"if {Who(m, 1)} had");
        Add("بعد از have ever و have never شکل سوم فعل میاد", "(have|has|had|['’]ve) (ever |never )([a-z]+)", m => Bases.TryGetValue(L(m, 3), out var v) && v.Done != v.Base ? $"{G(m, 1)} {G(m, 2)}{v.Done}" : null);
        Add("زمان تموم‌شده گذشته‌ی ساده می‌خواد", "(i|you|he|she|we|they)(?: have| has|['’]ve) ((?:just |already )?)([a-z]+)(?=([^,.;!?\n]{0,45}?) (?:yesterday|(?<!the )last (?:night|week|month|year)|(?:\\d+|a|an|two|three|four|five|six|few|many) (?:minutes?|hours?|days?|weeks?|months?|years?) ago)\\b)", m =>
        {
            if (Regex.IsMatch(G(m, 4), @"\b(?:than|that|which|who|when|because|and|but|since|to do|for|until)\b", RegexOptions.IgnoreCase) || L(m, 2) != "") return null;
            if (L(m, 3) == "been") return $"{Who(m, 1)} {(G(m, 4).StartsWith(" to ") ? "went" : L(m, 1) is "i" or "he" or "she" ? "was" : "were")}";
            return Any(L(m, 3)) is { } v && (v.Done == L(m, 3) || v.Past == L(m, 3)) && v.Base != "have" ? $"{Who(m, 1)} {v.Past}" : null;
        });
        Add("شکل سوم فعل تنها نمیاد", Clause + "(i|you|we|they|he|she) (seen|done|gone|taken|written|eaten|been|given|known|spoken|broken|chosen|forgotten|driven|drunk|begun)(?= )", m => L(m, 2) == "been" ? $"{Who(m, 1)} {(Third(L(m, 1)) ? "has" : "have")} been" : $"{Who(m, 1)} {Dones[L(m, 2)].Past}");
    }

    /// <summary>A verb form that cannot also be a plain word after "can you": sent, went, speaks.</summary>
    private static bool Forms(string w) => !Bases.ContainsKey(w) && !Adjectives.Contains(w) && !Plural.ContainsKey(w);

    private static void Last()
    {
        // ---------- wrong word ----------
        Add("چیزی که حوصله رو سر می‌بره boring ـه، نه bored", "((?:movie|film|book|class|lesson|game|party|lecture|job|story|song|show|trip|news|match) (?:is|was|are|were)) ((?:so |very |really |too )?)(bored|interested|excited|tired|confused|disappointed|surprised)" + End, m => $"{G(m, 1)} {G(m, 2)}{L(m, 3)[..^2]}ing");
        Add("mean فعله؛ اسمش meaning ـه", "(the|what is the) mean of", "$1 meaning of");
        Add("قبل از good at حرف a نمیاد", "(is|am|are|was|were|['’]s|['’]m|['’]re) a ((?:very |really |so )?)(good|bad|great) (at|in)(?= [a-z]+)", m => $"{G(m, 1)} {G(m, 2)}{G(m, 3)} at");
        Add("feel خودش کافیه", "(feel|feels|felt) (?:myself|himself|herself|yourself|themselves|ourselves) (good|bad|sick|tired|happy|sad|better|worse|lonely|great)", "$1 $2");
        Add("help جمع بسته نمی‌شه", "(your|my|his|her|their|the) helps" + End, "$1 help");
        Add("hard یعنی سخت؛ hardly یعنی به‌سختی", "(work|works|worked|working|study|studies|studied|try|tried|tries) (very |so |really )?hardly" + End, "$1 $2hard");
        Add("کاری که هنوز ادامه داره با have been میاد", "(i am|i['’]m|we are|we['’]re|they are|they['’]re|you are|he is|he['’]s|she is|she['’]s|it is|it['’]s) ([a-z]+ing)( [^.!?\n]{0,25}?)? since(?! (?:i|you|he|she|it|we|they|the \\w+ (?:is|was|are)))", m => { string who = Regex.Match(G(m, 1), "^[A-Za-z]+").Value; return Ings.ContainsKey(L(m, 2)) ? $"{who} {(Third(who.ToLowerInvariant()) ? "has" : "have")} been {G(m, 2)}{G(m, 3)} since" : null; });
        Add("food معمولاً جمع بسته نمی‌شه", "(some|much|any|enough) foods", "$1 food");
        Add("the same as درسته", "(is|am|are|was|were|have|has|at|in|with) same ([a-z]+) as", "$1 the same $2 as");
        Add("at home درسته", "in home" + End, "at home");
        Add("hair برای موی سر جمع بسته نمی‌شه", "(long|short|black|blonde|brown|curly|straight|dark|red|white|gr[ea]y|beautiful) hairs", "$1 hair");
        Add("much توی جمله‌ی مثبت a lot of می‌شه", "(spend|spent|have|has|had|earn|earned|drink|eat|ate|drank) much (money|time|food|water|coffee|tea|work|fun)", m => Regex.IsMatch(Sentence(m)[..], @"(?:n['’]t|\bnot|\bnever|\bhow|\btoo|\bso|\bas|\?|\bif)\b", RegexOptions.IgnoreCase) ? null : $"{G(m, 1)} a lot of {G(m, 2)}");
        Add("عدد قبل از اسم، صفت می‌شه و جمع نمی‌گیره", "a (two|three|four|five|six|seven|eight|nine|ten|\\d+) (day|week|month|year|hour|minute|mile|page|star)s(?= (trip|tour|vacation|holiday|course|class|break|visa|plan|project|contract|drive|flight|walk|journey|experience|meeting|book)\\b)", "a $1-$2");
        Add("the اضافه‌ست", "(is|am|are|was|were) the responsible", "$1 responsible");
        Add("از کسی قرض گرفتن borrow و به کسی قرض دادن lend ـه", "(can|could|will|would) you (please )?borrow (me|us)", "$1 you $2lend $3");
        Add("اشتباه کردن می‌شه make a mistake", "(do|does|did|doing|done) (a|an|many|some|this|the same|a big|so many) (mistakes?)", m => $"{(L(m, 1) switch { "do" => "make", "does" => "makes", "doing" => "making", _ => "made" })} {G(m, 2)} {G(m, 3)}");
        Add("تکلیف و ورزش با do میاد", "(make|makes|made|making) ((?:my|your|his|her|our|their|the) )?(homework|exercises?|sports?)", m => $"{(L(m, 1) switch { "make" => "do", "makes" => "does", "made" => "did", _ => "doing" })} {G(m, 2)}{G(m, 3)}");
        Add("روشن و خاموش کردن می‌شه turn on و turn off", "(open|opened|close|closed) the (lights?|lamp|tv|television|fan|heater|ac|radio)" + Soft, m => $"{(L(m, 1).EndsWith("ed") || L(m, 1) == "closed" ? "turned" : "turn")} {(L(m, 1).StartsWith("open") ? "on" : "off")} the {G(m, 2)}");
        Add("جا موندن از چیزی می‌شه miss", "(lose|lost) (the|my|our|his|her) (bus|train|flight|plane|class)" + Soft, m => $"{(L(m, 1) == "lose" ? "miss" : "missed")} {G(m, 2)} {G(m, 3)}");
        Add("برای نقل حرف کسی say میاد", "(i|he|she|we|they|you) (tell|tells|told) that(?= (?:i|he|she|it|we|they|you|there|the)\\b)", m => $"{Who(m, 1)} {(L(m, 2) switch { "tell" => "say", "tells" => "says", _ => "said" })} that");
        Add("برای پرسیدن اسم چیزی what میاد", "how (do|did) you call (this|it|that)( in [a-z]+)?" + End, "what $1 you call $2$3");
        Add("prefer با to میاد", "(prefer|prefers|preferred) ([a-z]+(?: [a-z]+)?) than", m => Regex.IsMatch(G(m, 2), "(?:er|more|rather|less)$") ? null : $"{G(m, 1)} {G(m, 2)} to");
        Add("خود آدم bored می‌شه، boring یعنی حوصله‌سربر", "(i am|i['’]m|i was|i feel|i felt|i got|i get) ((?:so |very |really )?)(boring|confusing|tiring|exciting|surprising|disappointing|embarrassing|frustrating|depressing)(?= (?:in|with|about|by|because|today|now|at|of|to|right)\\b)", m => $"{G(m, 1)} {G(m, 2)}{L(m, 3)[..^3]}ed");
        Add("interested درسته", "(am|is|are|was|were|['’]m|['’]s|['’]re|not|very|really) interesting in", "$1 interested in");
        Add("با این فعل قید میاد", "(sing|sings|sang|drive|drives|drove|dance|dances|danced|write|writes|wrote|speak|speaks|spoke|play|plays|played|work|works|worked) ((?:very |so |really )?)(beautiful|careful|perfect|fluent|quick|professional)" + End, m => $"{G(m, 1)} {G(m, 2)}{G(m, 3)}ly");
        Add("قبل از فعل really میاد، نه very", Clause + Subject + " very (much )?([a-z]+)", m => L(m, 3) is "like" or "likes" or "love" or "loves" or "want" or "wants" or "enjoy" or "enjoys" or "enjoyed" or "liked" or "loved" or "hate" or "appreciate" or "need" ? $"{Who(m, 1)} really {G(m, 3)}" : null);
        Add("قبل از صفت too یا so کافیه", "(too|so) much (expensive|hot|cold|difficult|hard|easy|big|small|slow|fast|late|early|tired|busy|beautiful|important|high|low|long|short|old|young|heavy|happy|sad|angry)(?! (?:work|time|money|people|food|stuff|water)\\b)", "$1 $2");
        Add("enough بعد از صفت میاد", "enough (good|big|old|tall|fast|strong|smart|warm|rich|close|long|clear|easy|cheap|brave)(?=\\s*(?:[.!?,]|$)| (?:to|for)\\b)", "$1 enough");
        Add("شکل درستش اینه", "(is|are|was|were|look|looks|do|does|the) same like", m => L(m, 1) == "the" ? "the same as" : G(m, 1) + " the same as");
        Add("the same as درسته", "(is|are|was|were|look|looks) same as", "$1 the same as");
        Add("شکل درستش اینه", "it(?:['’]s| is) depends?", "it depends");
        Add("شکل درستش اینه", "each others", "each other"); Add("another برای مفرده", "another people", "other people"); Add("شکل درستش اینه", "others (people|things|countries|students|friends)", "other $1");
        Add("the اضافه‌ست", "the most of(?= (?:the|my|our|his|her|their|people)\\b)", "most of"); Add("the اضافه‌ست", "the both", "both");
        Add("بدون the، بعد از most حرف of نمیاد", "most of ([a-z]+)(?= )", m => (Single.ContainsKey(L(m, 1)) && !Folk.Contains(L(m, 1)) || L(m, 1) == "people") && !Ss.ContainsKey(L(m, 1)) ? "most " + G(m, 1) : null);
        Add("my و your جای the رو می‌گیرن", "(?:the|a) (my|your|our|their)(?! (?:own|and)\\b)(?= )", "$1");
        Add("شکل درستش اینه", "according to me", "in my opinion");
        Add("دو تا منفی پشت‌سرهم معنی رو برعکس می‌کنه", "(can)(?:['’]t|not) hardly", "$1 hardly");
        Add("بعد از wish درباره‌ی الان، گذشته میاد", "wish (i|you|he|she|it|we|they) (can|am|is|are|have|has|will|know)(?= )", m => $"wish {Who(m, 1)} {(L(m, 2) switch { "can" => "could", "will" => "would", "know" => "knew", "have" or "has" => "had", _ => "were" })}");

        // ---------- prepositions ----------
        Add("شکل درستش اینه", "(am|is|are|was|were|stay|stayed|be|i['’]m) in home", "$1 at home");
        Add("in the morning درسته", "(?:at|on) the (morning|evening|afternoon)" + End, "in the $1"); Add("با this حرف اضافه نمیاد", "in this (morning|evening|afternoon)" + End, "this $1"); Add("با last night حرف اضافه نمیاد", "(?:in|at|on) last night", "last night");
        Add("برای تفریح go با ing میاد و to نمی‌خواد", "(go|goes|went|going) to (shopping|swimming|fishing|hiking|camping|running|dancing|skiing|cycling)(?! (?:mall|cent|pool|class|lesson|list|event))", "$1 $2");
        Add("این کلمه to نمی‌خواد", "(go|goes|went|come|comes|came|get|got|going|coming|move|moved) to (there|here|abroad|downtown|upstairs|downstairs|outside)" + @"(?=\s*(?:[.!?,;]|\n|$)| (?:and|for|by|with|on|at|in|every|yesterday|tomorrow|again|now|today|tonight|but|because|when|before|after|last|next|to)\b)", "$1 $2");
        Add("similar با to میاد", "similar (?:with|like)", "similar to"); Add("responsible با for میاد", "responsible (?:of|about)", "responsible for"); Add("famous با for میاد", "famous (?:of|about|by)(?! )", "famous for"); Add("full با of میاد", "full with", "full of");
        Add("با شخص with میاد", "(angry|satisfied) (?:from|of)", "$1 with"); Add("proud با of میاد", "proud (?:about|to)(?= (?:my|you|him|her|them|his|our|your)\\b)", "proud of");
        Add("laugh با at میاد", "(laugh|laughs|laughed|laughing) (?:to|on) " + Me, "$1 at $2");
        Add("help با with میاد", "(help|helps|helped) " + Me + " (?:for|in|about|on) (this|that|my|your|his|her|the|these|those) (problem|homework|project|issue|question|work|exam|assignment|task|exercise|bug|code)", "$1 $2 with $3 $4");
        Add("برای هدف، to با فعل ساده میاد", "for ([a-z]+)", m => PlainVerb(L(m, 1), out var v) && Object(m) && L(m, 1) is not ("all" or "like" or "example" or "let" or "make" or "free" or "sale" or "use" or "help" or "want") && !Adjectives.Contains(v.Base) && (!v.Noun || v.Base is "find" or "buy" or "learn" or "improve" or "get" or "see") ? Before(m, @"\b(?:good|great|useful|responsible|time|thanks|sorry|used|you|important|reason|way|best|perfect)") ? "for " + v.Ing : "to " + G(m, 1) : null);
        Add("بعد از before و after و by، فعل ing می‌گیره", "(before|after|without|by) ([a-z]+)", m => PlainVerb(L(m, 2), out var v) && !v.Noun && !Adjectives.Contains(v.Base) && !Plural.ContainsKey(v.Base) && Object(m) ? $"{G(m, 1)} {v.Ing}" : null);
        Add("بعد از be used to، فعل ing می‌گیره", "(i am|i['’]m|you are|you['’]re|he is|he['’]s|she is|she['’]s|we are|we['’]re|i was) ((?:not )?)used to ([a-z]+)", m => PlainVerb(L(m, 3), out var v) && !Plural.ContainsKey(v.Base) || State.Contains(L(m, 3)) && Bases.TryGetValue(L(m, 3), out v!) || Bases.TryGetValue(L(m, 3), out v!) && v.Base is "wake" or "work" or "live" or "drive" or "sleep" or "run" or "walk" ? $"{G(m, 1)} {G(m, 2)}used to {v.Ing}" : null);
        Add("to با فعل میاد", "(want|wants|wanted|need|needs|going|like|try|used|have|has|had) too ([a-z]+)", m => Bases.ContainsKey(L(m, 2)) && L(m, 2) != "much" ? $"{G(m, 1)} to {G(m, 2)}" : null);
        Add("too یعنی «هم» یا «زیادی»؛ اینجا to درسته", "(go|goes|went|going|come|came|back|get|got|talk|listen|speak|next|close) too(?= (?:the|a|an|my|your|his|her|their|our|this|that|school|work|bed|me|him|them|us)\\b)", "$1 to");

        // ---------- people and things ----------
        Add("برای چیزها that میاد، who برای آدمه", "((?:the|a|this|that|my|your) (?:car|book|phone|app|house|laptop|computer|movie|film|song|game|website|site|program|thing|word|picture|photo|bag|city|country|problem|file|food)) who", "$1 that");
        Add("برای آدم‌ها who میاد", "((?:the|a|this|that|my|every|any) (?:man|woman|person|guy|girl|boy|teacher|doctor|student|friend|driver|people|child|kid|men|women|children)) which", "$1 who");
        Add("news مفرده", "(news) (are|were|have)(?= )", m => Before(m, @"\band") ? null : $"{G(m, 1)} {(L(m, 2) switch { "are" => "is", "were" => "was", _ => "has" })}");
        Add("hair برای موی سر جمع بسته نمی‌شه", "(my|your|his|her) hairs((?: (?:are|were))?)", m => $"{G(m, 1)} hair{(L(m, 2) switch { " are" => " is", " were" => " was", _ => "" })}");
        Add("police جمعه", "the police (is|was|has|isn['’]t|wasn['’]t)", m => "the police " + (L(m, 1).Replace('’', '\'') switch { "is" => "are", "was" => "were", "has" => "have", "isn't" => "aren't", _ => "weren't" }));
        Add("سن با be گفته می‌شه", "(i|he|she|we|they|my [a-z]+) (have|has) (\\d{1,2}|[a-z]+(?:teen|ty)(?:[ -][a-z]+)?|ten|eleven|twelve) years" + End, m => $"{(L(m, 1) == "i" ? "I" : G(m, 1))} {(L(m, 1) == "i" ? "am" : L(m, 1) is "we" or "they" ? "are" : "is")} {G(m, 3)} years old");
        Add("این اسم شمارش‌ناپذیره و a نمی‌گیره", "(?:a|an) ((?:good |bad |great |big |nice |useful |important |new |very good |very useful |very bad |very important |really good |really useful )?(?:news|information|advice|homework|furniture|equipment|luggage|weather|traffic|knowledge|software|progress))" + End, m => Before(m, @"\b(?:what|such)") && false ? null : (G(m, 1).EndsWith("advice") || G(m, 1).EndsWith("news") || G(m, 1).EndsWith("information") ? "some " : "") + G(m, 1));
        Add("این‌ها جمعن، پس are میاد", "(these|those) (is|was|has)(?= )", m => $"{G(m, 1)} {(L(m, 2) switch { "is" => "are", "was" => "were", _ => "have" })}"); Add("برای جمع these میاد", Clause + "this are", "these are");
        Add("فاعل جمعه", Clause + "(the (?:[a-z]+ )?)([a-z]+s|children|people|men|women) (is|was|has|isn['’]t|wasn['’]t|doesn['’]t)", m =>
        {
            string w = L(m, 2); if (!Single.TryGetValue(w, out var one) && w != "people" || one == w || w is "news" or "series" or "states" or "means" or "species" or "games" or "nations" or "times" or "sales" or "works" or "sims" or "simpsons") return null;
            if (Regex.IsMatch(G(m, 1), @" (?:of|in|on|at|for|with|and|that|to|by|from|user|if|is) $") || Before(m, @"\b(?:of|and|than|one|each|every|none|with|which)")) return null;
            return $"{G(m, 1)}{G(m, 2)} " + (L(m, 3).Replace('’', '\'') switch { "is" => "are", "was" => "were", "has" => "have", "isn't" => "aren't", "wasn't" => "weren't", _ => "don't" });
        });
        Add("one of و each of مفرده", "((?:one|each|every one) of (?:the|my|our|his|her|their|your|these|those|them|us|you)(?: [a-z]+s)?) (are|were|have)(?= )", m => Before(m, @"\b(?:if|only|the)") ? null : $"{G(m, 1)} {(L(m, 2) switch { "are" => "is", "were" => "was", _ => "has" })}");
        Add("صفت عالی the می‌خواد", "(am|is|are|was|were|he['’]s|she['’]s|it['’]s|i['’]m) ((?:tall|big|small|fast|old|young|strong|cheap|high|long|short|smart|rich|nice|hard|great|clos|larg|near|bigg|happi|easi|funni)est|best|worst|most [a-z]+) ([a-z]+)(?= (?:in|of|on|i|ever|at|that)\\b)", m => Dones.ContainsKey(L(m, 3)) || L(m, 3) is "of" or "in" or "to" or "when" or "if" or "likely" || L(m, 2) == "most likely" ? null : $"{G(m, 1)} the {G(m, 2)} {G(m, 3)}");
        Add("everyday صفته؛ «هر روز» دو کلمه‌ست", "everyday" + @"(?=\s*(?:[.!?,;]|\n|$)| (?:and|but|at|in|because|for|from|i|he|she|we|they|when|after|before|to|with)\b)", "every day");
        Add("here یعنی اینجا، hear یعنی شنیدن", "(right|over|come|came|live|lived|lives|been|stay|stayed|are|is|am|was|were|get|got|out) hear" + End, "$1 here");
        Add("بعدش جمعه، پس are میاد", "there is (a lot of|lots of) (people|[a-z]+s)(?= |[.!?,]|$)", m => L(m, 2) == "people" || Single.ContainsKey(L(m, 2)) && L(m, 2) != "news" ? $"there are {G(m, 1)} {G(m, 2)}" : null);
        Add("here یعنی اینجا، hear یعنی شنیدن", "(there (?:is|are|was|were) [a-z ]{3,25}) hear" + End, "$1 here");
        Add("let's یعنی بیا با هم", @"(?<=^|\n|[.!?,] ?|\bso |\bok |\bokay )lets (not |all )?([a-z]+)", m => Bases.ContainsKey(L(m, 2)) ? $"let's {G(m, 1)}{G(m, 2)}" : null);

        Add("one of مفرده، پس فعل s می‌گیره", "(one of (?:my|our|his|her|their|your|the) [a-z]+s) (live|work|want|need|like|know|think|say|go|speak|love|come|help|play|study)(?= )", m => Before(m, @"\b(?:let|make|made|help|see|saw|did|does|can|will|would)") ? null : $"{G(m, 1)} {Bases[L(m, 2)].S}");
        // ---------- reported questions ----------
        Add("سؤالِ وسط جمله، ترتیب عادی داره", "(asked|asks|ask|asking|know|knows|knew|wonder|wondering|understand|remember|(?:tell|told|tells|asked|ask|explain) (?:me|him|her|them|us|you)) (what|where|when|why|how|who) (do|does|did) " + Subject + " ([a-z]+)", m =>
        {
            if (!Bases.TryGetValue(L(m, 5), out var v)) return null;
            return $"{G(m, 1)} {G(m, 2)} {Who(m, 4)} {(L(m, 3) == "did" ? v.Past : Third(L(m, 4)) ? v.S : v.Base)}";
        });
        Add("سؤالِ وسط جمله، ترتیب عادی داره", "(asked|know|knows|knew|wonder|wondering|understand|remember|sure|(?:tell|told|asked|ask) (?:me|him|her|them|us)) (what|where|when|why|how|who) (is|are|was|were|can|will|should) " + Subject + "(?! that)", m => $"{G(m, 1)} {G(m, 2)} {Who(m, 4)} {G(m, 3)}");
        Add("سؤالِ وسط جمله، ترتیب عادی داره", "(asked|know|knows|knew|wonder|understand|remember|(?:tell|told|asked|ask) (?:me|him|her|them|us)) (what|where|when|why|how|who) (is|are|was|were) ((?:the|my|your|his|her|our|their) [a-z]+(?: (?!in|on|at|for|to|of|with|doing|going)[a-z]+)?)" + End, "$1 $2 $4 $3");
        Add("time بعدش ترتیب عادی داره", "(know|tell me|asked me|ask) what time is it", "$1 what time it is");

        // ---------- time ----------
        Add("کاری که هنوز ادامه داره با has میاد", "(he|she) (works|lives|studies|is)( [^.!?\n]{0,30}?)? since(?= )", m => L(m, 2) == "is" && !Regex.IsMatch(G(m, 3), @"^ (?:here|there|sick|married|busy|in|at|single|away)\b", RegexOptions.IgnoreCase) ? null : $"{G(m, 1)} has {(L(m, 2) switch { "works" => "worked", "lives" => "lived", "studies" => "studied", _ => "been" })}{G(m, 3)} since");
        Add("کاری که هنوز ادامه داره با have been میاد", "(i am|i['’]m|we are|we['’]re|they are) ((?:here|there|sick|married|busy|single|away|in [a-z]+|at [a-z]+)) (since|for)(?= (?:\\d|yesterday|last|monday|two|three|a |the morning|this morning))", m => $"{Regex.Match(G(m, 1), "^[A-Za-z]+").Value} have been {G(m, 2)} {G(m, 3)}");
        Add("زمان جمله گذشته‌ست، پس فعل هم گذشته می‌شه", "((?:my|his|her|our|your|their) (?:" + People + ")s?) ([a-z]+)", m => Regex.IsMatch(Sentence(m), PastTime, RegexOptions.IgnoreCase) && !Regex.IsMatch(Sentence(m), @"\b(?:since|every|did|to)\b", RegexOptions.IgnoreCase) && !Before(m, @"\b(?:and|with|to|for|of|see|saw|let|make|made|help|helped|do|does|can|will)") && (PlainVerb(L(m, 2), out var v) || Ss.TryGetValue(L(m, 2), out v!) && !Single.ContainsKey(L(m, 2))) && !Mind.Contains(v.Base) && (!v.Noun || Object(m)) && v.Base != "be" ? $"{G(m, 1)} {v.Past}" : null);
    }
}
