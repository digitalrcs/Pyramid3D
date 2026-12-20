# Inside the temple in 2.17.12

The Windows player renders the close-ups below in an inspection alcove. The models use the same scale, textures and materials you see while playing.

| A guardian, papyrus and a painted chest | The four canopic jars |
| --- | --- |
| ![Seated bronze cat with gold jewellery beside an inlaid chest and a pot of papyrus](../docs/screenshots/temple-guardians.webp) | ![Four pale vessels with human, baboon, jackal and falcon lids](../docs/screenshots/canopic-jars.webp) |
| **The solar barque** | **Magic armour and the golden idol** |
| ![Red sun disk, gilded cobra and sweeping horns above a narrow ceremonial boat](../docs/screenshots/solar-barque.webp) | ![Blue and gold corselet and crowned golden falcon](../docs/screenshots/armour-and-horus.webp) |

## Visual references

- The [British Museum’s Gayer-Anderson cat](https://www.britishmuseum.org/sites/default/files/2019-10/traveltrade_brochure_2019.pdf#page=5) informed the upright pose, dark bronze and gold rings.
- Compare the silhouette of the horns on [The Met’s aegis](https://www.metmuseum.org/art/collection/search/546000), the jackal on [Tetinakht’s jar](https://www.metmuseum.org/art/collection/search/544796) and the proportions of the [Horus falcon](https://www.metmuseum.org/art/collection/search/570708). These are references for original Blender models. The game does not include the museum photographs.
- The arches of the streams and agitation of the water follow the example of [Olav3D’s Blender water simulation](https://www.youtube.com/watch?v=FmJHw1NOT34). The game calculates each jet from its initial velocity, the height of the stone joint and gravity. The shader carries waves down the curved mesh and refracts the scene. A short liquid simulation from Blender shapes the splash and eddies where a jet lands. Splash sounds use two [CC0 field recordings](LICENSES-sounds.md).
- The new winged scarab and pyramid icon, faience pattern and revised Coronation and Procession paintings use OpenAI image generation. Their final textures live in this repository. The Unity relief importer builds the material channels from those textures.

## Rebuilding assets

Run these commands from the Unity project root with Blender 5.3 and PowerShell 7. Use fresh output directories. Review the exported dimensions and material names in `temple.json` before replacing the corresponding FBX files under `Assets/Resources/Models`. Keep each Unity importer’s existing `.meta` file.

```powershell
blender -b --factory-startup --python-exit-code 1 --python ArtSource/build_temple.py -- --out Builds/Temple
blender -b --factory-startup --python-exit-code 1 --python ArtSource/render_satchel.py -- Builds/Satchel
./ArtSource/pack-icon.ps1
```

[build_temple.py](build_temple.py) owns all 20 exports, including both sun disks and the two pieces of large cover. [render_satchel.py](render_satchel.py) reads the models back for the inventory. Copy its atlas and matching index together. The icon script takes the transparent 1024-pixel master and writes the Windows icon, Unity icon and small setup image.

The [Nile eel](../Assets/Game/Scripts/EelForm.cs) uses a continuous skin on 30 joints. The head, jaw and fins follow the course of the animal. The smaller hit areas follow the same skeleton through a turn.

The [Golden Summit](../Assets/Game/Scripts/GoldenSummit.cs) uses the player’s camera. Its [exterior](../Assets/Game/Scripts/SummitView.cs) reuses the opening film’s camp, adds ruins and palms and flies two flocks of ibises above the dunes. The exterior and its daylight turn off on the walk back down.

## The water on the stairs

Bake a small pool in Blender 5.3. The second command uses Python with NumPy and SciPy. Run both from the project root. Only the packed displacement field goes into the Windows game.

```powershell
blender -b -t 7 --factory-startup --python-exit-code 1 --python ArtSource/bake_spring.py -- Builds/Spring 144 96
python ArtSource/pack_spring.py Builds/Spring
```

The first 36 frames let the water settle. The next 108 produce a three-second loop with an 18-frame overlap at the join. The packer keeps the connected free surface and drops detached spray. It encodes a 64 cm patch as 90 frames of 64 × 64 heights, using half a millimetre per step. The 360 KiB volume is shared by all the springs on Level 1.

[StoneSpring.cs](../Assets/Game/Scripts/StoneSpring.cs) builds the curved jets, ballistic droplets, impact grids and wet joints in one mesh. [StoneSpring.shader](../Assets/Resources/Materials/StoneSpring.shader) reads the looping surface at each impact, interpolating in space and time. [Seepage.shader](../Assets/Resources/Materials/Seepage.shader) uses the same moving water normals for refraction and light patterns on the submerged tiles.
