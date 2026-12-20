"""Build the breakable furnishings, portable treasures and large combat cover.
blender -b --factory-startup --python-exit-code 1 --python ArtSource/build_temple.py -- --out Builds/Temple
Stage the tree outside Assets and copy FBX files to Assets/Resources/Models, keeping their importer metadata.
"""
import argparse
import json
from pathlib import Path
import sys

import bpy
sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0,str(HERE))
import build_models as bm
from temple_mesh import assemble, reset
from temple_statues import bastet
from temple_ruins import drum, ruin, stump
from temple_treasures import coin, hoard, horus
from temple_armour import armour
from temple_solar import sun_disk, barque
from temple_canopic import canopic, canopic_set
from temple_offerings import papyrus, casket, offering

DESIGNS = {
    "decor_bastet": bastet,
    "decor_ruin": ruin,
    "Sanctum/Drum": drum,
    "Sanctum/Stump": stump,
    "golden_idol": horus,
    "decor_treasure": hoard,
    **{f"coin_{i+1}":(lambda index=i:coin(index)) for i in range(5)},
    "magic_armor": armour,
    "decor_boat": barque,
    "Relics/sun_disk": sun_disk,
    "sun_disk": sun_disk,
    "decor_canopic": canopic_set,
    "canopic_jar": canopic,
    "decor_papyrus": papyrus,
    "decor_chest": casket,
    "decor_offering": offering,
}


def emit(name, make, dest):
    reset()
    make()
    path = Path(name)
    obj = assemble(path.name)
    mesh = obj.data
    mesh.calc_loop_triangles()
    tris = len(mesh.loop_triangles)
    mats = [m.name for m in mesh.materials]
    if tris > 48000 or len(mats)>15 or len(set(mats))!=len(mats) or min(obj.dimensions)<.007:
        raise ValueError(f"Check the budget for {name} ({tris}, {mats}, {obj.dimensions})")
    result = dict(triangles=tris, materials=mats, extent=[round(a,4) for a in obj.dimensions],
                  lowest=round(min(v.co.z for v in mesh.vertices),4))
    bm.OUT = str(dest / path.parent)
    bm.export(path.name,[obj])
    print(f"{name} {tris} triangles, {len(mats)} materials, {result['extent']}")
    return result


def main():
    if not bpy.app.background:
        raise RuntimeError("Use a new Blender background process")
    parser = argparse.ArgumentParser()
    parser.add_argument("--out",type=Path,required=True)
    parser.add_argument("only",nargs="*")
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:])
    dest = args.out.resolve()
    if HERE.parent / "Assets" in (dest,*dest.parents):
        raise ValueError("Stage outside Assets")
    dest.mkdir(exist_ok=False,parents=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    result = {key:emit(key,DESIGNS[key],dest) for key in args.only or DESIGNS}
    (dest/"temple.json").write_text(json.dumps(result,indent=2),encoding="utf-8")


if __name__=="__main__":
    main()
