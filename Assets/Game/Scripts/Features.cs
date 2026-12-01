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
        (level != null && System.Array.IndexOf(level.relics, item) >= 0);

    // Copies the item's model, lifts and spins it with a burst of light, then lets it fade.
    public static void Play(GameObject source, string item, LevelData level)
    {
        bool important = IsImportant(item, level);
        bool coin = item.StartsWith("gold coin");
        bool weapon = Weapons.FromItem(item) != null || item == "shield";
        Sound.Play(important ? "find_important" : coin ? "find_coin" : weapon ? "find_weapon" : "find_small", important ? 1f : 0.8f, 0.03f);
        if (important) GameController.Instance.Banner(WorldBuilder.Capitalise(item));

        GameObject copy = Instantiate(source, source.transform.position, source.transform.rotation);
        foreach (Collider part in copy.GetComponentsInChildren<Collider>()) Destroy(part);
        foreach (MonoBehaviour behaviour in copy.GetComponentsInChildren<MonoBehaviour>()) Destroy(behaviour);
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

// ----- Clay jars -----

public class Breakable : MonoBehaviour
{
    bool broken;

    public void Break(Vector3 from)
    {
        if (broken) return;
        broken = true;
        Vector3 at = transform.position;
        Sound.PlayAt("jar_break", at + Vector3.up * 0.5f, 0.9f, 0.1f);
        Material clay = Art.Named("clay");
        for (int i = 0; i < 8; i++)
        {
            GameObject shard = Shapes.Part(PrimitiveType.Cube, "Shard", null, at + new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.2f, 0.8f), Random.Range(-0.2f, 0.2f)),
                new Vector3(Random.Range(0.06f, 0.16f), 0.03f, Random.Range(0.06f, 0.14f)), clay, true);
            Rigidbody body = shard.AddComponent<Rigidbody>();
            body.mass = 0.2f;
            Vector3 away = (shard.transform.position - from).normalized;
            body.linearVelocity = (away + Vector3.up) * Random.Range(1.5f, 3.5f);
            body.angularVelocity = Random.insideUnitSphere * 10f;
            Destroy(shard, 6f);
        }
        Loot(at);
        Destroy(gameObject);
    }

    // About one jar in three hides something.
    static void Loot(Vector3 at)
    {
        GameController game = GameController.Instance;
        int roll = Random.Range(0, 100);
        if (roll < 18)
        {
            game.State.health = Mathf.Min(game.State.maxHealth, game.State.health + 15f);
            game.Say("The clay jar breaks, revealing healing herbs. (+15 health)");
            Sound.Play("find_small", 0.7f, 0.05f);
        }
        else if (roll < 28 && game.State.weapons.Contains("bow"))
        {
            game.State.arrows += 4;
            game.Say("Cracked shards spill a bundle of arrows. (+4 arrows)");
            Sound.Play("find_small", 0.7f, 0.05f);
        }
        else if (roll < 38)
        {
            game.State.score += 25;
            game.Say("A broken jar exposes a small gold trinket. (+25 score)");
            Sound.Play("find_coin", 0.7f, 0.05f);
        }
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
        shrine.flame = Shapes.Part(PrimitiveType.Sphere, "Flame", root.transform, new Vector3(0, 1.45f, 0), new Vector3(0.35f, 0.5f, 0.35f), Art.Glow(new Color(1f, 0.6f, 0.2f), 6f));
        shrine.flame.SetActive(false);
        shrine.glow = Atmosphere.PointLight(shrine.flame, new Color(1f, 0.65f, 0.3f), 9f, 30f, false);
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
