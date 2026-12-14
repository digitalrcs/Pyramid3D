// Features.cs
// Version 1.7 gameplay features, kept together:
//   Difficulty   - the three settings chosen at the start of an expedition.
//   FoundEffect  - the animation, light and sound when something is picked up.
//   Breakable    - clay jars that shatter when struck or shot, sometimes hiding supplies.
//   Shrine       - shrines of Ra: light one to heal, and you wake there if you fall.
//   Popups       - floating damage numbers over enemies.

using System.Collections.Generic;
using UnityEngine;

public static class Difficulty
{
    public static readonly string[] Names = { "Explorer", "Adventurer", "Legend" };
    // Version 2.14: Peaceful is the Explorer setting with no enemies at all.
    public const string PeacefulName = "Peaceful";
    public const string PeacefulDescription = "No enemies: explore, solve the puzzles and find the treasure in peace.";
    public static readonly string[] Descriptions =
    {
        "Easy: fewer and weaker enemies, only one attacks at a time, faster healing.",
        "Normal: a fair fight. At most two enemies attack at once.",
        "Hard: every enemy, stronger blows, up to three attackers at once.",
    };

    static int Level
    {
        get
        {
            GameController game = GameController.Instance;
            return game != null && game.State != null ? Mathf.Clamp(game.State.difficulty, 0, 2) : 1;
        }
    }

    public static float EnemyHealth => new[] { 0.7f, 1f, 1.25f }[Level];
    public static float EnemyDamage => new[] { 0.55f, 0.8f, 1.15f }[Level];
    public static int MaxAttackers => new[] { 1, 2, 3 }[Level];
    public static float SpawnShare => new[] { 0.55f, 0.75f, 1f }[Level];   // Share of enemy spawns kept.
    public static float Healing => new[] { 1.6f, 1f, 0.7f }[Level];

    // Decides, the same way every time, whether a given spawn is kept at this difficulty.
    public static bool Keep(int index, int seed) => ((index * 7919 + seed * 31) % 100) / 100f < SpawnShare;
}

// ----- Finding things -----

public class FoundEffect : MonoBehaviour
{
    float age;
    Vector3 start;
    Light flash;
    bool important;
    readonly List<Transform> sparks = new List<Transform>();

    public static bool IsImportant(string item, LevelData level) =>
        item == "golden idol" || item == "magic armor" || item == "crystal of thoth" || item == "lamp" ||
        (Collectibles.Find(item) != null && Collectibles.Find(item).rare) ||
        (level != null && System.Array.IndexOf(level.relics, item) >= 0);

    // Copies the item's model, lifts and spins it with a burst of light, then lets it fade.
    public static void Play(GameObject source, string item, LevelData level)
    {
        bool important = IsImportant(item, level);
        bool coin = item.StartsWith("gold coin") || item.EndsWith("deben");
        bool weapon = Weapons.FromItem(item) != null || item == "shield";
        Sound.Play(important ? "find_important" : coin ? "find_coin" : weapon ? "find_weapon" : "find_small", important ? 1f : 0.8f, 0.03f);
        if (important && item != "golden idol" && (level == null || System.Array.IndexOf(level.relics, item) < 0)) GameController.Instance.Banner(WorldBuilder.Capitalise(item));   // The idol shows its own banner.

        // Only the visible model should rise. Copying the entire pickup duplicated
        // its interaction, network ID, colliders and plinth until the end of the frame.
        Transform model = source.transform.Find("Model " + item);
        if (model == null) return;
        GameObject copy = Instantiate(model.gameObject, model.position, model.rotation);
        foreach (Collider part in copy.GetComponentsInChildren<Collider>()) { part.enabled = false; Destroy(part); }
        foreach (Hover hover in copy.GetComponentsInChildren<Hover>()) { hover.enabled = false; Destroy(hover); }
        copy.name = "Found " + item;
        FoundEffect effect = copy.AddComponent<FoundEffect>();
        effect.start = copy.transform.position;
        effect.important = important;
        effect.flash = Atmosphere.PointLight(copy, important ? new Color(1f, 0.8f, 0.4f) : new Color(1f, 0.9f, 0.7f), important ? 8f : 4f, important ? 40f : 12f, false);
        Material glow = Art.Glow(important ? new Color(1f, 0.75f, 0.3f) : new Color(1f, 0.95f, 0.8f), 6f);
        int count = important ? 14 : 7;
        for (int i = 0; i < count; i++)
        {
            GameObject spark = Shapes.Part(PrimitiveType.Sphere, "Spark", null, effect.start, Vector3.one * 0.05f, glow);
            spark.transform.rotation = Quaternion.Euler(Random.Range(-30f, 60f), i * 360f / count, 0);
            effect.sparks.Add(spark.transform);
        }
    }

