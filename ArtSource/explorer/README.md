# The realistic explorer (version 2.15)

Oklahoma Smith is made in Blender 5.2 with MPFB 2 (MakeHuman for Blender) and its
CC0 asset packs, then animated with the Quaternius Universal Animation Library
(CC0). Licences: ArtSource/LICENSES-explorer.md.

## One-time setup

1. Install the MPFB add-on in Blender 5.2 (Edit > Preferences > Get Extensions, "MPFB").
2. Download these CC0 packs from https://static.makehumancommunity.org/assets/assetpacks.html
   and unzip them into MPFB's user data folder
   (%APPDATA%\Blender Foundation\Blender\5.2\extensions\.user\user_default\mpfb\data):
   makehuman_system_assets, system_clothes_materials01, system_hair_materials01, skins02.
3. Download the Universal Animation Library (Standard) from
   https://quaternius.com/packs/universalanimationlibrary.html and set the UAL path at
   the top of retarget.py.

## Build

    blender -b --python build_explorer.py -- shirt   <folder>    (or jacket, bearded)
    blender -b <folder>/shirt.blend --python export_explorer.py -- <Game3D folder>

build_explorer.py makes the man and his clothes and renders three preview shots.
export_explorer.py retargets the moves (retarget.py), writes the textures to
Assets/Resources/Textures/Explorer and the model to Assets/Resources/Models/anim_explorer.fbx
with four levels of detail. Then, in Unity: Pyramid > Build explorer materials
(or -executeMethod ExplorerMaterials.Build in batch mode).

## Moves

The game plays clips by name (CharacterAnimation.cs). retarget.py's CLIPS table says
which library move becomes which clip and how long it lasts in the game.
