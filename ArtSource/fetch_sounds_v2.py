# fetch_sounds_v2.py
# Downloads CC0 (public domain) recordings for the combat, creature and trap
# sounds, cuts them to the useful part, trims silence, levels them and writes
# OGG files into Assets/Resources/Sounds under the game's own names.
#
# Sources are Kenney packs (https://kenney.nl, all CC0) and OpenGameArt pages
# whose licence list includes CC0. Each OpenGameArt page is fetched and its
# licence label checked before any of its files are used. Some game sounds
# are a small mix of two recordings (for example a crunch plus a squish).
# Sources are written to ArtSource/LICENSES-sounds-v2.md.
#
# Needs numpy and ffmpeg on PATH. Run from the Game3D folder:
#
#   python ArtSource/fetch_sounds_v2.py

import http.cookiejar
import io
import json
import os
import re
import subprocess
import tempfile
import urllib.request
import zipfile

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Sounds")
LICENCE_FILE = os.path.join(ROOT, "ArtSource", "LICENSES-sounds-v2.md")
# Downloads are cached outside the project so re-runs are quick.
CACHE = os.path.join(tempfile.gettempdir(), "pyramid3d_sound_cache")
RATE = 44100
USER_AGENT = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36"
OGA_FILES = "https://opengameart.org/sites/default/files/"

# ----- Sources -----
# Key -> (kind, location, page URL, author, title)
#   kind "kenney":   location is the pack name on kenney.nl; files are read from its Audio folder.
#   kind "oga_zip":  location is a zip file on OpenGameArt.
#   kind "oga_file": location is a single audio file on OpenGameArt.
SOURCES = {
    "k_impact": ("kenney", "impact-sounds", "https://kenney.nl/assets/impact-sounds", "Kenney", "Impact Sounds"),
    "k_scifi": ("kenney", "sci-fi-sounds", "https://kenney.nl/assets/sci-fi-sounds", "Kenney", "Sci-fi Sounds"),
    "battle": ("oga_zip", "battle_sound_effects_0.zip", "https://opengameart.org/content/battle-sound-effects", "artisticdude (Ogrebane)", "Battle Sound Effects"),
    "tiny": ("oga_zip", "tinysized.zip", "https://opengameart.org/content/fantasy-sound-effects-tinysized-sfx", "Vehicle", "Fantasy Sound Effects (Tinysized SFX)"),
    "creature1": ("oga_zip", "80-CC0-creature-SFX_0.zip", "https://opengameart.org/content/80-cc0-creature-sfx", "rubberduck", "80 CC0 creature SFX"),
    "creature2": ("oga_zip", "80-CC0-creature-sfx-2.zip", "https://opengameart.org/content/80-cc0-creture-sfx-2", "rubberduck", "80 CC0 creature SFX #2"),
    "rpg80": ("oga_zip", "80-CC0-RPG-SFX_0.zip", "https://opengameart.org/content/80-cc0-rpg-sfx", "rubberduck", "80 CC0 RPG SFX"),
    "breaking": ("oga_zip", "sfx_breaking_and_falling.zip", "https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx", "rubberduck", "75 CC0 breaking / falling / hit SFX"),
    "insect": ("oga_zip", "insect.zip", "https://opengameart.org/content/insect-sounds", "fvcalderan", "Insect Sounds"),
    "rpgpack": ("oga_zip", "rpg_sound_pack.zip", "https://opengameart.org/content/rpg-sound-pack", "artisticdude", "RPG Sound Pack"),
    "household": ("oga_zip", "MoreSounds.zip", "https://opengameart.org/content/202-more-sound-effects", "OwlishMedia", "202 More Sound Effects"),
    "squish": ("oga_file", "squish_01_0.mp3", "https://opengameart.org/content/squish-sounds-effects", "EZduzziteh", "Squish Sounds Effects"),
    "fireball": ("oga_file", "105016__julien-matthey__jm-fx-fireball-01.wav", "https://opengameart.org/content/fireball-1", "Julien Matthey (uploaded by diligentcircle)", "Fireball"),
    "flame": ("oga_file", "flame_0.ogg", "https://opengameart.org/content/catching-fire", "themightyglider", "Catching fire"),
    "fireplace": ("oga_file", "fire.wav", "https://opengameart.org/content/fireplace-sound-loop", "PagDev", "Fireplace Sound loop"),
    "monster_roar": ("oga_file", "monster_roar.wav", "https://opengameart.org/content/cc0-deep-monster-roar", "trazzz123", "CC0 Deep Monster Roar"),
    "rumble": ("oga_file", "rumble.wav", "https://opengameart.org/content/rumble-fx", "cinameng", "rumble fx"),
    "boulder": ("oga_file", "move_boulder_0.ogg", "https://opengameart.org/content/moving-boulder", "themightyglider", "Moving Boulder"),
    "bell": ("oga_file", "bell_ding2.wav", "https://opengameart.org/content/bell-dingschimes", "PWL", "Bell dings/chimes"),
}

