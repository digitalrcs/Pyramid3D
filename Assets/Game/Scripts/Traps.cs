// Traps.cs
// The pyramid's defences. Each trap is described in the level file and built
// here; a Trap component then runs it.
//   spikes   - a floor plate whose bronze spikes shoot up on a rhythm.
//   firejet  - a cobra-headed vent that roars with flame, then falls quiet.
//   darts    - a pressure plate in a corridor; step on it and darts fly from the wall.
//   boulder  - entering the long corridor sets a great stone rolling toward you.
//   floor    - cracked tiles over a shaft; they crumble a moment after you step on them.
// Each trap gives a warning (a rattle, a hiss, a click, a rumble, a crack) so a
// careful explorer can time a run past it or dodge.

using System.Collections.Generic;
using UnityEngine;

public class Trap : MonoBehaviour
{
    public string kind;
    public float strength = 1f;
    public Vector3 along;          // Corridor direction (darts, boulder).
    public Vector3 across;         // Corridor sideways direction (darts).
    public float length;           // Corridor length (boulder).

    Transform moving;              // Spikes, flame, or boulder.
    Light glow;
    AudioSource loop;
    float timer;
    float damageCooldown;
    int phase;                     // Meaning depends on the kind.
    readonly List<Tile> tiles = new List<Tile>();

    class Tile { public Transform transform; public Vector3 home; public float crack = -1f; public float down = -1f; }

    // ----- Building -----

    public static void Build(TrapData data, LevelData level, Transform parent)
    {
        if (!string.IsNullOrEmpty(data.room))
        {
            RoomData room = LevelLoader.FindRoom(level, data.room);
            if (room == null) return;
            Vector3 centre = WorldBuilder.Center(room);
            if (data.kind == "spikes") Spikes(centre, parent, level.mummyStrength);
            if (data.kind == "firejet") FireJet(centre, parent, level.mummyStrength);
            return;
        }
        if (!WorldBuilder.CorridorSpan(level, data.from, data.to, out Vector3 start, out Vector3 end)) return;
        if (data.kind == "darts") Darts(start, end, parent, level.mummyStrength);
        if (data.kind == "boulder") Boulder(start, end, parent, level.mummyStrength);
        if (data.kind == "floor") CollapsingFloor(start, end, parent);
    }

    static Trap Make(string kind, Vector3 position, Transform parent, float strength)
    {
        GameObject root = Shapes.Root("Trap " + kind, parent, position);
        Trap trap = root.AddComponent<Trap>();
        trap.kind = kind;
        trap.strength = strength;
        trap.timer = Random.Range(0f, 2f);
        return trap;
    }

    static void Spikes(Vector3 centre, Transform parent, float strength)
    {
        Trap trap = Make("spikes", centre, parent, strength);
        GameObject model = Models.Spawn("trap_spikes", trap.transform, Vector3.zero);
        Transform spikes = model != null ? model.transform.Find("Spikes") : null;
        if (spikes == null)
        {
            Shapes.Part(PrimitiveType.Cube, "Plate", trap.transform, new Vector3(0, 0.03f, 0), new Vector3(2.5f, 0.06f, 2.5f), Art.Stone());
            spikes = Shapes.Root("Spikes", trap.transform, Vector3.zero).transform;
            for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                    Shapes.Part(PrimitiveType.Cylinder, "Spike", spikes, new Vector3(x * 0.33f, 0.2f, z * 0.33f), new Vector3(0.06f, 0.2f, 0.06f), Art.Bronze());
        }
        trap.moving = spikes;
        spikes.localPosition = Vector3.down * 0.45f;
        WarnLabel(trap.transform);
    }

