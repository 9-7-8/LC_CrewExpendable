# 2026-12-06: 0.2.0 release build, two-client LAN with the Core essentials

Automated check, not human play: two copies of the game on one Windows PC over LAN (127.0.0.1), driven by the Modpack
Builder smoke test (`lan.py run`), Lethal Company v81, Experimentation.

Mods on both sides: Crew Expendable 0.2.0 (the release zip), Modpack Builder's Core essentials (MoreCompany, LethalLib,
ReservedItemSlotCore, ReservedFlashlightSlot, InputUtils, LethalLevelLoader, Lategame Upgrades, HookGenPatcher, LethalConfig,
FixPluginTypesSerialization, Coroner, MonoDetour, CSync, Interactive Terminal API, Modpack Harmonizer 0.1.11), Suit Tailor 0.4.0,
Blame Finder 0.1.1.

**Result: pass.** Host: landed, picked up scrap, brought it aboard, took off. Client: joined, saw the landing, died on the moon,
alive again in orbit. `compare.txt`: 0 differences (5 bodies and 4 letters on both sides). Nothing froze.

Errors (Blame Finder), none from Crew Expendable: LethalLevelLoader's transpiler at startup (both); a
`NullReferenceException` in the game's `IngamePlayerSettings.waitToLoadSettings` (both); a save-file sharing violation on
the host (the two copies share one save folder); the game's own `RagdollGrabbableObject` (the dead client's body) destroyed
on the client as the ship left.

User folders read `%USERPROFILE%`.