# ----- Recipes -----
# Game sound -> settings:
#   parts: list of (source key, file in archive or None, start s, length s or None, gain, delay s, ffmpeg filter or None)
#          The parts are mixed together, each starting at its delay.
#   join:  True to play the parts one after another (with a short crossfade) instead of mixing.
#   loop:  seconds; the result is made seamless by crossfading its end into its start.
#   max:   longest allowed length in seconds (a fade-out is applied at the cut).
#   level: loudness relative to the standard level, in dB (quieter loops, breaths).
RECIPES = {
    # Weapons
    "spear_thrust": {"parts": [("battle", "battle_sound_effects/swish_2.wav", 0, None, 1.0, 0, None)]},
    "axe_swing": {"parts": [("battle", "battle_sound_effects/swish_3.wav", 0, None, 1.0, 0, "asetrate=44100*0.8,aresample=44100")]},
    "bow_draw": {"parts": [("tiny", "sfx-cc0/quiver-leather-squeeze-02.wav", 0.45, 0.8, 1.0, 0, None)], "level": -3},
    "bow_release": {"parts": [("battle", "battle_sound_effects/Bow.wav", 0, None, 1.0, 0, None)]},
    "arrow_hit": {"parts": [("k_impact", "impactWood_heavy_002.ogg", 0, None, 1.0, 0, None),
                            ("k_impact", "impactPunch_medium_001.ogg", 0, None, 0.5, 0, None)]},
    "flask_throw": {"parts": [("tiny", "sfx-cc0/tube-plastic-whoosh-02.wav", 0, None, 1.0, 0, None)], "level": -2},
    "fire_burst": {"parts": [("fireball", None, 0, None, 1.0, 0, None),
                             ("flame", None, 0, None, 0.6, 0, None)], "max": 1.8},
    "fire_loop": {"parts": [("fireplace", None, 8.0, 4.6, 1.0, 0, None)], "loop": 4.0, "level": -8},
    # Combat feedback
    "block": {"parts": [("k_impact", "impactPlate_heavy_001.ogg", 0, None, 1.0, 0, None),
                        ("k_impact", "impactWood_heavy_000.ogg", 0, None, 0.5, 0, None)]},
    "parry": {"parts": [("tiny", "sfx-cc0/sword-clash-03.wav", 0, None, 1.0, 0, None)], "max": 0.8},
    "dodge": {"parts": [("rpgpack", "RPG Sound Pack/inventory/cloth-heavy.wav", 0, None, 1.0, 0, None),
                        ("battle", "battle_sound_effects/swish_4.wav", 0, None, 0.4, 0, "lowpass=f=2500")], "max": 0.6, "level": -3},
    "stamina_empty": {"parts": [("creature1", "breath.ogg", 0, None, 1.0, 0, None)], "level": -4},
    "heavy_hit": {"parts": [("k_impact", "impactPunch_heavy_002.ogg", 0, None, 1.0, 0, None)]},
    # Creatures
    "scarab_skitter": {"parts": [("insect", "insect0.ogg", 0, None, 1.0, 0, None),
                                 ("insect", "insect2.ogg", 0, None, 1.0, 0, None),
                                 ("insect", "insect3.ogg", 0, None, 1.0, 0, None)], "join": True, "level": -4},
    "scarab_die": {"parts": [("breaking", "bfh1_wood_breaking_02.ogg", 0, None, 1.0, 0, None),
                             ("squish", None, 0, None, 0.8, 0.02, None)], "max": 0.8},
    "guardian_roar": {"parts": [("creature1", "monster_04.ogg", 0, None, 1.0, 0, None)]},
    "boss_roar": {"parts": [("monster_roar", None, 0.3, 3.0, 1.0, 0, None)], "max": 3.0, "level": 1},
    "boss_hit": {"parts": [("creature2", "stomp_01.ogg", 0, None, 1.0, 0, None),
                           ("k_impact", "impactPunch_heavy_000.ogg", 0, None, 0.8, 0, None),
                           ("k_scifi", "lowFrequency_explosion_001.ogg", 0, None, 0.5, 0, None)], "max": 1.0, "level": 1},
    # Traps and world
    "spikes_out": {"parts": [("tiny", "sfx-cc0/seax-unsheathe-02.wav", 0, None, 1.0, 0, None)]},
    "dart_shoot": {"parts": [("tiny", "sfx-cc0/tin-whistle-whoosh-02.wav", 0, None, 1.0, 0, None),
                             ("tiny", "sfx-cc0/compressed-air-spray-01.wav", 0.2, 0.25, 0.4, 0, None)], "level": -2},
    "dart_hit": {"parts": [("k_impact", "impactWood_light_002.ogg", 0, None, 1.0, 0, None)]},
    "boulder_roll": {"parts": [("rumble", None, 11.5, 4.6, 1.0, 0, None),
                               ("boulder", None, 0, None, 0.35, 0.8, None),
                               ("boulder", None, 0, None, 0.35, 2.6, None)], "loop": 4.0, "level": -3},
    "floor_crack": {"parts": [("breaking", "bfh1_rock_breaking_01.ogg", 0, None, 1.0, 0, None),
                              ("breaking", "bfh1_rock_falling_03.ogg", 0, None, 0.8, 0.25, None)], "max": 1.4},
    "pressure_plate": {"parts": [("rpg80", "item_stone_04.ogg", 0, None, 1.0, 0, None),
                                 ("k_impact", "impactWood_light_003.ogg", 0, None, 0.6, 0, None)]},
    "potion_drink": {"parts": [("household", "Drink/Drink_02.wav", 0, None, 1.0, 0, None),
                               ("household", "Drink/Drink_03.wav", 0, None, 1.0, 0, None)], "join": True, "level": -2},
    "weapon_pickup": {"parts": [("rpgpack", "RPG Sound Pack/inventory/metal-small2.wav", 0, None, 1.0, 0, None)], "level": -2},
    "save_chime": {"parts": [("bell", None, 0, None, 1.0, 0, None)], "max": 1.4, "level": -3},
}

opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
opener.addheaders = [("User-Agent", USER_AGENT)]


# ----- Downloading -----

def fetch(url, referer=None):
    request = urllib.request.Request(url, headers={"Referer": referer} if referer else {})
    with opener.open(request, timeout=120) as response:
        return response.read()


def cached(filename, download):
    """Returns the bytes for filename, downloading them only the first time."""
    os.makedirs(CACHE, exist_ok=True)
    path = os.path.join(CACHE, filename)
    if not os.path.exists(path):
        data = download()
        with open(path, "wb") as file:
            file.write(data)
    with open(path, "rb") as file:
        return file.read()


def check_licence(key):
    """Stops the run unless the source's page lists CC0 among its licences."""
    kind, location, page, author, title = SOURCES[key]
    html = fetch(page).decode("utf-8", "replace")
    if kind == "kenney":
        ok = "CC0" in html or "Creative Commons Zero" in html
    else:
        ok = "CC0" in re.findall(r"class='license-name'>([^<]*)<", html)
    if not ok:
        raise SystemExit("Licence check failed for %s (%s)" % (key, page))


def download_kenney(pack):
    # The asset page sets a session cookie and holds the download id; the
    # download-link endpoint then returns a signed URL for the zip.
    page = fetch("https://kenney.nl/assets/" + pack).decode("utf-8", "replace")
    download_id = re.search(r"data-download-id='([0-9a-f]+)'", page).group(1)
    link = json.loads(fetch("https://kenney.nl/download-link/" + download_id, "https://kenney.nl/assets/" + pack))["url"]
    return fetch(link)


