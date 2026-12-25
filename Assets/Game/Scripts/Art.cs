// Art.cs
// Creates every material the game uses. Textures are painted in code
// (sandstone blocks, flagstones, starry ceilings, mummy bandages) so the
// game runs without any downloaded art. The gold relief friezes reuse the
// room illustrations from the original text game.
//
// All materials are copies of Resources/Materials/BaseLit, an HDRP Lit
// material created by the editor setup script with the normal map, mask map
// and emissive map features switched on. Copying a saved material keeps
// those shader versions included in Windows builds.

using System.Collections.Generic;
using UnityEngine;

public static class Art
{
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
    static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
    static readonly Dictionary<Material, Material> heldCache = new Dictionary<Material, Material>();
    static Material baseMaterial;

    // ----- Public material helpers -----

    // Photo-scanned textures (Assets/Resources/Textures, from Poly Haven) are used when present;
    // otherwise the textures painted in code below are used.
    public static Material Sandstone(Vector2 tiling) => Textured("sandstone", SandstoneTexture, tiling, 0.15f, "wall");
    public static Material Floor(Vector2 tiling) => Textured("floor", FloorTexture, tiling, 0.25f, "floor");
    public static Material Sand(Vector2 tiling) => Textured("sand", SandTexture, tiling, 0.05f, "sand");
    public static Material Ceiling(Vector2 tiling) => Textured("ceiling", CeilingTexture, tiling, 0.1f);
    public static Material Bandage() => Textured("bandage", BandageTexture, new Vector2(2, 2), 0.05f, "linen");

    public static Material Gold() => WeaponSurface("architectural gold", "metal", new Color(.96f,.71f,.29f),.67f,.68f);
    public static Material Bronze() => Named("w_bronze");
    public static Material Stone() => WeaponSurface("ashlar", "limestone", new Color(.64f, .59f, .5f), .02f, .32f);
    public static Material DarkStone() => WeaponSurface("darkstone", "rock", new Color(.31f, .31f, .33f), .08f, .41f);
    public static Material DressedBase() =>
        WeaponSurface("foundation", "limestone", new Color(.68f,.62f,.506f), .03f, .39f);
    public static Material Basalt() => WeaponSurface("basalt", "rock", new Color(.17f, .19f, .23f), .06f, .52f);
    public static Material Wood() => WeaponSurface("wood", "oldwood", new Color(.77f, .64f, .51f), .01f, .34f);
    public static Material Rope() => WeaponSurface("rope", "cord", new Color(.92f, .78f, .54f), 0, .27f);
    public static Material Ivory() => Plain("ivory", new Color(0.93f, 0.89f, 0.80f), 0f, 0.5f);
    public static Material White() => Plain("white", new Color(0.92f, 0.92f, 0.90f), 0f, 0.3f);
    public static Material Black() => Plain("black", new Color(0.03f, 0.03f, 0.03f), 0f, 0.4f);
    public static Material Grain() => Plain("grain", new Color(0.72f, 0.60f, 0.33f), 0f, 0.05f);
    public static Material Glass() => Plain("glass", new Color(0.30f, 0.55f, 0.45f), 0f, 0.9f);
    public static Material Water() => Plain("water", new Color(0.05f, 0.18f, 0.22f), 0.2f, 0.95f);
    public static Material Lapis() => WeaponSurface("lapis", "rock", new Color(.115f, .32f, .6f), .14f, .7f);

    public static Material Clay() => Plain("clay", new Color(0.62f, 0.36f, 0.22f), 0f, 0.25f);
    public static Material BandageDark() => Plain("bandage_dark", new Color(0.50f, 0.45f, 0.36f), 0f, 0.05f);

    static Material Chitin(string name, bool claw)
    {
        var shell = CreatureSurface(name, "chitin", claw ? new Color(.86f,.91f,1f) : Color.white, .92f);
        shell.SetFloat("_NormalScale", claw ? 1.56f : .52f);
        shell.SetFloat("_SmoothnessRemapMin", claw ? .23f : .41f);
        shell.SetFloat("_SmoothnessRemapMax", claw ? .82f : .91f);
        return shell;
    }

    // UVs span both wing covers. Bend the colour bands around the pronotum
    // and let the fluting in the model break up the reflected highlights.
    static Material JewelCarapace()
    {
        const string key = "scarab_jewel";
        if (cache.TryGetValue(key, out var shell)) return shell;
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "Jewel beetle shell", wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = (y + .5f) / size;
            float hood = 1f - Mathf.SmoothStep(0f, 1f, (v - .31f) * 6f);
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size - .5f;
                float band = u * (.98f + .24f * Mathf.Sin(13f * v) * hood);
                float hue = .408f + band + .046f * Mathf.Sin(39f * u + 1.4f * v)
                          + hood * (.083f * Mathf.Sin(18f * v + 6f * u) - .06f);
                float value = .53f + .095f * Mathf.Cos(88f * u + 3f * v) - .4f * u * u;
                pixels[y * size + x] = Color.HSVToRGB(Mathf.Repeat(hue, 1f), .81f, value);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        shell = Plain(key, Color.white, .51f, .71f);
        shell.SetTexture("_BaseColorMap", texture);
        return shell;
    }

