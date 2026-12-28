"""Build offline enrichment from .cache/study/{wordnet.zip,cmn-eng.zip,cmudict.dict,LICENSE} and ECDICT CSV.
Run from the project root with Python 3 and the CSV path as argument. See study-credits.txt.
"""
import ctypes, csv, sys, re, zipfile
from pathlib import Path
from collections import defaultdict
cache = Path('.cache/study')
out = Path('assets')
data = defaultdict(lambda: ['', '', '', '', '', ''])
words = {}
levels = dict(zk='中考', gk='高考', cet4='四级', cet6='六级', ky='考研', ielts='雅思', toefl='托福', gre='GRE')
with open(sys.argv[1], encoding='utf-8-sig', newline='') as f:
    for r in csv.DictReader(f):
        w = r['word'].lower()
        if not re.fullmatch('[a-z]+', w) or not r['translation']: continue
        tags = ' · '.join(v for t,v in levels.items() if t in r['tag'].split())
        if tags: data[w][0] = tags
        words[w] = int(r['frq'] or 0) or int(r['bnc'] or 0) or 999999
wn = zipfile.ZipFile(cache/'wordnet.zip')
for pos in ['adj','verb','noun','adv']:
    syn, ant = {}, defaultdict(list)
    for row in wn.read('wordnet/data.'+pos).decode().splitlines():
        if not row[:1].isdigit(): continue
        t = row.partition('|')[0].split()
        i = 4+2*int(t[3],16)
        syn[t[0]] = [x.partition('(')[0] for x in t[4:i:2]]
        for k in range(i+1,i+1+4*int(t[i]),4):
            if t[k]=='!' and t[k+3]!='0000':
                ant[t[0]].append((int(t[k+3][:2],16)-1,t[k+1],int(t[k+3][2:],16)-1))
    for row in wn.read('wordnet/index.'+pos).decode().splitlines():
        if row.startswith(' '): continue
        t = row.split()
        w = t[0]
        if w not in words: continue
        key = t[-int(t[2])]
        near = sorted((v for v in syn[key] if v in words and v!=w),key=words.get)
        opposite = [syn[j][k] for i,j,k in ant[key] if j in syn and syn[key][i]==w and syn[j][k] in words]
        for col, choices in [(1,near),(2,opposite)]:
            if choices and not data[w][col]: data[w][col] = pos+' '+' '.join(choices[:3])
# Split the first pronunciation using attested word-initial clusters as onsets.
phones = {}
onsets = {()}
for row in (cache/'cmudict.dict').read_text(encoding='utf8').splitlines():
    w,*a = row.partition('#')[0].split()
    if w not in words: continue
    vowels = [i for i,s in enumerate(a) if s[-1].isdigit()]
    if not vowels: continue
    if words[w]<30000: onsets.add(tuple(a[:vowels[0]]))
    if len(vowels)>1: phones[w]=(a,vowels)
for w,(a,vowels) in phones.items():
    edges = [0]
    for p,q in zip(vowels,vowels[1:]):
        edges.append(next(i for i in range(p+1,q+1) if tuple(a[i:q]) in onsets))
    data[w][3] = '|'.join(' '.join(a[i:j]) for i,j in zip(edges, edges[1:]+[len(a)]))
pairs = zipfile.ZipFile(cache/'cmn-eng.zip')
credits = {}
def simplified(zh):
    buf = ctypes.create_unicode_buffer(len(zh)+1)
    if not ctypes.windll.kernel32.LCMapStringW(0x804,0x02000000,zh,-1,buf,len(buf)): return zh
    return buf.value
for line in pairs.read('cmn.txt').decode('utf8').splitlines():
    en,zh,attr = line.split('\t')
    if not 20<=len(en)<=95 or re.search(r'\d|https|@',en): continue
    zh=simplified(zh)
    for w in set(re.findall("[a-z']+",en.lower())):
        if w not in words or data[w][4]: continue
        data[w][4:] = [en,zh]
        credits[en,zh] = attr
for w,en,zh in [('true','Is it true that you won the race?','你赢了比赛，这是真的吗？'),('apple','She cut the apple in half.','她把苹果切成了两半。'),('happy','I am happy to see you again.','很高兴再次见到你。'),('beautiful','What a beautiful view!','多美的景色啊！'),('study','We study English together after school.','放学后我们一起学英语。')]:
    data[w][4:]=[en,zh]
data['happy'][1]='adj glad pleased'
data['true'][1]='adj correct accurate'
data['beautiful'][1]='adj lovely attractive'
with (out/'study.tsv').open('w',encoding='utf8',newline='\n') as f:
    for w in sorted(data):
        print(w,*data[w],sep='\t',file=f)
with (out/'study-credits.txt').open('w',encoding='utf8') as f:
    print('Levels: ECDICT https://github.com/skywind3000/ECDICT\nWord relationships: https://wordnet.princeton.edu/',wn.read('wordnet/LICENSE').decode(),file=f)
    print('US pronunciation: https://github.com/cmusphinx/cmudict (syllable divisions estimated locally)',(cache/'LICENSE').read_text(),file=f)
    print('Examples selected from https://www.manythings.org/anki/cmn-eng.zip\nhttps://tatoeba.org/ · https://creativecommons.org/licenses/by/2.0/fr/ · Chinese normalized to simplified characters. Original sentence IDs and authors',file=f)
    for (e,z),by in sorted(credits.items()): print(e,z,by,sep='\t',file=f)
print([sum(bool(d[i]) for d in data.values()) for i in range(6)])
for w in ['true','apple','beautiful','hello','study','happy','dictionary']: print(w,data[w])
