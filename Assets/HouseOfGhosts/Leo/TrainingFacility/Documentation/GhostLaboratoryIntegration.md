# Training Facility: ghost laboratory and practice house

## What is reused

| System | Owner | How it is used |
|---|---|---|
| `GhostTarget` | Khamid | One instance per room, in its own test-dummy mode. Unmodified |
| `FlashlightCaptureDetector` | Khamid | Added to the flashlight instance of this scene by the builder, with the same materials and effects as in KhamidPlayground. Unmodified |
| `HolyPistolController` | Khamid | Fires at the ghost exactly as in the game. Unmodified |
| Flashlight, belt, rig | Leo | Unchanged |

No ghost AI, spawner, round system or game manager of the real level is in this scene. The training ghost cannot attack.

## Laboratory terminal

Scenarios: SANDBOX, DETECT (hold the beam on a still ghost for 2 s), OBSERVE (4 s on a moving ghost), LOCATE (find a ghost that fades in and out, 3 times), FLASHLIGHT CAPTURE, PISTOL BANISH, FULL CAPTURE (evasive, flickering ghost in low light).
Sandbox settings: behaviour (passive, wander, evasive), visibility (solid, flicker, intermittent), speed, room light (bright, dim, dark).
RESPAWN GHOST brings her back. EMERGENCY RESET stops everything, restores the lights, brings the ghost home and recalls your equipment. It works in every state.

The ghost is kept inside the marked containment area by `TrainingGhostMotor`.

## Practice house (final investigation)

A five-room mock house inside the simulation hall. START INVESTIGATION picks one of four ghost positions at random, optionally switches some lamps off and plays a ghost sound from her position. Steps: take your equipment, enter the house, find her, capture her, return to the EXIT marker. The result shows time and grade; the best time is saved. RESET SIMULATION restores everything.

## Limits, stated plainly

- The real ghost's cloak and movement AI are not used here; the dummy's fading is a simple timer. The laboratory teaches finding, lighting and capturing, not how the real ghost hunts you.
- The capture rule in the texts follows the scripts as they are today. If Khamid changes capture time or pistol rules, update the texts in `Data/Module_6_*.asset` and the laboratory plaque.