    void Update()
    {
        age += Time.unscaledDeltaTime;
        float length = important ? 1.8f : 1f;
        float t = Mathf.Clamp01(age / length);
        transform.position = start + Vector3.up * (important ? 1.1f : 0.6f) * Mathf.Sin(t * Mathf.PI * 0.6f);
        transform.Rotate(0, (important ? 540f : 360f) * Time.unscaledDeltaTime * (1f - t * 0.5f), 0, Space.World);
        float size = important ? 1f + 0.5f * Mathf.Sin(Mathf.Min(1f, t * 2f) * Mathf.PI * 0.5f) : 1f;
        transform.localScale = Vector3.one * size * (t > 0.75f ? Mathf.Lerp(1f, 0f, (t - 0.75f) / 0.25f) : 1f);
        if (flash != null) flash.intensity = Atmosphere.Brightness((important ? 40f : 12f) * (1f - t));
        foreach (Transform spark in sparks)
            if (spark != null)
            {
                spark.position = start + Vector3.up * 0.3f + spark.forward * (t * (important ? 1.6f : 0.9f));
                spark.localScale = Vector3.one * 0.06f * (1f - t);
            }
        if (t >= 1f)
        {
            foreach (Transform spark in sparks) if (spark != null) Destroy(spark.gameObject);
            Destroy(gameObject);
        }
    }
}

// ----- Breakable things -----
// Jars, statues, chests, urns, braziers and coffins shatter when struck or shot.
// Small things break at once; big ones take a few blows. Only jars hold treasure.

public class Breakable : MonoBehaviour
{
    public int toughness = 1;     // Blows needed to break it.
    public bool jar = true;       // Clay jars may spill treasure (see Collectibles.cs).
    public string holds;          // Version 2.17: what a sealed jar always holds ("ankh"), instead of a random spill.
    bool broken;
    float shakeTime;
    Vector3 rest;

    // Adds breakability to a furnishing; toughness from its size.
    public static void Make(GameObject target, bool jar)
    {
        if (target == null) return;
        Breakable breakable = target.AddComponent<Breakable>();
        breakable.jar = jar;
        NetIds.Tag(target);
        Bounds bounds = new Bounds(target.transform.position, Vector3.zero);
        foreach (Renderer part in target.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(part.bounds);
        float size = bounds.size.x * bounds.size.y * bounds.size.z;
        breakable.toughness = jar ? 1 : size > 6f ? 4 : size > 1.5f ? 3 : size > 0.3f ? 2 : 1;
    }

    // A blow or a bullet. Returns true when it breaks.
    public bool Hit(Vector3 from)
    {
        if (broken) return false;
        toughness--;
        if (toughness > 0)
        {
            Sound.PlayAt("jar_break", transform.position + Vector3.up * 0.6f, 0.45f, 0.25f);
            if (shakeTime <= 0f) rest = transform.position;
            shakeTime = 0.25f;
            return false;
        }
        Break(from);
        return true;
    }

    void Update()
    {
        if (shakeTime <= 0f) return;
        shakeTime -= Time.deltaTime;
        transform.position = rest + (shakeTime > 0f ? Random.insideUnitSphere * 0.03f : Vector3.zero);
    }

    public void Break(Vector3 from, bool fromPartner = false)
    {
        if (broken) return;
        broken = true;
        int netId = NetIds.IdOf(gameObject);
        SaveGame.NoteBroken(netId);              // Version 2.16: stays broken when the expedition continues.
        if (!fromPartner && netId != 0) Coop.Send("JAR", netId);
        Vector3 at = shakeTime > 0f ? rest : transform.position;
        Bounds bounds = new Bounds(at + Vector3.up * 0.5f, Vector3.one * 0.5f);
        List<Material> looks = new List<Material>();
        foreach (Renderer part in GetComponentsInChildren<Renderer>())
        {
            bounds.Encapsulate(part.bounds);
            if (part.sharedMaterial != null && looks.Count < 4 && !looks.Contains(part.sharedMaterial)) looks.Add(part.sharedMaterial);
        }
        if (looks.Count == 0) looks.Add(Art.Named("clay"));
        float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        Sound.PlayAt("jar_break", bounds.center, Mathf.Clamp(0.6f + size * 0.2f, 0.6f, 1f), 0.1f);
        if (size > 1.5f) Sound.PlayAt("door_grind", bounds.center, 0.5f, 0.2f);
        // Version 2.5: it falls apart into pieces of what it was (see Debris.cs):
        // clay shards for jars, splinters for chests, chunks for statues and so on.
        Stuff stuff = Debris.StuffOf(gameObject.name);
        int count = Mathf.Clamp(Mathf.RoundToInt(6 + size * 6), 6, 22);
        Debris.Scatter(stuff, bounds, from, count, Mathf.Clamp(size, 0.4f, 2.5f) * (stuff == Stuff.Clay ? 0.8f : 1f), looks);
        GameController.Instance?.Shake(Mathf.Clamp(size * 0.05f, 0.02f, 0.2f));
        if (fromPartner) { }                                             // Whatever it held went to the other explorer.
        else if (holds == "ankh") Collectibles.SpillAnkh(at);
        else if (jar) Collectibles.SpillFrom(at);
        else if (Random.value < 0.2f) Collectibles.SpillFrom(at);      // Now and then a chest or statue hides something too.
        Destroy(gameObject);
    }
}

// ----- Shrines of Ra -----

public class Shrine : MonoBehaviour
{
    public bool lit;
    GameObject flame;
    Light glow;

