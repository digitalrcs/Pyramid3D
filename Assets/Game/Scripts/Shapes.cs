// Shapes.cs
// Builds models out of Unity's simple shapes (cubes, cylinders, spheres,
// capsules). These stand in until Blender models replace them in Phase 2.
// Every function returns the root GameObject of the model it built.

using UnityEngine;

public static class Shapes
{
    // Thousands of decorative parts share this handful of meshes. A deferred
    // Destroy still leaves colliders in the first physics query of the frame.
    static readonly System.Collections.Generic.Dictionary<PrimitiveType, Mesh> geometry =
        new System.Collections.Generic.Dictionary<PrimitiveType, Mesh>();
    public static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale,
                                  Material material, bool keepCollider = false, Vector3 rotation = default)
    {
        GameObject part;
        if (keepCollider || !geometry.TryGetValue(type, out var mesh) || !mesh)
        {
            part = GameObject.CreatePrimitive(type);
            part.name = name;
            geometry[type] = part.GetComponent<MeshFilter>().sharedMesh;
            if (!keepCollider)
            {
                Collider temporary = part.GetComponent<Collider>();
                temporary.enabled = false;
                Object.Destroy(temporary);
            }
        }
        else
        {
            part = new GameObject(name);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>();
        }
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localEulerAngles = rotation;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        return part;
    }

    public static GameObject Root(string name, Transform parent, Vector3 position)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = position;
        return root;
    }

    // ----- Collectable items -----

    // Blender model name and scale for each item.
    static bool BlenderModel(string item, out string model, out float scale)
    {
        model = null; scale = 1f;
        switch (item)
        {
            case "bottle": model = "bottle"; scale = 1.2f; break;
            case "grain": model = "grain"; scale = 1.2f; break;
            case "rope": model = "rope"; break;
            case "bronze khopesh": model = "khopesh"; break;
            case "golden scarab": model = "scarab"; scale = 1.5f; break;
            case "ivory ibis": model = "ibis_relic"; scale = 1.1f; break;
            case "sun disk": model = "sun_disk"; scale = 1.1f; break;
            case "ankh": model = "ankh"; scale = 1.1f; break;
            case "cedar plank": model = "cedar_plank"; scale = 0.8f; break;
            case "spear": model = "weapon_spear"; scale = 0.5f; break;
            case "war axe": model = "weapon_axe"; scale = 0.8f; break;
            case "bow": model = "weapon_bow"; scale = 0.6f; break;
            case "arrows": model = "weapon_arrow"; break;
            case "fire flasks": model = "weapon_flask"; scale = 1.5f; break;
            case "shield": model = "weapon_shield"; scale = 0.8f; break;
            case "shotgun": model = "weapon_shotgun"; break;    // Version 2.7: modelled in ArtSource/build_weapons.py.
            // Version 2.8: the trader's wares (ArtSource/build_shop.py) and the hidden chambers' coin chests.
            case "hunting rifle": model = "weapon_rifle"; break;
            case "bronze mace": model = "weapon_mace"; break;
            case "dynamite": model = "weapon_dynamite"; scale = 1.3f; break;
            case "coin chest": model = "decor_chest"; scale = 0.55f; break;
            case "healing potion": model = "pickup_potion"; scale = 1.5f; break;
            case "golden idol": model = "golden_idol"; scale = 1.3f; break;
            case "magic armor": model = "magic_armor"; scale = 1f; break;
            case "crystal of thoth": model = "answer_crystal"; scale = 1.3f; break;
            default:
                if (item.StartsWith("gold coin ")) { model = "coin_" + item.Substring(10); scale = 1.8f; break; }
                if (item == "healing herbs") { model = "healing_herbs"; scale = 2.5f; break; }
                CollectibleInfo treasure = Collectibles.Find(item);
                if (treasure != null) { model = treasure.model; scale = treasure.scale > 0f ? treasure.scale : item == "broad collar" ? 1.6f : item == "ushabti figurine" ? 2.2f : 3f; break; }
                model = item.Replace(' ', '_'); scale = 1.4f; break; // Levels 2 to 6 items.
        }
        return model != null;
    }

    public static GameObject ItemModel(string item, Transform parent)
    {
        if (item == "lamp") return TombDetails.Lamp(parent);
        GameObject root = Root("Model " + item, parent, Vector3.zero);
        if (Codex.IsRelic(item) && Models.Spawn("Relics/" + item.Replace(' ', '_'), root.transform, Vector3.zero) != null)
            return root;
        if (BlenderModel(item, out string modelName, out float modelScale) && Models.Spawn(modelName, root.transform, Vector3.zero, modelScale) != null)
            return root;
        Transform t = root.transform;
        switch (item)
        {
            case "bottle":
                Part(PrimitiveType.Cylinder, "Body", t, new Vector3(0, 0.14f, 0), new Vector3(0.16f, 0.14f, 0.16f), Art.Glass());
                Part(PrimitiveType.Cylinder, "Neck", t, new Vector3(0, 0.33f, 0), new Vector3(0.06f, 0.06f, 0.06f), Art.Glass());
                break;
            case "grain":
                Part(PrimitiveType.Sphere, "Sack", t, new Vector3(0, 0.18f, 0), new Vector3(0.36f, 0.32f, 0.36f), Art.Grain());
                Part(PrimitiveType.Cylinder, "Tie", t, new Vector3(0, 0.36f, 0), new Vector3(0.1f, 0.05f, 0.1f), Art.Rope());
                break;
            case "rope":
                for (int i = 0; i < 4; i++)
                    Part(PrimitiveType.Cylinder, "Coil" + i, t, new Vector3(0, 0.03f + i * 0.05f, 0), new Vector3(0.4f - i * 0.03f, 0.025f, 0.4f - i * 0.03f), Art.Rope());
                break;
            case "bronze khopesh":
                // The curved Egyptian sword: a grip, a straight neck, then a sickle-shaped blade.
                Part(PrimitiveType.Cube, "Grip", t, new Vector3(0, 0.1f, 0), new Vector3(0.045f, 0.2f, 0.045f), Art.Wood());
                Part(PrimitiveType.Cube, "Guard", t, new Vector3(0, 0.21f, 0), new Vector3(0.1f, 0.025f, 0.06f), Art.Gold());
                Part(PrimitiveType.Cube, "Neck", t, new Vector3(0, 0.36f, 0), new Vector3(0.025f, 0.28f, 0.04f), Art.Bronze());
                Part(PrimitiveType.Cube, "Curve 1", t, new Vector3(0, 0.53f, 0.03f), new Vector3(0.025f, 0.1f, 0.07f), Art.Bronze(), false, new Vector3(25, 0, 0));
                Part(PrimitiveType.Cube, "Curve 2", t, new Vector3(0, 0.6f, 0.1f), new Vector3(0.025f, 0.11f, 0.08f), Art.Bronze(), false, new Vector3(60, 0, 0));
                Part(PrimitiveType.Cube, "Curve 3", t, new Vector3(0, 0.62f, 0.19f), new Vector3(0.025f, 0.1f, 0.07f), Art.Bronze(), false, new Vector3(95, 0, 0));
                Part(PrimitiveType.Cube, "Tip", t, new Vector3(0, 0.58f, 0.27f), new Vector3(0.02f, 0.08f, 0.05f), Art.Bronze(), false, new Vector3(135, 0, 0));
                break;
            case "golden scarab":
                Part(PrimitiveType.Sphere, "Shell", t, new Vector3(0, 0.1f, 0), new Vector3(0.26f, 0.14f, 0.34f), Art.Gold());
                Part(PrimitiveType.Sphere, "Head", t, new Vector3(0, 0.08f, 0.19f), new Vector3(0.12f, 0.08f, 0.1f), Art.Gold());
                Part(PrimitiveType.Cube, "Line", t, new Vector3(0, 0.17f, 0), new Vector3(0.01f, 0.02f, 0.3f), Art.Black());
                break;
            case "ivory ibis":
                Ibis(t, 0.35f, Art.Ivory());
                break;
            case "sun disk":
                Part(PrimitiveType.Cylinder, "Disk", t, new Vector3(0, 0.25f, 0), new Vector3(0.4f, 0.02f, 0.4f), Art.Glow(new Color(1f, 0.75f, 0.3f), 1.5f), false, new Vector3(90, 0, 0));
                Part(PrimitiveType.Cube, "Stand", t, new Vector3(0, 0.03f, 0), new Vector3(0.2f, 0.06f, 0.1f), Art.Gold());
                break;
            case "ankh":
                Ankh(t, 0.5f);
                break;
            case "bronze key":   // Version 2.4: carried by the guard post's tomb guardian.
                Part(PrimitiveType.Cylinder, "Shaft", t, new Vector3(0, 0.04f, 0), new Vector3(0.05f, 0.16f, 0.05f), Art.Bronze(), false, new Vector3(90, 0, 0));
                Part(PrimitiveType.Cylinder, "Bow", t, new Vector3(0, 0.04f, -0.2f), new Vector3(0.2f, 0.02f, 0.2f), Art.Bronze());
                Part(PrimitiveType.Cube, "Bit", t, new Vector3(0.05f, 0.04f, 0.14f), new Vector3(0.08f, 0.03f, 0.05f), Art.Bronze());
                Part(PrimitiveType.Cube, "Bit 2", t, new Vector3(0.05f, 0.04f, 0.06f), new Vector3(0.06f, 0.03f, 0.04f), Art.Bronze());
                break;
            case "shotgun":      // Version 2.6: double-barrelled, walnut stock, blued steel.
            {
                Material steel = Art.Plain("gunmetal", new Color(0.42f, 0.44f, 0.48f), 1f, 0.75f);
                Material walnut = Art.Plain("walnut", new Color(0.55f, 0.3f, 0.14f), 0f, 0.5f);
                Part(PrimitiveType.Cylinder, "Barrel left", t, new Vector3(-0.022f, 0.06f, 0.33f), new Vector3(0.042f, 0.3f, 0.042f), steel, false, new Vector3(90, 0, 0));
                Part(PrimitiveType.Cylinder, "Barrel right", t, new Vector3(0.022f, 0.06f, 0.33f), new Vector3(0.042f, 0.3f, 0.042f), steel, false, new Vector3(90, 0, 0));
                Part(PrimitiveType.Cube, "Rib", t, new Vector3(0, 0.085f, 0.33f), new Vector3(0.012f, 0.012f, 0.6f), steel);
                Part(PrimitiveType.Cube, "Fore-end", t, new Vector3(0, 0.03f, 0.2f), new Vector3(0.07f, 0.045f, 0.22f), walnut);
                Part(PrimitiveType.Cube, "Action", t, new Vector3(0, 0.05f, 0.0f), new Vector3(0.08f, 0.08f, 0.13f), steel);
                Part(PrimitiveType.Cube, "Trigger guard", t, new Vector3(0, 0.0f, -0.03f), new Vector3(0.02f, 0.04f, 0.08f), steel);
                Part(PrimitiveType.Cube, "Grip", t, new Vector3(0, 0.02f, -0.12f), new Vector3(0.06f, 0.08f, 0.12f), walnut, false, new Vector3(-12, 0, 0));
                Part(PrimitiveType.Cube, "Stock", t, new Vector3(0, -0.01f, -0.3f), new Vector3(0.07f, 0.12f, 0.26f), walnut, false, new Vector3(-8, 0, 0));
                Part(PrimitiveType.Cube, "Butt plate", t, new Vector3(0, -0.03f, -0.435f), new Vector3(0.075f, 0.13f, 0.015f), Art.Black(), false, new Vector3(-8, 0, 0));
                break;
            }
            case "scarab bombs":  // Version 2.17: a sealed clay pot of natron and incense, a scarab on the lid.
            case "scarab bomb":
                Part(PrimitiveType.Sphere, "Pot", t, new Vector3(0, 0.1f, 0), new Vector3(0.2f, 0.18f, 0.2f), Art.Clay());
                Part(PrimitiveType.Cylinder, "Band", t, new Vector3(0, 0.1f, 0), new Vector3(0.205f, 0.02f, 0.205f), Art.Lapis());
                Part(PrimitiveType.Cylinder, "Lid", t, new Vector3(0, 0.195f, 0), new Vector3(0.1f, 0.015f, 0.1f), Art.Gold());
                Part(PrimitiveType.Sphere, "Scarab", t, new Vector3(0, 0.215f, 0), new Vector3(0.06f, 0.03f, 0.08f), Art.Lapis());
                Part(PrimitiveType.Cylinder, "Wick", t, new Vector3(0.03f, 0.23f, 0), new Vector3(0.012f, 0.03f, 0.012f), Art.Glow(new Color(1f, 0.55f, 0.2f), 3f));
                break;
            case "stone weight": // Version 2.4: for the pressure plate.
                Part(PrimitiveType.Cube, "Block", t, new Vector3(0, 0.17f, 0), new Vector3(0.34f, 0.34f, 0.34f), Art.Basalt());
                Part(PrimitiveType.Cylinder, "Ring", t, new Vector3(0, 0.36f, 0), new Vector3(0.14f, 0.02f, 0.14f), Art.Bronze());
                break;
            default:
                Part(PrimitiveType.Cube, "Box", t, new Vector3(0, 0.12f, 0), new Vector3(0.24f, 0.24f, 0.24f), Art.Gold());
                break;
        }
        return root;
    }

    // The ankh, the Egyptian sign of life. Picking one up heals the player.
    public static void Ankh(Transform parent, float size)
    {
        Material glow = Art.Glow(new Color(0.95f, 0.75f, 0.3f), 1.2f);
        Part(PrimitiveType.Cube, "Stem", parent, new Vector3(0, size * 0.35f, 0), new Vector3(size * 0.12f, size * 0.6f, size * 0.08f), glow);
        Part(PrimitiveType.Cube, "Arms", parent, new Vector3(0, size * 0.68f, 0), new Vector3(size * 0.6f, size * 0.12f, size * 0.08f), glow);
        Part(PrimitiveType.Sphere, "Loop", parent, new Vector3(0, size * 0.92f, 0), new Vector3(size * 0.32f, size * 0.42f, size * 0.08f), glow);
    }

    // A long-legged ibis. Used for the living guardian and for the ivory relic.
    public static void Ibis(Transform parent, float size, Material body)
    {
        Material beak = Art.Black();
        Part(PrimitiveType.Sphere, "Body", parent, new Vector3(0, size * 0.6f, 0), new Vector3(size * 0.35f, size * 0.3f, size * 0.55f), body);
        Part(PrimitiveType.Cylinder, "Neck", parent, new Vector3(0, size * 0.85f, size * 0.22f), new Vector3(size * 0.07f, size * 0.18f, size * 0.07f), body, false, new Vector3(25, 0, 0));
        Part(PrimitiveType.Sphere, "Head", parent, new Vector3(0, size * 1.02f, size * 0.32f), new Vector3(size * 0.12f, size * 0.12f, size * 0.14f), beak);
        Part(PrimitiveType.Cylinder, "Beak", parent, new Vector3(0, size * 0.9f, size * 0.5f), new Vector3(size * 0.025f, size * 0.2f, size * 0.025f), beak, false, new Vector3(120, 0, 0));
        Part(PrimitiveType.Cylinder, "LegL", parent, new Vector3(-size * 0.08f, size * 0.22f, 0), new Vector3(size * 0.025f, size * 0.22f, size * 0.025f), beak);
        Part(PrimitiveType.Cylinder, "LegR", parent, new Vector3(size * 0.08f, size * 0.22f, 0), new Vector3(size * 0.025f, size * 0.22f, size * 0.025f), beak);
    }

    // ----- Room furniture -----

    public static void Pillar(Transform parent, Vector3 position, float height)
    {
        GameObject root = Root("Pillar", parent, position);
        GameObject model = Models.Spawn("pillar", root.transform, Vector3.zero);
        if (model != null)
        {
            model.transform.localScale = new Vector3(1f, height / 8f, 1f); // Modelled 8 m tall.
            TombDetails.Collar(root.transform, height);
            CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
            collider.radius = 0.5f;
            collider.height = height;
            collider.center = new Vector3(0, height / 2f, 0);
            return;
        }
        Part(PrimitiveType.Cylinder, "Shaft", root.transform, new Vector3(0, height / 2f, 0), new Vector3(0.9f, height / 2f, 0.9f), Art.Sandstone(new Vector2(2, 2)), true);
        Part(PrimitiveType.Cylinder, "Base", root.transform, new Vector3(0, 0.15f, 0), new Vector3(1.2f, 0.15f, 1.2f), Art.Stone());
        Part(PrimitiveType.Cylinder, "Capital", root.transform, new Vector3(0, height - 0.5f, 0), new Vector3(1.25f, 0.25f, 1.25f), Art.Gold());
        Part(PrimitiveType.Cylinder, "Band", root.transform, new Vector3(0, height * 0.55f, 0), new Vector3(0.95f, 0.1f, 0.95f), Art.Lapis());
    }

    public static GameObject Jar(Transform parent, Vector3 position, float size)
    {
        GameObject root = Root("Jar", parent, position);
        if (Models.Spawn("jar", root.transform, Vector3.zero, size, Random.Range(0f, 360f)) != null)
        {
            CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
            collider.radius = 0.3f * size;
            collider.height = size;
            collider.center = new Vector3(0, size / 2f, 0);
            Breakable.Make(root, true);
            return root;
        }
        Part(PrimitiveType.Sphere, "Body", root.transform, new Vector3(0, size * 0.45f, 0), new Vector3(size * 0.6f, size * 0.8f, size * 0.6f), Art.Stone(), true);
        Part(PrimitiveType.Cylinder, "Neck", root.transform, new Vector3(0, size * 0.9f, 0), new Vector3(size * 0.28f, size * 0.1f, size * 0.28f), Art.Stone());
        return root;
    }

    // A painted coffin. Mummies rise beside these.
    public static void Sarcophagus(Transform parent, Vector3 position, float yaw)
    {
        GameObject root = Root("Sarcophagus", parent, position);
        root.transform.localEulerAngles = new Vector3(0, yaw, 0);
        Transform t = root.transform;
        var model = Models.Spawn("sarcophagus", t, Vector3.zero);
        if (model)
        {
            BoxCollider collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, 0.5f, 0);
            collider.size = new Vector3(1.05f, 1f, 2.3f);
            // Keep the old save index. An explosion should never destroy
            // another explorer's unopened cache or award ammo at a distance.
            NetIds.Tag(root);
            ExpeditionCache.TombAt(t, model.transform.Find("Lid"));
            return;
        }
        Part(PrimitiveType.Cube, "Box", t, new Vector3(0, 0.45f, 0), new Vector3(0.9f, 0.9f, 2.2f), Art.Basalt(), true);
        Part(PrimitiveType.Cube, "Lid", t, new Vector3(0.35f, 0.95f, 0.1f), new Vector3(0.95f, 0.12f, 2.25f), Art.Gold(), false, new Vector3(0, 12, 8));
        Part(PrimitiveType.Sphere, "Face", t, new Vector3(0.35f, 1.05f, 0.95f), new Vector3(0.45f, 0.15f, 0.4f), Art.Gold());
        Part(PrimitiveType.Cube, "Stripe", t, new Vector3(0, 0.45f, 0), new Vector3(0.92f, 0.1f, 2.22f), Art.Lapis());
    }

    // A wall torch in a gold bracket with a real flickering light.
    public static void Brazier(Transform parent, Vector3 position, float range)
    {
        GameObject root = Root("Brazier", parent, position);
        GameObject brazier = Models.Spawn("brazier", root.transform, Vector3.zero);
        if (brazier != null)
        {
            root.AddComponent<CapsuleCollider>().center = new Vector3(0, 0.6f, 0);
            Breakable.Make(root, false);
            foreach (Renderer part in brazier.GetComponentsInChildren<Renderer>()) part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        else
        {
        Part(PrimitiveType.Cylinder, "Stand", root.transform, new Vector3(0, 0.5f, 0), new Vector3(0.12f, 0.5f, 0.12f), Art.Bronze(), true);
        Part(PrimitiveType.Cylinder, "Bowl", root.transform, new Vector3(0, 1.05f, 0), new Vector3(0.55f, 0.1f, 0.55f), Art.Bronze());
        }
        Firelight.Plume(root.transform, Vector3.up * 1.125f, .82f, .88f);
        GameObject lightObject = Root("Light", root.transform, new Vector3(0, 1.46f, 0));
        Atmosphere.PointLight(lightObject, new Color(1f, 0.6f, 0.3f), range, 2.5f, true);
        lightObject.AddComponent<Flicker>();
    }
}
