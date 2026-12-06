# 2026-12-06: 0.2.0 self-test with the Core essentials

Profile: Crew Expendable 0.2.0 (Debug build) with Modpack Builder's Core essentials (MoreCompany, LethalLib, ReservedItemSlotCore,
ReservedFlashlightSlot, InputUtils, LethalLevelLoader, Lategame Upgrades, HookGenPatcher, LethalConfig, FixPluginTypesSerialization,
Coroner, MonoDetour, CSync, Interactive Terminal API, Modpack Harmonizer 0.1.11), Suit Tailor 0.4.0 and Blame Finder 0.1.1.
`sh tools/selftest.sh <profile> mods`, Experimentation, one player, one Windows PC, Lethal Company v81.

- **Run 1 (files in this folder): 77 of 79.** Both carrying checks failed (the held body 1.3 m from the hands, 1.5 m after
  putting it down), and from then on the game's `PlayerControllerB.LateUpdate` threw a `NullReferenceException` every frame
  (938 times, no mod in the stack). Both came from the test, not the mod:
  - the errors started on the frame the test turned on the player's helmet light to take a picture. With the helmet light on
    and nothing held that needs a battery, the game's `LateUpdate` reads `pocketedFlashlight.insertedBattery`, and no
    flashlight was in the pocket. The patches on `LateUpdate` (ReservedItemSlotCore's prefix and postfix, Lategame
    Upgrades' stamina transpiler) don't touch held items. The test now lights the scene with its own copy of the light.
  - the carried body lay next to a pit and a wall (the player hit the pit's death trigger while the pictures were taken)
    and its limbs snagged on them. The test now carries the body to the open floor inside the main entrance before
    checking it.
- **Run 2 (`run2-fixed/`), with the test fixed: 79 of 79.** Held body 0.61 m from the eyes; through a door 0.15 m from the
  hands (127 m without the door fix). 0 `NullReferenceException`s. Blame Finder: 1 error, LethalLevelLoader's transpiler
  at startup.

User folders read `%USERPROFILE%`.
