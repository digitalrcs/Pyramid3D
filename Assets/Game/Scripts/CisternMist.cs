using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// One continuous bank per floor elevation. A metre grid matches the layout
// planner, so corners and doorways share the same flowing noise as their rooms.
internal sealed class CisternMist : MonoBehaviour
{
    const float Height = .95f;
    // Cover a full sightline through two galleries and their connecting passage.
    // Integration still stops at the first opaque surface, with a fixed step budget.
    internal const float Radius = 58f;
    const float SettleSeconds = 8f;
    const int SamplesPerSecond = 16, HistorySize = 5 * SamplesPerSecond;
    static readonly int Explorer = Shader.PropertyToID("_Explorer");
    static readonly int Current = Shader.PropertyToID("_Current");
    static readonly int Centre = Shader.PropertyToID("_Centre");
    static readonly int Flow = Shader.PropertyToID("_Flow");
    Texture2D coverage, outflow;
    byte[] history;
    float fraction;
    int steadySamples = HistorySize;
    MeshRenderer surface, cascade;
    Material air, falling;
    Bounds area;
    Vector3 trailing;
    float moving, remaining, feed;

    internal static void Build(LevelData level, Transform parent)
    {
        var shader = Resources.Load<Shader>("Materials/CisternMist");
        if (!shader || !shader.isSupported || !Firelight.TryGetVolume(out var cube, out var noise)) return;

        var floors = new Dictionary<float, Dictionary<Vector2Int, byte>>();
        var hazards = new HashSet<string>();
        foreach (var trap in level.traps)
            if (!string.IsNullOrEmpty(trap.room)) hazards.Add(trap.room);

        Dictionary<Vector2Int, byte> Floor(float y)
        {
            if (!floors.TryGetValue(y, out var cells))
                floors[y] = cells = new Dictionary<Vector2Int, byte>();
            return cells;
        }

        // Leave trap rooms, the starting camp, shrines and boss arena clear.
        // Keep side chambers thinner than the two rooms with active sources.
        foreach (var room in level.rooms)
        {
            if (hazards.Contains(room.id)) continue;
            bool source = (level.number == 1 && room.id == "east") || (level.number == 2 && room.id == "west");
            byte amount = (byte)(source ? 255 : room.id switch
            {
                "gallery" when level.number == 5 => 76, // Keep the guardian visible as she slips away.
                "hub" or "gallery" => 182,
                "west" or "east" => 203,
                "x-store" when room.floor < -4 => 32, // Reveal the reflected water and its ripples.
                "study" or "x-store" or "x-chamber" => 173,
                _ => 0
            });
            if (amount == 0) continue;
            var cells = Floor(room.floor);
            var half = new Vector3(room.width, 0, room.depth) * .5f;
            var centre = WorldBuilder.Center(room);
            var min = Layout.Cell(centre - half);
            var end = Layout.Cell(centre + half);
            for (int x = min.x; x < end.x; x++)
                for (int z = min.y; z < end.y; z++)
                    cells[new Vector2Int(x, z)] = amount;
        }
        foreach (var route in Layout.Routes)
        {
            // Special stretches contain traps, seals or shafts. Skip the entire
            // flight of stairs too, including the landings at either end.
            if (route.straight || route.a == null || route.b == null || route.a.face.y != route.b.face.y) continue;
            var cells = Floor(route.a.face.y);
            const byte hall = 209;
            foreach (var cell in route.floor.Keys) cells[cell] = hall;
            // Layout leaves the wall thickness to the room mesh. Join the two
            // fields across just the open width, never through the adjacent rock.
            void Threshold(Door door)
            {
                var middle = door.face - door.outward * (Layout.WallThickness * .5f);
                var across = Vector3.Cross(door.outward, Vector3.up);
                int half = Mathf.FloorToInt(WorldBuilder.DoorWidth * .5f);
                for (int i = -half; i <= half; i++)
                {
                    cells[Layout.Cell(middle + across * i)] = hall;
                    // Spill a few curling fingers through an otherwise sharp, dry
                    // threshold. Do not add mist to hazards, pits or the stair itself.
                    var room = LevelLoader.FindRoom(level, door.room);
                    if (room == null || hazards.Contains(door.room) || room.floor != door.face.y) continue;
                    var edge = door.face - door.outward * Layout.WallThickness;
                    float spread = 4.8f - .46f * Mathf.Abs(i) + .42f * Mathf.Sin(2.7f * i + edge.x + edge.z);
                    for (int d = 0; d < 6; d++)
                    {
                        Vector3 point = edge + across * i - door.outward * (d + .5f);
                        if (!GameController.InsideRoom(room, point)) break;
                        Vector2Int k = Layout.Cell(point);
                        byte fade = (byte)Mathf.RoundToInt(hall * Mathf.SmoothStep(1f, 0f, (d + .5f) / spread));
                        if (fade > 0 && (!cells.TryGetValue(k, out var old) || fade > old)) cells[k] = fade;
                    }
                }
            }
            Threshold(route.a);
            Threshold(route.b);
        }

        foreach (var pair in floors)
        {
            if (pair.Value.Count == 0) continue;
            var root = Shapes.Root("Low mist", parent, Vector3.up * pair.Key);
            var mist = root.AddComponent<CisternMist>();
            mist.remaining = Settings.Current.volumetricFog ? 1f : 0f;
            mist.feed = mist.remaining;
            mist.air = new Material(shader) { name = "Cold air", hideFlags = HideFlags.DontSave };
            mist.air.SetTexture("_Eddies", noise);
            mist.MapFloor(pair.Value);
            mist.surface = mist.Volume("Ground mist", cube, mist.air,
                Vector3.up * (Height * .5f), new Vector3(2 * Radius, Height, 2 * Radius));
            if (level.number == 1)
                foreach (var spot in level.hotspots)
                    if (spot.kind == "cistern")
                    {
                        var room = LevelLoader.FindRoom(level, spot.room);
                        if (room.floor == pair.Key) mist.Springs(room, WorldBuilder.SlotOffset(room, spot.slot));
                    }
            if (level.number == 2)
            {
                var room = LevelLoader.FindRoom(level, "west"); // Sluice works
                if (room != null && room.floor == pair.Key && !room.lit) mist.Waterfall(room, cube);
            }
        }
    }

