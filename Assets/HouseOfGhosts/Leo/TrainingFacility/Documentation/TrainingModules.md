# Training Facility: the seven modules

A module starts by itself in guided mode when you enter its room, and only if it is not completed or skipped yet. Each room has a module panel with RESTART, SHOW ME, SKIP STEP, RESET ROOM and SKIP MODULE. A hint appears after 25 seconds on a step, a highlight after 50 seconds. The timer only runs while you are in the room.

A step completes on a real outcome, never on a bare button press. Skipping a step records the module as "Skipped". "Investigator Certified" needs all seven completed.

| # | Module | Room | Steps and what completes them |
|---|---|---|---|
| 1 | VR orientation | Reception | Look around (head turned through 300 degrees). Open and close the pause menu (the real pause menu opened and closed). Step onto the gold circle (feet inside the circle). |
| 2 | Movement and comfort | Movement room | Reach marker A. Turn around (330 degrees of rig rotation). Change a comfort setting (the game's comfort settings changed). Reach marker B behind the pillars. Reach marker C on the platform. |
| 3 | Physical interaction | Interaction room | Pick up a loose object. Pass it to the other hand. Open the cupboard door (35 degrees). Pull the drawer (10 cm). Use the lamp switch (the lamp changed state). |
| 4 | Equipment | Equipment room | Take the flashlight from the belt. Switch it on. Switch to UV. Let go (it returns to the belt). Draw the Holy Pistol. Fire a real shot. Rack the slide. Insert a magazine. Press a recall button. |
| 5 | Shooting range | Shooting range | Step up to the firing line. Hit three targets in free practice. Finish any challenge. |
| 6 | Paranormal laboratory | Laboratory | Complete DETECT (beam on the ghost for 2 s). Keep the beam on a moving ghost for 3 s. Capture the ghost. |
| 7 | Final investigation | Practice house | Complete the investigation exercise. |

## Controls that the texts teach

Taken from the project's input bindings and scripts, not invented:
- Grip: grab. Trigger: use (flashlight on/off, fire).
- Primary button (A / X) while holding the flashlight: UV mode.
- Secondary button (B / Y) while holding the pistol: drop the magazine.
- Free hand, trigger on the slide, pull back: rack. The slide must be racked before every shot.
- Left controller menu button: pause menu.
- Thumbstick forward and release: teleport. Right thumbstick: turn. Smooth movement is a comfort setting.

## What the game really does (checked in the scripts)

- Holy Pistol: 2 rounds per magazine, about 3 seconds between shots, slide rack before every shot. A loose magazine can be picked up when the pistol is empty, or (new since 2026-12-11, Khamid) when the belt has a free magazine pouch. The rig in this scene has no magazine pouches yet, so here the first rule is the one that applies and the one the text teaches.
- Ghost capture: about 15 seconds of normal white beam, or one Holy Pistol shot. A cloaked or faded ghost lets the shot pass through and must be exposed by the beam first. Ultraviolet does not capture.
- The training ghosts are Khamid's ghost in its built-in test-dummy mode: they cannot attack and a visible dummy can always be banished.

## Editing the texts

The texts are in `Data/Module_*.asset` (title, instruction, hint, control hint per step). Edit them in the Inspector. A rebuild keeps your edits. To get the builder's defaults back, delete the asset and rebuild.