    // The game material for a Blender material name (see ArtSource/build_models.py).
    public static Material Named(string name)
    {
        int dot = name.IndexOf('.');
        if (dot > 0) name = name.Substring(0, dot);   // "gold.001" becomes "gold".
        if (name.StartsWith("explorer_")) return Explorer(name);   // Version 2.15: the realistic Oklahoma Smith.
        switch (name)
        {
            case "sandstone": return Sandstone(new Vector2(2, 2));
            case "stone": return Stone();
            case "basalt": return Basalt();
            case "gold": return Gold();
            case "bronze": return Bronze();
            case "wood": return Wood();
            case "rope": return Rope();
            case "ivory": return Ivory();
            case "white": return White();
            case "black": return Black();
            case "grain": return Grain();
            case "clay": return Clay();
            case "lapis": return Lapis();
            // Version 2.17: inlay stones and alabaster for the royal burial goods (ArtSource/build_relics.py).
            case "carnelian": return WeaponSurface(name, "rock", new Color(.8f, .26f, .11f), .08f, .79f);
            case "tusk": return WeaponSurface(name, "rock", new Color(.79f,.61f,.34f),.08f,.53f);
            case "riverstone": return WeaponSurface(name, "rock", new Color(.25f,.39f,.304f),.11f,.54f);
            case "royal_basalt": return WeaponSurface(name, "rock", new Color(.2f, .22f, .25f), .13f, .62f);
            case "porphyry": return WeaponSurface(name, "rock", new Color(.51f, .28f, .20f), .04f, .47f);
            case "fedora_felt": return WeaponSurface(name, "linen", new Color(.52f, .322f, .176f), 0, .18f);
            case "boot": return WeaponSurface(name, "leather", new Color(.40f, .29f, .21f), .01f, .36f);
            case "hide": return WeaponSurface(name, "leather", new Color(.28f, .166f, .105f), 0, .31f);
            case "gilt": return WeaponSurface(name, "metal", new Color(.97f, .67f, .24f), .64f, .66f);
            case "electrum": return WeaponSurface(name, "metal", new Color(.98f, .83f, .51f), .58f, .73f);
            case "faience": return WeaponSurface(name, "rock", new Color(.055f, .51f, .53f), .16f, .58f);
            case "garnet": return WeaponSurface(name, "rock", new Color(.77f, .155f, .065f), .16f, .75f);
            case "turquoise": return WeaponSurface(name, "rock", new Color(.24f, .73f, .67f), .08f, .67f);
            case "alabaster": return Plain("alabaster", new Color(0.9f, 0.86f, 0.74f), 0f, 0.6f);
            case "bandage": return Bandage();
            case "bandage_dark": return CreatureSurface(name, "linen_dark", new Color(0.66f, 0.6f, 0.48f), 0.2f);   // Version 2.8: woven and resin-stained.
            case "eye_glow": return Glow(new Color(0.4f, 1f, 0.5f), 6f);
            case "flame_glow": return Glow(new Color(1f, 0.6f, 0.2f), 3f);
            case "ember_glow": return Glow(new Color(1f, 0.4f, 0.1f), 4f);
            case "sun_glow": return Glow(new Color(1f, 0.75f, 0.3f), 1.5f);
            case "iron": return Plain("iron", new Color(0.18f, 0.17f, 0.16f), 0.8f, 0.35f);
            case "silver": return WeaponSurface(name, "metal", new Color(.88f, .9f, .98f), .68f, .71f);
            case "sapphire": return Plain("sapphire", new Color(0.08f, 0.2f, 0.85f), 0.2f, 0.95f);
            // Furnishings and portable antiquities (ArtSource/build_temple.py).
            case "patinated_bronze": return WeaponSurface(name,"metal",new Color(.27f,.435f,.362f),.51f,.53f);
            case "ebony": return WeaponSurface(name,"walnut",new Color(.21f,.115f,.099f),.07f,.51f);
            case "kohl": return WeaponSurface(name,"rock",new Color(.061f,.09f,.12f),.09f,.31f);
            case "honey_calcite": return WeaponSurface(name,"limestone",new Color(1.29f,1.14f,.875f),.015f,.54f);
            case "glaze_blue": return WeaponSurface(name,"rock",new Color(.082f,.289f,.666f),.16f,.75f);
            case "jasper_red": return WeaponSurface(name,"rock",new Color(.79f,.227f,.102f),.08f,.68f);
            case "papyrus_green": return WeaponSurface(name,"linen",new Color(.29f,.66f,.234f),0f,.38f);
            case "leaf_light": return WeaponSurface(name,"linen",new Color(.538f,.752f,.293f),0f,.32f);
            case "fresh_reed": return WeaponSurface(name,"linen",new Color(.671f,.838f,.334f),0f,.31f);
            case "leaf_dark": return WeaponSurface(name,"linen",new Color(.22f,.477f,.205f),0f,.27f);
            case "bread": return WeaponSurface(name,"limestone",new Color(1.07f,.614f,.33f),0f,.26f);
            case "bread_cut": return WeaponSurface(name,"limestone",new Color(1.4f,1.04f,.71f),0f,.31f);
            case "grape": return WeaponSurface(name,"rock",new Color(.37f,.16f,.378f),.01f,.65f);
            case "pomegranate": return WeaponSurface(name,"rock",new Color(.986f,.198f,.13f),.01f,.57f);
            case "clay_ochre": return WeaponSurface(name,"limestone",new Color(.946f,.484f,.249f),.03f,.39f);
            case "worn_lime": return WeaponSurface(name,"limestone",new Color(.914f,.881f,.756f),.015f,.26f);
            case "fresh_lime": return WeaponSurface(name,"rock",new Color(1.13f,.957f,.747f),.01f,.2f);
            case "flax": return WeaponSurface(name,"cord",new Color(1.14f,.95f,.823f),0f,.23f);
            case "sunstone": return WeaponSurface(name,"rock",new Color(1.27f,.33f,.076f),.127f,.81f);
            case "old_gilt": return WeaponSurface(name,"metal",new Color(.896f,.575f,.18f),.68f,.51f);
            case "eel_mottle": return CreatureSurface(name, "leather", new Color(.41f,.52f,.51f), .88f);
            case "eel_olive": return CreatureSurface(name, "leather", new Color(.75f,.79f,.54f), .82f);
            case "eel_belly": return CreatureSurface(name, "linen", new Color(.89f,.84f,.64f), .74f);
            case "eel_fin_olive": return Plain(name, new Color(.52f,.46f,.23f),0,.71f);
            case "eel_fin": return Plain(name, new Color(.23f,.35f,.33f),0,.72f);
            case "eel_gums": return Plain(name, new Color(.55f,.18f,.165f),0,.76f);
            case "chitin": return Chitin(name, false);
            case "chitin_grain": return Chitin(name, true);
            case "chitin_hinge": return Plain(name, new Color(.215f,.138f,.093f), 0f,.45f);
            case "chitin_glass": return Plain(name, new Color(.091f,.072f,.06f), 0f,.81f);
            case "cobra_sand": return Plain(name, new Color(.61f,.45f,.33f), 0f,.39f);
            case "cobra_russet": return Plain(name, new Color(.43f,.255f,.15f), 0f,.46f);
            case "cobra_cream": return Plain(name, new Color(.88f,.76f,.57f), 0f,.38f);
            case "cobra_band": return Plain(name, new Color(.44f,.36f,.32f), 0f,.40f);
            case "cobra_umber": return Plain(name, new Color(.185f,.102f,.073f), 0f,.44f);
            case "cobra_eye": return Plain(name, new Color(.035f,.023f,.015f), 0f,.84f);
            case "scarab_green": return Plain(name, new Color(.11f,.52f,.12f), .49f,.64f);
            case "scarab_jet": return Plain(name, new Color(.064f,.06f,.073f), .15f,.56f);
            case "scarab_azure": return Plain(name, new Color(.13f,.20f,.36f), .38f,.68f);
            case "scarab_copper": return Plain(name, new Color(.47f,.20f,.115f), .33f,.60f);
            case "scarab_jewel": return JewelCarapace();
            case "obsidian": return Plain("obsidian", new Color(0.04f, 0.03f, 0.05f), 0.1f, 0.95f);
            case "jade": return Plain("jade", new Color(0.15f, 0.55f, 0.32f), 0f, 0.85f);
            case "amber": return Plain("amber", new Color(0.9f, 0.5f, 0.1f), 0f, 0.9f);
            case "pearl": return Plain("pearl", new Color(0.95f, 0.93f, 0.9f), 0.3f, 0.9f);
            case "crystal": return Glow(new Color(0.7f, 0.9f, 1f), 0.4f);
            case "papyrus": return Plain("papyrus", new Color(0.86f, 0.76f, 0.52f), 0f, 0.1f);
            case "copper": return Plain("copper", new Color(0.8f, 0.42f, 0.25f), 1f, 0.6f);
            case "brass": return Plain("brass", new Color(0.82f, 0.65f, 0.3f), 1f, 0.6f);
            case "bronze_bright": return Plain("bronze_bright", new Color(0.9f, 0.7f, 0.4f), 1f, 0.85f);
            case "velvet": return Plain("velvet", new Color(0.35f, 0.05f, 0.08f), 0f, 0.1f);
            case "reed": return Plain("reed", new Color(0.55f, 0.6f, 0.3f), 0f, 0.3f);
            case "linen_cloth": return Plain("linen_cloth", new Color(0.85f, 0.8f, 0.68f), 0f, 0.05f);
            case "water": return Water();
            case "mirror": return Plain("mirror", new Color(0.92f, 0.94f, 0.97f), 1f, 0.98f);
            case "teal_glow": return Glow(new Color(0.3f, 0.9f, 1f), 4f);
            case "bone": return CreatureSurface(name, "bone", new Color(0.8f, 0.74f, 0.64f), 0.45f);                 // Version 2.8: pores and hairline cracks.
            case "skin": return Plain("skin", new Color(0.72f, 0.52f, 0.38f), 0f, 0.35f);
            case "mummy_skin": return CreatureSurface(name, "mummy_skin", new Color(0.3f, 0.21f, 0.14f), 0.4f);     // Version 2.8: wrinkled, split, dried.
            // Individual strands break the silhouette. The tiled normal supplies
            // the finer coat and short velvet hair inside the ears.
            case "jackal": return CreatureSurface(name, "jackal", new Color(.37f,.39f,.43f), .54f);
            case "jackal_guard": return CreatureSurface(name, "jackal", new Color(.42f,.405f,.37f), .38f);
            case "jackal_inner": return CreatureSurface(name, "jackal", new Color(.54f,.3f,.25f), .28f);
            case "jackal_nose":
                // The close lantern catches even shallow pores on the muzzle.
                var nose = CreatureSurface(name, "leather", new Color(.071f,.069f,.08f), .64f);
                nose.SetFloat("_NormalScale", .21f);
                nose.SetTextureScale("_BaseColorMap", new Vector2(2.2f,2.2f));
                return nose;
            case "jackal_lip": return CreatureSurface(name, "leather", new Color(.088f,.067f,.069f), .46f);
            case "jackal_dark": return Plain(name, new Color(.006f,.004f,.005f), .48f, .2f);
            case "jackal_amber": return Glow(new Color(1,.24f,.015f), .66f);
            case "jackal_sun": return Glow(new Color(1,.6f,.082f), 1.14f);
            case "jackal_gold": return WeaponSurface(name, "metal", new Color(.93f,.628f,.255f), .73f,.75f);
            case "jackal_inlay": return WeaponSurface(name, "rock", new Color(.085f,.48f,.56f), .11f,.84f);
            case "jackal_garnet": return WeaponSurface(name, "rock", new Color(.72f,.073f,.024f), .07f,.87f);
            case "hair": return Plain("hair", new Color(0.09f, 0.06f, 0.04f), 0f, 0.3f);
            case "khaki": return Plain("khaki", new Color(0.71f, 0.64f, 0.47f), 0f, 0.1f);
            case "olive": return Plain("olive", new Color(0.33f, 0.36f, 0.20f), 0f, 0.1f);
            case "tan_cloth": return Plain("tan_cloth", new Color(0.66f, 0.53f, 0.36f), 0f, 0.1f);
            case "leather": return Plain("leather", new Color(0.40f, 0.24f, 0.13f), 0f, 0.4f);
            case "red_cloth": return Plain("red_cloth", new Color(0.62f, 0.10f, 0.08f), 0f, 0.1f);
            case "canvas": return Plain("canvas", new Color(0.56f, 0.50f, 0.36f), 0f, 0.05f);
            case "felt": return Plain("felt", new Color(0.78f, 0.68f, 0.50f), 0f, 0.05f);
            case "dune_sand":
                // Wind ripples carry the grazing light. Reserve the trampled
                // sand material for the spaces the expedition has disturbed.
                var sand = Textured("desert", SandTexture, Vector2.one, .08f, "drift");
                sand.SetFloat("_NormalScale", .40f);
                sand.SetColor("_BaseColor", new Color(1.40f,1.165f,.90f));
                return sand;
            case "casing_limestone": return Textured("casing", SandstoneTexture, new Vector2(1, 1), 0.2f, "limestone");
            case "quarry": return WeaponSurface(name,"limestone",new Color(.69f,.61f,.52f),0,.19f);
            case "worn": return WeaponSurface(name,"rock",new Color(.82f,.72f,.61f),.01f,.21f);
            case "serpentine": return WeaponSurface(name,"rock",new Color(.24f,.29f,.3f),.12f,.46f);
            case "marl": return WeaponSurface(name,"limestone",new Color(.93f,.89f,.82f),.015f,.24f);
            case "pale": return WeaponSurface(name,"limestone",new Color(.97f,.94f,.89f),.015f,.255f);
            case "tura": return WeaponSurface(name,"limestone",new Color(1f,.975f,.88f),.02f,.47f);
            case "honey": return WeaponSurface(name,"limestone",new Color(.88f,.82f,.72f),.01f,.24f);
            case "pyramidion":
                var crown = WeaponSurface(name,"metal",new Color(.99f,.74f,.33f),.64f,.72f);
                SetEmission(crown,new Color(1f,.62f,.17f)*2550);
                return crown;
            // Version 2.11: the camp in the opening film (ArtSource/make_camp_textures.py).
            case "palm_leaf": return Textured("palmleaf", SandstoneTexture, new Vector2(1, 1), 0.35f, "palm_leaf");
            case "palm_dry": return Textured("palmdry", SandstoneTexture, new Vector2(1, 1), 0.1f, "palm_dry");
            case "palm_trunk":
                var bark = Textured("date palm", SandstoneTexture, Vector2.one, .16f, "datebark");
                bark.SetTextureScale("_BaseColorMap", new Vector2(2, .46f));
                bark.SetColor("_BaseColor", new Color(.86f,.77f,.65f));
                return bark;
            case "tent_canvas": return Textured("tent", SandstoneTexture, new Vector2(1, 1), 0.08f, "canvas");
            case "camp_wood": return Textured("campwood", SandstoneTexture, new Vector2(1, 1), 0.2f, "oldwood");
            case "camp_rock": return Textured("camprock", SandstoneTexture, new Vector2(1, 1), 0.18f, "rock");
            case "dates": return Plain("dates", new Color(0.48f, 0.2f, 0.06f), 0f, 0.6f);
            case "flame_core": return Glow(new Color(1f, 0.5f, 0.16f), 9f);     // Bright enough to bloom softly.
            case "fire_glow": return Glow(new Color(1f, 0.45f, 0.12f), 6f);
            // Version 2.7: the weapons' textured surfaces (ArtSource/build_weapons.py).
            case "w_steel": return WeaponSurface(name, "metal", new Color(0.62f, 0.63f, 0.66f), 0.85f, 0.72f);
            case "w_blued": return WeaponSurface(name, "metal", new Color(0.24f, 0.26f, 0.3f), 0.8f, 0.7f);
            case "w_iron": return WeaponSurface(name, "metal", new Color(0.3f, 0.29f, 0.28f), 0.8f, 0.5f);
            case "w_bronze": return WeaponSurface(name, "metal", new Color(0.72f, 0.52f, 0.3f), 0.85f, 0.66f);
            case "w_brass": return WeaponSurface(name, "metal", new Color(0.86f, 0.7f, 0.38f), 0.9f, 0.7f);
            case "w_gold": return WeaponSurface(name, "metal", new Color(1f, 0.78f, 0.36f), 0.9f, 0.78f);
            case "w_walnut": return WeaponSurface(name, "walnut", new Color(0.78f, 0.64f, 0.56f), 0f, 0.6f);
            case "w_oldwood": return WeaponSurface(name, "oldwood", new Color(0.95f, 0.9f, 0.85f), 0f, 0.4f);
            case "patrol_strap": return WeaponSurface(name, "linen", new Color(.12f,.49f,.36f), 0f, .34f);
            case "w_leather": return WeaponSurface(name, "leather", new Color(0.62f, 0.45f, 0.32f), 0f, 0.45f);
            case "w_cord": return WeaponSurface(name, "cord", new Color(0.68f, 0.56f, 0.4f), 0f, 0.15f);
            case "canopy": return WeaponSurface(name, "linen", new Color(.15f, .34f, .43f), 0f, .3f);
            case "hem": return WeaponSurface(name, "linen", new Color(.88f, .56f, .18f), .18f, .38f);
            case "w_linen": return WeaponSurface(name, "linen", new Color(0.95f, 0.92f, 0.85f), 0f, 0.1f);
            // Version 2.8: the trader's stall awning and the dynamite's waxed paper.
            case "w_redlinen": return WeaponSurface(name, "linen", new Color(0.72f, 0.14f, 0.1f), 0f, 0.1f);
            case "dyn_paper": return WeaponSurface(name, "linen", new Color(0.6f, 0.13f, 0.08f), 0f, 0.45f);
            default: return Stone();
        }
    }