archives = {}


def source_bytes(key, member):
    """Returns the raw bytes of one recording (a file inside an archive, or a single file)."""
    kind, location, page, author, title = SOURCES[key]
    if kind == "oga_file":
        return cached(location, lambda: fetch(OGA_FILES + location))
    if key not in archives:
        if kind == "kenney":
            data = cached("kenney-" + location + ".zip", lambda: download_kenney(location))
        else:
            data = cached(location, lambda: fetch(OGA_FILES + location))
        archives[key] = zipfile.ZipFile(io.BytesIO(data))
    if kind == "kenney":
        member = "Audio/" + member
    return archives[key].read(member)


# ----- Audio handling (ffmpeg in and out, numpy in between) -----

def decode(data, audio_filter=None):
    """Decodes any audio file's bytes to mono float samples at RATE."""
    command = ["ffmpeg", "-v", "error", "-i", "pipe:0"]
    if audio_filter:
        command += ["-af", audio_filter]
    command += ["-ac", "1", "-ar", str(RATE), "-f", "f32le", "pipe:1"]
    result = subprocess.run(command, input=data, capture_output=True, check=True)
    return np.frombuffer(result.stdout, dtype=np.float32).astype(np.float64)


def encode(samples, path):
    """Writes mono float samples to an OGG Vorbis file."""
    pcm = np.clip(samples, -1, 1).astype(np.float32).tobytes()
    command = ["ffmpeg", "-y", "-v", "error", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "pipe:0",
               "-c:a", "libvorbis", "-q:a", "6", path]
    subprocess.run(command, input=pcm, check=True)


def fade(samples, fade_in, fade_out):
    samples = samples.copy()
    n_in, n_out = min(int(fade_in * RATE), len(samples)), min(int(fade_out * RATE), len(samples))
    if n_in:
        samples[:n_in] *= np.linspace(0, 1, n_in)
    if n_out:
        samples[-n_out:] *= np.linspace(1, 0, n_out)
    return samples


def trim_silence(samples, start_db=-40, end_db=-50):
    """Cuts quiet lead-in and tail, measured relative to the loudest sample."""
    level = np.abs(samples)
    top = level.max()
    if top == 0:
        return samples
    loud_start = np.nonzero(level > top * 10 ** (start_db / 20))[0]
    loud_end = np.nonzero(level > top * 10 ** (end_db / 20))[0]
    first = max(0, loud_start[0] - int(0.005 * RATE))
    last = min(len(samples), loud_end[-1] + int(0.02 * RATE))
    return samples[first:last]


def make_loop(samples, seconds):
    """Returns exactly "seconds" of audio whose end flows into its start without a click."""
    length = int(seconds * RATE)
    overlap = len(samples) - length
    if overlap < int(0.05 * RATE):
        raise ValueError("Loop source must be at least 0.05 s longer than the loop")
    ramp = np.linspace(0, 1, overlap)
    loop = samples[:length].copy()
    # The extra audio after the loop point fades out over the start as the start fades in.
    loop[:overlap] = samples[:overlap] * ramp + samples[length:] * (1 - ramp)
    return loop


