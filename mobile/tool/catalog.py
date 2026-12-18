"""Copies from the website what the app needs to draw decks like it: its line icons (Icon.razor), which game each card
kind belongs to (Cards.cs) and each game's type and icon (GameCatalog.cs). Run from mobile/: python3 tool/catalog.py"""
import json, pathlib, re

app = pathlib.Path(__file__).resolve().parent.parent
src = app.parent / 'src'
icons = dict(re.findall(r'case "([a-z0-9-]+)":\s*(.*?)\s*break;', (src / 'Mingle.Client/Components/Icon.razor').read_text(), re.S))
kinds = {k: (re.search(r'DeckStyle\.(\w+)', rest) or [0, 'Questions'])[1]
         for k, rest in re.findall(r'CardKind \w+ = new\("([a-z0-9]+)",([^;]*);', (src / 'Mingle.Engine/Cards.cs').read_text())}
catalog = (src / 'Mingle.Client/Services/GameCatalog.cs').read_text()
styles = dict(re.findall(r'DeckStyle\.(\w+) => "([a-z]+)"', catalog))
types = ['Quick', 'Quiz', 'Know', 'Think', 'Who', 'Words']
games = {g: (types.index(ty), ic) for g, ic, ty in re.findall(r'new\("([a-z]+)", "\w+", "([a-z0-9-]+)", GameType\.(\w+)', catalog)}
assert kinds['open'] == 'Questions' and kinds['word'] == 'Blitz' and 'questions' in games, 'the website files changed shape'
questions = [(q, m == 'true', re.findall(r'"([^"]+)"', opts)) for q, m, opts in
             re.findall(r'new\("([a-z]+)", (true|false), \[([^\]]*)\]\)', (src / 'Mingle.Engine/Profile.cs').read_text())]
assert questions and questions[0][0] == 'age', 'the website files changed shape'
d = lambda x: json.dumps(x, ensure_ascii=False)
(app / 'lib/catalog.dart').write_text(f"""// Made by tool/catalog.py from the website's files; run it again when they change.

/// The website's line icons, the inside of a 24×24 drawing.
const iconPaths = <String, String>{d(icons)};

/// The deck style (DeckStyle) of a card kind, and the game of each style; a style not listed plays as questions.
const kindStyle = <String, String>{d(kinds)};
const styleGame = <String, String>{d(styles)};

/// Each game's type (an index into the colours) and icon.
const games = <String, (int, String)>{{{', '.join(f'{d(g)}: ({t}, {d(i)})' for g, (t, i) in games.items())}}};

/// The "about me" questions in order: id, several answers allowed, the answers.
const aboutQuestions = <(String, bool, List<String>)>[{', '.join(f'({d(q)}, {str(m).lower()}, {d(o)})' for q, m, o in questions)}];
""")
print(len(icons), 'icons,', len(kinds), 'kinds,', len(games), 'games')
