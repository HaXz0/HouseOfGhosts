# Training Facility: shooting range

Room: 25 x 12 m, 4.2 m high. You stand behind the counter at the west end. Teleporting is only possible on your side of the counter.

## Targets (22 in total)

| Kind | Count | Behaviour |
|---|---|---|
| Stationary ring targets | 5 | On a rack that moves to 5 m, 9 m or 13 m. Outer ring x1, inner ring x2, bullseye x3 |
| Moving targets | 4 | Slide on rails at different depths and speeds |
| Reactive pop-ups | 6 | Rise from behind cover for a limited time |
| Spectral targets | 4 | Range rule: must be lit by the flashlight's normal beam, then shot |
| Jars | 3 | Free practice extras |

## Modes

| Mode | What happens |
|---|---|
| FREE PRACTICE | No timer. Choose target set (stationary, moving, reactive, all) and distance. Statistics still count |
| PRECISION | Stationary targets, a hit target comes back after a moment |
| TRACKING | Moving targets |
| REACTION | Random pop-ups with a time window; a target that drops unhit ends your streak |
| PARANORMAL | Spectral targets, flashlight plus pistol |
| ENDURANCE | Waves of mixed targets, the multiplier rises 0.25 per cleared wave, bonus for each cleared wave |

Difficulty (easy, standard, hard) changes time windows, spawn pace and mover speed. Duration has three choices per mode.

## Terminal states

Ready, Starting (3 second countdown), Active, Paused (follows the game pause), Completed, Resetting, Error. Settings are locked while a challenge runs. STOP and RESET RANGE always work. A challenge stops by itself when you leave the range for 25 seconds. If no Holy Pistol is found, the terminal shows an error instead of starting.

## Scoring

Points for a hit = base points x zone x wave multiplier + streak bonus (10 per hit in a row, at most 100). A miss or an expired target ends the streak.
Accuracy = hits / shots fired, from real pistol shots only. Before the first shot the scoreboard shows a dash, not 0 % or 100 %.
Grades D to S come from score thresholds in each challenge asset, scaled by the chosen duration.
Personal bests are kept per challenge, difficulty and assist setting.

## Assists

- UNLIMITED AMMO: the magazine is topped up after each shot. Slide rack and cooldown stay real.
- RAPID FIRE ASSIST: also chambers the round and clears the cooldown. Runs with this assist get their own personal best and are marked as assisted.
Both only work while you stand inside the range, so the reload lesson in the equipment room stays real. They use the pistol's own public methods.

## Tuning

`Data/Range_*.asset`: durations, spawn interval, active window, simultaneous targets, mover speed, waves, difficulty scaling, grade thresholds. The thresholds are first estimates and were not play-tested.
