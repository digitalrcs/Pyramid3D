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

    public static Material Gold() => Plain("gold", new Color(0.95f, 0.72f, 0.25f), 1f, 0.8f);
    public static Material Bronze() => Plain("bronze", new Color(0.62f, 0.38f, 0.18f), 1f, 0.55f);
    public static Material Stone() => Plain("stone", new Color(0.45f, 0.40f, 0.34f), 0f, 0.2f);
    public static Material DarkStone() => Plain("darkstone", new Color(0.16f, 0.14f, 0.13f), 0f, 0.35f);
    public static Material Basalt() => Plain("basalt", new Color(0.07f, 0.07f, 0.08f), 0f, 0.6f);
    public static Material Wood() => Plain("wood", new Color(0.36f, 0.22f, 0.12f), 0f, 0.2f);
    public static Material Rope() => Plain("rope", new Color(0.58f, 0.45f, 0.26f), 0f, 0.05f);
    public static Material Ivory() => Plain("ivory", new Color(0.93f, 0.89f, 0.80f), 0f, 0.5f);
    public static Material White() => Plain("white", new Color(0.92f, 0.92f, 0.90f), 0f, 0.3f);
    public static Material Black() => Plain("black", new Color(0.03f, 0.03f, 0.03f), 0f, 0.4f);
    public static Material Grain() => Plain("grain", new Color(0.72f, 0.60f, 0.33f), 0f, 0.05f);
    public static Material Glass() => Plain("glass", new Color(0.30f, 0.55f, 0.45f), 0f, 0.9f);
    public static Material Water() => Plain("water", new Color(0.05f, 0.18f, 0.22f), 0.2f, 0.95f);
    public static Material Lapis() => Plain("lapis", new Color(0.10f, 0.22f, 0.60f), 0f, 0.7f);

    public static Material Clay() => Plain("clay", new Color(0.62f, 0.36f, 0.22f), 0f, 0.25f);
    public static Material BandageDark() => Plain("bandage_dark", new Color(0.50f, 0.45f, 0.36f), 0f, 0.05f);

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
            case "carnelian": return Plain("carnelian", new Color(0.62f, 0.16f, 0.08f), 0f, 0.8f);
            case "turquoise": return Plain("turquoise", new Color(0.2f, 0.62f, 0.6f), 0f, 0.75f);
            case "alabaster": return Plain("alabaster", new Color(0.9f, 0.86f, 0.74f), 0f, 0.6f);
            case "bandage": return Bandage();
            case "bandage_dark": return CreatureSurface(name, "linen_dark", new Color(0.66f, 0.6f, 0.48f), 0.2f);   // Version 2.8: woven and resin-stained.
            case "eye_glow": return Glow(new Color(0.4f, 1f, 0.5f), 6f);
            case "flame_glow": return Glow(new Color(1f, 0.6f, 0.2f), 3f);
            case "ember_glow": return Glow(new Color(1f, 0.4f, 0.1f), 4f);
            case "sun_glow": return Glow(new Color(1f, 0.75f, 0.3f), 1.5f);
            case "iron": return Plain("iron", new Color(0.18f, 0.17f, 0.16f), 0.8f, 0.35f);
            case "silver": return Plain("silver", new Color(0.85f, 0.86f, 0.9f), 1f, 0.75f);
            case "sapphire": return Plain("sapphire", new Color(0.08f, 0.2f, 0.85f), 0.2f, 0.95f);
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
            case "jackal": return CreatureSurface(name, "jackal", new Color(0.36f, 0.34f, 0.33f), 0.5f);              // Version 2.8: Anubis's short black fur.
            case "hair": return Plain("hair", new Color(0.09f, 0.06f, 0.04f), 0f, 0.3f);
            case "khaki": return Plain("khaki", new Color(0.71f, 0.64f, 0.47f), 0f, 0.1f);
            case "olive": return Plain("olive", new Color(0.33f, 0.36f, 0.20f), 0f, 0.1f);
            case "tan_cloth": return Plain("tan_cloth", new Color(0.66f, 0.53f, 0.36f), 0f, 0.1f);
            case "leather": return Plain("leather", new Color(0.40f, 0.24f, 0.13f), 0f, 0.4f);
            case "red_cloth": return Plain("red_cloth", new Color(0.62f, 0.10f, 0.08f), 0f, 0.1f);
            case "canvas": return Plain("canvas", new Color(0.56f, 0.50f, 0.36f), 0f, 0.05f);
            case "felt": return Plain("felt", new Color(0.78f, 0.68f, 0.50f), 0f, 0.05f);
            case "dune_sand": return Sand(new Vector2(1, 1));
            case "casing_limestone": return Textured("casing", SandstoneTexture, new Vector2(1, 1), 0.2f, "limestone");   // Version 2.10: weathered casing blocks (ArtSource/make_limestone.py).
            // Version 2.11: the camp in the opening film (ArtSource/make_camp_textures.py).
            case "palm_leaf": return Textured("palmleaf", SandstoneTexture, new Vector2(1, 1), 0.35f, "palm_leaf");
            case "palm_dry": return Textured("palmdry", SandstoneTexture, new Vector2(1, 1), 0.1f, "palm_dry");
            case "palm_trunk": return Textured("palmbark", SandstoneTexture, new Vector2(1, 1), 0.1f, "palm_bark");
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
            case "w_leather": return WeaponSurface(name, "leather", new Color(0.62f, 0.45f, 0.32f), 0f, 0.45f);
            case "w_cord": return WeaponSurface(name, "cord", new Color(0.68f, 0.56f, 0.4f), 0f, 0.15f);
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
        if (Resources.Load<Texture2D>("Textures/" + scan + "_diff") == null) return Sandstone(tiling);
        return Textured(scan, SandstoneTexture, tiling, 0.2f, scan);
    }

    // A wall band showing one of the original gold relief illustrations.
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
            image.filterMode = FilterMode.Point;
            image.wrapMode = TextureWrapMode.Repeat;
            material.SetTexture("_BaseColorMap", image);
            material.SetTexture("_EmissiveColorMap", image);
            material.SetTextureScale("_BaseColorMap", new Vector2(rounded, 1));
        }
        material.SetColor("_BaseColor", Color.white);
        SetSurface(material, 0f, 0.45f);
        SetEmission(material, new Color(0.30f, 0.24f, 0.10f) * 0.6f);
        cache[key] = material;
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

    static Material WeaponSurface(string name, string scan, Color tint, float metallic, float smoothness)
    {
        string key = "weapon " + name;
        if (cache.TryGetValue(key, out Material found)) return found;
        Material material = NewMaterial();
        SetSurface(material, metallic, smoothness);
        material.SetColor("_BaseColor", tint);
        Texture2D colour = Resources.Load<Texture2D>("Textures/" + scan + "_diff");
        if (colour != null) material.SetTexture("_BaseColorMap", colour);
        Texture2D normal = Resources.Load<Texture2D>("Textures/" + scan + "_nor");
        if (normal != null) { material.SetTexture("_NormalMap", normal); material.SetFloat("_NormalScale", 1f); }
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
        if (TextureSet == 1 && scan != null && System.Array.IndexOf(SecondSet, scan) >= 0) scan += "2";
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