    // A single low, depth-clipped volume per treated place. The red
    // channel holds the perimeter, green holds its weighted floor height
    // so drifting vapour follows steps instead of hovering over a landing.
    bool natron;
    float arrived;
    internal static void NatronBank(Transform parent, Dictionary<Vector2Int, float> tiles)
    {
        if (tiles.Count == 0) return;
        var shader = Resources.Load<Shader>("Materials/CisternMist");
        if (!shader || !shader.isSupported || !Firelight.TryGetVolume(out var cube, out var noise)) return;

        var min = new Vector2Int(int.MaxValue, int.MaxValue);
        var max = new Vector2Int(int.MinValue, int.MinValue);
        float low = float.MaxValue, high = float.MinValue;
        foreach (var cell in tiles)
        {
            min = Vector2Int.Min(min, cell.Key);
            max = Vector2Int.Max(max, cell.Key);
            low = Mathf.Min(low, cell.Value);
            high = Mathf.Max(high, cell.Value);
        }
        min -= Vector2Int.one;
        var size = max - min + 2 * Vector2Int.one;
        var plan = new Color[size.x * size.y];
        var sides = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
        foreach (var cell in tiles)
        {
            float weight = 0;
            foreach (var side in sides)
            {
                if (!tiles.ContainsKey(cell.Key + side)) { weight = 1; break; }
                if (!tiles.ContainsKey(cell.Key + 2 * side)) weight = .10f;
            }
            var p = cell.Key - min;
            plan[p.y * size.x + p.x] = new Color(weight, weight * (cell.Value - low), 0, 0);
        }
        var centre = new Vector3(min.x + .5f * size.x, (low + high) * .5f + .39f, min.y + .5f * size.y);
        var boxSize = new Vector3(size.x, high - low + .88f, size.y);
        var root = Shapes.Root("Natron perimeter", parent, Vector3.zero);
        var mist = root.AddComponent<CisternMist>();
        mist.natron = true;
        mist.arrived = Time.time;
        mist.area = new Bounds(centre, boxSize);
        mist.coverage = new Texture2D(size.x, size.y, TextureFormat.RGHalf, false, true)
        {
            name = "Incense along the walls", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        mist.coverage.SetPixels(plan);
        mist.coverage.Apply(false, true);
        mist.air = new Material(shader) { name = "Green incense", hideFlags = HideFlags.DontSave };
        mist.air.SetTexture("_Eddies", noise);
        mist.air.SetTexture("_Coverage", mist.coverage);
        mist.air.SetVector("_Map", new Vector4(min.x, min.y, 1f / size.x, 1f / size.y));
        mist.air.SetVector("_Natron", new Vector4(1, low, 0, 0));
        mist.surface = mist.Volume("Repellent", cube, mist.air, centre, boxSize);
    }

    void ShowNatron(GameController game, PlayerController explorer)
    {
        // This is a gameplay marker even with ambient mist disabled.
        bool show = explorer && !game.TitleOpen && area.SqrDistance(explorer.transform.position) < 34 * 34;
        if (surface.enabled != show) surface.enabled = show;
        if (!show) return;
        air.SetVector(Current, new Vector4(Mathf.SmoothStep(0, 1, Time.time - arrived), 0,
            Time.time, Settings.Current.preset <= 1 ? 14 : 24));
    }

    void MapFloor(Dictionary<Vector2Int, byte> cells)
    {
        // A dry border on every side makes bilinear filtering fade to zero
        // against rock, even if a shuffled corridor touches the edge of the map.
        Vector2Int min = new(int.MaxValue, int.MaxValue), max = new(int.MinValue, int.MinValue);
        foreach (var cell in cells.Keys)
        {
            min = Vector2Int.Min(min, cell);
            max = Vector2Int.Max(max, cell);
        }
        min -= Vector2Int.one;
        var size = max - min + Vector2Int.one * 2;
        var pixels = new byte[size.x * size.y];
        foreach (var pair in cells)
        {
            var c = pair.Key - min;
            pixels[c.y * size.x + c.x] = pair.Value;
        }
        coverage = new Texture2D(size.x, size.y, TextureFormat.R8, false, true)
        {
            name = "Mist floor plan", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        coverage.LoadRawTextureData(pixels);
        coverage.Apply(false, false);
        air.SetTexture("_Coverage", coverage);
        air.SetVector("_Map", new Vector4(min.x, min.y, 1f / size.x, 1f / size.y));
        area = new Bounds(transform.position + new Vector3(min.x + size.x * .5f, 0, min.y + size.y * .5f),
            new Vector3(size.x, Height, size.y));
    }

    void Springs(RoomData room, Vector3 basin)
    {
        var c = WorldBuilder.Center(room) - transform.position;
        air.SetVector("_Basin", new Vector4(c.x + basin.x, c.z + basin.z, 1.5f, .5f));
        Vector4 Pair(Vector3 a, Vector3 b, float turn)
        {
            MistVent.Build(transform, a, turn);
            MistVent.Build(transform, b, turn + 25);
            return new Vector4(a.x, a.z, b.x, b.z);
        }
        air.SetVector("_VentsA", Pair(c + new Vector3(-1.92f, 0, -.78f), c + new Vector3(1.55f, 0, -1.38f), 15));
        air.SetVector("_VentsB", Pair(c + new Vector3(-1.04f, 0, 1.85f), c + new Vector3(1.98f, 0, .81f), -22));
    }

    void Waterfall(RoomData room, Mesh cube)
    {
        var centre = WorldBuilder.Center(room) - transform.position;
        CeilingVent.Build(transform, centre + Vector3.up * room.height);
        float h = room.height - .13f;
        air.SetVector("_Outlet", new Vector4(centre.x, centre.z, h, 0));
        falling = new Material(air) { name = "Falling mist", hideFlags = HideFlags.DontSave };
        falling.SetVector("_Outlet", new Vector4(centre.x, centre.z, h, 1));
        history = new byte[HistorySize];
        if (feed > 0) System.Array.Fill(history, byte.MaxValue);
        outflow = new Texture2D(HistorySize, 1, TextureFormat.R8, false, true)
        {
            name = "Ceiling vent history", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        outflow.SetPixelData(history, 0);
        outflow.Apply(false, false);
        falling.SetTexture("_Outflow", outflow);
        cascade = Volume("Falling mist", cube, falling, centre + Vector3.up * (.5f * h), new Vector3(3.4f, h, 3.4f));
    }

    // Sample the valve in simulation time. The shader reads further back
    // in this history the further a puff has travelled. Closing and reopening
    // can leave a gap in the stream, but can never reverse its direction.
    bool AdvanceVent(bool supply)
    {
        fraction += Time.deltaTime * SamplesPerSecond;
        int target = supply ? 255 : 0;
        bool changed = false;
        while (fraction >= 1)
        {
            fraction--;
            if (steadySamples == HistorySize && history[0] == target) continue;
            System.Array.Copy(history, 0, history, 1, HistorySize - 1);
            history[0] = (byte)Mathf.MoveTowards(history[0], target, 32);
            steadySamples = history[0] == history[1] ? steadySamples + 1 : 1;
            changed = true;
        }
        if (changed)
        {
            outflow.SetPixelData(history, 0);
            outflow.Apply(false, false);
        }
        // At this seven-metre ceiling, vapour reaches knee height in three
        // seconds. Don't replenish the bank before the plume arrives.
        int landing = 3 * SamplesPerSecond;
        feed = Mathf.Lerp(history[landing], history[landing - 1], fraction) / 255f;
        return steadySamples < HistorySize || history[0] != 0;
    }

    MeshRenderer Volume(string label, Mesh cube, Material mat, Vector3 centre, Vector3 size)
    {
        mat.SetVector("_Size", size);
        mat.SetVector(Centre, centre);
        var box = Shapes.Root(label, transform, centre);
        box.transform.localScale = size;
        box.AddComponent<MeshFilter>().sharedMesh = cube;
        var renderer = box.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        renderer.enabled = false;
        return renderer;
    }

    void LateUpdate()
    {
        var game = GameController.Instance;
        var player = game ? game.Player : null;
        if (natron) { ShowNatron(game, player); return; }
        // Opening the graphics menu must not consume the fade while paused.
        bool supply = Settings.Current.volumetricFog;
        bool inFlight = cascade && AdvanceVent(supply);
        if (!cascade) feed = Mathf.MoveTowards(feed, supply ? 1 : 0, Time.deltaTime / 1.2f);
        if (!supply) remaining = Mathf.MoveTowards(remaining, 0, Time.deltaTime / SettleSeconds);
        else if (!cascade || feed > 0) remaining = Mathf.MoveTowards(remaining, 1, Time.deltaTime * feed / 2);
        bool show = player && !game.TitleOpen && (remaining > 0 || inFlight)
            && area.SqrDistance(player.transform.position) < Radius * Radius;
        bool ground = show && remaining > 0;
        if (surface.enabled != ground)
        {
            surface.enabled = ground;
            moving = 0;
            if (ground) trailing = player.transform.position;
        }
        if (cascade) cascade.enabled = show && inFlight
            && cascade.bounds.SqrDistance(player.transform.position) < Radius * Radius;
        if (!show) return;

        // Only the integration box follows the camera. The map, eddies and
        // sources stay fixed to the stone, with distance fade inside the box.
        var feet = player.transform.position;
        var centre = new Vector3(feet.x, Height * .5f, feet.z);
        surface.transform.localPosition = centre;
        air.SetVector(Centre, centre);
        if ((feet - trailing).sqrMagnitude > 6.25f) trailing = feet;
        trailing = Vector3.Lerp(trailing, feet, 1 - Mathf.Exp(-3.6f * Time.deltaTime));
        var wake = trailing - feet;
        moving = Mathf.Lerp(moving, Mathf.Clamp01(wake.magnitude * 2.6f), 1 - Mathf.Exp(-4 * Time.deltaTime));
        bool lit = game.State.lampOn && game.State.Has("lamp");
        var explorer = new Vector4(feet.x, feet.z, lit ? 1 : 0, moving);
        var current = new Vector4(wake.x, wake.z, Time.time, Settings.Current.preset == 1 ? 14 : 24);
        var flow = new Vector4(Mathf.SmoothStep(0, 1, remaining), feed,
            (.5f - fraction) / HistorySize, (float)SamplesPerSecond / HistorySize);
        air.SetVector(Flow, flow);
        air.SetVector(Explorer, explorer);
        air.SetVector(Current, current);
        if (cascade && cascade.enabled)
        {
            falling.SetVector(Flow, flow);
            falling.SetVector(Explorer, explorer);
            falling.SetVector(Current, current);
        }
    }

    void OnDestroy()
    {
        if (coverage) Destroy(coverage);
        if (outflow) Destroy(outflow);
        if (air) Destroy(air);
        if (falling) Destroy(falling);
    }
}
