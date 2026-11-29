"""python -I tools/read_game.py
Reads the game's item prices, body models and fly effects straight from its files (read-only; nothing is copied out).
Items have no type information in the built game, so they're read field by field, in the order of the Item class, and
anything that doesn't look right is skipped."""
import glob, os, struct, sys
import UnityPy
sys.stdout.reconfigure(encoding="utf-8")
GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Lethal Company\Lethal Company_Data"

class R:
    def __init__(s, d): s.d, s.p = d, 0
    def u(s, f): v = struct.unpack_from("<" + f, s.d, s.p)[0]; s.p += struct.calcsize(f); return v
    def i(s): return s.u("i")
    def f(s): return s.u("f")
    def b(s):
        v = s.d[s.p]; s.p += 4
        if v > 1: raise ValueError
        return bool(v)
    def ptr(s): return s.u("i"), s.u("q")
    def s(s):
        n = s.i()
        if not 0 <= n < 80: raise ValueError
        v = s.d[s.p:s.p + n].decode("utf-8"); s.p += (n + 3) & ~3; return v

def item(d):
    r = R(d); r.ptr(); r.b(); r.ptr(); asset = r.s()
    iid, name, n = r.i(), r.s(), r.i()
    if not 0 <= n < 20 or not name.strip() or not name.isprintable(): raise ValueError
    for _ in range(n): r.ptr()
    two, _, _, _, _ = [r.b() for _ in range(5)]
    w = r.f()
    if not 0.5 < w < 5: raise ValueError
    *_, scrap = [r.b() for _ in range(5)]
    price = r.i(); r.b(); r.i(); hi, lo = r.i(), r.i(); prefab = r.ptr(); bat = r.b(); use = r.f()
    if not (0 <= price < 100000 and 0 <= lo <= 100000 and 0 <= hi <= 100000): raise ValueError
    return dict(asset=asset, id=iid, name=name, scrap=scrap, price=price, lo=lo, hi=hi, battery=bat, usage=use)

seen = {}
for path in sorted(glob.glob(os.path.join(GAME, "sharedassets*.assets")) + [os.path.join(GAME, "resources.assets")]):
    env = UnityPy.load(path)
    for o in env.objects:
        t = o.type.name
        if t == "MonoBehaviour":
            try: it = item(o.get_raw_data())
            except Exception: continue
            seen.setdefault((it["asset"], it["name"]), it)
        elif t == "GameObject":
            try: n = o.read().m_Name
            except Exception: continue
            low = n.lower()
            if "ragdoll" in low or low.startswith("flies") or "fly" in low.split("(")[0] and "flying" not in low:
                print("OBJECT", os.path.basename(path), n)
print("--- items with a store price, or not scrap")
for it in sorted(seen.values(), key=lambda x: x["name"].lower()):
    if it["price"] > 0 and not it["scrap"] or not it["scrap"]: print(f"{it['name']:26} price {it['price']:5}  values {it['lo']}-{it['hi']}  battery {it['battery']}  ({it['asset']})")
print("--- scrap that could count as gear")
for it in sorted(seen.values(), key=lambda x: x["name"].lower()):
    if it["scrap"] and any(k in it["name"].lower() for k in ("shotgun", "knife", "ammo", "shell", "flash", "hive", "body")): print(it)
print(len(seen), "items read")