    static void FireJet(Vector3 centre, Transform parent, float strength)
    {
        Trap trap = Make("firejet", centre, parent, strength);
        if (Models.Spawn("trap_firejet", trap.transform, Vector3.zero, 1f) == null)
            Shapes.Part(PrimitiveType.Cylinder, "Vent", trap.transform, new Vector3(0, 0.15f, 0), new Vector3(0.7f, 0.15f, 0.7f), Art.Bronze());
        GameObject column = Firelight.Plume(trap.transform, new Vector3(0, .19f, 0), 1.42f, 3.54f, .96f, 1.9f, 50);
        column.SetActive(false);
        trap.moving = column.transform;
        GameObject light = Shapes.Root("Fire light", trap.transform, new Vector3(0, 1.8f, 0));
        trap.glow = Atmosphere.PointLight(light, new Color(1f, 0.5f, 0.15f), 10f, 0f, false);
        trap.loop = trap.gameObject.AddComponent<AudioSource>();
        trap.loop.playOnAwake = false;
        trap.loop.clip = Resources.Load<AudioClip>("Sounds/fire_loop");
        trap.loop.loop = true;
        trap.loop.spatialBlend = 1f;
        trap.loop.maxDistance = 20f;
        trap.loop.rolloffMode = AudioRolloffMode.Linear;
    }

    static void Darts(Vector3 start, Vector3 end, Transform parent, float strength)
    {
        Vector3 along = (end - start).normalized;
        Vector3 across = new Vector3(along.z, 0, -along.x);
        Vector3 middle = (start + end) / 2f;
        Trap trap = Make("darts", middle, parent, strength);
        trap.along = along;
        trap.across = across;
        if (Models.Spawn("trap_pressure_plate", trap.transform, new Vector3(0, 0.0f, 0)) == null)
            Shapes.Part(PrimitiveType.Cube, "Plate", trap.transform, new Vector3(0, 0.03f, 0), new Vector3(0.9f, 0.06f, 0.9f), Art.Gold());
        // The dart wall sits on one side of the corridor, facing across it.
        GameObject wall = Shapes.Root("Dart wall", trap.transform, across * 1.35f);
        wall.transform.rotation = Quaternion.LookRotation(-across);
        if (Models.Spawn("trap_dart_wall", wall.transform, Vector3.zero, 0.9f) == null)
            Shapes.Part(PrimitiveType.Cube, "Panel", wall.transform, new Vector3(0, 1.2f, 0), new Vector3(2.4f, 2.4f, 0.2f), Art.Sandstone(Vector2.one));
    }

    static void Boulder(Vector3 start, Vector3 end, Transform parent, float strength)
    {
        Trap trap = Make("boulder", start, parent, strength);
        trap.along = (end - start).normalized;
        trap.length = Vector3.Distance(start, end);
        GameObject boulder = Models.Spawn("trap_boulder", trap.transform, Vector3.zero, 0.75f);
        if (boulder == null) boulder = Shapes.Part(PrimitiveType.Sphere, "Boulder", trap.transform, Vector3.zero, Vector3.one * 1.6f, Art.Sandstone(Vector2.one));
        GameObject holder = Shapes.Root("Rolling stone", trap.transform, Vector3.zero);
        boulder.transform.SetParent(holder.transform, false);
        holder.SetActive(false);
        trap.moving = holder.transform;
        // A moving emitter on the root used to move the entire trap along
        // with its child. Keep the corridor origin fixed between runs.
        trap.loop = holder.AddComponent<AudioSource>();
        trap.loop.playOnAwake = false;
        trap.loop.clip = Resources.Load<AudioClip>("Sounds/boulder_roll");
        trap.loop.loop = true;
        trap.loop.spatialBlend = 1f;
        trap.loop.dopplerLevel = .3f;
        trap.loop.maxDistance = 34f;
        trap.loop.rolloffMode = AudioRolloffMode.Linear;
    }

    static void CollapsingFloor(Vector3 start, Vector3 end, Transform parent)
    {
        Vector3 along = (end - start).normalized;
        Vector3 across = new Vector3(along.z, 0, -along.x);
        Vector3 middle = (start + end) / 2f;
        Trap trap = Make("floor", middle, parent, 1f);
        // Four rows of three tiles cover the 4 m shaft cut in this corridor.
        for (int row = 0; row < 4; row++)
            for (int col = -1; col <= 1; col++)
            {
                Vector3 position = middle + along * (row - 1.5f) + across * col + Vector3.down * 0.125f;
                GameObject tile = Models.Spawn("trap_floor_tile", trap.transform, Vector3.zero);
                GameObject holder = Shapes.Root("Tile", trap.transform, Vector3.zero);
                holder.transform.position = position;
                if (tile != null) { tile.transform.SetParent(holder.transform, false); tile.transform.localPosition = Vector3.down * 0.125f; }
                else Shapes.Part(PrimitiveType.Cube, "Stone", holder.transform, Vector3.zero, new Vector3(0.98f, 0.25f, 0.98f), Art.Floor(Vector2.one));
                BoxCollider collider = holder.AddComponent<BoxCollider>();
                collider.size = new Vector3(0.98f, 0.25f, 0.98f);
                trap.tiles.Add(new Tile { transform = holder.transform, home = position });
            }
    }

