"""Export source atlases as small, numbered, four-color room reliefs.

Requires Pillow. Original AVIF and generated atlases are never overwritten.
Two-column / five-row atlas layout, in World.RoomOrder order for each level.
"""
import argparse
import hashlib
import json
from pathlib import Path
import tempfile
from PIL import Image, ImageFilter, ImageOps, ImageDraw

ROOT = Path(__file__).resolve().parent
REFERENCE = ROOT / "room-art"
RUNTIME = ROOT.parents[1] / "Assets" / "Resources" / "RoomArt"
PALETTE = [(17,18,16), (78,65,42), (148,122,77), (219,182,117)]
BAYER = ((0,8,2,10), (12,4,14,6), (3,11,1,9), (15,7,13,5))
ROOM_IDS = ['camp','hub','west','west-shrine','east','east-shrine','gallery','study','north-shrine','gate']
ROOM_NAMES = [
 ['Desert threshold','Hall of dust','Star basin','River shrine','Cistern of reeds','Ibis sanctuary','Broken crossing',"Scribe's alcove",'Sun terrace','Buried gate'],
 ['Archive landing','Hall of currents','Sluice works','Flooded stacks','Weighing room',"Heron's vault",'Canal bridge',"Keeper's study",'Crystal grotto','Archive stair'],
 ['Observatory landing','Hall of dusk','Mirror workshop','Lunar shrine','Star engine','Sapphire dome','Light well',"Astronomer's study",'Eye chamber','Stair of eclipses'],
 ['Echo landing','Whispering hall','Bell chamber','Mask vault','Reed door',"Musician's tomb",'Echo crossing','Silent study','Pearl niche','Hushed stair'],
 ['Judgment landing','Hall of witnesses','Heart scales','Jade sanctuary','Veiled doorway','Royal crypt','Serpent passage',"Judge's study",'Crown shrine','Final ascent'],
 ["Gods' threshold",'Hall of five names','Scales of eternity','Feather shrine','Ankh mechanism','Chamber of ages','Solar passage','Divine archive','Heart of the sun','Throne of the gods']
]

def gold_pixels(image, size=(192,64), edge_source=False):
    if edge_source:
        signal = ImageOps.autocontrast(image.convert('L').filter(ImageFilter.GaussianBlur(1.5)))
        signal = signal.filter(ImageFilter.FIND_EDGES)
        signal = ImageOps.autocontrast(signal, cutoff=2)
    else:
        # Isolate ink from near-black background; removes gradients/noise.
        signal = image.convert('RGB').getchannel('R').point(lambda p: max(0,min(255,round((p-25)*255/190))))
    signal = signal.resize(size, Image.Resampling.LANCZOS)
    signal = ImageOps.autocontrast(signal, cutoff=.4)
    result=Image.new('P',size)
    result.putpalette([v for c in PALETTE for v in c]+[0]*(768-12))
    pixels=[]
    for y in range(size[1]):
        for x in range(size[0]):
            value=signal.getpixel((x,y))/255
            # Keep the outer edge dark so the tile blends into the application.
            fade=min(1,x/4,(size[0]-1-x)/4,y/2,(size[1]-1-y)/2)
            value=max(0,value-.035)*1.10*max(0,fade)
            threshold=(BAYER[y%4][x%4]+.5)/16-.5
            pixels.append(max(0,min(3,int(value*3+threshold*.70+.5))))
    result.putdata(pixels)
    return result.resize((size[0]*2,size[1]*2),Image.Resampling.NEAREST)

def validate(directory, manifest):
    expected = {f'room{i}.png' for i in range(1, 61)}
    if len(manifest) != 60 or {row['file'] for row in manifest} != expected:
        raise ValueError("Expected 60 distinct room numbers, 1 through 60")
    if {p.name for p in directory.glob('*.png')} != expected:
        raise ValueError(f"Unexpected or missing images in {directory}")
    seen = set()
    for number, entry in enumerate(manifest, 1):
        level, slot = divmod(number - 1, 10)
        path = directory / f'room{number}.png'
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        if (entry['number'], entry['level'], entry['roomId'], entry['name'], entry['file'], entry['sha256']) != (
                number, level + 1, ROOM_IDS[slot], ROOM_NAMES[level][slot], path.name, digest):
            raise ValueError(f"Room or checksum mismatch at {path}")
        with Image.open(path) as png:
            if png.format != 'PNG' or png.size != (384, 128):
                raise ValueError(f"Unexpected format at {path}")
            png.verify()
        if digest in seen:
            raise ValueError(f"Duplicate room image at {path}")
        seen.add(digest)


