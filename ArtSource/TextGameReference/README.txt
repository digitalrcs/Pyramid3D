ROOM ART
The original AVIF is preserved. Six generated atlases contain ten scenes each.
generation-prompts.json records the prompts used with the built-in image generator.
build_room_art.py crops the actual gutters, reduces each scene to 192x64 pixels,
applies ordered dithering in four gold/black colors, and exports 384x128 PNGs.
Requires Python and Pillow. Run: python ImagesForGame/build_room_art.py
Runtime assets: Pyramid.Web/Client/public/room-art/room1.png through room60.png.
manifest.json maps numbers to level, room ID, name and SHA256. Contact sheets
and a separately dithered copy of the supplied relief are in processed/.
The web header shows the current room only when lit. Images are atmospheric
illustrations, not maps or authoritative puzzle diagrams; follow the text.