    // A small row of gold warning glyphs beside floor traps.
    static void WarnLabel(Transform parent)
    {
        Shapes.Part(PrimitiveType.Cube, "Warning", parent, new Vector3(0, 0.07f, -1.35f), new Vector3(1.6f, 0.02f, 0.08f), Art.Glow(new Color(0.9f, 0.4f, 0.1f), 1.2f));
    }

    // ----- Running -----

    void Update()
    {
        GameController game = GameController.Instance;
        if (loop) loop.volume = game && !game.Paused ? Sound.Effects * .72f : 0;
        if (game == null || game.Player == null || game.Paused) return;
        damageCooldown -= Time.deltaTime;
        Vector3 player = game.Player.transform.position;
        switch (kind)
        {
            case "spikes": RunSpikes(game, player); break;
            case "firejet": RunFire(game, player); break;
            case "darts": RunDarts(game, player); break;
            case "boulder": RunBoulder(game, player); break;
            case "floor": RunFloor(game, player); break;
        }
    }

    bool Near(Vector3 player, Vector3 point, float halfSize, float height = 2f)
    {
        return Mathf.Abs(player.x - point.x) < halfSize && Mathf.Abs(player.z - point.z) < halfSize && player.y < point.y + height && player.y > point.y - 1f;
    }

    void Hurt(GameController game, float damage, Vector3 from, bool blockable)
    {
        if (damageCooldown > 0f) return;
        damageCooldown = 0.8f;
        game.Player.ReceiveHit(damage * strength, from, !blockable, null);
    }

    // Down 2.6 s, rattling 0.6 s, up 1.2 s.
    void RunSpikes(GameController game, Vector3 player)
    {
        timer += Time.deltaTime;
        float down = 2.6f, warn = 0.6f, up = 1.2f;
        float t = timer % (down + warn + up);
        float height;
        if (t < down) height = -0.45f;
        else if (t < down + warn) height = -0.4f + Mathf.Sin(t * 60f) * 0.02f;
        else height = 0f;
        if (t >= down + warn && phase != 1) { phase = 1; Sound.PlayAt("spikes_out", transform.position, 0.9f, 0.1f); }
        if (t < down) phase = 0;
        moving.localPosition = Vector3.up * Mathf.MoveTowards(moving.localPosition.y, height, Time.deltaTime * 6f);
        if (phase == 1 && Near(player, transform.position, 1.25f)) Hurt(game, 18f, player + Vector3.down, false);
    }

    // Quiet 2.8 s, hissing 0.5 s, burning 2.2 s.
    void RunFire(GameController game, Vector3 player)
    {
        timer += Time.deltaTime;
        float quiet = 2.8f, hiss = 0.5f, burn = 2.2f;
        float t = timer % (quiet + hiss + burn);
        bool burning = t >= quiet + hiss;
        moving.gameObject.SetActive(burning || (t >= quiet && Mathf.Sin(t * 50f) > 0.6f));
        if (burning)
        {
            moving.localScale = Vector3.one;
            glow.intensity = Atmosphere.Brightness(8.7f + Mathf.PerlinNoise(Time.time * 9f, 0) * 3);
            if (!loop.isPlaying && loop.clip != null && !Sound.Muted) loop.Play();
            if (Near(player, transform.position, 1.1f, 3.5f)) Hurt(game, 12f, transform.position, false);
        }
        else
        {
            moving.localScale = new Vector3(.35f, .19f, .35f);
            glow.intensity = Atmosphere.Brightness(t >= quiet ? 1.4f : 0f);
            if (loop.isPlaying) loop.Stop();
        }
    }

