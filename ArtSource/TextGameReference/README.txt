ROOM ART

Pyramid 3D uses 60 four-colour story illustrations from the original text game.
The six atlases have ten scenes each. These atmospheric illustrations are
different from the floor plans of the sixteen playable rooms in each level.
The source prompts are in generation-prompts.json.

Run from the Game3D checkout with Python 3 and Pillow installed.

    python ArtSource/TextGameReference/build_room_art.py

This verifies every entry in room-art/manifest.json against both the reference
PNGs here and the copies in Assets/Resources/RoomArt. Each file must be a
distinct 384 by 128 PNG with the correct number, name, level and SHA-256.

To validate external atlases too, supply the directory with level1-atlas.png
through level6-atlas.png. All six sheets must be different and readable.

    python ArtSource/TextGameReference/build_room_art.py --source ../ImagesForGame/generated

To regenerate, add --stage and give a new folder name.

    python ArtSource/TextGameReference/build_room_art.py --source ../ImagesForGame/generated --stage Builds/RoomArt-review

The exporter detects gutters, dithers each scene at 192 by 64, scales by two
and checks all sixty output files before writing the manifest. Review the
PNGs in room-art/ and contact sheets in processed/ under the new folder.
The original AVIF, atlases, game assets and other projects stay in place.
