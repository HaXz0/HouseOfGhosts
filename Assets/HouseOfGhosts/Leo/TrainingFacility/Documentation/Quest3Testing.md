# Training Facility: Quest 3 test plan

**Status: not device tested.** Nothing in this folder has run on a headset. Everything below is a plan for a person with a Quest 3. Fill in the result column as you go.

## Before the first build

1. Add `Assets/HouseOfGhosts/Scenes/LeoScenes/TrainingFacility.unity` to File / Build Profiles / Scene List. This changes the shared `ProjectSettings/EditorBuildSettings.asset`, so agree on it with the team first.
2. Open the scene once and run Tools / House of Ghosts / Validate Training Facility. The Console should say OK.
3. Link or build as you normally do. In the editor with Link, just open the scene and press Play.

## Comfort and safety first (5 minutes)

| Check | Expected | Result |
|---|---|---|
| Spawn | You stand in the reception, facing the corridor door, floor at foot level | |
| Text | Wall signs and terminals are readable from 1.5 m without leaning in | |
| Terminal reach | You can press every terminal button with the ray from a normal standing position | |
| Pause | Left menu button opens Leo's pause menu; Resume returns | |
| Teleport | Works on every room floor; not onto the range behind the counter; not through walls | |
| Smooth movement | Walls and the range counter stop you | |
| Brightness | No room is too dark to read in; the laboratory on DARK is still navigable with the flashlight | |
| Flicker | With "optional effects" off, no light flickers anywhere | |

## Module by module

| Module | Check | Result |
|---|---|---|
| 1 Orientation | All three steps complete by themselves when you do them | |
| 2 Movement | Markers A, B, C register; changing a comfort setting registers and really changes movement | |
| 3 Interaction | Grab, hand swap, cupboard door, drawer, lamp switch all register | |
| 4 Equipment | Flashlight and pistol steps register in order; the magazine tray refills; RECALL returns lost tools | |
| 5 Range | Hits register on the target you aimed at; the scoreboard numbers match what you did | |
| 6 Laboratory | Ghost reacts to the beam; pistol capture works; EMERGENCY RESET always recovers | |
| 7 Investigation | The exercise can be finished; result and best time appear | |
| Certificate | After all seven are completed (not skipped) the reception shows "Investigator Certified" | |

## Shooting range details

| Check | Expected | Result |
|---|---|---|
| Hit position | The spark appears where the shot landed; bullseye scores triple | |
| Miss | A miss raises "shots" but not "hits" | |
| Every mode | Starts, counts down, runs, ends with a result | |
| Stop and restart | Work at any moment, targets fold away | |
| Leave the range mid-run | Challenge stops after about 25 s | |
| Paranormal | Unlit spectral target flashes purple and does not score | |
| Assists | Only work inside the range | |

## Things I could not check without a headset and expect to need tuning

- Height and distance of terminals for different body heights.
- Whether posing the pistol in a real hand gives the same hit matching as the automated test (the test fires the real pistol script, but from a scripted pose).
- Magazine handling at the equipment station with real hands.
- Grade thresholds and reaction windows (first estimates).
- Ghost speed and fade timings in the laboratory.
- Audio levels.

## Performance

**Not measured.** Design facts only: baked lighting with 2 lightmaps, 7 real-time lights (2 laboratory lamps, 5 practice house lamps) plus the flashlight, no real-time shadows from room lights, pooled effects, 487 renderers under the generated root, almost all static and sharing 26 generated materials.
To measure: OVR Metrics Tool or the Meta Quest Developer Hub performance overlay, 72 Hz target, walk through every room, then run ENDURANCE on the range and FULL CAPTURE in the laboratory. Note FPS, CPU and GPU level, and stale frames here.

| Place | FPS | Notes |
|---|---|---|
| Reception | | |
| Interaction room | | |
| Shooting range, Endurance | | |
| Laboratory, Full capture | | |
| Practice house | | |
