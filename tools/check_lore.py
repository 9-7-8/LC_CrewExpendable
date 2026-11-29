"""python -I tools/check_lore.py
Checks src/CrewExpendable/Resources/lore.json: its structure, lengths and banned words, and that every moon, piece of
scrap and monster a note needs is really in the game (read from the game's files, read-only). It can't judge the writing,
or whether a claim fits the story: that still takes a person."""
import collections, glob, json, os, re, sys
import UnityPy
sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
reader = open(os.path.join(HERE, "read_game.py"), encoding="utf-8").read()
exec(reader[:reader.index("seen = {}")])   # GAME and item()

lore = json.load(open(os.path.join(HERE, "..", "src", "CrewExpendable", "Resources", "lore.json"), encoding="utf-8"))
notes, letters = lore["notes"], lore["letters"]
problems = []
BANNED = ["specimen", "intake", "containment", "special order", "night vale", "station management", "weyland", "drill",
          "brother", "teddy", "laptop", "famine", "perplexity"]
def text_ok(where, t, most):
    if not t.strip() or len(t) > most: problems.append(f"{where}: {len(t)} characters (most {most})")
    for w in BANNED:
        if re.search(r"\b" + re.escape(w), t.lower()): problems.append(f"{where}: says \"{w}\"")
    if t.count("\n") > 3: problems.append(f"{where}: too many lines")

ids = collections.Counter(n.get("id") for n in notes)
problems += [f"id used twice: {i}" for i, c in ids.items() if c > 1 or not i]
texts = collections.Counter(n["text"] for n in notes)
problems += [f"same text twice: {t[:40]}" for t, c in texts.items() if c > 1]
for n in notes:
    text_ok(n["id"], n["text"], 260)
    if n.get("basis") not in ("canon", "gap", "theory"): problems.append(f"{n['id']}: basis {n.get('basis')}")
    if n.get("rarity") not in (1, 2, 3): problems.append(f"{n['id']}: rarity {n.get('rarity')}")
    if n.get("body") not in (None, "fresh"): problems.append(f"{n['id']}: body {n['body']}")
    for k in set(n) - {"id", "basis", "rarity", "text", "moon", "scrap", "monster", "body"}: problems.append(f"{n['id']}: unknown field {k}")
for i, t in enumerate(letters["plain"]): text_ok(f"plain letter {i}", t, 200)
for i, l in enumerate(letters["lore"]):
    text_ok(f"lore letter {i}", l["text"], 200)
    if l["basis"] not in ("canon", "gap"): problems.append(f"lore letter {i}: basis {l['basis']}")

for k, ts in list(lore["warnings"].items()) + [("anyWarning", lore["anyWarning"]), ("scrapHints", lore["scrapHints"])]:
    if not ts: problems.append(f"{k}: no text")
    for t in ts: text_ok(k, t, 260)
if any("{0}" not in t or "{1}" not in t for t in lore["scrapHints"]): problems.append("a scrap hint doesn't say what or where")
if any("{0}" not in t for t in lore["anyWarning"]): problems.append("anyWarning doesn't say which monster")
if any("{" in t for ts in lore["warnings"].values() for t in ts): problems.append("a monster's own warning has a { in it")
if sorted(lore["relations"]) != sorted("husband wife daughter son mother father brother sister friend".split()): problems.append("relations aren't the nine in the spec")

# what's really in the game
scrap, strings = {}, set()
for path in sorted(glob.glob(os.path.join(GAME, "sharedassets*.assets"))):
    env = UnityPy.load(path)
    for o in env.objects:
        if o.type.name != "MonoBehaviour": continue
        d = o.get_raw_data()
        try:
            it = item(d)
            if it["scrap"]: scrap[it["name"]] = (it["lo"] + it["hi"]) / 2 * 0.4
            continue
        except Exception: pass
        if len(d) < 20000:
            strings.update(m.decode() for m in re.findall(rb"[A-Z][A-Za-z0-9 \-]{2,30}", d))
for n in notes:
    if "scrap" in n and n["scrap"] not in scrap: problems.append(f"{n['id']}: no scrap called {n['scrap']}")
    if "moon" in n and n["moon"] not in strings: problems.append(f"{n['id']}: no moon called {n['moon']}")
    if "monster" in n and n["monster"] not in strings: problems.append(f"{n['id']}: no monster called {n['monster']}")

for k in lore["warnings"]:
    if k not in strings: problems.append(f"warnings: no monster called {k}")

# what the notes say about prices
def price(what, ok): print(("PASS  " if ok else "FAIL  ") + what); ok or problems.append(what)
v = scrap
price("a hairdryer is worth at least double the engine", v["Hairdryer"] >= 2 * v["V-type engine"])
price("toilet paper beats the apparatus", v["Toilet paper"] > v["Apparatus"])
price("a duck beats a steering wheel", v["Rubber Ducky"] > v["Steering wheel"])
price("toys sell well (toy robot in the top third)", sorted(v.values(), reverse=True).index(v["Toy robot"]) < len(v) / 3)
price("whoopie cushions are cheap (bottom third)", sorted(v.values()).index(v["Whoopie cushion"]) < len(v) / 3)
price("gold is worth the most", v["Gold bar"] == max(v.values()))
price("pickles beat the engine", v["Jar of pickles"] > v["V-type engine"])
price("teeth are worth almost as much as the hairdryer", 0.85 * v["Hairdryer"] <= v["Teeth"] < v["Hairdryer"])
price("a hand is worth next to nothing", v["Hand"] == min(v.values()))

print("notes:", len(notes), dict(collections.Counter(n["basis"] for n in notes)), "rarity", dict(sorted(collections.Counter(n["rarity"] for n in notes).items())),
      "| moon", sum("moon" in n for n in notes), "scrap", sum("scrap" in n for n in notes), "monster", sum("monster" in n for n in notes),
      "| letters:", len(letters["plain"]), "plain,", len(letters["lore"]), "lore")
print("\n".join("PROBLEM  " + p for p in problems) if problems else "ALL OK")
sys.exit(bool(problems))
