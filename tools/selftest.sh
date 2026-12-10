#!/bin/sh
# Runs Crew Expendable's in-game self-test: starts Lethal Company through Steam with a test profile and
# --ce-selftest, waits for the mod to write its results and quit, then prints them.
# Never runs while the game is already open (someone may be playing).
# Usage: sh tools/selftest.sh [profile] [mods|mirage|remnants|rnd|pack|plain] [moon] [measure]   (default CE-SelfTest: only Crew Expendable and LethalLib, so other mods can't skew it)
PROFILE="${1:-CE-SelfTest}"
EXTRA=""; [ "$2" = "mods" ] && EXTRA="--ce-withmods"   # expects MoreCompany and Suit Tailor in the profile
[ "$2" = "mirage" ] && EXTRA="--ce-withmods --ce-mirage"   # expects Mirage (and what it needs) in the profile too
[ "$2" = "remnants" ] && EXTRA="--ce-withmods --ce-remnants"   # expects Remnants in the profile too
[ "$2" = "rnd" ] && EXTRA="--ce-withmods --ce-rnd"   # expects Company R&D 0.5.2 or later in the profile too
[ "$2" = "mrapi" ] && EXTRA="--ce-mrapi"   # expects ModelReplacementAPI and a suit it replaces (e.g. TsuShi-Bobby_Bearhug with More Suits)
[ "$2" = "pack" ] && EXTRA="--ce-withmods --ce-pack"   # a copy of a whole modpack, which takes much longer to load
[ "$4" = "measure" ] && EXTRA="$EXTRA --ce-measure"   # then visits five moons and measures their interiors
[ -n "$3" ] && EXTRA="$EXTRA --ce-moon=$3"      # a scene name, like Level8Titan
BASE="$APPDATA/Thunderstore Mod Manager/DataFolder/LethalCompany/profiles/$PROFILE"
RESULTS="$BASE/BepInEx/CrewExpendable-selftest.txt"
STEAM="/c/Program Files (x86)/Steam/steam.exe"
running() { tasklist //FI "IMAGENAME eq Lethal Company.exe" //NH | grep -qi "lethal company"; }

if running; then echo "Lethal Company is already running: not starting a self-test."; exit 2; fi
# Her settings and saves are shared by every profile: snapshot them now, put them back when this script exits (guard.sh, 2026-12-07).
GUARD="$(dirname "$0")/../../modpack-builder/tools/smoketest/guard.sh"
if [ -f "$GUARD" ]; then . "$GUARD"; guard_begin || exit 4; else echo "WARNING: $GUARD not found, so her settings file is NOT protected"; fi
[ -d "$BASE" ] || { echo "No profile $PROFILE"; exit 2; }
FREE=$(powershell -NoProfile -Command "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024)" | tr -d '\r')
echo "Memory available: $FREE MB"
[ "$FREE" -ge "${CE_MIN_FREE:-5500}" ] || { echo "Not enough memory: not starting."; exit 3; }
rm -f "$RESULTS"
# test the code that's in the repo now: a Debug build (only Debug builds have the self-test), copied into the profile first
REPO="$(cd "$(dirname "$0")/.." && pwd)"
dotnet build -c Debug -nologo -v q "$REPO/src/CrewExpendable" >/dev/null || { echo "The Debug build failed."; exit 1; }
mkdir -p "$BASE/BepInEx/plugins/CrewExpendable"
cp "$REPO/src/CrewExpendable/bin/Debug/netstandard2.1/CrewExpendable.dll" "$BASE/BepInEx/plugins/CrewExpendable/"
PRELOADER="$(cygpath -w "$BASE/BepInEx/core/BepInEx.Preloader.dll")"
# Blame Finder in every mod test (her rule, 2026-12-05); skipped with MB_NO_BLAME=1
[ -f "$(dirname "$0")/../../blame-finder/tools/add-to-profile.sh" ] && sh "$(dirname "$0")/../../blame-finder/tools/add-to-profile.sh" "$BASE"
# Core essentials in every mod test (her rule, 2026-12-05): adds whatever the profile is missing; MB_NO_CORE=1 skips (bare control runs only)
CORE="$(dirname "$0")/../../modpack-builder/tools/smoketest/core.py"
if [ -f "$CORE" ]; then python -I "$CORE" ensure "$PROFILE" || { echo "Core essentials missing: not starting."; exit 2; }; else echo "WARNING: $CORE not found, so the Core essentials were not checked"; fi
echo "Starting Lethal Company ($PROFILE) for the self-test..."
"$STEAM" -applaunch 1966720 --doorstop-enabled true --doorstop-target-assembly "$PRELOADER" --ce-selftest $EXTRA >/dev/null 2>&1 </dev/null &   # if this starts Steam itself, Steam must not hold our output open

# wait for the game to start, then for the results (the mod gives up and quits by itself after 10 minutes)
for i in $(seq 1 60); do running && break; sleep 2; done
running || { echo "The game didn't start."; exit 1; }
TRIES=480; [ "$2" = "pack" ] && TRIES=960
for i in $(seq 1 $TRIES); do
  if [ -f "$RESULTS" ] && head -1 "$RESULTS" | grep -qE '^(ALL PASSED|[0-9]+ FAILED)'; then break; fi   # the file can be empty while it's being rewritten
  running || break
  sleep 2
done
for i in $(seq 1 30); do running || break; sleep 2; done
if [ -f "$RESULTS" ]; then cat "$RESULTS"; else echo "No results file: the game closed before the self-test finished. See $BASE/BepInEx/LogOutput.log"; exit 1; fi
head -1 "$RESULTS" | grep -q '^ALL PASSED'