    // HDRP measures light physically, so self-lit (emissive) colours need large
    // values. One factor converts the game's simple "strength" numbers.
    public const float EmissionScale = 4f;

    public static Material Glow(Color color, float strength)
    {
        string key = "glow" + color + strength;
        if (cache.TryGetValue(key, out Material found)) return found;
        Material material = NewMaterial();
        material.SetColor("_BaseColor", color);
        SetEmission(material, color * strength);
        cache[key] = material;
        return material;
    }

    // A carved hieroglyph surface (textures from ArtSource/make_glyphs.py). Falls back to plain sandstone.
    public static Material Carving(string scan, Vector2 tiling)
    {
        if (scan == "Ashlar") return Textured("cut limestone",SandstoneTexture,tiling,.19f,"wall");
        if (scan == "RoughBlocks") return Textured("quarried stone",SandstoneTexture,tiling,.27f,"wall2");
        return CarvedStone.Upright(Engraving(scan,tiling));
    }

    static Material Engraving(string scan, Vector2 tiling)
    {
        if (scan == "Registry" || scan == "Nut" || scan == "BlueFaience" || scan == "Aswan") return PaintedStone(scan, tiling);
        if (Resources.Load<Texture2D>("Textures/" + scan + "_diff") == null) return Sandstone(tiling);
        return Textured(scan, SandstoneTexture, tiling, 0.2f, scan);
    }