def level(samples, offset_db=0.0):
    """Sets loudness: RMS of the louder half of the sound to -16 dBFS (+ offset), peak at most -1 dBFS."""
    frame = int(0.02 * RATE)
    count = max(1, len(samples) // frame)
    rms = np.sqrt((samples[:count * frame].reshape(count, -1) ** 2).mean(axis=1))
    loud = np.sort(rms)[count // 2:]
    current = np.sqrt((loud ** 2).mean())
    gain = 10 ** ((-16 + offset_db) / 20) / max(current, 1e-9)
    peak = np.abs(samples).max() * gain
    if peak > 10 ** (-1 / 20):
        gain *= 10 ** (-1 / 20) / peak
    return samples * gain


def build(recipe):
    pieces = []
    for key, member, start, length, gain, delay, audio_filter in recipe["parts"]:
        samples = decode(source_bytes(key, member), audio_filter)
        samples = samples[int(start * RATE):]
        if length:
            samples = samples[:int(length * RATE)]
        if not recipe.get("loop"):
            samples = trim_silence(samples)
        pieces.append((samples * gain, delay))

    if recipe.get("join"):
        # One after another with a 20 ms crossfade between pieces.
        overlap = int(0.02 * RATE)
        mix = pieces[0][0]
        for samples, _ in pieces[1:]:
            ramp = np.linspace(0, 1, overlap)
            mix = np.concatenate([mix[:-overlap], mix[-overlap:] * (1 - ramp) + samples[:overlap] * ramp, samples[overlap:]])
    else:
        total = max(int(delay * RATE) + len(samples) for samples, delay in pieces)
        mix = np.zeros(total)
        for samples, delay in pieces:
            offset = int(delay * RATE)
            mix[offset:offset + len(samples)] += samples

    if recipe.get("loop"):
        mix = make_loop(mix, recipe["loop"])
    else:
        mix = trim_silence(mix)
        if recipe.get("max") and len(mix) > recipe["max"] * RATE:
            mix = fade(mix[:int(recipe["max"] * RATE)], 0, 0.25)
        mix = fade(mix, 0.002, min(0.03, len(mix) / RATE / 4))
    return level(mix, recipe.get("level", 0.0))


# ----- Licence list -----

def write_licences():
    with open(LICENCE_FILE, "w", encoding="utf-8") as file:
        file.write("# Sound sources (v2: combat, creatures, traps)\n\n")
        file.write("Written by `fetch_sounds_v2.py`. Every recording is CC0 (public domain): Kenney packs from "
                   "kenney.nl, and OpenGameArt pages whose licence list includes CC0 (the script checks the label "
                   "before downloading). Recordings were cut, pitch-shifted or mixed as listed; no sound here is "
                   "synthesised.\n\n")
        file.write("| Game file | Source | File(s) used | Author | Licence |\n| --- | --- | --- | --- | --- |\n")
        for name, recipe in RECIPES.items():
            sources, files, authors = [], [], []
            for key, member, *_ in recipe["parts"]:
                kind, location, page, author, title = SOURCES[key]
                link = "[%s](%s)" % (title, page)
                if link not in sources:
                    sources.append(link)
                if author not in authors:
                    authors.append(author)
                used = member if member else location
                if used not in files:
                    files.append(used)
            file.write("| %s.ogg | %s | %s | %s | CC0 |\n" % (name, "<br>".join(sources), "<br>".join(files), ", ".join(authors)))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for key in sorted({part[0] for recipe in RECIPES.values() for part in recipe["parts"]}):
        check_licence(key)
    for name, recipe in RECIPES.items():
        samples = build(recipe)
        # Remove any older version with the same name so Unity loads this one.
        wav = os.path.join(OUT, name + ".wav")
        if os.path.exists(wav):
            os.remove(wav)
        encode(samples, os.path.join(OUT, name + ".ogg"))
        print("Saved %-15s %.2f s" % (name, len(samples) / RATE))
    write_licences()
