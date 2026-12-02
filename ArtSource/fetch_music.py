# fetch_music.py
# Downloads CC0 (public domain) music and creature voices from OpenGameArt
# into Assets/Resources/Music and Assets/Resources/Sounds, converting WAV
# files to OGG with ffmpeg to keep the download small. Sources are written
# to ArtSource/LICENSES-music.md.
#
#   python ArtSource/fetch_music.py

import os
import subprocess
import tempfile
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = "https://opengameart.org/sites/default/files/"

# Game file -> (folder, source file, page, author, title)
TRACKS = {
    "music_tomb": ("Music", "osiris_tomb_3-1_loop.ogg", "osiris-tomb", "Bobjt", "Osiris Tomb"),
    "music_desert": ("Music", "Negev%20Desert%20Loop.wav", "desert-calmness-and-fighting-orchestral-141", "Dizzy Crow", "Desert calmness and fighting (calm loop)"),
    "music_danger": ("Music", "Negev%20Fight%20Loop.wav", "desert-calmness-and-fighting-orchestral-141", "Dizzy Crow", "Desert calmness and fighting (fight loop)"),
    # Version 2.1: more music, so each level has its own set and the score changes over time.
    "music_meditation": ("Music", "v312.ogg", "egyptian-meditation-music", "HaelDB", "Egyptian Meditation Music (CC0 option of a dual licence)"),
    "music_hidden_temple": ("Music", "hidden_temple_0.wav", "hidden-temple", "Eldritch Grim", "Hidden Temple"),
    "music_caravan": ("Music", "caravan.ogg.ogg", "desert-theme", "yd", "Desert Theme (Caravan)"),
    "music_settlement": ("Music", "desert_settlement.wav", "desert-settlement", "vitalezzz", "Desert Settlement"),
    "music_forgotten_tomb1": ("Music", "Forgoten_tombs_1.mp3", "forgoten-tomb-ambience", "Kindland", "Forgotten Tomb Ambience 1"),
    "music_forgotten_tomb2": ("Music", "Forgoten_tombs_2.mp3", "forgoten-tomb-ambience", "Kindland", "Forgotten Tomb Ambience 2"),
    "music_desert_creep": ("Music", "desert5.ogg", "desertcreep", "tozan", "DesertCreep"),
    "music_desert_loop": ("Music", "desert_loop_0.mp3", "desert-loop", "iamoneabe", "Desert Loop"),
    "music_white_limestone": ("Music", "white_limestone_-_extended_0.ogg", "white-limestone", "Bobjt", "White Limestone (extended)"),
    "music_boss": ("Music", "egyptian%20fortress%20boss_0.ogg", "egyptian-fortress-boss", "Spring Spring", "Egyptian Fortress Boss (CC0 option of a multi licence)"),
    "mummy_groan1": ("Sounds", "undead-1.ogg", "undead-moans", "AntumDeluge", "Undead Moans"),
    "mummy_groan2": ("Sounds", "undead-2.ogg", "undead-moans", "AntumDeluge", "Undead Moans"),
    "mummy_groan3": ("Sounds", "undead-3.ogg", "undead-moans", "AntumDeluge", "Undead Moans"),
    "mummy_wake": ("Sounds", "hungry-ghoul.ogg", "hungry-ghoul", "Darsycho", "Hungry ghoul"),
    "mummy_death": ("Sounds", "undead-4.ogg", "undead-moans", "AntumDeluge", "Undead Moans"),
    "skeleton_rattle": ("Sounds", "bones-2.ogg", "bones-2", "AntumDeluge", "Bones 2"),
    "skeleton_wake": ("Sounds", "skeleton1sfx_0.wav", "skeletonsfxshortpack", "Colodical", "SkeletonSFXShortPack"),
    "skeleton_die": ("Sounds", "skeleton2sfx_0.wav", "skeletonsfxshortpack", "Colodical", "SkeletonSFXShortPack"),
}


# Long recordings cut down to their first few seconds.
TRIM = {"mummy_wake": 3.0, "skeleton_rattle": 2.0, "skeleton_wake": 2.5, "skeleton_die": 2.0}


def fetch(url):
    request = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0 (Pyramid3D music fetch)"})
    with urllib.request.urlopen(request, timeout=120) as response:
        return response.read()


if __name__ == "__main__":
    rows = []
    for name, (folder, source, page, author, title) in TRACKS.items():
        out_dir = os.path.join(ROOT, "Assets", "Resources", folder)
        os.makedirs(out_dir, exist_ok=True)
        for old in (".wav", ".ogg"):
            if os.path.exists(os.path.join(out_dir, name + old)):
                os.remove(os.path.join(out_dir, name + old))
        data = fetch(BASE + source)
        target = os.path.join(out_dir, name + ".ogg")
        trim = TRIM.get(name)
        if source.endswith(".ogg") and not trim:
            open(target, "wb").write(data)
        else:
            with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as temp:
                temp.write(data)
            command = ["ffmpeg", "-y", "-loglevel", "error", "-i", temp.name]
            if trim:
                # Keep only the opening seconds, fading out at the end.
                command += ["-t", str(trim), "-af", "afade=t=out:st=%s:d=0.6" % (trim - 0.6)]
            subprocess.run(command + ["-c:a", "libvorbis", "-q:a", "6", target], check=True)
            os.remove(temp.name)
        print("Saved", name)
        rows.append("| %s | [%s](https://opengameart.org/content/%s) | %s | CC0 |" % (name, title, page, author))

    with open(os.path.join(ROOT, "ArtSource", "LICENSES-music.md"), "w", encoding="utf-8") as file:
        file.write("# Music and creature voices\n\nAll from OpenGameArt.org, released under CC0 (public domain).\n\n")
        file.write("| Game file | Source | Author | Licence |\n| --- | --- | --- | --- |\n")
        file.write("\n".join(rows) + "\n")
