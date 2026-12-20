# Sound sources

The four shallow-water footsteps (`wade0` through `wade3`) use short sections of [Shoes in the Water by Joseph Sardin](https://bigsoundbank.com/shoes-in-the-water-s0690.html), released under CC0. [build_shallows.py](build_shallows.py) checks recording 0690, trims, filters and fades four steps and resamples them to 44.1 kHz.

The running spring (`spring.wav`) uses part of [Fountain of a Japanese Temple by Olivier du Japon](https://bigsoundbank.com/fountain-of-a-japanese-temple-s0913.html), released under CC0. The same script filters, downmixes and crossfades recording 0913 into a twelve-second loop.

The ghost cat calls use two CC0 recordings by patchytherat on Freesound. [Meow 1](https://freesound.org/people/patchytherat/sounds/534269/) became `cat_chirp` and [meow 2](https://freesound.org/people/patchytherat/sounds/534268/) became `cat_call`. Both were trimmed, filtered and given a short echo. The ibis warning is synthesized. See [animals.py](score/animals.py) for the audio render and source checksums.

For a rebuild, place [534269_5911297-hq.mp3](https://cdn.freesound.org/previews/534/534269_5911297-hq.mp3) and [534268_5911297-hq.mp3](https://cdn.freesound.org/previews/534/534268_5911297-hq.mp3) in `Builds/AudioSources/TempleCats` and run `python -B ArtSource/score/animals.py`.

The recorded impacts below are CC0 from Kenney, from [Impact Sounds](https://kenney.nl/assets/impact-sounds) and [RPG Audio](https://kenney.nl/assets/rpg-audio). The slab and sand variations layer these recorded steps with generated textures. The [new effects](score/README.md) are rendered by `score/foley.py`. See [the music and creature credits](LICENSES-music.md) for other recordings. `build_sounds.py` generates the remaining legacy sounds.

| Game sound | Pack | File |
| --- | --- | --- |
| footstep0 | impact-sounds | footstep_concrete_000.ogg |
| footstep1 | impact-sounds | footstep_concrete_001.ogg |
| footstep2 | impact-sounds | footstep_concrete_002.ogg |
| sword_hit | impact-sounds | impactPunch_heavy_000.ogg |
| punch_hit | impact-sounds | impactPunch_medium_000.ogg |
| mummy_strike | impact-sounds | impactSoft_heavy_001.ogg |
| bell_strike | impact-sounds | impactBell_heavy_001.ogg |
| plank | impact-sounds | impactPlank_medium_000.ogg |
| dial_click | rpg-audio | metalLatch.ogg |
| sword_draw | rpg-audio | drawKnife1.ogg |
| cloth | rpg-audio | cloth1.ogg |
