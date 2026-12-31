"""Verb, noun and adjective forms for the grammar rules.  python -I forms.py <folder with lists> <src/forms.tsv>"""
import re, sys, os
D, OUT = sys.argv[1:3]
rd = lambda f: open(os.path.join(D, f), encoding='utf-8-sig').read().splitlines()
fl, forms = {}, set()
V = 'aeiou'
def s_(w): return w[:-1] + 'ies' if w[-1] == 'y' and w[-2:-1] not in V else w + 'es' if re.search('(s|x|z|ch|sh)$', w) or w in ('go', 'do', 'echo', 'veto') else w + 's'
for l in rd('en.dic')[1:]:
    w, _, f = l.partition('/')
    if re.fullmatch('[a-z]+', w): fl[w] = fl.get(w, '') + f
web = {w: int(c) for w, c in (l.split() for l in rd('en82.txt'))}
subs = {w: int(c) for w, c in (l.split() for l in rd('en50.txt'))}
common = lambda w: web.get(w, 0) > 1_500_000 or subs.get(w, 0) > 250
irr = """be was been|go went gone|come came come|see saw seen|do did done|have had had|get got got|take took taken|give gave given|make made made|know knew known|think thought thought|tell told told|say said said|find found found|buy bought bought|bring brought brought|leave left left|eat ate eaten|drink drank drunk|write wrote written|speak spoke spoken|break broke broken|begin began begun|run ran run|sleep slept slept|feel felt felt|hear heard heard|keep kept kept|lose lost lost|meet met met|pay paid paid|send sent sent|sell sold sold|understand understood understood|win won won|forget forgot forgotten|drive drove driven|fly flew flown|grow grew grown|teach taught taught|choose chose chosen|fall fell fallen|become became become|hold held held|stand stood stood|sit sat sat|catch caught caught|build built built|spend spent spent|lend lent lent|throw threw thrown|show showed shown|sing sang sung|swim swam swum|ride rode ridden|rise rose risen|wear wore worn|steal stole stolen|wake woke woken|hide hid hidden|bite bit bitten|draw drew drawn|fight fought fought|seek sought sought|shoot shot shot|shake shook shaken|lead led led|feed fed fed|bleed bled bled|dig dug dug|hang hung hung|stick stuck stuck|strike struck struck|swear swore sworn|tear tore torn|freeze froze frozen|bend bent bent|deal dealt dealt|mean meant meant|sweep swept swept|weep wept wept|slide slid slid|spin spun spun|ring rang rung|sink sank sunk|shine shone shone|light lit lit|blow blew blown|overcome overcame overcome|mistake mistook mistaken|cut cut cut|put put put|let let let|set set set|hit hit hit|hurt hurt hurt|cost cost cost|shut shut shut|quit quit quit|read read read|spread spread spread|burst burst burst|bet bet bet|lie lied lied|die died died|tie tied tied|undo undid undone|redo redid redone|rewrite rewrote rewritten"""
out, verbs = [], set()
AUX = set('can will may might must shall should would could need dare'.split()) - {'need'}
def noun(w): return w not in ('go', 'depend', 'eat', 'say', 'know') and ('M' in fl.get(w, '') or w in NOUNS)
NOUNS = set("work study stop help need want talk try walk look start finish answer change call play use love hope fear plan visit wait work rest cook dance drink fight fall feel run show report offer order practice practise support test travel trust turn vote wash watch wish worry thank please welcome complete open close clean clear dry empty free live own present correct direct separate slow warm cool calm tidy narrow lower better perfect secure mature elaborate appropriate deliberate moderate subject content object project record increase decrease export import upload download update upgrade install commit push pull merge release build".split())
def ing(w): return w[:-2] + 'ying' if w.endswith('ie') else w[:-1] + 'ing' if w.endswith('e') and not w.endswith(('ee', 'oe', 'ye')) and w != 'be' else w + 'ing'
def dbl(w): return len(w) > 2 and w[-1] not in 'aeiouwxy' and w[-2] in V and w[-3] not in V or w in ('quit', 'equip')
for x in irr.split('|'):
    b, p, pp = x.split(); verbs.add(b)
    if b == 'be': continue
    g = b + b[-1] + 'ing' if b in ('get cut put let set hit shut quit run win begin sit swim dig spin forget bet').split() else ing(b)
    out.append(('v', b, 'has' if b == 'have' else s_(b), p, pp, g, 'n' if noun(b) else '-'))
for w, f in fl.items():
    if w in ('friend', 'people') or w in verbs or w in AUX or len(w) < 3 or not common(w): continue
    if 'D' in f and 'G' in f and w + 'e' in fl and common(w + 'e') and w not in ('breath', 'cloth'): continue   # cared, caring belong to care, not car
    if 'D' in f and 'G' in f: ed, g = (w + 'd' if w[-1] == 'e' else w[:-1] + 'ied' if w[-1] == 'y' and w[-2] not in V else w + 'ed'), ing(w)
    elif dbl(w) and w + w[-1] + 'ed' in fl and w + w[-1] + 'ing' in fl: ed, g = w + w[-1] + 'ed', w + w[-1] + 'ing'
    else: continue
    out.append(('v', w, s_(w), ed, ed, g, 'n' if noun(w) or 'T' in f or 'Y' in f or 'P' in f else '-'))
# stems the dictionary only reaches through a prefix (depend, from pend): accept when every form is an attested word
known = {x[1] for x in out if x[0] == 'v'}; added = []
for w in web:
    if len(w) < 4 or w in known or w in verbs or w in AUX or w in fl and 'M' in fl[w] or not common(w) or w.endswith(('ed', 'ing', 's')) or dbl(w) or w + 'e' in web: continue   # car is not the verb of cared
    e, g = (w + 'd' if w[-1] == 'e' else w[:-1] + 'ied' if w[-1] == 'y' and w[-2] not in V else w + 'ed'), ing(w)
    if e in web and g in web and s_(w) in web and w not in ('friend', 'brother'): out.append(('v', w, s_(w), e, e, g, '-' if w in ('depend', 'happen', 'agree', 'allow') else 'n')); added.append(w)
print('added', len(added), added[:60])
for a, b in (x.split() for x in "brother brothers|friend friends|child children|man men|woman women|person people|foot feet|tooth teeth|mouse mice|goose geese|wife wives|life lives|knife knives|leaf leaves|half halves|shelf shelves|wolf wolves|thief thieves".split('|')): out.append(('n', a, b))
mass = set("information money water news time work music love help fun stuff sugar milk coffee tea food rice bread weather traffic air advice knowledge software hardware furniture homework luggage research progress evidence equipment energy power electricity internet sleep health education experience peace".split())
for w, f in fl.items():
    if 'S' in f and 'M' in f and len(w) > 2 and common(w) and w not in ('man', 'woman', 'person', 'foot', 'life', 'leaf', 'half', 'shelf', 'news', 'people', 'other', 'one', 'more', 'lot', 'few', 'must', 'like', 'back', 'down', 'over', 'under', 'out', 'off', 'yes', 'why', 'how', 'who', 'this'): out.append(('n', w, s_(w)))
    if ('T' in f or 'P' in f or 'Y' in f and 'M' not in f) and common(w) and w != 'friend': out.append(('a', w))
for w in "work study".split(): out.append(('n', w, s_(w)))
open(OUT, 'w', encoding='utf-8', newline='\n').write('\n'.join('\t'.join(x) for x in out) + '\n'); print(len(out), 'forms', sum(x[0] == 'v' for x in out), 'verbs')
