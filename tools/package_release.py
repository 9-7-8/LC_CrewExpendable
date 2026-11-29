"""python -I tools/package_release.py
Builds the Thunderstore package release/CrewExpendable-<version>.zip. Build the mod first:
dotnet build -c Release src/CrewExpendable"""
import glob, json, os, re, struct, zipfile

R = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
at = lambda *p: os.path.join(R, *p)
src = at("src", "CrewExpendable")
version = re.search(r"<Version>([0-9.]+)</Version>", open(os.path.join(src, "CrewExpendable.csproj"), encoding="utf-8").read()).group(1)
assert f'Version = "{version}"' in open(os.path.join(src, "Plugin.cs"), encoding="utf-8").read(), "Plugin.cs has another version"
assert f"## {version}\n" in open(at("release", "CHANGELOG.md"), encoding="utf-8").read(), "no changelog entry for " + version

manifest = {
    "name": "CrewExpendable",
    "version_number": version,
    "website_url": "https://github.com/9-7-8/LC_CrewExpendable",
    "description": "Find the dead bodies of earlier crews, with their gear, letters and lore. Sell them and their families write to you, unless a mimic raises them first. Supports modded moons, suits, MoreCompany cosmetics, Mirage and Remnants. Very configurable.",
    "dependencies": ["BepInEx-BepInExPack-5.4.2305", "Evaisa-LethalLib-1.2.0"],
}
assert len(manifest["description"]) <= 250, len(manifest["description"])

with open(at("release", "icon.png"), "rb") as f:
    assert struct.unpack(">II", f.read(24)[16:24]) == (256, 256), "the icon must be 256x256"

dll = os.path.join(src, "bin", "Release", "netstandard2.1", "CrewExpendable.dll")
sources = glob.glob(os.path.join(src, "*.cs")) + [os.path.join(src, "CrewExpendable.csproj"), os.path.join(src, "Resources", "lore.json")]
for s in sources:
    assert os.path.getmtime(dll) >= os.path.getmtime(s), "build again: " + os.path.basename(s) + " is newer than the DLL"

out = at("release", f"CrewExpendable-{version}.zip")
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    z.writestr("manifest.json", json.dumps(manifest, indent=2))
    for name in ("icon.png", "README.md", "CHANGELOG.md"): z.write(at("release", name), name)
    z.write(at("LICENSE"), "LICENSE")
    z.write(dll, "BepInEx/plugins/CrewExpendable/CrewExpendable.dll")
print("PACKAGE", out, os.path.getsize(out) // 1024, "KB; description", len(manifest["description"]), "characters")
expected = {"manifest.json", "icon.png", "README.md", "CHANGELOG.md", "LICENSE", "BepInEx/plugins/CrewExpendable/CrewExpendable.dll"}
with zipfile.ZipFile(out) as z:
    assert set(z.namelist()) == expected, z.namelist()   # nothing from the game or other mods
    for i in z.infolist(): print("  ", i.filename, i.file_size)
    for i in z.infolist():
        data = z.read(i).lower()
        for word in (b"is" + b"abe", b"ix" + b"ora", b"herr" + b"ick"):
            assert word not in data and word.decode().encode("utf-16-le") not in data, (i.filename, "contains a private name")
print("no private names in the package")