    static readonly Dictionary<string, Texture2D[]> relief = new Dictionary<string, Texture2D[]>();

    // Material channels baked by ReliefImporter. On mobile or an incomplete
    // editor checkout the base colour and limestone finish still work.
    static void Relief(Material mat, string name, float normalStrength)
    {
        if (!relief.TryGetValue(name, out var channels))
        {
            channels = Resources.LoadAll<Texture2D>("Materials/" + name);
            relief.Add(name, channels);
            if (channels.Length != 2)
            {
                Debug.LogWarning("[Art] Missing relief channels for " + name);
                return;
            }
        }
        foreach (var channel in channels)
        {
            if (channel.format == TextureFormat.BC5 || channel.name.EndsWith("-normal", System.StringComparison.Ordinal))
            {
                mat.SetTexture("_NormalMap", channel);
                mat.SetFloat("_NormalScale", normalStrength);
            }
            else
            {
                mat.SetTexture("_MaskMap", channel);
                mat.SetFloat("_AORemapMin", .1f);
                mat.SetFloat("_MetallicRemapMin", .01f);
                mat.SetFloat("_MetallicRemapMax", .77f);
                mat.SetFloat("_SmoothnessRemapMin", .06f);
                mat.SetFloat("_SmoothnessRemapMax", .84f);
            }
        }
    }

