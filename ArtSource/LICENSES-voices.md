# Voices

Fourteen lines of dialogue are synthesised off-line with Piper. Pitch, equalisation, room response and final mixing are applied during authoring. The software and model weights stay on the development machine.

The pharaoh’s daughters use the separately supplied recording `egyptian_phrase_female.mp3`. The game uses the processed stereo take `daughter_haunt.ogg` and the contributor’s English subtitle. The spoken approximation is not a verified reconstruction of ancient Egyptian.

| Piper model card | Source recordings | Recording licence listed by the model author | Roles |
| --- | --- | --- | --- |
| [en_US-ljspeech-high](https://huggingface.co/rhasspy/piper-voices/blob/main/en/en_US/ljspeech/high/MODEL_CARD) | LJ Speech | Public domain | Sacred ibis, Ra |
| [en_US-norman-medium](https://huggingface.co/rhasspy/piper-voices/blob/main/en/en_US/norman/medium/MODEL_CARD) | LibriVox | Public domain | Stone serpent, Voice of the gate |
| [en_US-joe-medium](https://huggingface.co/rhasspy/piper-voices/blob/main/en/en_US/joe/medium/MODEL_CARD) | OHF voice datasets | CC0 | Anubis |

Rebuild with `python -B ArtSource/build_voices.py` using piper-tts 1.8.0, SciPy, NumPy and FFmpeg. The script checks the hashes of all model files, renders the lines to `Builds/VoiceTakes` and writes matching subtitles. Listen for pronunciation and timing. Run `python -B ArtSource/build_voices.py --install` to copy the complete session to Resources/Voices.
