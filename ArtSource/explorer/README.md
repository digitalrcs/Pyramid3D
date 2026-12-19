# Building Oklahoma Smith

The live explorer uses a MakeHuman MPFB 2 rig and motion from the Quaternius Universal Animation Library. The [source credits](../LICENSES-explorer.md) cover both. Unity keeps four levels of detail in `Assets/Resources/Models/anim_explorer.fbx`. The hand poses are applied after animation by [Fingers](../../Assets/Game/Scripts/Fingers.cs), [FirstPersonArms](../../Assets/Game/Scripts/FirstPersonArms.cs) and [ExplorerHands](../../Assets/Game/Scripts/ExplorerHands.cs). Changing finger poses does not require a new FBX. [ExplorerFit](../../Assets/Game/Editor/ExplorerFit.cs) replaces the short satchel strap on import. Its profile fits the shipped jacket and inherits skin weights from the garment. Check the shoulder and bag anchors in all four LODs if you change the rig or garment.

## Prepare the source

1. To make a new preview, install MPFB in Blender using **Edit → Preferences → Get Extensions**. The original previews used Blender 5.2.
2. Install [MakeHuman asset packs](https://static.makehumancommunity.org/assets/assetpacks.html) `makehuman_system_assets`, `system_clothes_materials01`, `system_hair_materials01` and `skins02`. Locate the MPFB data directory containing `eyes/materials/brown_eye.png`.
3. Obtain the Unity FBX from [Quaternius Universal Animation Library Standard](https://quaternius.com/packs/universalanimationlibrary.html).
4. Use an unanimated MPFB preview. The exporter also fits the satchel and strap to older previews missing both parts. It rejects incomplete pairs.

## Export to staging

Run in PowerShell from the Game3D repository root. Each output path must be new and outside the Unity Assets folder. Adapt the three input paths to your local copies.

```powershell
$data = Join-Path $env:APPDATA 'Blender Foundation/Blender/5.2/extensions/.user/user_default/mpfb/data'
$ual = '../CharacterKit/ual/Animation Library[Standard]/Unity/AnimationLibrary_Unity_Standard.fbx'
$preview = '../CharacterKit/previews/shirt.blend'
blender --factory-startup -b $preview --python-exit-code 1 --python ArtSource/explorer/export_explorer.py -- --stage Builds/Explorer --ual $ual --mpfb-data $data
if ($LASTEXITCODE) { throw 'Character export failed' }
Get-Content Builds/Explorer/explorer.json
```

To create the preview first, use a Blender installation with MPFB enabled. Run `blender -b --python-exit-code 1 --python ArtSource/explorer/build_explorer.py -- shirt Builds/Preview` and set `$preview` to `Builds/Preview/shirt.blend`. Alternative looks include `jacket` and `bearded`. The export step itself was tested on Blender 5.3.1. Pass `--save-blend` to keep an intermediate animated scene inside the stage folder.

## Review before import

The exporter checks the source clips against `retarget.CLIPS`, bakes the moves, exports the four skinned meshes and imports the FBX again in a clean Blender scene. Only a completed round trip writes `explorer.json`. It records the input hashes, output hashes, material names, frame counts and triangle counts. The reference shirt preview yielded 24 clips at 30 fps, 11 materials and 201756, 51144, 15250 and 5183 triangles. The import check also verifies the hand and finger weights on the close-up mesh.

Compare each generated material and texture to the current Unity version. A different skin pack or original preview can change the colour even when the rig checks pass. Preview the face, strap, wrist, empty hands, lamp and each prop. Use a disposable Unity project copy for that review.

For an approved model update, copy only the chosen files under `Models` and `Textures/Explorer` to their matching paths under `Assets/Resources`. Retain Unity's existing `.meta` files. Rebuild explorer materials with **Pyramid → Build explorer materials** and run the Input and Coop suites in [the player checks](../../Tools/test-player.ps1). Never copy an older staging directory's C# scripts into the game.
