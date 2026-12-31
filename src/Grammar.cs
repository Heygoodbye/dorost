using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Dorost;

/// <summary>Small, precise rules for slips a dictionary cannot see. Each one must be safe on correct text.</summary>
public static class Grammar
{
    private static readonly List<(Regex, MatchEvaluator)> Rules = new();

    private static void Add(string pattern, string with) => Rules.Add((R(pattern), m => Keep(m.Value, m.Result(with))));
    private static void Add(string pattern, Func<Match, string> with) => Rules.Add((R(pattern), m => Keep(m.Value, with(m))));
    private static Regex R(string p) => new(@"\b(?:" + p + @")\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static string Keep(string old, string now) => char.IsUpper(old[0]) && now.Length > 0 ? char.ToUpperInvariant(now[0]) + now[1..] : now;

    private static readonly Dictionary<string, string> Base = ("went go|came come|saw see|did do|had have|got get|took take|gave give|made make|knew know|thought think|told tell|said say|found find|" +
        "bought buy|brought bring|left leave|ate eat|drank drink|wrote write|spoke speak|broke break|began begin|ran run|slept sleep|felt feel|heard hear|kept keep|lost lose|met meet|paid pay|" +
        "sent send|sold sell|understood understand|won win|wanted want|needed need|worked work|liked like|called call|asked ask|tried try|used use|looked look|started start|finished finish|" +
        "played play|helped help|watched watch|opened open|closed close|changed change|happened happen|received receive|believed believe|remembered remember|forgot forget|drove drive|flew fly|grew grow|taught teach|chose choose|fell fall|studied study|learned learn")
        .Split('|').Select(p => p.Split(' ')).ToDictionary(p => p[0], p => p[1]);
    private static readonly string Past = string.Join('|', Base.Keys);

    static Grammar()
    {
        // have / of
        Add(@"(could|should|would|might|must) of(?= (?!course))", "$1 have");
        Add(@"(could|should|would|might|must)n['’]t of", "$1n't have");
        // your / you're, its / it's, their / there
        Add(@"your (welcome|not|going|gonna|coming|doing|being|getting|making|trying|looking|talking|saying|very|really|so|too|the|a|an|always|never|already|still|supposed|kidding|joking|wrong|crazy|awesome|amazing|beautiful|late|sure|probably)(?! \w*(?:ness|ity)\b)(?= |[.!?,]|$)", m => NotNoun(m, "you're"));
        Add(@"(?<=^|[.!?,] |\bif |\bthink |\bthat |\bbecause |\bsince |\bhope |\bknow )your right(?=$|[.!?,]| about)", "you're right");
        Add(@"you['’]re (own|name|phone|house|car|email|number|friend|friends|family|mother|father|brother|sister|life|job|account|password|computer|laptop|website|project|code|message|help|time|opinion|answer|question|team|book|room|address)", "your $1");
        Add(@"its (not|been|going|a|an|the|very|really|so|too|just|ok|okay|fine|good|bad|great|nice|time to|like|because|also|still|always|never|already|me|raining|cold|hot|hard|easy|possible|impossible|important|true|getting|working|funny|crazy|weird|better|easier|harder|more|too late)(?= |[.!?,]|$)", m => m.Groups[1].Value.ToLowerInvariant() is var g && Previous(m, @"\b(?:has|of|in|on|with|for|to|from|by|at|all|lost|and|into)\s+$") ? m.Value : "it's " + g);
        Add(@"it['’]s (own|self)", m => m.Groups[1].Value.ToLowerInvariant() == "self" ? "itself" : "its own");
        Add(@"their (is|are|was|were|isn['’]t|aren['’]t|will be|has been|have been|must be|should be|might be)", "there $1");
        Add(@"there (house|car|parents|kids|children|family|friends|names|own|website|team|app|products?|customers|lives|jobs)(?= |[.,!?]|$)", m => Previous(m, @"\b(?:is|are|was|were|out|over|in|from|go|goes|get|been)\s+$") ? m.Value : "their " + m.Groups[1].Value);
        Add(@"(?:their|there) (going to|coming|trying to|not going|doing|playing|working on)(?= )", m => Previous(m, @"\b(?:is|are|was|were|be|over|out|been|with|from|of|in|to|by|for)\s+$") ? m.Value : "they're " + m.Groups[1].Value);
        Add(@"(go|went|going|goes|been|over|stay|stayed|live|lived|right|out|up|down) their(?=[.!?,]|$)", "$1 there");
        Add(@"(where|who) (.{2,20}) form(?=\s*(?:[.!?]|$))", "$1 $2 from");
        Add(@"(want|wants|need|needs|have|has|had|going|like|wanted|able) to by (a|an|the|some|new|it|one|more|this|that)", "$1 to buy $2");
        Add(@"the whether(?! or\b)", "the weather");
        // then / than, to / too, lose
        Add(@"(more|less|better|worse|bigger|hotter|colder|warmer|richer|nicer|smarter|lighter|thinner|happier|smaller|faster|slower|older|younger|higher|lower|easier|harder|cheaper|stronger|taller|longer|shorter|greater|earlier|later|rather|other) then(?= (?:i|you|he|she|it|we|they|me|him|her|us|them|my|your|his|our|their|this|that|these|those|the|a|an|ever|before|any|one|two|yesterday|last|expected|usual|\d+))", "$1 than");
        Add(@"more ([a-z]+(?:ful|ive|ing|ous|ent|ant|able|ible|al|ic|ed|ly|ular|ult)|modern|recent|complex|simple|important) then(?= (?:i|you|he|she|it|we|they|me|him|her|us|them|my|your|his|our|their|this|that|the|a|an|ever|before)\b)", "more $1 than");
        Add(@"its (?:to|too) (much|many|late|early|expensive|difficult|slow|fast|big|small|bad|hot|cold|hard|easy|far|long|dangerous|loud|dark|heavy|short)(?= (?:to|for|today|now|here|there|and|but|i)\b|[.!?,]|$)", "it's too $1");
        Add(@"to (much|many|late|early|expensive|difficult|slow|fast|big|small|bad|tired|busy|hot|cold)(?= (?:to|for|work|time|money|people|of|and|today|now|here|there|in|at|tonight|right|already|but|because)\b|[.!?,]|$)", m => Previous(m, @"\b(?:is|its|are|was|were|be|it['’]s|i['’]m|you['’]re|way|not|got|came|too|eat|ate|have|has|had|there['’]s|spend|spent|drink|asking)\s+$") ? "too " + m.Groups[1].Value : m.Value);
        Add(@"me to(?=[.!?]|$)", m => Previous(m, @"(?:^|[.!?,]\s*)$") ? "me too" : m.Value);
        Add(@"(to|will|gonna|won['’]t|don['’]t|can['’]t|would|might|could|did|didn['’]t) loose", "$1 lose");
        // agreement
        Add(@"(he|she|it) don['’]?t", "$1 doesn't");
        Add(@"(?<!\b(?:does|did|doesn't|didn't|can|could|will|would|should|may|might|must|let|make|makes|made|if|help|helps|to|and|than|when|that|had|have|but|shall|cannot|can't|won't|couldn't|wouldn't|shouldn't|recommend|suggest|insist|see|saw|hear) )(he|she) have(?! (?:been )?\w+ed by)", "$1 has");
        Add(@"i (has|is|are)(?= )", m => Previous(m, @"\b(?:and|or|that|than|like|what)\s+$") ? m.Value : m.Groups[1].Value.ToLowerInvariant() == "has" ? "I have" : "I am");
        Add(@"(you|we|they) (was|is)(?= |[.!?,]|$)", m => !Previous(m, @"(?:^|[.!?,;:]|\b(?:but|because|so|if|when|that|while|think|know))\s*$") ? m.Value : m.Groups[1].Value + (m.Groups[2].Value.ToLowerInvariant() == "was" ? " were" : " are"));
        Add(@"(everyone|everybody|someone|somebody|nobody|everything|nothing) (are|have)(?= )", m => Previous(m, @"\b(?:does|did|can|could|will|would|should|let|and|of|to|make|has)\s+$") ? m.Value : m.Groups[1].Value + (m.Groups[2].Value.ToLowerInvariant() == "are" ? " is" : " has"));
        Add(@"(did|does|do|can|could|will|would|should)(n['’]t| not) (" + Past + ")", m => m.Groups[1].Value + m.Groups[2].Value + " " + Base[m.Groups[3].Value.ToLowerInvariant()]);
        Add(@"did (i|you|he|she|it|we|they) (" + Past + ")", m => "did " + m.Groups[1].Value + " " + Base[m.Groups[2].Value.ToLowerInvariant()]);
        Add(@"(can|could|will|should|must) to (?=[a-z]{2,})", m => Previous(m, @"\b(?:the|a|an|his|her|their|my|your|own|free|of)\s+$") ? m.Value : m.Groups[1].Value + " ");
        const string free = @"(?<!\b(?:does|did|doesn['’]t|didn['’]t|do|can|could|will|would|should|may|might|must|let|lets|make|makes|made|help|helped|helps|if|to|and|or|than|that|had|have|has|but|shall|cannot|can['’]t|won['’]t|couldn['’]t|wouldn['’]t|shouldn['’]t|recommend|suggest|insist|see|saw|hear|heard|watch|watched|of|for|with|lest|who|what|like|between|from) )";
        Add(free + @"(he|she) (always |never |often |usually |sometimes |also |really |still |just |only )?(go|want|need|like|know|think|say|make|work|live|lie|come|get|look|do|love|play|speak|try|study|use|feel|tell|give|take|eat|watch|call|ask)(?= |[.!?,]|$)", m => m.Groups[1].Value + " " + m.Groups[2].Value + ThirdPerson(m.Groups[3].Value));
        Add(free + @"(i|you|we|they) (always |never |often |usually |sometimes |also |really |still |just |only )?(goes|wants|needs|likes|knows|thinks|says|makes|works|lives|comes|gets|looks|does|loves|has|plays|speaks|tries|uses|feels)(?= |[.!?,]|$)", m => m.Groups[1].Value + " " + m.Groups[2].Value + (m.Groups[3].Value.ToLowerInvariant() switch { "goes" => "go", "does" => "do", "has" => "have", "tries" => "try", var x => x[..^1] }));
        Add(free + @"(he|she) are(?= |[.!?,]|$)", "$1 is");
        // Persian-speaker slips
        Add(@"(i am|i['’]m|we are|we['’]re|you are|you['’]re|they are|they['’]re) (not )?agree(?! ?d)", m => { string s = m.Groups[1].Value.Split(' ', '\'', '’')[0]; return (s.ToLowerInvariant() == "i" ? "I" : s) + (m.Groups[2].Success ? " don't agree" : " agree"); });
        Add(@"i have (\d+|[a-z]+(?:teen|ty)(?:[ -][a-z]+)?) years old", "I am $1 years old");
        Add(@"(depend|depends|depended|depending) (?:to|of)(?= )", "$1 on");
        Add(@"(married) with", "$1 to");
        Add(@"(discuss|discussed|discussing) about", "$1");
        Add(@"(explain|explained|describe|described|suggest|suggested) me", m => m.Groups[1].Value + " to me");
        Add(@"(more) (better|worse|easier|faster|bigger|cheaper|stronger|smaller|older|younger|happier)", "$2");
        Add(@"most (best|worst|biggest|easiest|fastest|cheapest)", "$1");
        Add(@"(informations|advices|equipments|homeworks|furnitures|knowledges|feedbacks|softwares|researches show)", m => m.Value.ToLowerInvariant() switch { "researches show" => "research shows", var x => x[..^1] });
        Add(@"(an|one) (information|advice)", m => "some " + m.Groups[2].Value);
        Add(@"since (\d+|two|three|four|five|six|seven|eight|nine|ten|many|several) (days|weeks|months|years|hours|minutes)(?! ago)", "for $1 $2");
        Add(@"(look|looking) forward to (hear|see|meet|work|talk|speak)", "$1 forward to $2ing");
        Add(@"(two|three|four|five|six|seven|eight|nine|ten|many|several|few|\d{2,}|[2-9]) (day|week|month|year|hour|minute)(?= (?:ago|later|now|before)\b|[.!?,]|$)", "$1 $2s");
        Add(@"any (?:where|body|thing) (?=else|is)", m => m.Value.Remove(3, 1));
        Add(@"some (one|body|times)(?= (?:is|was|has|who|else|i|you|we|they|he|she|it)\b)", m => "some" + m.Groups[1].Value);
        Add(@"can not", "cannot");
        Add(@"suppose to(?= )", m => Previous(m, @"\b(?:am|is|are|was|were|i['’]m|you['’]re|he['’]s|she['’]s|it['’]s|we['’]re|they['’]re|not)\s+$") ? "supposed to" : m.Value);
        Add(@"use to(?= (?:be|have|do|go|live|work|play|think|love|like)\b)", m => Previous(m, @"\b(?:i|he|she|it|we|they)\s+$") ? "used to" : m.Value);
        // repeated little words
        Add(@"(the|a|an|to|of|in|is|and|for|on|with|are|be|was|my|your|at|as|we|he|she|they|i)( \1)+", "$1");
        // a / an
        Add(@"a (?=[aeiou])(?!(?:uni(?![nm])|use|usa|usu|uti|eu|one|once|ubi|ukr|ura|u\b|ut[ei]|ewe|uk\b|ufo|url|usb|ux|ui\b))([a-z]{2,})", m => Previous(m, @"(?:\b(?:vitamin|plan|class|type|grade|hepatitis|option|section|part|point|team|group|a)|[-/.])\s*$") || m.Value[0] == 'A' && Regex.IsMatch(_text[..m.Index], @"[\w,]\s*$") || Regex.IsMatch(m.Groups[1].Value, "^U[A-Z]") || m.Value.EndsWith(" and") || m.Value.EndsWith(" is") || m.Value.EndsWith(" or") || m.Value.EndsWith(" as") || m.Value.EndsWith(" in") ? m.Value : "an " + m.Groups[1].Value);
        Add(@"a (hour|honest|hono[u]?r|heir|sms|mp3|html|xml|ssd|sdk|llm|mvp|seo)", "an $1");
        Add(@"an (?=[bcdfgjklmnpqrstvwyz])([a-z]*[aeiouy][a-z]{2,})(?<!\ban (?:sms|mp|mri|nba|ssl|svg|npc|fps|rpg|lcd))", m => m.Groups[1].Value.Any(char.IsUpper) ? m.Value : "a " + m.Groups[1].Value);
        Add(@"an (uni(?:versit|que|form|on|t|corn|vers)[a-z]*|use[a-z]*|usual[a-z]*|european|one|house|home|hotel|huge|happy|hard|human|hand|high|hot|hundred|husband|horse)", "a $1");
    }

    private static bool Previous(Match m, string pattern) => Regex.IsMatch(_text[..m.Index], pattern, RegexOptions.IgnoreCase);

    /// <summary>"your late father" and "your going rate" are fine; "your late." is not.</summary>
    private static string NotNoun(Match m, string with)
    {
        string g = m.Groups[1].Value.ToLowerInvariant();
        string rest = _text[(m.Index + m.Length)..];
        bool sure = g is "welcome" or "not" or "gonna" or "very" or "really" or "so" or "too" or "the" or "a" or "an" or "always" or "never" or "supposed" or "kidding" or "joking" or "still" or "already" or "probably";
        bool ends = Regex.IsMatch(rest, @"^(?:$|[.!?,]| (?:to|a|an|the|at|for|about|with|it|and|that|if|now|today|me|too|on|in)\b)");
        return sure && g != "welcome" || ends ? with + " " + m.Groups[1].Value : m.Value;
    }

    private static string ThirdPerson(string v) => v.ToLowerInvariant() switch { "go" => "goes", "do" => "does", "watch" => "watches", "try" => "tries", "study" => "studies", var x => x + "s" };

    private static readonly Dictionary<string, string> Chat = "u you|r are|ur your|pls please|plz please|thx thanks|thnx thanks|tnx thanks|ty thank_you|bcz because|bcuz because|coz because|cuz because|2moro tomorrow|tmrw tomorrow|tmr tomorrow|msg message|abt about|ppl people|sth something|smth something|gd good|gr8 great|b4 before|bday birthday|wanna want_to|gonna going_to|gotta have_to|gimme give_me|lemme let_me|dunno don't_know|kinda kind_of|cya see_you|y why|k ok"
        .Split('|').Select(p => p.Split(' ')).Where(p => p[0] is not ("wanna" or "gonna" or "gotta" or "gimme" or "lemme" or "dunno" or "kinda" or "y" or "k" or "ty")).ToDictionary(p => p[0], p => p[1].Replace('_', ' '));
    private static readonly Regex ChatWord = new(@"(?<![\w'’.\-/&+])(?:" + string.Join('|', Chat.Keys) + @")(?![\w'’\-/&+]|\.\w)", RegexOptions.Compiled);

    /// <summary>how r u → how are you. Lower case only, so R and U as names or letters survive.</summary>
    public static string Expand(string s) => ChatWord.Replace(s, m => Chat[m.Value]);

    [ThreadStatic] private static string _text = "";

    public static string Apply(string s, List<Note> notes)
    {
        foreach (var (rx, ev) in Rules) { _text = s; s = rx.Replace(s, m => { string n = ev(m); if (n != m.Value) notes.Add(new Note(m.Value, n, "گرامر")); return n; }); }
        return s;
    }
}