    public static Material Inlay(string name)
    {
        if (cache.TryGetValue(name, out var current)) return current;
        var image = Resources.Load<Texture2D>("Textures/" + name);
        if (!image) return Lapis();
        var mat = NewMaterial();
        mat.name = name;
        mat.SetTexture("_BaseColorMap", image);
        mat.SetTexture("_EmissiveColorMap", image);
        mat.SetColor("_BaseColor", Color.white);
        Relief(mat, name, .87f);
        SetEmission(mat, new Color(.14f, .122f, .096f));
        return cache[name] = CarvedStone.Upright(mat);
    }

    // A chased gold sheet keeps the relief normals and occlusion of the
    // original carving. The colours come from metal and incident light.
    internal static Material GoldRelief(string scene,int across=1)
    {
        string key = "Gold relief " + scene + " " + across;
        if (cache.TryGetValue(key, out var found)) return found;
        var sheet = new Material(Named("gilt")) { name = key };
        sheet.SetTexture("_BaseColorMap",Resources.Load<Texture2D>("Textures/metal_diff"));
        sheet.SetTextureScale("_BaseColorMap",new Vector2(across,1));
        Relief(sheet,scene,2.13f);
        SetSurface(sheet,.56f,.48f);
        sheet.SetFloat("_AORemapMin",.04f);
        sheet.SetFloat("_SmoothnessRemapMin",.27f);
        sheet.SetFloat("_SmoothnessRemapMax",.68f);
        sheet.SetColor("_BaseColor",new Color(1f,.744f,.32f));
        return cache[key] = CarvedStone.Upright(sheet);
    }

    internal static Material FiredClay(int form)
    {
        string key = "Throwing slip " + form;
        if (cache.TryGetValue(key, out var found)) return found;
        var mat = NewMaterial();
        Color clay = form switch {
            1 => new Color(.81f,.53f,.37f), 2 => new Color(.96f,.80f,.65f),
            3 => new Color(.67f,.32f,.208f), 4 => new Color(.88f,.68f,.51f),
            _ => new Color(.765f,.469f,.285f)
        };
        mat.SetTexture("_BaseColorMap", Resources.Load<Texture2D>("Textures/limestone_diff"));
        mat.SetTexture("_NormalMap", Resources.Load<Texture2D>("Textures/limestone_nor"));
        mat.SetColor("_BaseColor", clay);
        mat.SetFloat("_NormalScale",.52f);
        SetSurface(mat, 0, .25f);
        return cache[key] = mat;
    }

    internal static Material Earthenware(int id)
    {
        string key = "Pottery/" + id;
        if (cache.TryGetValue(key, out var found)) return found;
        var mat = NewMaterial();
        mat.name = "Painted clay " + id;
        mat.SetTexture("_BaseColorMap", Resources.Load<Texture2D>("Textures/" + key));
        mat.SetColor("_BaseColor", new Color(.94f,.89f,.82f));
        mat.SetTexture("_NormalMap", Resources.Load<Texture2D>("Textures/limestone_nor"));
        mat.SetFloat("_NormalScale", .235f);
        SetSurface(mat, .025f, .28f);
        return cache[key] = mat;
    }

    // Keep the inscription registers at a consistent scale across sections.
    static Material PaintedStone(string scan, Vector2 tiles)
    {
        bool sky = scan == "Nut";
        var repeats = new Vector2(Mathf.Max(.0625f, Mathf.Round(tiles.x * 16) / 16),
                                  Mathf.Max(.0625f, Mathf.Round(tiles.y * 16) / 16));
        string key = scan + repeats;
        if (cache.TryGetValue(key, out var cached)) return cached;
        Texture2D paint = Resources.Load<Texture2D>("Textures/" + scan);
        if (!paint) return Sandstone(tiles);
        Material mat = NewMaterial();
        mat.SetTexture("_BaseColorMap", paint);
        mat.SetTextureScale("_BaseColorMap", repeats);
        mat.SetColor("_BaseColor", sky ? new Color(.82f, .86f, .9f) : Color.white);
        mat.SetTexture("_NormalMap", Resources.Load<Texture2D>("Textures/limestone_nor"));
        mat.SetFloat("_NormalScale", .39f);
        SetSurface(mat, sky ? .21f : .09f, sky ? .45f : .31f);
        Relief(mat, scan, sky ? .63f : scan == "Aswan" ? .72f : .91f);
        if (sky)
        {
            mat.SetTexture("_EmissiveColorMap", paint);
            mat.SetTextureScale("_EmissiveColorMap", repeats);
            SetEmission(mat, new Color(.45f, .42f, .46f));
        }
        return cache[key] = mat;
    }

