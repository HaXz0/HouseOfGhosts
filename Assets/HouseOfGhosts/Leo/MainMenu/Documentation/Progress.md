# Main menu overhaul: progress

Branch `claude/project-thread-kwfget`, started from `main` at `93048f8` (clean working tree).

Evidence levels used below: **Implemented** (code written), **Compile-checked** (compiles outside Unity against reference DLLs and hand-written stubs), **Not verified** (never run in Unity). Nothing here has been run in the Unity Editor, on a Quest 3 or by a human playtester yet.

| WP | Scope | Status | Evidence |
|---|---|---|---|
| 0 | Inspection, ownership allowlist, initial git state | Done | See OwnershipAudit.md |
| A | Theme, procedural icons, buttons, sliders, switches, segmented controls, navigator, dialogs | Implemented | Compile-checked |
| B | Scene catalog, investigation cards, async loading with fade, slow-load warning, error recovery | Implemented | Compile-checked |
| C | Settings hub, comfort presets, context-sensitive rows, audio mix, accessibility, scoped reset | Implemented | Compile-checked, edit-mode self-test written but not run |
| D | Calibration UX, first-launch welcome, How to Play | Implemented | Compile-checked |
| D | Practice area | Deferred | Only a binding slot exists (`MenuEnvironmentBinding.practiceArea`) |
| E | Licensed audio download | Blocked | Proxy blocks audio sites here, see AudioLicenses.md |
| F | Audio system (UI voices, spatial one-shots, loops, ducking, categories) | Implemented | Compile-checked, uses existing Unity Companion clips |
| G | Fog, porch light, door opening, supernatural events | Implemented | Compile-checked |
| H | Pause menu (menu button / Esc), safe pause, confirmations, auto-pause on focus loss | Implemented | Compile-checked |
| I | Haptics, reduce flashing/motion, large text, credits | Implemented | Compile-checked |
| J | Optimization | Partly | Designed for it (no shadows on porch light, pooled voices, idle saver turns itself off), not measured |
| K | Validator, self-test, ownership audit | Implemented | Validator and self-test not run in Unity |

## Not done yet
- MainMenu.unity is hooked up by a hand edit of the scene file (not done through the Unity Editor). Open it once and check it looks right.
- Real audio clips for door, creaks, knocks, thunder, wind, lamp hum and music.
- Running in Unity: compile in the real Editor, self-test, validator, screenshots, Quest 3 test.
