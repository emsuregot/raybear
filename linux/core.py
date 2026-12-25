"""Raybear Linux launcher and timer logic."""
import re
from difflib import SequenceMatcher
from urllib.parse import urlsplit,quote_plus


def score(query, name, extra=''):
    q, n = query.casefold().strip(), name.casefold()
    if not q or n == q:
        return 0
    if n.startswith(q):
        return 1
    if q in n:
        return 2
    if q in extra.casefold():
        return 3
    if len(q) >= 4 and abs(len(q) - len(n)) <= 3:
        similarity = SequenceMatcher(None, q, n).ratio()
        if similarity >= .72:
            return 5 - similarity
    return 10


def search(items, query, usage):
    ranked = []
    for name, extra, app in items:
        s = score(query,name,extra)
        if s < 10:
            ranked.append((s, -usage.get(app.get_id(),0), name, app))
    return sorted(ranked,key=lambda r:r[:3])[:8]


def seconds(s):
    m = re.fullmatch(r'([1-9][0-9]{0,5})([smh])',s)
    if not m:
        raise ValueError('Use a duration like 10s, 15m or 1h')
    value = int(m[1]) * dict(s=1,m=60,h=3600)[m[2]]
    if value > 604800:
        raise ValueError('Maximum duration is 7 days')
    return value


def phases(args):
    auto = args[:1] == ['auto']
    args = args[1:] if auto else args
    if len(args)>3:
        raise ValueError('Use pomo auto 25m 5m 15m')
    focus,short,long = map(seconds,args+['25m','5m','15m'][len(args):])
    if not auto:
        return [('Focus',focus),('Break',short)]
    result = []
    for i in range(1,5):
        result.extend([(f'Focus {i}/4',focus),
                       ('Short break',short) if i<4 else ('Long break',long)])
    return result


def link(template, query):
    url = template.replace('{query}',quote_plus(query))
    parsed = urlsplit(url)
    if parsed.scheme not in ('http','https') or not parsed.hostname or parsed.username:
        raise ValueError('Use an http or https link')
    return url


def palette(css):
    values = dict(re.findall(r'--([a-z-]+)\s*:\s*(#[a-fA-F0-9]{6})\s*;',css))
    font = re.search(r'--font-family:\s*["\x27]?([\w -]+)',css)
    return values, font[1].strip() if font else 'Fira Code'
