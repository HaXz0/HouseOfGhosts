# Audio and font licences

## In use now
| File | Source | Licence |
|---|---|---|
| `Button_14_hover`, `Button_22_click`, `Button Pop` (already in the project) | Unity XR Interaction Toolkit samples | Unity Companion License |
| `AmbientBackgroundNoise.mp3` (already in the project) | Already in Leo's folder | Same as before this PR, not checked again |
| `Fonts/Cinzel-SemiBold.ttf` | Google Fonts, Copyright 2020 The Cinzel Project Authors | SIL Open Font License 1.1 (`Fonts/OFL-Cinzel.txt`) |
| `Fonts/Inter-Regular.ttf`, `Inter-SemiBold.ttf` | Google Fonts, Copyright 2016 The Inter Project Authors | SIL Open Font License 1.1 (`Fonts/OFL-Inter.txt`) |

No new audio was downloaded.

## Why no new audio
This cloud session's network blocks opengameart.org, kenney.nl, freesound.org, pixabay, mixkit and sonniss. Per the brief, no workaround was tried. An environment called "HouseOfGhosts" that allows opengameart.org and kenney.nl was created; a new session on that environment can fetch CC0 audio.

## Missing clips (slots in `MenuAudioLibrary.asset`)
Empty slots are silent, nothing breaks.
- Door: unlock, open, close
- Events: wood creak, distant knock, distant thunder, leaves gust
- Loops: menu music, wind, porch lamp hum

Suggested CC0 sources: Kenney (Impact Sounds, Interface Sounds), OpenGameArt CC0 packs. Put files in `Audio/UI`, `Audio/SFX`, `Audio/Ambience` or `Audio/Music` under `Leo/MainMenu` and the importer sets Quest-friendly import settings. Add each one to the table above with its licence.
