"""Builds src/words.bin from the downloaded word lists.  python -I build.py <folder with lists> <output>"""
import gzip, math, os, re, struct, sys
from collections import defaultdict
D, OUT = sys.argv[1], sys.argv[2]
rd = lambda f: open(os.path.join(D, f), encoding='utf-8-sig').read().splitlines()

# ---------- English ----------
web = {w: int(c) for w, c in (l.split() for l in rd('en82.txt'))}
subs = {w: int(c) for w, c in (l.split() for l in rd('en50.txt'))}
NW, NS = sum(web.values()), sum(subs.values())

rules = defaultdict(list); cross = {}
for l in rd('en.aff'):
    p = l.split()
    if len(p) == 4 and p[0] in ('PFX', 'SFX') and p[2] in ('Y', 'N'): cross[p[1]] = p[2] == 'Y'
    elif len(p) >= 5 and p[0] in ('PFX', 'SFX'):
        rules[p[1]].append((p[0], '' if p[2] == '0' else p[2], p[3], re.compile(('^' + p[4]) if p[0] == 'PFX' else (p[4] + '$'))))
def affix(w, f, kind):
    for k, strip, add, cond in rules.get(f, []):
        if k != kind or not cond.search(w): continue
        if k == 'SFX' and w.endswith(strip): yield w[:len(w) - len(strip)] + add
        if k == 'PFX' and w.startswith(strip): yield add + w[len(strip):]
forms = set(); 
for l in rd('en.dic')[1:]:
    w, _, fl = l.partition('/')
    if not re.fullmatch(r"[A-Za-z]+(?:'[A-Za-z]+)*", w) or 'c' in fl or '!' in fl: continue
    forms.add(w)
    for f in fl:
        if f == 'M': continue
        for s in affix(w, f, 'SFX'): forms.add(s)
        for s in affix(w, f, 'PFX'):
            forms.add(s)
            for g in fl:
                if g != 'M' and cross.get(g):
                    for t in affix(s, g, 'SFX'): forms.add(t)
display = {}
for w in forms:
    lo = w.lower()
    if w == lo: display[lo] = lo
    elif lo not in display: display[lo] = w
lower_forms = {w for w in forms if w == w.lower()}

contr = {"i'm":4e-3,"don't":5e-3,"it's":4e-3,"that's":3e-3,"can't":1.5e-3,"you're":3e-3,"i'll":1.5e-3,"didn't":1.3e-3,"i've":1.2e-3,
 "he's":1.5e-3,"she's":8e-4,"we're":1.3e-3,"they're":7e-4,"what's":1.3e-3,"let's":9e-4,"there's":8e-4,"i'd":7e-4,"doesn't":7e-4,"isn't":6e-4,
 "won't":6e-4,"you'll":6e-4,"we'll":6e-4,"wasn't":4e-4,"couldn't":3e-4,"wouldn't":4e-4,"you've":5e-4,"we've":4e-4,"aren't":2.5e-4,"haven't":3e-4,
 "you'd":3e-4,"he'll":2e-4,"she'll":1e-4,"they'll":1e-4,"they've":1e-4,"he'd":2e-4,"she'd":1e-4,"we'd":1e-4,"they'd":1e-4,"who's":3e-4,
 "where's":3e-4,"how's":2e-4,"here's":3e-4,"shouldn't":2e-4,"hasn't":1.5e-4,"hadn't":8e-5,"weren't":1e-4,"it'll":1e-4,"it'd":3e-5,"that'll":5e-5,
 "ain't":2e-4,"y'all":3e-5,"o'clock":7e-5,"mustn't":2e-5,"needn't":1e-5,"could've":3e-5,"should've":4e-5,"would've":4e-5,"might've":1e-5,
 "ma'am":1e-4,"everyone's":5e-5,"everything's":5e-5,"someone's":4e-5,"nobody's":3e-5,"when's":2e-5,"why's":1e-5,"that'd":2e-5,"there'll":1e-5,"who'll":1e-5,"who'd":2e-5,"who've":1e-5,"what're":1e-5,"what'll":1e-5}
extra = [l.strip() for l in open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'modern.txt'), encoding='utf-8') if l.strip() and l[0] != '#']
extras = {}
for l in extra:
    p = l.split('\t') if '\t' in l else [l]
    for w in p[0].split(): extras[w.lower()] = w
en = {}
for w in set(web) | set(display) | set(extras) | set(contr):
    p = 0.5 * web.get(w, 0) / NW + 0.5 * subs.get(w, 0) / NS
    if "'" in w: p = contr.get(w, 1e-8)
    if w in extras: p = max(p, 3e-6)
    if w in display and len(w) > 1: p = max(p, 2e-9)
    if len(w) == 1 and w not in 'ai': continue
    if p <= 0: continue
    en[w] = p
# contraction leftovers of the subtitle tokenizer
for w in ('don','didn','doesn','isn','wasn','couldn','wouldn','ll','ve','re','aren','haven','hasn','shouldn','ain','weren','hadn','mon'):
    if w in en: en[w] = min(en[w], 0.5 * web.get(w, 0) / NW + 1e-9)
