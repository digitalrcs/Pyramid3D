# Pyramid 3D

A first-person 3D version of the Pyramid text adventure, built with Unity 6 (6000.6, URP) for Windows 11.
All six levels of the original campaign are playable in first person: the Buried Gate, the Drowned Archive, the Observatory, the Halls of Echoes, the Hall of Judgment and the Chamber of the Gods. Each has ten rooms, three relics, three or four puzzles, a riddle and Mummies that grow stronger as you climb. The final chamber asks you to place five gods in the order the five tablets describe.

## Install

Download `Pyramid3D-Setup-<version>.exe` from [Releases](https://github.com/digitalrcs/Pyramid3D/releases) and run it. It installs to its own folder, adds Start menu (and optional desktop) shortcuts and an uninstaller. When a newer release is published, the title screen and menu offer to update.

To build the installer: `.\Installer\build-installer.ps1` (add `-Release` to publish a GitHub release for the version in `VERSION`).

## Safety and security

- **Signed by its publisher.** The game, installer and uninstaller are code-signed (verified publisher: Daniel Roberts Jr., DigitalRCS).
- **Safe updates.** Updates come only from this repository's Releases. The game checks each download against GitHub's SHA-256 checksum and has Windows confirm the installer's signature and publisher before it runs.
- **Private co-op chat.** Text and voice go straight between the two PCs: nothing is recorded, stored or sent to a server, and chat never goes into the log. Voice is off until a player turns it on; players can mute, hide messages, use the word filter or turn chat off.
- **Parental controls with a PIN** (salted PBKDF2 hash, never stored in plain text): blood and gore, fighting (Peaceful mode), text chat, voice chat, co-op play and cheats.
- **No strangers, no tracking.** No public lobbies or matchmaking, no accounts, no analytics. Saves and scores stay on the PC. The firewall rule covers home and work networks only.

Details: [Player Guide, sections 10 to 12](docs/PlayerGuide.md).

## Documentation

- [Player Guide](docs/PlayerGuide.md) (also `docs/Pyramid3D-PlayerGuide.pdf`, installed with the game and on the Start menu)
- [Secrets and Cheats](docs/SecretsAndCheats.md) (spoilers: hidden chambers, puzzle answers, developer console)

## Play

Run `Builds/Windows/Pyramid3D.exe` after building (see below).

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Walk / run | W A S D, Shift to run | Left stick (press to run) |
| Look | Mouse | Right stick |
| Take or use what the centre dot points at | E | A |
| Quick attack / heavy attack | Click / hold and release | RT tap / hold |
| Block (block just before a blow lands to parry) | Hold right click | Hold LT |
| Dodge (Space also swims up when in water) | Space | B |
| Swim down (in water) | C or Ctrl | B |
| Change weapon | 1-7 or mouse wheel | LB / RB |
| Drink a healing potion | R | X |
| Lamp on or off | L | Y |
| Switch first / third person | V | Right stick press |
| Map | M | |
| Journal / hint / menu | J / H / Esc | Start |

Weapons: fists, Oklahoma Smith's service pistol (never runs out of ammunition), khopesh, spear (long reach), war axe (slow, staggers), bow (hold to draw) and fire flasks (thrown). Each weapon works better against some enemies than others: hits show "Effective!" or "Barely scratched" (for example, the axe shatters skeletons, fire burns Mummies and wraiths, the spear and bow beat cobras and bats, and bullets pass through wraiths). A shield makes blocking much stronger. Running, attacking, blocking and dodging use stamina.

Difficulty: choose Explorer (easy), Adventurer (normal) or Legend (hard) when starting a new expedition. It sets how many enemies appear, how hard they hit, how tough they are, how fast you heal, and how many may attack at once (one, two or three; the rest circle and wait their turn).

A short, skippable intro film opens each new expedition. The explorer is Oklahoma Smith, an original 1930s desert archaeologist, seen in third person. Every level has its own floor plan: rooms stand on diagonals and at different heights, some walls have two doorways, and passages are routed through the rock between them, becoming stairways where rooms are higher or lower. Passages branch into alcoves; puzzle tools are hidden in different places each expedition. Health slowly recovers when you avoid harm.

Hidden chambers: each level hides two coin chambers (five gold coins struck with hieroglyphs) and, on Levels 1 to 5, a golden idol shrine, behind false walls (in rooms and now in passages too). The false wall is the same stone as the rest; its hairline cracks only show when you are within a few steps. Push a suspicious wall (E) or strike it to open it. Coins restore health; an idol restores more and reveals the next level's whole map once. Hidden chambers never show on the map. Finding all 60 coins and 5 idols earns a 2000-point bonus at the end.

Hidden armoury (2.6): on Level 2 the golden idol's hidden shrine also holds a double-barrelled shotgun on a weapon rack. It does twice the pistol's damage (more against scarab swarms and bats), its blast spreads a little, and like the pistol it never runs out of ammunition. Once taken it stays with you for the rest of the expedition and is kept in your saved game.

Dungeons and flooded grottos: Levels 2, 4 and 6 each have an open archway with stairs down to a torch-lit dungeon guarded by skeletons. On its far wall stands a set of magic armour: the first set absorbs the next three enemy blows, the second two, the third one. Levels 1, 3 and 5 each have a flooded grotto: dive into the pool, swim through the underwater tunnel (watch the breath bar) and take the Crystal of Thoth, which reveals the answer to the level's gate question and writes it in your journal. Both are optional.

Fair fights: an enemy hurts you only when its blow lands in front of it and within reach, not just by standing close. Each blow hits one enemy (a heavy blow at most two), so scarabs in a swarm must each be killed.

Enemies: Mummies, skeleton warriors (never in the same room as Mummies), scarab swarms, armoured tomb guardians, and Anubis, who guards every level's gate. A new kind joins on each level: cobras that spit venom (Level 2), tomb bats that fly and swoop (Level 3), armoured giant scorpions (Level 4), sand wraiths that vanish and reappear beside you (Level 5) and fire priests who hurl fireballs (Level 6). Wounded enemies show a health bar, darken as they are hurt, and stay hurt if you run and come back. Damage numbers rise from every hit.

Also: shrines of Ra in the central hall and the gallery (light one to heal fully; you wake there if you fall), clay jars that shatter and sometimes hide herbs, arrows or gold, slow-motion finishing blows, combo counts that add to the score, and a spinning, glowing reveal with its own sound when you pick something up (with a title banner for relics, idols, armour and crystals). Traps: spike plates, fire jets, dart corridors, a rolling boulder and collapsing floors. The game saves at the start of each level; choose Continue on the title screen.

Voices: the sacred ibis, the stone serpent, Anubis, the voice of the gate and Ra at the shrines speak their lines, with subtitles. They are made offline by `ArtSource/build_voices.py` with Piper text-to-speech, using only voice models trained on public domain or CC0 recordings (see `ArtSource/LICENSES-voices.md`).

Music: each level has its own playlist of three CC0 pieces that crossfade as you explore, a fight loop that blends in when enemies hunt you, and a battle theme for Anubis. Even-numbered levels are built from a second stone (Poly Haven CC0 textures, with the hieroglyphs carved into it).

Carnage (Settings > Gameplay): Off, Normal or High. Creatures that bleed spray droplets that splash and run on floors and walls, carry wound marks where they were struck, and leave pools that spread beneath them (Mummies bleed old dark blood, scarabs and scorpions green ichor); skeletons, wraiths and priests throw out bone, mist and embers. On High the dead break apart and stains last longer. The blood textures are painted in code by `ArtSource/make_blood.py`.

Co-op (Play together, on the title screen and pause menu): two explorers in one pyramid over the network. One PC hosts (it is the server) and the other joins by address. The host chooses a new expedition (any difficulty) or their saved one; the joining explorer arrives on the same level with the same layout. Both see each other, share the enemies (which hunt whichever explorer is nearer), puzzles, relics, doors, hidden walls, jars and the gate, and rise through the portal together.

- Port: TCP 47515 by default, changeable on the co-op screen. Games on the same home network can be found with "Find games on my home network" (UDP 47516).
- Over the internet: the host's game asks the router to open the port automatically (UPnP) and shows whether it worked and which internet address to give a friend. If the router does not allow it, forward TCP 47515 to the host PC in the router's settings.
- Windows may ask whether Pyramid 3D may use the network the first time you host: choose Allow.

Explorers and high scores (title screen): several people can play on one PC, each with their own saved expedition and settings. The high-score table lists the best expeditions of every explorer on the PC.

Finishing a level: when the gate opens, a stair behind it climbs to a carved portal gateway; walk through the portal to rise to the next level. Picking up a relic shows a banner and a message saying to take it back to the relic altar in the first room.

More rooms and challenges (2.4): every level now has 16 rooms. Six of them guard their doors in new ways: a store room crowded with jars to smash for coins; a hall of three bronze levers that must be pulled in the order its scratched verse gives (this opens a treasury holding one of the level's puzzle tools); a guard post whose tomb guardian carries the bronze key to the vault next door; and a sealed chamber opened from the gallery, by a stone weight on a pressure plate (odd levels) or by turning a sun mirror the way the chamber door's words say (even levels). Puzzle tools are hidden farther from the doors they open, and in co-op enemy drops (the key included) appear for both explorers. The room texts are in `ArtSource/extra_rooms.json`, and `ArtSource/apply_layouts.py` places the rooms.

Breakable things: clay jars, statues, chests, urns, braziers and coffins all shatter when struck or shot (big pieces take a few blows). They fall apart into pieces of what they were, made in code by `Debris.cs`: curved clay shards from jars, splinters from chests, rough chunks from statues and bent plates from braziers. Creatures do too: skeletons into bones, scarabs and scorpions into shell, Mummies into wrappings and bones.

Healing over time: health creeps back on its own when you have not been hurt for 5 seconds, a little faster the longer you stay unhurt (up to 2 points a second after half a minute). Scarabs bite for much less than before.

Clay jars: break them (strike or shoot) and about two in three hold something (four in ten hold coins): copper or silver deben (the weights Egyptians priced goods in), a scarab, Eye of Horus or Isis knot amulet, an ushabti figurine, a gold signet ring, a broad collar, healing herbs or arrows. Spilled items are gathered by walking over them. The inventory (I or Tab) lists the satchel, weapons, supplies, hidden gold and every treasure with what it is.

The puzzle props (the sacred ibis, mirror, cistern, basin, altar, stela, sluice, dial, bell frame, reed panel, tuning plate, veil, archive and shrine niches) are detailed Blender models made by `ArtSource/build_props_a.py` and `build_props_b.py`; the treasures by `build_collectibles.py`. All are original and covered by the project licence (no third-party store assets are used, so the source can stay public).

Settings (title screen or pause menu): on first run the game picks Low, Medium, High or Ultra graphics to suit the graphics card (Ultra on ray tracing cards with 10 GB or more). Every option can be changed: render scale with NVIDIA DLSS upscaling, ray tracing, reflections, shadows, volumetric fog, ambient occlusion, texture quality, anti-aliasing and film effects; resolution, window mode, vertical sync and frame rate limit; master, music and effects volume; mouse sensitivity, invert mouse, field of view, camera shake and damage numbers; and the keyboard keys for every action. Settings are saved for this PC in `settings.json` next to the saved game.

Graphics: Unity's High Definition Render Pipeline on DirectX 12 (volumetric fog and light shafts, physically based lights), with ray-traced reflections on water, mirrors, gold and polished stone and ray-traced ambient occlusion on RTX cards. Built for RTX-class graphics cards.

## Developer console

A hidden console for testing and for guided walk-throughs. Normal players never see it.

- Unlock it by starting the game with `-dev` (for example `Pyramid3D.exe -dev`), or by opening the pause menu (Esc) and typing the word `khufu`.
- Press `~` (the key left of 1) to open or close it. Type `help` for the list. Up and Down recall earlier commands.

| Command | What it does |
| --- | --- |
| `level N`, `next` | Jump to level N (1 to 6), or the next level, with the lamp and a sword |
| `rooms`, `tp ROOM` | List this level's rooms; go to one (by id or part of its name) |
| `passage [N]`, `secret [N]`, `enemy [KIND]` | List or go to a passage; stand before a hidden wall; stand facing an enemy |
| `fly` | Fly through walls: W A S D where you look, Space up, C down, Shift fast |
| `god` | Nothing can hurt you |
| `heal`, `kill` | Restore health, stamina and breath; defeat every enemy on the level |
| `map` | Full map: every room, hidden chamber, dungeon and grotto, treasure (gold), items (blue) and enemies (red) |
| `reveal` | Open every hidden wall and turn on the full map |
| `treasure`, `relics`, `collect` | Collect this level's treasure, its relics, or every item |
| `give all`, `give ITEM` | Every weapon and supply, or one item (for example `give bow`) |
| `answer` | Show the level's gate answer |
| `look N`, `pos`, `shot FILE` | Face N degrees (0 is north), show your position, save a screenshot |

Commands can also run at start-up, separated by semicolons, with `wait N` to pause: `Pyramid3D.exe -dev -run "level 4; god; reveal; wait 2; shot C:\temp\level4.png"`. Runs started this way do not overwrite the saved game.

## Build

From the Unity editor: open the `Game3D` folder in Unity Hub, then choose **Pyramid > Build Windows**.

From the command line:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe" -batchmode -quit -projectPath "E:\Data\SourceCode\Pyramid3d\Game3D" -executeMethod PyramidSetup.BuildWindows -logFile Logs\build.log
```

Testing aids (run against the built game):

- `Pyramid3D.exe -playtest -logFile playtest.log` plays all six levels automatically and writes `PLAYTEST PASS` or `PLAYTEST FAIL` to the log.
- `Pyramid3D.exe -preset low` starts with a graphics preset (low, medium, high or ultra).
- `Pyramid3D.exe -level 4` starts at a chosen level with the lamp and sword.
- `Pyramid3D.exe -capture C:\temp\shots -screen-fullscreen 0` saves a screenshot of every room, the level's dungeon or grotto, and a Mummy.
- `Pyramid3D.exe -captureintro C:\temp\intro -screen-fullscreen 0` plays the intro film and saves a frame from each shot.

## How the code is organised

The scene holds one object, `Game`, with `GameController`. Everything else is built in code when the game starts, from the level file.

| File | What it does |
| --- | --- |
| `Assets/Resources/Levels/level1.json` | The level: rooms, exits, hotspots, puzzles, Mummy and ankh spawns. Text comes from the original game's `World.cs`. |
| `LevelData.cs` | Plain classes matching the JSON, and `LevelLoader.Load(number)`. |
| `WorldBuilder.cs` | Turns level data into rooms, corridors, sealed doors, the rope-bridge shaft, hotspots and items. |
| `Shapes.cs` | Places item and prop models; falls back to simple shapes if a Blender model is missing. |
| `Models.cs` | Loads a Blender model and applies the game materials. |
| `Sound.cs` | Plays sound effects and the ambience. |
| `Art.cs` | Creates materials. Sandstone, floor, starry ceiling and bandage textures are painted in code; the gold friezes reuse the original room art. |
| `GameController.cs` | The rules: pickups, puzzles, altar, tablet, gate word, damage, healing, hints, level advance. |
| `PlayerController.cs` | First-person movement, looking, using, striking and the lamp. |
| `DevConsole.cs` | The hidden developer console and its commands. |
| `Coop.cs`, `CoopScreen.cs`, `RemoteExplorer.cs`, `Upnp.cs` | Co-op: the link between the two PCs, the Play together screen, the other explorer, and automatic router port opening. |
| `Chat.cs` | Co-op text chat: the chat line, the message list and the word filter. |
| `VoiceChat.cs`, `VoiceCodec.cs`, `VoiceStream.cs` | Co-op voice chat: microphone, sound cleaning, push to talk and open mic, UDP with TCP fallback; the 16 kHz IMA ADPCM packing; the jitter buffer and smooth playback. |
| `Parental.cs` | Parental controls: the PIN (salted PBKDF2 hash), recovery code and locks. |
| `Blood.cs` | Blood and ichor: droplet sprays, stains (HDRP decals), pools and wound marks. |
| `Profiles.cs`, `ProfileScreen.cs` | Explorer profiles, their save folders, and the high-score table. |
| `Voice.cs` | Spoken lines and subtitles. |
| `Carnage.cs` | Hit bursts, floor marks and breaking the dead apart. |
| `Portal.cs` | The stair hall behind each gate and the portal to the next level. |
| `Collectibles.cs` | Treasures in clay jars: what each jar holds, spilling and collecting them. |
| `IbisLife.cs` | Makes the sacred ibis dip its head and shift its weight. |
| `Settings.cs`, `SettingsScreen.cs` | Graphics presets, all the player's settings and key bindings, and the settings screen. |
| `Layout.cs` | Plans each level: doorways, routed passages and stairways, and where hidden chambers can go. |
| `Features.cs` | Difficulty, pickup effects, breakable jars, shrines of Ra and damage numbers. |
| `Underworld.cs` | Builds the dungeons (stairs, vault, armour, skeletons) and flooded grottos (pool, underwater tunnel, crystal), and knows where the water is. |
| `Mummy.cs` | Mummy construction, waking, chasing, attacking, taking hits and dying. |
| `Props.cs` | Builds the Level 2 to 6 puzzle props and the god niches. |
| `Hud.cs` | The on-screen display, journal, gate word prompt and menu. |
| `FlagReactor.cs` | Makes the world respond to a solved puzzle (a door sinks, a bridge appears, the ibis steps aside). |
| `Editor/PyramidSetup.cs` | Creates the base material and scene, sets URP shadows and player settings, and builds the Windows player. |

## Art and sound

All models and sounds are generated from scripts, so they can be changed and rebuilt:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup --python ArtSource\build_models.py
python ArtSource\build_sounds.py
python ArtSource\fetch_textures.py
python ArtSource\fetch_sounds.py
python ArtSource\make_levels.py
```

- `ArtSource/fetch_textures.py` downloads photo-scanned CC0 textures from Poly Haven (walls, floors, sand, linen) with normal and ambient-occlusion maps. Sources: `ArtSource/LICENSES-textures.md`.
- `ArtSource/fetch_sounds.py` downloads recorded CC0 sounds from Kenney (stone footsteps, hits, bell, latch, sword draw). Sources: `ArtSource/LICENSES-sounds.md`.
- `ArtSource/rig_player.py` and `ArtSource/rig_enemies.py` rig and keyframe-animate Oklahoma Smith, the skeleton, the Mummy, Anubis and the tomb guardian (`anim_*.fbx`, played by `CharacterAnimation.cs`). `ArtSource/build_intro.py` builds the intro's dunes, pyramid exterior, camp and treasure; `ArtSource/fetch_intro_music.py` fetches its CC0 score.
- `ArtSource/build_treasures.py` strikes the hieroglyph coins and the golden Horus idol.
- `ArtSource/build_characters.py` builds Oklahoma Smith, the Mummy, Anubis and the skeleton warrior; `ArtSource/build_labels.py` builds carved lettering.
- `ArtSource/make_glyphs.py` renders carved and painted hieroglyph textures from the Noto Sans Egyptian Hieroglyphs font (SIL Open Font License; see `ArtSource/LICENSES-glyphs.md`). `ArtSource/make_masks.py` builds HDRP mask maps.
- `ArtSource/fetch_music.py` downloads CC0 music and creature voices (`ArtSource/LICENSES-music.md`).
- `ArtSource/make_levels.py` writes `level2.json` to `level6.json` from the text game's `World.cs`, adding prop placement, choice puzzles and Mummy strength.

- `ArtSource/build_models.py` builds the Mummy, khopesh, lamp, ankh, relics, bottle, grain, rope, sarcophagus, papyrus pillar, jar, brazier and ibis, and exports FBX files to `Assets/Resources/Models`. Blender material names (gold, bandage, sandstone and so on) are swapped for the game's materials by `Art.Named()`.
- The Mummy's arms and legs are separate pieces pivoting at the shoulders and hips; `Mummy.cs` swings them to walk and strike.
- `ArtSource/build_sounds.py` synthesises sword swings, Mummy groans, chimes, stone grinding, healing, the gate and the looping tomb ambience into `Assets/Resources/Sounds`. `Sound.cs` plays them; Mummy sounds are positional.
- `ArtSource/TextGameReference` keeps the original text game's level data, rules and room art for building Levels 2 to 6.

## Adding a level

Copy `level1.json` to `level2.json` and change the content. When the player completes a level, the game loads the next file if it exists.
Hotspot kinds: `altar`, `basin`, `cistern`, `ibis`, `ring`, `tablet`, `gate` (in `WorldBuilder.cs`) and `wheel`, `scales`, `ledge`, `mirror`, `engine`, `dial`, `bell`, `reed`, `plate`, `veil`, `serpent`, `ankhmech`, `archive`, `throne`, `niche` (in `Props.cs`).
A puzzle with `options` and `answer` opens a choice panel (a dial setting, the bell marks in order, or a spoken name).
