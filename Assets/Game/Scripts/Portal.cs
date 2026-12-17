// Portal.cs
// Behind every level's gate (Levels 1 to 5): a stair hall climbing four metres
// to a landing with a portal gateway. When the gate opens, the portal wakes
// (it glows and shimmers) and walking through it takes the explorer to the
// next level.
//
// The stair hall is built through the wall behind the gate. Layout.cs keeps
// that rock free, and WorldBuilder leaves an opening in the wall.

using UnityEngine;
using UnityEngine.Rendering;

public class Portal : MonoBehaviour
{
    public static Portal Current;
    public const float OpeningWidth = 4.4f, OpeningHeight = 5.8f;
    public const float Reach = 19f;           // How far the stair hall runs beyond the wall (for Layout.cs).
    const int Steps = 16;
    const float Rise = 0.25f, Run = 0.6f, HalfWidth = 2.2f, Ceiling = 11f;

    public Vector3 Centre;                      // Middle of the portal opening, at its floor.
    public Vector3 Foot;                        // The floor just inside the gate opening.
    public Vector3 StairBottom, StairTop;       // The first and last step (for the playtest's walk).
    static readonly int Flow = Shader.PropertyToID("_Flow");
    GameObject surface;
    Material mist;
    Light glow;
    bool open, entered, waitingForTrade;
    float clock;

    // The side of a room whose wall the stair hall goes through (the wall behind the gate).
    public static string SideFor(LevelData level, string roomId)
    {
        foreach (HotspotData hotspot in level.hotspots)
            if (hotspot.room == roomId && hotspot.kind == "gate")
                return hotspot.slot == "s" ? "south" : hotspot.slot == "e" ? "east" : hotspot.slot == "w" ? "west" : "north";
        return null;
    }

    public static void Build(RoomData room, string side, Transform parent)
    {
        Vector3 outward = Layout.Out(side);
        float inner = side == "north" || side == "south" ? room.depth / 2f : room.width / 2f;
        Transform root = Shapes.Root("Portal stair", parent, WorldBuilder.Center(room) + outward * inner).transform;
        root.rotation = Quaternion.LookRotation(outward);     // Local +Z runs up the stair, away from the room.
        Material stone = Art.Sandstone(new Vector2(2, 2)), floor = Art.Floor(new Vector2(2, 2)), dark = Art.DarkStone();
        Material carved = Art.Carving("glyphs_wall", new Vector2(4, 2)), ceiling = Art.Ceiling(new Vector2(3, 3));
        void Block(string name, Vector3 min, Vector3 max, Material material) =>
            Shapes.Part(PrimitiveType.Cube, name, root, (min + max) / 2f, max - min, material, true);

        float start = 1f;                                       // The outer face of the room wall.
        float stairEnd = start + Steps * Run, top = Steps * Rise, back = stairEnd + 7f;
        for (int i = 0; i < Steps; i++)
            Block("Step", new Vector3(-HalfWidth, -0.5f, start + i * Run), new Vector3(HalfWidth, Rise * (i + 1), start + (i + 1) * Run), floor);
        // The landing is wider than the stair, to hold the portal's pylons.
        const float Hall = 3.6f;
        Block("Landing", new Vector3(-Hall - 1f, -0.5f, stairEnd), new Vector3(Hall + 1f, top, back), floor);
        Block("Wall", new Vector3(-HalfWidth - 1f, -0.5f, start), new Vector3(-HalfWidth, Ceiling, stairEnd), carved);
        Block("Wall", new Vector3(HalfWidth, -0.5f, start), new Vector3(HalfWidth + 1f, Ceiling, stairEnd), carved);
        Block("Landing wall", new Vector3(-Hall - 1f, top, stairEnd), new Vector3(-Hall, Ceiling, back), carved);
        Block("Landing wall", new Vector3(Hall, top, stairEnd), new Vector3(Hall + 1f, Ceiling, back), carved);
        Block("Landing front", new Vector3(-Hall - 1f, top, stairEnd - 0.5f), new Vector3(-HalfWidth, Ceiling, stairEnd), carved);
        Block("Landing front", new Vector3(HalfWidth, top, stairEnd - 0.5f), new Vector3(Hall + 1f, Ceiling, stairEnd), carved);
        Block("Back wall", new Vector3(-Hall - 1f, -0.5f, back), new Vector3(Hall + 1f, Ceiling + 0.5f, back + 1f), dark);
        Block("Ceiling", new Vector3(-Hall - 1f, Ceiling, 0f), new Vector3(Hall + 1f, Ceiling + 0.5f, back), ceiling);
        if (room.height < Ceiling)      // The great halls (version 2.13) are taller than the stair: nothing to fill.
            Block("Over the gate", new Vector3(-HalfWidth - 1f, room.height, 0f), new Vector3(HalfWidth + 1f, Ceiling, start), stone);
        // Gold trim along the stair walls, rising with the steps.
        for (int i = 0; i < Steps; i += 4)
            foreach (float x in new[] { -HalfWidth + 0.03f, HalfWidth - 0.03f })
                Shapes.Part(PrimitiveType.Cube, "Trim", root, new Vector3(x, Rise * i + 1.2f, start + (i + 2) * Run), new Vector3(0.04f, 0.12f, Run * 4f), Art.Gold());

        // Torches up the stair.
        foreach (float z in new[] { start + 3f, start + 7f, stairEnd + 2f })
            foreach (float x in new[] { -HalfWidth + 0.2f, HalfWidth - 0.2f })
            {
                float h = Mathf.Min(top, Mathf.Max(0f, (z - start) / Run) * Rise) + 2.6f;
                GameObject torch = Shapes.Root("Stair torch", root, new Vector3(x * .87f, h, z));
                Atmosphere.PointLight(torch, new Color(1f, 0.6f, 0.3f), 8f, 3f, false);
                torch.AddComponent<Flicker>();
                Firelight.HangingBowl(torch.transform, Ceiling - h);
            }

        // The portal gateway on the landing, facing back down the stair.
        Vector3 portalSpot = new Vector3(0, top, back - 2.2f);
        GameObject gateway = Shapes.Root("Portal", root, portalSpot);
        gateway.transform.localRotation = Quaternion.Euler(0, 180f, 0);
        Portal portal = gateway.AddComponent<Portal>();
        GameObject model = Models.Spawn("portal_gate", gateway.transform, Vector3.zero);
        if (model == null)
        {
            // A simple gateway if the model is missing.
            Shapes.Part(PrimitiveType.Cube, "Pylon", gateway.transform, new Vector3(-2.1f, 2.6f, 0), new Vector3(1.2f, 5.2f, 1f), Art.Basalt(), true);
            Shapes.Part(PrimitiveType.Cube, "Pylon", gateway.transform, new Vector3(2.1f, 2.6f, 0), new Vector3(1.2f, 5.2f, 1f), Art.Basalt(), true);
            Shapes.Part(PrimitiveType.Cube, "Lintel", gateway.transform, new Vector3(0, 4.6f, 0), new Vector3(5.4f, 1f, 1.1f), Art.Gold(), true);
        }
        portal.BuildMist(model);
        portal.glow = Atmosphere.PointLight(new GameObject("Portal light"), new Color(.19f, .54f, 1f), 13f, 0f, false);
        portal.glow.transform.SetParent(gateway.transform, false);
        portal.glow.transform.localPosition = new Vector3(0, 1.96f, .85f);
        Atmosphere.LightLayers(portal.glow, Atmosphere.WorldLayer | Atmosphere.PartnerLayer);
        portal.Centre = gateway.transform.position;
        portal.Foot = root.TransformPoint(new Vector3(0, 0, -1.5f));
        portal.StairBottom = root.TransformPoint(new Vector3(0, 0, start - 0.2f));
        portal.StairTop = root.TransformPoint(new Vector3(0, top, stairEnd + 0.5f));
        Current = portal;
    }