def flags(w):
    """1 capitalised, 2 odd case (see table), 4 known to Hunspell or modern list, 8 slang"""
    d = w if w in lower_forms else extras.get(w) or display.get(w, w)
    f = 0
    if d != w: f = 1 if d == w[0].upper() + w[1:] else 2
    if w in display or w in extras or w in contr: f |= 4
    return f, d

def trie(words):
    """breadth-first, children contiguous and sorted"""
    ws = sorted(words, key=lambda s: [ord(c) for c in s]); ids = {}
    ch, first, count, wid = [0], [0], [0], [-1]
    q = [(0, 0, len(ws), 0)]; i = 0
    while i < len(q):
        n, a, b, d = q[i]; i += 1
        if len(ws[a]) == d: wid[n] = a; ids[ws[a]] = a; a += 1
        first[n] = len(ch); c = 0
        while a < b:
            e = a; x = ws[a][d]
            while e < b and ws[e][d] == x: e += 1
            ch.append(ord(x)); first.append(0); count.append(0); wid.append(-1)
            q.append((len(ch) - 1, a, e, d + 1)); c += 1; a = e
        count[n] = c
    return ws, ids, (ch, first, count, wid)
score = lambda p: min(255, max(0, round(-math.log10(p) * 20)))

out = bytearray()
def put(fmt, *a): out.extend(struct.pack('<' + fmt, *a))
def puts(s): b = s.encode(); put('H', len(b)); out.extend(b)
def putlex(words, sc, fl, disp):
    ws, ids, (ch, first, count, wid) = trie(words)
    put('ii', len(ws), len(ch))
    put(f'{len(ch)}H', *ch); put(f'{len(ch)}i', *first); put(f'{len(ch)}B', *count); put(f'{len(ch)}i', *wid)
    put(f'{len(ws)}B', *[sc(w) for w in ws]); put(f'{len(ws)}B', *[fl(w) for w in ws])
    put('i', len(disp))
    for k, v in disp.items(): put('i', ids[k]); puts(v)
    return ids
odd = {w: flags(w)[1] for w in en if flags(w)[0] & 2}
ids = putlex(en, lambda w: score(en[w]), lambda w: flags(w)[0], odd)
bi = {}
for l in rd('bi.txt'):
    a, b, c = l.split(); c = int(c)
    if a in ids and b in ids: bi[ids[a] << 20 | ids[b]] = score(c / 1.02e12)
ks = sorted(bi); put('i', len(ks)); put(f'{len(ks)}Q', *ks); put(f'{len(ks)}B', *[bi[k] for k in ks])
print('english', len(en), 'bigrams', len(ks), 'odd case', len(odd))

# ---------- Persian ----------
Z = '\u200c'
tr = str.maketrans({'ي': 'ی', 'ك': 'ک', 'ى': 'ی', 'ة': 'ه', 'ۀ': 'ه', 'أ': 'ا', 'إ': 'ا', 'ؤ': 'و', **{c: None for c in 'ًٌٍَُِّْـٰٔ'}})
norm = lambda s: s.translate(tr)
ok = re.compile('^[آ-یءئپچژکگ]+$')
lil, zw = {}, {}
for l in rd('fa.dic')[1:]:
    w, _, fl = l.partition('/'); w = norm(w).strip(Z); k = w.replace(Z, '')
    if not ok.match(k): continue
    lil[k] = lil.get(k, '') + fl
    zw.setdefault(k, set()).add(w)
cnt = defaultdict(int)
for l in rd('fa50.txt'):
    w, c = l.split(); w = norm(w).replace(Z, '')
    if ok.match(w): cnt[w] += int(c)
NF = sum(cnt.values())
fa = {}
for w in set(cnt) | set(lil):
    if len(w) == 1 and w not in 'وو': continue
    if w not in lil and cnt[w] < 40: continue
    fa[w] = cnt.get(w, 0) / NF + (1e-8 if w in lil else 0)
def ffa(w):
    """1 in Lilak, 2 Lilak spells it only with a half-space, 4 takes plural ha, 8 verb form after mi"""
    f = 0
    if w in lil:
        f |= 1
        if all(Z in s for s in zw[w]): f |= 2
        if 'sg' in lil[w] or 'sd' in lil[w]: f |= 4
    if w in lil and any(x in lil[w] for x in ('sp', 'sc', 'sm')): f |= 16
    if 'می' + w in zw and any(s.startswith('می' + Z) for s in zw['می' + w]): f |= 8
    return f
dz = {w: min((s for s in zw[w]), key=len) for w in fa if w in lil and ffa(w) & 2}
putlex(fa, lambda w: score(fa[w]), ffa, dz)
print('persian', len(fa), 'half-space forms', len(dz))
open(OUT, 'wb').write(gzip.compress(bytes(out), 9, mtime=0)); print('raw', len(out), 'packed', os.path.getsize(OUT))