    public static void Build(Vector3 position, Transform parent)
    {
        GameObject root = Shapes.Root("Shrine of Ra", parent, position);
        Shapes.Part(PrimitiveType.Cube, "Base", root.transform, new Vector3(0, 0.25f, 0), new Vector3(1.2f, 0.5f, 1.2f), Art.Basalt(), true);
        Shapes.Part(PrimitiveType.Cylinder, "Column", root.transform, new Vector3(0, 0.85f, 0), new Vector3(0.5f, 0.35f, 0.5f), Art.Sandstone(new Vector2(1, 1)), true);
        Shapes.Part(PrimitiveType.Cylinder, "Bowl", root.transform, new Vector3(0, 1.25f, 0), new Vector3(0.9f, 0.08f, 0.9f), Art.Gold(), true);
        Shapes.Part(PrimitiveType.Sphere, "Sun disc", root.transform, new Vector3(0, 2.1f, 0), new Vector3(0.45f, 0.45f, 0.08f), Art.Gold());
        Shrine shrine = root.AddComponent<Shrine>();
        shrine.flame = Shapes.Root("Sacred fire", root.transform, new Vector3(0, 1.61f, 0));
        Firelight.Plume(shrine.flame.transform, Vector3.down * .29f, .78f, .83f, .84f, 1f, 85);
        shrine.flame.SetActive(false);
        shrine.glow = Atmosphere.PointLight(shrine.flame, new Color(1f, 0.65f, 0.3f), 8f, 6.5f, false);
        Interactable use = root.AddComponent<Interactable>();
        use.kind = InteractKind.Shrine;
        use.label = "Shrine of Ra";
    }

    public void Light()
    {
        GameController game = GameController.Instance;
        game.State.health = game.State.maxHealth;
        game.State.stamina = game.State.maxStamina;
        game.Checkpoint = transform.position + transform.forward * 1.8f + Vector3.up * 0.2f;
        Sound.PlayAt("shrine_activate", transform.position + Vector3.up, 1f, 0f);
        Voice.Speak("ra_rest");
        if (!lit)
        {
            lit = true;
            flame.SetActive(true);
            flame.AddComponent<Flicker>();
            game.Say("The shrine of Ra lights up, healing you. You will wake here if you fall.", true);
            game.Banner("Shrine of Ra");
            game.State.score += 15;
        }
        else game.Say("The warm glow settles into the stone. You are healed.");
    }
}

// ----- Damage numbers -----

public static class Popups
{
    public struct Popup { public Vector3 position; public string text; public Color colour; public float time; }
    public static readonly List<Popup> Active = new List<Popup>();

    public static void Add(Vector3 position, string text, Color colour)
    {
        Active.Add(new Popup { position = position, text = text, colour = colour, time = Time.time });
        if (Active.Count > 30) Active.RemoveAt(0);
    }
}
