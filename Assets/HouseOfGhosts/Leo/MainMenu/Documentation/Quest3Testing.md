# Quest 3 test checklist

Not run yet. Tick these off on a device build.

## Main menu
- [ ] Menu is readable at arm's length, no blurry text, rays hit every button.
- [ ] Hover sound + haptic tick on every button, click sound on press.
- [ ] First launch shows the welcome page; second launch does not.
- [ ] Each comfort preset changes movement/turn/vignette in the next scene.
- [ ] Height calibration: calibrate, cancel restores old height, reset works.
- [ ] Reset to defaults keeps height calibration and other games' PlayerPrefs.
- [ ] ENTER THE HOUSE: door swings, fade, scene loads, no black screen stuck.
- [ ] Large text, reduce motion, reduce flashing, events off all do what they say.
- [ ] Quit asks first, then closes the app.

## Pause menu (PlayerTestScene)
- [ ] Left menu button opens and closes it; it appears in front of you.
- [ ] While paused: ghosts and physics stop, no locomotion, grabbing does nothing, flashlight trigger does nothing, arms still follow hands.
- [ ] Taking the headset off pauses the game.
- [ ] Resume: no accidental grab or shot in the first moment.
- [ ] Restart and Return to main menu ask first and work.
- [ ] Settings changed in pause menu show up in the wrist menu and the other way round.

## Performance
- [ ] Main menu holds 72/90 Hz in OVR Metrics Tool.
- [ ] No hitch when a page opens (first open builds the page).
- [ ] Scene load time noted.