    // A single carved panel. Preserve the image aspect and use it as a source of
    // reflected colour in unlit spaces. No extra lights or shadow maps.
    public static Material SunLintel()
    {
        const string key = "SunLintel";
        if (cache.TryGetValue(key, out var found)) return found;
        var paint = Resources.Load<Texture2D>("Textures/" + key);
        if (paint == null) return Carving("glyphs_frieze", Vector2.one);
        Material panel = NewMaterial();
        panel.SetTexture("_BaseColorMap", paint);
        panel.SetTexture("_EmissiveColorMap", paint);
        panel.SetColor("_BaseColor", Color.white);
        SetSurface(panel, 0.16f, 0.38f);
        Relief(panel, key, .73f);
        SetEmission(panel, new Color(.57f, .54f, .51f));
        return cache[key] = CarvedStone.Upright(panel);
    }

    // Keep a whole number of complete, upright repeats on each stretch of wall.
    public static Material TempleBand(bool marsh, float length, float height)
    {
        string motif = marsh ? "Marsh" : "Uraei";
        int repeats = Mathf.Max(1, Mathf.RoundToInt(length / (3.17f * height)));
        string key = motif + "-" + repeats;
        if (cache.TryGetValue(key, out var mat)) return mat;
        mat = new Material(Inlay(motif)) { name = key };
        var scale = new Vector2(repeats, 1);
        mat.SetTextureScale("_BaseColorMap", scale);
        mat.SetTextureScale("_EmissiveColorMap", scale);
        mat.SetColor("_BaseColor", new Color(.87f, .85f, .83f));
        SetEmission(mat, new Color(.265f, .24f, .2f));
        return cache[key] = CarvedStone.Upright(mat);
    }

    // Small panels retain the original room emblems from the illustrated adventure.
    // "tiles" is how many copies of the image repeat along the band.
    public static Material Frieze(string artName, float tiles = 1f)
    {
        float rounded = Mathf.Max(1, Mathf.Round(tiles));
        string key = "frieze" + artName + rounded;
        if (cache.TryGetValue(key, out Material found)) return found;
        Texture2D image = Resources.Load<Texture2D>("RoomArt/" + artName);
        Material material = NewMaterial();
        if (image != null)
        {
            image.filterMode = FilterMode.Trilinear;
            image.anisoLevel = 4;
            image.wrapMode = TextureWrapMode.Repeat;
            material.SetTexture("_BaseColorMap", image);
            material.SetTexture("_EmissiveColorMap", image);
            material.SetTextureScale("_BaseColorMap", new Vector2(rounded, 1));
            material.SetTextureScale("_EmissiveColorMap", new Vector2(rounded, 1));
        }
        material.SetColor("_BaseColor", Color.white);
        SetSurface(material, 0f, 0.45f);
        SetEmission(material, new Color(.34f, .28f, .16f));
        cache[key] = CarvedStone.Upright(material);
        return material;
    }

    // An unlit copy of a material for objects held right in front of the camera,
    // so the lamp (only a hand's width away) cannot glare off them.
    public static Material Held(Material source)
    {
        if (source == null) return null;
        if (heldCache.TryGetValue(source, out Material found)) return found;
        Material unlit = Resources.Load<Material>("Materials/BaseUnlit");
        Material material = unlit != null ? new Material(unlit) : new Material(source);
        Color colour = source.GetColor("_BaseColor") * 0.9f;
        if (source.HasProperty("_EmissiveColor")) colour += source.GetColor("_EmissiveColor") * 0.5f;
        colour.a = 1f;
        material.SetColor("_UnlitColor", colour);
        heldCache[source] = material;
        return material;
    }

    // ----- Internal helpers (HDRP Lit material properties) -----

    static Texture2D whiteMask;

    static Material NewMaterial()
    {
        if (baseMaterial == null)
        {
            baseMaterial = Resources.Load<Material>("Materials/BaseLit");
            if (baseMaterial == null) baseMaterial = new Material(Shader.Find("HDRP/Lit"));
        }
        if (whiteMask == null) whiteMask = Texture2D.whiteTexture;
        Material material = new Material(baseMaterial);
        material.SetTexture("_MaskMap", whiteMask);
        SetSurface(material, 0f, 0.2f);
        SetEmission(material, Color.black);
        return material;
    }

    // Metal and smoothness are fixed through the mask map's remapping ranges.
    static void SetSurface(Material material, float metallic, float smoothness)
    {
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_MetallicRemapMin", metallic);
        material.SetFloat("_MetallicRemapMax", metallic);
        material.SetFloat("_SmoothnessRemapMin", smoothness);
        material.SetFloat("_SmoothnessRemapMax", smoothness);
        material.SetFloat("_AORemapMin", 1f);
        material.SetFloat("_AORemapMax", 1f);
    }

    // Version 2.7: a weapon surface from a texture set in Resources/Textures (colour,
    // normal and mask maps from ArtSource/make_weapon_textures.py). The tint colours
    // the pale metal texture as steel, bronze, brass or gold; the mask's smoothness is
    // spread between 40% and 100% of the given value, so scratches catch the light.
    // Version 2.8: a copy of a material with its colour multiplied by a tint, keeping its
    // texture maps and glow (used for the sand wraith and the fire priest).
    public static Material Tinted(Material source, Color tint, string tag)
    {
        if (source == null) return null;
        string key = "tinted " + tag + " " + source.name;
        if (cache.TryGetValue(key, out Material found)) return found;
        Material material = new Material(source) { name = source.name + " (" + tag + ")" };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", source.GetColor("_BaseColor") * tint);
        cache[key] = material;
        return material;
    }