    // Step on the plate: a click, then three darts fly across the corridor.
    void RunDarts(GameController game, Vector3 player)
    {
        timer -= Time.deltaTime;
        if (phase == 1 && timer <= 0f)
        {
            phase = 2;
            timer = 2.5f;
            Vector3 wall = transform.position + across * 1.2f;
            foreach (float height in new[] { 0.9f, 1.3f, 1.7f })
                Projectile.Launch(Projectile.Kind.Dart, wall + Vector3.up * height + along * Random.Range(-0.3f, 0.3f), -across * 18f, 12f * strength, false);
            Sound.PlayAt("dart_shoot", wall + Vector3.up * 1.3f, 1f, 0.1f);
            return;
        }
        if (phase == 2 && timer <= 0f) phase = 0;
        if (phase == 0 && Near(player, transform.position, 0.55f))
        {
            phase = 1;
            timer = 0.35f;
            Sound.PlayAt("pressure_plate", transform.position, 1f, 0.05f);
        }
    }

    // Walk a few metres into the corridor and the stone starts rolling from the far end.
    void RunBoulder(GameController game, Vector3 player)
    {
        timer -= Time.deltaTime;
        Vector3 offset = player - transform.position;
        float into = Vector3.Dot(offset, along);
        float side = Vector3.Dot(offset, new Vector3(along.z, 0, -along.x));
        if (phase == 0 && timer <= 0f && into > 3f && into < 9f && Mathf.Abs(side) < 2f && offset.y > -1.5f && offset.y < 3f)
        {
            phase = 1;
            moving.gameObject.SetActive(true);
            moving.position = transform.position + along * (length - 1.2f) + Vector3.up * 0.9f;
            if (loop.clip != null && !Sound.Muted) loop.Play();
            game.Say("A deep rumble... something is rolling toward you!", true);
            game.Shake(0.2f);
        }
        if (phase != 1) return;
        moving.position -= along * 6.5f * Time.deltaTime;
        moving.Rotate(Vector3.Cross(Vector3.up, -along), 6.5f / 0.9f * Mathf.Rad2Deg * Time.deltaTime, Space.World);
        Vector3 gap = player - moving.position;
        bool atHeight = gap.y > -2.2f && gap.y < 1.6f;
        gap.y = 0;
        if (gap.sqrMagnitude < 1.4f * 1.4f && atHeight)
        {
            Hurt(game, 35f, moving.position, false);
        }
        if (Vector3.Dot(moving.position - transform.position, along) < -0.5f)
        {
            // It rolls out into the room and crumbles.
            phase = 0;
            timer = 14f;
            loop.Stop();
            moving.gameObject.SetActive(false);
            Sound.PlayAt("floor_crack", moving.position, 1f, 0.05f);
            game.Shake(0.3f);
        }
    }

#if PYRAMID_QA
    internal static Trap CheckRoll(Transform parent, Vector3 start)
    {
        Boulder(start, start + Vector3.forward * 14, parent, 1f);
        var trap = parent.GetComponentInChildren<Trap>();
        trap.timer = 0f;
        return trap;
    }
    internal bool Rolling => phase == 1 && moving.gameObject.activeSelf && loop.transform == moving;
    internal bool ResetRoll => phase == 0 && !moving.gameObject.activeSelf && timer > 0f && !loop.isPlaying;
#endif

    // Tiles crack 0.45 s after being stepped on, fall, and return after 6 s.
    void RunFloor(GameController game, Vector3 player)
    {
        foreach (Tile tile in tiles)
        {
            if (tile.down >= 0f)
            {
                tile.down += Time.deltaTime;
                if (tile.down < 2f) tile.transform.position += Vector3.down * 9f * Time.deltaTime * tile.down;
                if (tile.down > 6f && !Near(player, tile.home, 0.6f))
                {
                    tile.down = -1f;
                    tile.transform.position = tile.home;
                    tile.transform.GetComponent<Collider>().enabled = true;
                }
                continue;
            }
            if (tile.crack >= 0f)
            {
                tile.crack += Time.deltaTime;
                tile.transform.position = tile.home + Random.insideUnitSphere * 0.02f;
                if (tile.crack > 0.45f)
                {
                    tile.crack = -1f;
                    tile.down = 0f;
                    tile.transform.GetComponent<Collider>().enabled = false;
                }
                continue;
            }
            if (Near(player, tile.home, 0.55f, 1f))
            {
                tile.crack = 0f;
                Sound.PlayAt("floor_crack", tile.home, 0.8f, 0.15f);
            }
        }
    }
}