def atlases(source):
    paths = [source / f'level{i}-atlas.png' for i in range(1, 7)]
    digests = set()
    for path in paths:
        with Image.open(path) as atlas:
            if atlas.format != 'PNG' or atlas.width < 384 or atlas.height < 320:
                raise ValueError(f"Invalid two-column, five-row atlas at {path}")
            atlas.verify()
        digests.add(hashlib.sha256(path.read_bytes()).digest())
    if len(digests) != 6:
        raise ValueError("Six different atlases are required")
    return paths


def build(paths, out, processed):
    out.mkdir()
    processed.mkdir()
    manifest = []
    for level, path in enumerate(paths, 1):
        with Image.open(path) as original:
            atlas = original.convert('RGB')
        # Generated sheets have uneven gutters. Find the actual empty rows.
        ink=atlas.getchannel('R').point(lambda p: 255 if p>85 else 0)
        counts=[sum(ink.crop((0,y,atlas.width,y+1)).getdata()) for y in range(atlas.height)]
        boundaries=[0]
        for row in range(1,5):
            center=round(row*atlas.height/5)
            candidates=range(center-round(atlas.height*.065),center+round(atlas.height*.065))
            quiet=min(counts[y] for y in candidates)
            gaps=[]; start=None
            for y in candidates:
                if counts[y]<=quiet+255*3:
                    if start is None:start=y
                elif start is not None:
                    gaps.append((start,y));start=None
            if start is not None:gaps.append((start,candidates.stop))
            gap=max(gaps,key=lambda p:p[1]-p[0])
            boundaries.append((gap[0]+gap[1])//2)
        boundaries.append(atlas.height)
        for slot in range(10):
            col,row=slot%2,slot//2
            tile=atlas.crop((round(col*atlas.width/2),boundaries[row],round((col+1)*atlas.width/2),boundaries[row+1]))
            bounds=tile.getchannel('R').point(lambda p:255 if p>85 else 0).getbbox()
            if bounds:tile=tile.crop(bounds)
            tile=ImageOps.pad(tile,(768,256),color=PALETTE[0])
            number=(level-1)*10+slot+1
            target=out/f'room{number}.png'
            gold_pixels(tile).save(target,optimize=True)
            manifest.append(dict(number=number,level=level,roomId=ROOM_IDS[slot],name=ROOM_NAMES[level-1][slot],file=target.name,sha256=hashlib.sha256(target.read_bytes()).hexdigest()))
    validate(out, manifest)
    (out / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
    reference = paths[0].parent.parent / 'giza-plateau-nefertiabet-relief.avif'
    if reference.exists():
        with Image.open(reference) as original:
            gold_pixels(original, size=(256, 256), edge_source=True).save(processed / 'source-relief-gold.png', optimize=True)
    # Contact sheets are review assets, not sent to players.
    for level in range(1,7):
        entries=[r for r in manifest if r['level']==level]
        if not entries:continue
        sheet=Image.new('RGB',(800,800),PALETTE[0]);draw=ImageDraw.Draw(sheet)
        for i,r in enumerate(entries):
            x=12+(i%2)*400;y=8+(i//2)*160
            with Image.open(out / r['file']) as tile:
                sheet.paste(tile.convert('RGB'), (x, y))
            draw.text((x+6,y+132),f"{r['number']:02d}  {r['name']}",fill=PALETTE[3])
        sheet.save(processed / f'level{level}-contact.png')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, help="Folder containing the six levelN-atlas.png sheets")
    parser.add_argument('--stage', type=Path, help="New directory for room-art/ and processed/")
    args = parser.parse_args()
    if args.stage is None:
        manifest = json.loads((REFERENCE / 'manifest.json').read_text(encoding='utf-8'))
        validate(REFERENCE, manifest)
        validate(RUNTIME, manifest)
        print('Verified all 60 reference and Unity room images.')
        if args.source:
            atlases(args.source.resolve(strict=True))
            print('Verified six source atlases.')
        return
    if args.source is None:
        parser.error('--stage requires --source')
    paths = atlases(args.source.resolve(strict=True))
    if args.stage.exists() or args.stage.is_symlink():
        parser.error('Choose a new staging directory')
    stage = args.stage.resolve()
    stage.parent.mkdir(exist_ok=True, parents=True)
    with tempfile.TemporaryDirectory(dir=stage.parent) as temp:
        candidate = Path(temp) / 'candidate'
        candidate.mkdir()
        build(paths, candidate / 'room-art', candidate / 'processed')
        candidate.rename(stage)
    print(f'Verified 60 distinct room illustrations in {stage}')


if __name__ == '__main__':
    main()