    // Version 2.8: the enemies' skin, bone, fur and dark wrappings use the same kind of
    // material as the weapons: colour, normal and mask maps drawn by make_creature_textures.py.
    static Material CreatureSurface(string name, string scan, Color tint, float smoothness) => WeaponSurface(name, scan, tint, 0f, smoothness);

    // Runtime HDRP materials are cloned from the same template. Preserve
    // the source instead of inferring the impact sound from the clone name.
    static readonly Dictionary<Material,Stuff> impactSurfaces = new();
    internal static bool SurfaceOf(Material material,out Stuff surface) =>
        impactSurfaces.TryGetValue(material,out surface);

    internal static Material PharaohSurface(MikhailModel.Surface finish, Texture2D complexion)
    {
        string key = "Festival " + finish.name;
        Color color = finish.dye;
        if (finish.family == 14)
        {
            var face = WeaponSurface(key, "mummy_skin", Color.white, .01f, .3f);
            if (complexion) face.SetTexture("_BaseColorMap", complexion);
            face.SetFloat("_NormalScale", .46f);
            return face;
        }
        if (finish.name == "Clouded jade") return Glow(color, .18f);
        if (finish.name == "Milky lens") return Glow(color, .15f);
        if (finish.name.EndsWith("glass") || finish.name == "Bottle glint")
            return Plain(key, color, .21f, finish.gloss);
        string scan = finish.family switch
        {
            1 => "metal", 2 => "wood", 4 => "leather", 6 => "linen", 7 or 13 => "linen_dark",
            11 => "mummy_skin", 12 => "bone", _ => null
        };
        if (scan == null) return Plain(key, color, finish.metal, finish.gloss);
        // The exposed skin scan already contains resin and ochre pigmentation.
        if (finish.family == 11)
        {
            color *= .92f;
            color.a = 1;
        }
        return WeaponSurface(key, scan, color, finish.metal, finish.gloss);
    }

    static Material WeaponSurface(string name, string scan, Color tint, float metallic, float smoothness)
    {
        string key = "weapon " + name;
        if (cache.TryGetValue(key, out Material found)) return found;
        Material material = NewMaterial();
        if (scan=="metal") impactSurfaces[material] = Stuff.Metal;
        if (scan is "wood" or "oldwood" or "walnut") impactSurfaces[material] = Stuff.Wood;
        SetSurface(material, metallic, smoothness);
        material.SetColor("_BaseColor", tint);
        Texture2D colour = Resources.Load<Texture2D>("Textures/" + scan + "_diff");
        if (colour != null) material.SetTexture("_BaseColorMap", colour);
        Texture2D normal = Resources.Load<Texture2D>("Textures/" + scan + "_nor");
        if (normal != null)
        {
            material.SetTexture("_NormalMap", normal);
            // Raised scratches on blued steel otherwise catch the hand
            // light like deep grooves, especially at the rear sight.
            material.SetFloat("_NormalScale", scan == "rock" ? .32f : scan == "metal" ? .29f : 1f);
        }
        Texture2D mask = Resources.Load<Texture2D>("Textures/" + scan + "_mask");
        if (mask != null)
        {
            material.SetTexture("_MaskMap", mask);
            material.SetFloat("_AORemapMin", 0.2f);
            material.SetFloat("_MetallicRemapMin", 0f);
            material.SetFloat("_MetallicRemapMax", metallic);
            material.SetFloat("_SmoothnessRemapMin", smoothness * 0.4f);
            material.SetFloat("_SmoothnessRemapMax", smoothness);
        }
        cache[key] = material;
        return material;
    }

    static void SetEmission(Material material, Color colour)
    {
        material.SetColor("_EmissiveColor", colour * EmissionScale);
        material.SetColor("_EmissiveColorLDR", colour);
    }

    // Version 2.15: the realistic explorer's skin, clothes and hair are saved material assets
    // (made by the editor script ExplorerMaterials.cs), so their shader variants are built.
    static Material Explorer(string name)
    {
        Material material = Resources.Load<Material>("Materials/Explorer/" + name);
        return material != null ? material : Plain(name, new Color(0.6f, 0.5f, 0.38f), 0f, 0.3f);
    }

    public static Material Plain(string key, Color color, float metallic, float smoothness)
    {
        if (cache.TryGetValue(key, out Material found)) return found;
        Material material = NewMaterial();
        material.SetColor("_BaseColor", color);
        SetSurface(material, metallic, smoothness);
        cache[key] = material;
        return material;
    }

    // Which stone the level is built from: 0 the first set, 1 the second set
    // (wall2, floor2 and their carvings; used on even-numbered levels).
    public static int TextureSet;
    static readonly string[] SecondSet = { "wall", "floor", "glyphs_wall", "glyphs_painted", "glyphs_column", "glyphs_frieze" };

    static Material Textured(string name, System.Func<Texture2D> painter, Vector2 tiling, float smoothness, string scan = null)
    {
        if (name != "cut limestone" && TextureSet == 1 && scan != null && System.Array.IndexOf(SecondSet, scan) >= 0) scan += "2";
        // Round the tiling so walls of similar size share one material.
        Vector2 rounded = new Vector2(Mathf.Max(1, Mathf.Round(tiling.x)), Mathf.Max(1, Mathf.Round(tiling.y)));
        string key = name + (scan ?? "") + rounded;
        if (cache.TryGetValue(key, out Material found)) return found;
        Material material = NewMaterial();
        SetSurface(material, 0f, smoothness);
        Texture2D colour = scan != null ? Resources.Load<Texture2D>("Textures/" + scan + "_diff") : null;
        if (colour != null)
        {
            // Colour, surface bumps (normal map), and crevice shading plus smoothness (mask map).
            material.SetTexture("_BaseColorMap", colour);
            Texture2D normal = Resources.Load<Texture2D>("Textures/" + scan + "_nor");
            if (normal != null) { material.SetTexture("_NormalMap", normal); material.SetFloat("_NormalScale", 1.3f); }
            Texture2D mask = Resources.Load<Texture2D>("Textures/" + scan + "_mask");
            if (mask != null)
            {
                material.SetTexture("_MaskMap", mask);
                material.SetFloat("_AORemapMin", 0f);
                material.SetFloat("_SmoothnessRemapMin", 0f);
                material.SetFloat("_SmoothnessRemapMax", Mathf.Min(1f, smoothness * 2.5f + 0.15f));
            }
        }
        else
        {
            if (!textures.TryGetValue(name, out Texture2D texture))
            {
                texture = painter();
                textures[name] = texture;
            }
            material.SetTexture("_BaseColorMap", texture);
        }
        material.SetTextureScale("_BaseColorMap", rounded);
        material.SetColor("_BaseColor", Color.white);
        cache[key] = material;
        return material;
    }

