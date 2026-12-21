# The chamber score

These are original cues and arrangements written for Pyramid 3D. Rendered stereo files ship in the game. The dry instrument recordings stay outside the install.

| Cue | Where it plays |
| --- | --- |
| Court | Title and setup screens. A harp ostinato in 24 bars at 74 bpm. |
| Shadow, Cistern and Starlight | Exploration. Each level starts with a different member of the three-piece rotation. |
| Pursuit and Guardian | Hunting enemies and the guardian encounter. |
| Threshold and Return | Opening and ending films. The title music is timed to the final image of each film. |

The five gameplay arrangements share a 32-bar harmonic timeline in 4/4 at 80 bpm. Each lasts exactly 4,233,600 stereo frames at 44.1 kHz. Playback starts together on Unity's DSP clock. The mixer changes the balance as the player walks, encounters an enemy or hears dialogue. The melodic scale uses D, E-flat, F-sharp, G, A, B-flat and C, with an occasional F-natural. This is a contemporary fantasy score.

## Recording credits

The sample sources are Versilian Studios and the contributing performers of the [Versilian Community Sample Library](https://versilian-studios.com/vcsl/) and [VSCO 2 Community Edition](https://github.com/sgossner/VSCO-2-CE). Both collections supply these recordings under CC0. The exact source revisions are [VCSL](https://github.com/sgossner/VCSL/tree/c1ea7bcc3c7309650ab0da9d15c9cd1fbc4a4c7e) and [VSCO](https://github.com/sgossner/VSCO-2-CE/tree/440300901dfe9275fd84e0b7763af1f8443ae62e). [instruments.tsv](instruments.tsv) records each instrument, library, Git blob ID and path. The sampler transposes, voices and pans individual notes and synthesises the room response.

The gate and counterweight layer a latch, rolling rock, low drum, dust and resonant stone. Creature breath treatments use the existing AntumDeluge and Darsycho recordings listed in the [creature credits](../LICENSES-music.md). Cloth and impact recordings reinforce the satchel and impact cues. The effects renderer layers Kenney [concrete footfalls](../LICENSES-sounds.md) with granular sand or resonant stone. Other effects include a sliding folio, a small stone key and a bronze confirmation sound, harp, frame drum and bell cues for discoveries and trades, room tone, wind and water. The [Classic option](../LICENSES-music.md) retains the original playlist and film cue.

`anubis_arrive` and `anubis_return` are short synthesized wind and bronze effects. Each peaks when the red and black storm is thickest.

`arrival_air` and `departure_air` are separate stereo location tracks for the opening and closing films. They combine the effects above with timed footsteps, cloth, wind and a synthesized radial engine. The ambience control sets their level independently of the score. Scenery, lamps and fire vents stay silent in both gameplay and films. Fire flasks and enemy fireballs use the sound effects volume. `Tools/record-intro.ps1` mixes `threshold` and `arrival_air` over all 63 seconds of picture.

## Rebuild

Run from the Game3D repository root with Python, NumPy, SciPy and FFmpeg including ffprobe, libvorbis and the ebur128 filter. Tested with Python 3.14.6, NumPy 2.5.5, SciPy 1.18.1 and FFmpeg 8.1.2.

```powershell
python -B ArtSource/score/fetch.py
python -B ArtSource/score/fetch.py --offline
python -B ArtSource/score/compose.py
python -B ArtSource/score/foley.py
python -B ArtSource/score/film.py
python -B Tools/audit-sound.py Builds/Score
python -B ArtSource/score/stage.py --install
python -B ArtSource/score/stage.py
```

Only the fetch step needs the network. It verifies all 186 files under `Builds/AudioSources`. Rendering writes to `Builds/Score`. Pass cue names to compose.py for a partial render. The install step requires all 44 outputs (8 pieces of music and 36 effects) and replaces just their corresponding audio files after validating the format and bar lengths. It preserves Unity import settings and IDs. Run the last line by itself to check the committed game audio with no downloads.

With a QA player, run `Tools/test-player.ps1 -Player <path-to-Pyramid3D.exe> -Suite Audio`. The test opens a visible player, keeps microphones disabled and writes the listener mix, the settings screenshot and the log into a fresh checks folder. Review the mix at your normal listening level. Per-asset LUFS and peak values measured by the audit tool do not include mixer gains.