    void BuildMist(GameObject model)
    {
        // Hide the model's opaque insert. Keep its carved ring and jambs.
        var insert = model ? Props.Child(model, "Surface") : null;
        if (insert) insert.SetActive(false);
        var shader = Resources.Load<Shader>("Materials/PortalMist");
        if (shader && shader.isSupported && Firelight.TryGetVolume(out var cube, out var eddies))
        {
            // The 3 x 4 metre opening holds a cloud that curls forward over
            // the sill. There is no collider, even when the camera is inside.
            surface = Shapes.Root("Swirling blue mist", transform, new Vector3(0, 2, -.1f));
            surface.transform.localScale = new Vector3(3.75f, 4.65f, 2.9f);
            mist = new Material(shader) { name = "Mist of the passage", hideFlags = HideFlags.DontSave };
            mist.SetTexture("_Eddies", eddies);
            mist.SetVector("_Size", surface.transform.localScale);
            surface.AddComponent<MeshFilter>().sharedMesh = cube;
            var renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mist;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }
        else
        {
            // Retain a visible destination if the driver cannot draw volumes.
            surface = insert ? insert : Shapes.Part(PrimitiveType.Cube, "Surface", transform,
                new Vector3(0, 2, 0), new Vector3(3, 4, .02f), Art.Basalt());
            foreach (Renderer part in surface.GetComponentsInChildren<Renderer>(true))
                part.sharedMaterial = Art.Glow(new Color(.12f, .44f, 1f), 2f);
        }
        surface.SetActive(false);
    }

    void OnDestroy()
    {
        if (mist) Destroy(mist);
        if (Current == this) Current = null;
    }

    // The gate has opened: the portal wakes.
    public void Open()
    {
        open = true;
        var game = GameController.Instance;
        game.Passage.Prepare(game);
        surface.SetActive(true);
        Sound.PlayAt("shrine_activate", Centre + Vector3.up * 2f, 1f, 0f);
        foreach (Interactable thing in FindObjectsByType<Interactable>())
            if (thing.kind == InteractKind.Hotspot && thing.hotspotId == "gate")
                foreach (Collider part in thing.GetComponents<Collider>()) part.enabled = false;   // The way through the gate is clear.
    }

    void Update()
    {
        if (!open) return;
        GameController game = GameController.Instance;
        clock += game && game.Passage.Departing ? Time.unscaledDeltaTime : Time.deltaTime;
        float strength = Mathf.SmoothStep(0, 1, clock / .85f);
        float pulse = .93f + .07f * Mathf.Sin(clock * 1.65f);
        if (glow) glow.intensity = Atmosphere.Brightness(3.8f * strength * pulse);
        if (mist && game)
        {
            float rush = game.Passage.WideShot ? Mathf.SmoothStep(0, 1, game.Passage.Age / 1.48f) : 0;
            // Navigation cue, visible even with ambient fog disabled.
            int samples = Settings.Current.preset == 0 ? 10 : Settings.Current.preset == 1 ? 14 : 22;
            mist.SetVector(Flow, new Vector4(clock, strength * pulse, rush, samples));
        }
        if (entered || game == null || game.Player == null || game.Paused) return;
        Vector3 offset = game.Player.transform.position - Centre;
        if (Mathf.Abs(offset.y) < 2f && new Vector2(offset.x, offset.z).magnitude < 1.4f)
        {
            if (waitingForTrade && PartnerTrade.Pending) return;
            entered = game.EnterPortal();
            waitingForTrade = !entered && PartnerTrade.Pending;
        }
        else waitingForTrade = false;
    }
}