    static Texture2D NewTexture(int size)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Bilinear;
        texture.anisoLevel = 4;
        return texture;
    }

    // Layered Perlin noise between 0 and 1, tiling every "size" pixels.
    static float Noise(int x, int y, int size, float scale, float seed)
    {
        float u = (float)x / size, v = (float)y / size;
        float a = Mathf.PerlinNoise(seed + u * scale, seed + v * scale);
        float b = Mathf.PerlinNoise(seed + 50 + u * scale * 4, seed + 50 + v * scale * 4);
        return a * 0.7f + b * 0.3f;
    }

    // Sandstone wall: courses of blocks with darker mortar and the odd carved mark.
    static Texture2D SandstoneTexture()
    {
        const int size = 256, rowHeight = 64, blockWidth = 128;
        Texture2D texture = NewTexture(size);
        Color baseColor = new Color(0.78f, 0.63f, 0.42f);
        System.Random random = new System.Random(7);
        float[] blockShade = new float[16];
        for (int i = 0; i < blockShade.Length; i++) blockShade[i] = 0.85f + (float)random.NextDouble() * 0.2f;

        for (int y = 0; y < size; y++)
        {
            int row = y / rowHeight;
            int offset = (row % 2) * (blockWidth / 2);
            for (int x = 0; x < size; x++)
            {
                int column = ((x + offset) % size) / blockWidth;
                int localX = (x + offset) % blockWidth;
                int localY = y % rowHeight;
                bool mortar = localX < 3 || localY < 3;
                float grain = Noise(x, y, size, 8f, 3.1f);
                float shade = blockShade[(row * 2 + column) % blockShade.Length] * (0.8f + grain * 0.35f);
                // Shallow carved lines, a hint of hieroglyph rows.
                bool carved = row % 2 == 0 && localY > 24 && localY < 40 && (localX / 10) % 3 == 1 && (localX % 10) < 6;
                if (carved) shade *= 0.78f;
                Color color = mortar ? baseColor * 0.45f : baseColor * shade;
                color.a = 1f;
                texture.SetPixel(x, y, color);
            }
        }
        texture.Apply();
        return texture;
    }

    // Floor: large worn flagstones.
    static Texture2D FloorTexture()
    {
        const int size = 256, tile = 128;
        Texture2D texture = NewTexture(size);
        Color baseColor = new Color(0.55f, 0.46f, 0.34f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool joint = x % tile < 3 || y % tile < 3;
                float wear = Noise(x, y, size, 6f, 9.4f);
                float tileShade = 0.9f + 0.1f * Mathf.Sin((x / tile) * 2.1f + (y / tile) * 1.3f);
                Color color = joint ? baseColor * 0.4f : baseColor * tileShade * (0.75f + wear * 0.4f);
                color.a = 1f;
                texture.SetPixel(x, y, color);
            }
        texture.Apply();
        return texture;
    }

    // Wind-blown sand for the threshold.
    static Texture2D SandTexture()
    {
        const int size = 256;
        Texture2D texture = NewTexture(size);
        Color baseColor = new Color(0.86f, 0.72f, 0.48f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float ripple = Mathf.Sin((x + Noise(x, y, size, 3f, 1f) * 60f) * 0.25f) * 0.04f;
                float grain = Noise(x, y, size, 20f, 4f);
                Color color = baseColor * (0.85f + grain * 0.2f + ripple);
                color.a = 1f;
                texture.SetPixel(x, y, color);
            }
        texture.Apply();
        return texture;
    }

    // Tomb ceiling: deep blue with painted gold stars, as in real Egyptian burial chambers.
    static Texture2D CeilingTexture()
    {
        const int size = 256, cell = 32;
        Texture2D texture = NewTexture(size);
        Color sky = new Color(0.06f, 0.09f, 0.22f);
        Color star = new Color(0.85f, 0.68f, 0.28f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int cx = x % cell - cell / 2, cy = y % cell - cell / 2;
                if ((y / cell) % 2 == 1) cx = (x + cell / 2) % cell - cell / 2;
                // A five-armed star shape made from two crossing bars.
                bool isStar = (Mathf.Abs(cx) < 2 && Mathf.Abs(cy) < 7) || (Mathf.Abs(cy) < 2 && Mathf.Abs(cx) < 7)
                              || (Mathf.Abs(cx - cy) < 2 && Mathf.Abs(cx) < 5) || (Mathf.Abs(cx + cy) < 2 && Mathf.Abs(cx) < 5);
                float shade = 0.8f + Noise(x, y, size, 5f, 2f) * 0.4f;
                Color color = isStar ? star * shade : sky * shade;
                color.a = 1f;
                texture.SetPixel(x, y, color);
            }
        texture.Apply();
        return texture;
    }

    // Mummy wrappings: slanted, overlapping linen strips with grime.
    static Texture2D BandageTexture()
    {
        const int size = 128;
        Texture2D texture = NewTexture(size);
        Color linen = new Color(0.74f, 0.68f, 0.55f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float band = ((y + x * 0.35f) % 16f) / 16f;
                float edge = band < 0.12f ? 0.6f : 1f;
                float dirt = Noise(x, y, size, 7f, 5.5f);
                Color color = linen * edge * (0.65f + dirt * 0.45f);
                color.a = 1f;
                texture.SetPixel(x, y, color);
            }
        texture.Apply();
        return texture;
    }
}
