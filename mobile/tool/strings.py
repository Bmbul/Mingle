"""Copies the website's texts that the app uses into assets/strings.json. Run from mobile/: python3 tool/strings.py"""
import html, json, pathlib, re

app = pathlib.Path(__file__).resolve().parent.parent
resources = app.parent / 'src/Mingle.Client/Resources'
code = ''.join(p.read_text(encoding='utf-8') for p in (app / 'lib').rglob('*.dart'))
used = set(re.findall(r"\btp?\('([A-Za-z0-9_-]+)'", code)) | set(re.findall(r"'((?:Kind|Depth|Account_Error|Rules|Shop|Rarity|Friends_Result|Profile|Editor_Game|Badge)_[A-Za-z0-9_-]*)", code))
prefixes = tuple(k for k in used if k.endswith('_'))  # built at run time: 'Kind_' + id

out = {}
for lang, file in [('en', 'Strings.resx'), ('hy', 'Strings.hy.resx'), ('ru', 'Strings.ru.resx')]:
    texts = dict(re.findall(r'<data name="([^"]+)"[^>]*>\s*<value>(.*?)</value>', (resources / file).read_text(encoding='utf-8'), re.S))
    out[lang] = {k: html.unescape(v) for k, v in sorted(texts.items())
                 if k in used or k.startswith(prefixes) or any(k.startswith(u + '_') for u in used)}
missing = sorted(k for k in used if not k.endswith('_') and k not in out['en'] and not any(x.startswith(k + '_') for x in out['en']))
(app / 'assets/strings.json').write_text(json.dumps(out, ensure_ascii=False, indent=0), encoding='utf-8')
print(len(out['en']), 'texts;', 'missing:', missing)
