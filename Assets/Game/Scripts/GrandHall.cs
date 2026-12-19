// GrandHall.cs
// The gate halls of Anubis and the final throne room.
//
// What the hall holds (all built from simple shapes and the game's own carvings):
//   - Two rows of colossal carved columns with lotus capitals and painted bands, carrying
//     carved beams under a blue, starred ceiling crossed by gold beams.
//   - Three registers of carvings on every wall: the gold relief frieze (from WorldBuilder),
//     a painted band of hieroglyphs, and two more relief friezes high above.
//   - Two colossal jackal shrines flanking the gate (or the five niches), a winged sun disk
//     over it, and a low stepped dais where Anubis rises (see Mummy.Seal and Emerge).
//   - Cover to hide behind: low carved walls, fallen column drums, broken column stumps,
//     tumbled blocks and sarcophagi. Each one blocks enemies and arrows alike.
//   - Fire bowls along the nave. Only a few cast shadows, and only on Medium and above
//     (Atmosphere.cs decides), so the Low preset stays quick on laptop graphics.
// The enlarged final court has six pairs of columns, an obelisk entrance, a gilded
// processional walk and high wall scenes. Earlier layouts keep their old footprints.
//
// Everything keeps clear of the doorways, the hidden openings, the central walk to the gate,
// the puzzle props and the ring of spots where WorldBuilder places items and enemies.

using System.Collections.Generic;
using UnityEngine;

public static class GrandHall
{
    public const float DaisHeight = 0.45f;       // Three steps of 0.15 m: easy to walk up.

    // True for the rooms built as a grand hall: the room holding the gate or the throne.
    public static bool Is(LevelData level, RoomData room)
    {
        foreach (HotspotData hotspot in level.hotspots)
            if (hotspot.room == room.id && (hotspot.kind == "gate" || hotspot.kind == "throne")) return true;
        return false;
    }

    static bool Final(LevelData level) => level.number == 6;

    // Older saved expeditions retain a smaller version of this room.
    static bool GreatCourt(LevelData level, RoomData room) =>
        Final(level) && room.width >= 46 && room.depth >= 42 && room.height >= 24;

    // Where Anubis waits: on top of the dais, in front of the gate (or between throne and niches).
    public static Vector3 DaisCentre(LevelData level, RoomData room)
    {
        // In the expanded chamber the old wall-relative position would put the
        // steps across the ring where WorldBuilder places items and enemies.
        float z = GreatCourt(level, room) ? room.depth * .18f : room.depth / 2f - (Final(level) ? 9f : 10f);
        return WorldBuilder.Center(room) + new Vector3(0, 0, z);
    }

    public static Vector3 BossSpot(LevelData level, RoomData room) => DaisCentre(level, room) + Vector3.up * (DaisHeight + 0.05f);

    // Builds the hall's furnishings inside the room object "r" (local positions from the room
    // centre). "openings" lists the doorways and hidden openings as (side, offset along the wall);
    // "taken" receives the world positions used, so later decoration keeps clear of them.
    public static void Build(LevelData level, RoomData room, Transform r, List<(string side, float offset)> openings, List<Vector3> taken)
    {
        float w = room.width, d = room.depth, h = room.height;
        bool final = Final(level);
        bool court = GreatCourt(level, room);
        Vector3 centre = WorldBuilder.Center(room);

        // ----- Colonnades -----
        int perSide = court ? 6 : final ? 5 : 4;
        float columnX = w / 2f - (court ? 7f : final ? 4.5f : 4f);
        float firstZ = -d / 2f + (court ? 5f : 4f), lastZ = -firstZ;
        List<Vector3> columns = new List<Vector3>();
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < perSide; i++)
            {
                float z = Mathf.Lerp(firstZ, lastZ, i / (perSide - 1f));
                if (NearOpening(openings, side > 0 ? "east" : "west", z, 3f)) continue;   // Never in front of a doorway.
                Vector3 spot = new Vector3(side * columnX, 0, z);
                if (court && NearOpening(openings, z > 0 ? "north" : "south", spot.x, 3.7f) &&
                    Mathf.Abs(z) > d / 2f - 6f) continue;
                Column(r, spot, h, court ? 1.52f : final ? 1.15f : 1f);
                columns.Add(spot);
                taken.Add(centre + spot);
            }
        // Carved beams along the tops of the colonnades, and gold beams across the ceiling.
        foreach (float side in new[] { -1f, 1f })
            CarvedStone.Block("Architrave",r,new Vector3(side*columnX,h-.6f,0),new Vector3(2.4f,1.2f,d),"glyphs_frieze");
        for (int i = 0; i < perSide; i++)
        {
            float z = Mathf.Lerp(firstZ, lastZ, i / (perSide - 1f));
            Shapes.Part(PrimitiveType.Cube, "Ceiling beam", r, new Vector3(0, h - 0.25f, z), new Vector3(w, 0.5f, 0.9f), Art.Stone());
            Shapes.Part(PrimitiveType.Cube, "Ceiling beam gold", r, new Vector3(0, h - 0.52f, z), new Vector3(w, 0.06f, 0.95f), Art.Gold());
        }

        // ----- Carvings on the walls, above the gold frieze that every room has -----
        float painted = 6.4f, highFrieze = Mathf.Min(h - 3.2f, 9.6f), topFrieze = h - 1.8f;
        foreach (string side in new[] { "north", "south", "east", "west" })
        {
            bool northSide = side == "north";
            float length = side == "north" || side == "south" ? w : d;
            // The painted band skips the middle of the north wall, where the gate's portal
            // opening reaches up to 5.8 m and the winged sun disk hangs.
            if (northSide)
            {
                float gap = 5.5f;
                WallBand(r, room, side, -length / 4f - gap / 4f, length / 2f - gap / 2f, painted, 2.0f, PaintedBand(length / 2f));
                WallBand(r, room, side, length / 4f + gap / 4f, length / 2f - gap / 2f, painted, 2.0f, PaintedBand(length / 2f));
            }
            else WallBand(r, room, side, 0, length, painted, 2.0f, PaintedBand(length));
            if (court && northSide)
            {
                // Leave a quiet field directly behind the winged sun.
                float panel = length * .5f - 11.5f;
                foreach (float sign in new[] { -1f, 1f })
                    WallBand(r, room, side, sign * (11.5f + panel*.5f), panel, highFrieze, 1.6f,
                        Art.TempleBand(true, panel, 1.6f));
            }
            else WallBand(r, room, side, 0, length, highFrieze, 1.6f, Art.TempleBand(true, length, 1.6f));
            if (topFrieze - highFrieze > 2.4f) WallBand(r, room, side, 0, length, topFrieze, 1.4f, Art.TempleBand(false, length, 1.4f));
        }

        // ----- The head of the hall: colossi, the winged sun, the dais -----
        float colossusX = court ? 10.6f : final ? 9.2f : 6.9f;
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 spot = new Vector3(side * colossusX, 0, d / 2f - (court ? 5.3f : 3.4f));
            if (court && NearOpening(openings, "north", spot.x, 5.3f)) continue;
            Colossus(r, spot, court ? 5.65f : final ? 4.6f : 4f);
            taken.Add(centre + spot);
            if (court) taken.Add(centre + spot + Vector3.forward * 4.2f); // Reserve the plinth's full depth for Decor.
            // A warm light at the colossus's feet throws it up against the wall.
            Vector3 offset = court ? new Vector3(-side * 2.1f, 4.1f, -5.9f) : new Vector3(-side * 1.5f, 3.5f, -4f);
            GameObject wash = Shapes.Root("Colossus light", r, spot + offset);
            Atmosphere.PointLight(wash, new Color(1f, .72f, .43f), 13f, court ? 16f : final ? 10f : 8f, false);
            var edge = Shapes.Root("Reflected skylight", r, spot + new Vector3(side * 2.5f, court ? 10.2f : 7.9f, .5f));
            Atmosphere.PointLight(edge, new Color(.36f, .64f, 1f), 11f, court ? 17f : final ? 13f : 10f, false);
        }
        WingedSun(r, new Vector3(0, court ? 10.9f : final ? 9f : 7.4f, d / 2f - 0.08f), court ? 2.22f : final ? 1.4f : 1.1f);

        Vector3 dais = DaisCentre(level, room) - centre;
        Dais(r, dais, court ? 11.8f : final ? 9f : 7.5f, court ? 4.8f : 3.4f);
        taken.Add(centre + dais);
        TombDetails.Medallion(r, new Vector3(0, 0, -d * .205f), court ? 6.4f : final ? 5.1f : 4.65f);
        if (court) ProcessionalCourt(r, room, dais, openings, taken);
        // ----- Cover -----
        // Spots are written as fractions of the half width and half depth, mirrored left and right.
        // In the large court the northern bays belong to the flanking shrines;
        // keep the middle open between the throne and all five niches.
        var cover = court ? new List<(float u, float v, string what, float yaw)>
        {
            (.45f, -.58f, "wall", 6f), (.34f, -.08f, "drum", 65f),
            (.55f, .27f, "blocks", 0f), (.875f, .02f, "stump", 0f),
            (.875f, -.76f, "sarcophagus", 0f), (.875f, .68f, "sarcophagus", 0f)
        } : new List<(float u, float v, string what, float yaw)>
        {
            (0.40f, -0.50f, "wall", 0f),   (0.42f, 0.20f, "wall", 90f),
            (0.30f, -0.80f, "drum", 35f),  (0.28f, 0.02f, "drum", 80f),
            (0.60f, -0.18f, "blocks", 0f), (0.58f, 0.58f, "stump", 0f),
            (0.88f, -0.55f, "sarcophagus", 0f), (0.88f, 0.30f, "sarcophagus", 0f),
            (0.20f, -0.30f, "blocks", 40f),
        };
        if (final && !court)
        {
            cover.Add((0.45f, 0.70f, "wall", 0f));
            cover.Add((0.70f, -0.75f, "stump", 0f));
        }
        List<Vector3> keepClear = KeepClear(level, room);
        foreach (var piece in cover)
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 spot = new Vector3(side * piece.u * w / 2f, 0, piece.v * d / 2f);
                if (!Clear(room, spot, openings, keepClear, columns, dais)) continue;
                float yaw = side * piece.yaw;
                switch (piece.what)
                {
                    case "wall": LowWall(r, spot, yaw); break;
                    case "drum": FallenDrum(r, spot, yaw); break;
                    case "blocks": Blocks(r, spot, yaw); break;
                    case "stump": Stump(r, spot); break;
                    case "sarcophagus": Shapes.Sarcophagus(r, spot, 0f); break;
                }
                taken.Add(centre + spot);
            }

        // ----- Level 6: standing gods along the aisles, and a sun over the throne -----
        if (final)
        {
            foreach (float side in new[] { -1f, 1f })
                foreach (float v in new[] { -0.25f, 0.35f })
                {
                    Vector3 spot = new Vector3(side * (w / 2f - 1.6f), 0, v * d / 2f);
                    if (NearOpening(openings, side > 0 ? "east" : "west", spot.z, 2.5f)) continue;
                    GodColossus(r, spot, side > 0 ? -90f : 90f);
                    taken.Add(centre + spot);
                }
            float drop = court ? 8.5f : 4.5f;
            HangingSun(r, new Vector3(0, h - drop, 0), drop);
        }

        // ----- Fire -----
        // Fire bowls along the nave; the two nearest the dais cast shadows (Medium and above).
        float nave = court ? 5.6f : final ? 4.2f : 3.6f;
        foreach (float side in new[] { -1f, 1f })
        {
            void Bowl(float z, bool shadows)
            {
                var point = new Vector3(side * nave, 0, z);
                if (court)
                {
                    if (z < -d*.5f + 6 && NearOpening(openings, "south", point.x, 2.6f)) return;
                    taken.Add(centre + point);
                }
                FireBowl(r, point, shadows);
            }
            Bowl(-d / 2f + 4.5f, false);
            Bowl(dais.z - (court ? 4.4f : 3f), true);
            if (final) Bowl(court ? -d * .28f : .5f, false);
            if (court) Bowl(-d * .085f, false);
        }
        // Cool overhead fill separates the ceiling from the fires down the nave.
        foreach (float z in new[] { -d / 4f, d / 4f })
        {
            GameObject high = Shapes.Root("High light", r, new Vector3(0, h - 3f, z));
            Atmosphere.PointLight(high, new Color(.51f, .72f, 1f), h + 8f, court ? 33f : final ? 22f : 17f, false);
        }
        // Pick out the taller model's face with a warm light. Keep the existing
        // shadow budget and avoid another visible cone in the dust.
        var key = Shapes.Root("Light of the solar barque", r, dais + new Vector3(-2.1f, court ? 11f : 8.2f, -5.7f));
        key.transform.localRotation = Quaternion.LookRotation(dais + Vector3.up * (court ? 4.3f : 3.4f) - key.transform.localPosition);
        Atmosphere.NoHaze(Atmosphere.SpotLight(key, new Color(1f, .81f, .56f), 17f, 61f, court ? 14f : 10f, false));
        if (court) Atmosphere.Bounce(r, dais + new Vector3(1.4f, 7.6f, 3.6f), new Color(.4f, .73f, 1f), 12f, 16f);
    }

    // ----- Pieces -----

    static void ProcessionalCourt(Transform r, RoomData room, Vector3 dais,
        List<(string side, float offset)> openings, List<Vector3> taken)
    {
        // The high register reads from across the nave without competing with
        // the reliefs, prayer niches or history stones at eye level.
        void Scene(string wall, string motif, float x, float width)
        {
            WallBand(r, room, wall, x, width, 17.5f, 6.7f, Art.Inlay(motif));
        }
        Scene("north", "Coronation", 0, 17.8f);
        Scene("south", "SolarBarge", 0, 17.8f);
        float entry = -room.depth * .5f;
        float end = dais.z - 2.4f;
        foreach (float side in new[] { -1f, 1f })
        {
            Scene("east", side > 0 ? "Weighing" : "Procession", side * 10f, 16.6f);
            Scene("west", side > 0 ? "Procession" : "Weighing", side * 10f, 16.6f);
            var line = new Vector3(side * 3.68f, .003f, (entry + end) * .5f);
            Shapes.Part(PrimitiveType.Cube, "Gilt processional border", r, line,
                new Vector3(.43f, .009f, end - entry), Art.Named("gilt"));
            Shapes.Part(PrimitiveType.Cube, "Blue faience inlay", r, line + Vector3.up * .007f,
                new Vector3(.304f, .007f, end - entry), Art.Named("faience"));

            var spot = new Vector3(side * 9.35f, 0, entry + 5f);
            if (NearOpening(openings, "south", spot.x, 3.5f)) continue;
            var monument = Shapes.Root("Gate of the two lands", r, spot);
            monument.transform.localRotation = Quaternion.Euler(0, 180f + side * 21f, 0);
            if (!Models.Spawn("decor_obelisk", monument.transform, Vector3.zero, 2.9f))
            {
                Object.Destroy(monument);
                continue;
            }
            var baseStone = monument.AddComponent<BoxCollider>();
            baseStone.size = new Vector3(2.61f, .87f, 2.61f);
            baseStone.center = Vector3.up * .435f;
            var pillar = monument.AddComponent<CapsuleCollider>();
            pillar.radius = .82f;
            pillar.height = 10.4f;
            pillar.center = Vector3.up * 5.2f;
            taken.Add(WorldBuilder.Center(room) + spot);
        }
    }

    // A colossal column: plinth, carved shaft, painted bands, lotus capital and abacus.
    static void Column(Transform parent, Vector3 position, float height, float girth)
    {
        GameObject root = Shapes.Root("Grand column", parent, position);
        Transform t = root.transform;
        float shaft = height - 3.2f;
        float radius = 0.95f * girth;
        Shapes.Part(PrimitiveType.Cube, "Plinth", t, new Vector3(0, 0.25f, 0), new Vector3(2.7f, 0.5f, 2.7f) * girth, Art.Stone());
        Shapes.Part(PrimitiveType.Cylinder, "Base", t, new Vector3(0, 0.62f, 0), new Vector3(2.4f * girth, 0.12f, 2.4f * girth), Art.DarkStone());
        Shapes.Part(PrimitiveType.Cylinder, "Shaft", t, new Vector3(0, 0.74f + shaft / 2f, 0), new Vector3(radius * 2f, shaft / 2f, radius * 2f),
                    Art.Carving("Registry", new Vector2(2f, Mathf.Round(shaft / 3.6f))));
        foreach (float y in new[] { 1.1f, 0.74f + shaft * 0.62f, 0.74f + shaft - 0.35f })
        {
            Shapes.Part(PrimitiveType.Cylinder, "Band lapis", t, new Vector3(0, y, 0), new Vector3(radius * 2.06f, 0.14f, radius * 2.06f), Art.Lapis());
            Shapes.Part(PrimitiveType.Cylinder, "Band gold", t, new Vector3(0, y + 0.2f, 0), new Vector3(radius * 2.06f, 0.04f, radius * 2.06f), Art.Gold());
        }
        TombDetails.Capital(t, height, radius);
        Shapes.Part(PrimitiveType.Cube, "Abacus", t, new Vector3(0, height - 0.8f, 0), new Vector3(2.3f, 0.6f, 2.3f) * girth, Art.Stone());

        CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
        collider.radius = radius + 0.15f;
        collider.height = height;
        collider.center = new Vector3(0, height / 2f, 0);
    }

    // A long band on the inside face of one wall, centred "offset" metres along it.
    static void WallBand(Transform r, RoomData room, string side, float offset, float length, float y, float height, Material material)
    {
        if (length < 0.5f) return;
        Vector3 outward = side == "north" ? Vector3.forward : side == "south" ? Vector3.back : side == "east" ? Vector3.right : Vector3.left;
        Vector3 along = new Vector3(Mathf.Abs(outward.z), 0, Mathf.Abs(outward.x));
        float inner = (side == "north" || side == "south" ? room.depth : room.width) / 2f;
        Vector3 middle = outward * (inner - 0.04f) + along * offset + Vector3.up * y;
        var relief = Shapes.Part(PrimitiveType.Quad, "Carved band " + side, r, middle - outward * .03f,
            new Vector3(length, height, 1f), material);
        relief.transform.localRotation = Quaternion.LookRotation(outward);
        relief.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Vector3 trim = along.x > 0.5f ? new Vector3(length, 0.1f, 0.1f) : new Vector3(0.1f, 0.1f, length);
        // A shallow gilded moulding is part of the relief. It must not
        // cast a disconnected black stripe across the inscription above it.
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var edge = Shapes.Part(PrimitiveType.Cube, "Band trim",r,
                middle + Vector3.up * (sign*(height*.5f+.05f)) - outward*.02f,trim,Art.Gold());
            edge.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    static Material PaintedBand(float length) => Art.Carving("glyphs_painted", new Vector2(Mathf.Max(1, Mathf.Round(length / 4f)), 1));

    // A jackal shrine of colossal size on a stepped basalt plinth (Sanctum/Guardian).
    static void Colossus(Transform parent, Vector3 position, float scale)
    {
        GameObject root = Shapes.Root("Colossus of Anubis", parent, position);
        Transform t = root.transform;
        Shapes.Part(PrimitiveType.Cube, "Plinth", t, new Vector3(0, 0.4f, 0), new Vector3(1.15f * scale, 0.8f, 1.65f * scale), Art.Basalt());
        Shapes.Part(PrimitiveType.Cube, "Plinth band", t, new Vector3(0, 0.62f, 0), new Vector3(1.17f * scale, 0.12f, 1.67f * scale), Art.Gold());
        CarvedStone.Block("Plinth glyphs",t,new Vector3(0,.3f,-.83f*scale),
            new Vector3(1.05f*scale,.45f,.02f),"glyphs_painted");
        if (Models.Spawn("Sanctum/Guardian", t, new Vector3(0, .8f, 0), scale, 180f + Mathf.Sign(position.x) * 18f) == null)
        {
            Shapes.Part(PrimitiveType.Cube, "Shrine", t, new Vector3(0, 0.8f + 0.35f * scale, 0), new Vector3(0.9f, 0.7f, 1.4f) * scale, Art.Basalt());
            Shapes.Part(PrimitiveType.Sphere, "Jackal", t, new Vector3(0, 0.8f + 1f * scale, -0.1f * scale), new Vector3(0.4f, 0.7f, 0.6f) * scale, Art.Basalt());
        }
        // The plinth projects past the sculpture. Include its gilt rim in
        // movement, impact and nearby sarcophagus clearance checks.
        var foot = root.AddComponent<BoxCollider>();
        foot.center = Vector3.up * .4f;
        foot.size = new Vector3(1.17f * scale, .8f, 1.67f * scale);
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0, 0.8f + 0.5f * scale, 0);
        collider.size = new Vector3(1.0f * scale, 1.6f + scale, 1.5f * scale);
    }

    // A standing god (the niche statue model) at colossal size, on a tall plinth.
    static void GodColossus(Transform parent, Vector3 position, float yaw)
    {
        GameObject root = Shapes.Root("Colossus", parent, position);
        root.transform.localEulerAngles = new Vector3(0, yaw, 0);
        Transform t = root.transform;
        Shapes.Part(PrimitiveType.Cube, "Plinth", t, new Vector3(0, 0.6f, 0), new Vector3(2.4f, 1.2f, 2.4f), Art.Basalt());
        Shapes.Part(PrimitiveType.Cube, "Plinth band", t, new Vector3(0, 1.1f, 0), new Vector3(2.45f, 0.12f, 2.45f), Art.Gold());
        if (Models.Spawn("statue", t, new Vector3(0, 1.2f, 0), 3.6f, 0f) == null)
            Shapes.Part(PrimitiveType.Capsule, "Figure", t, new Vector3(0, 4.4f, 0), new Vector3(1.4f, 3.2f, 1.4f), Art.Gold());
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0, 3.5f, 0);
        collider.size = new Vector3(2.4f, 7f, 2.4f);
    }

    // The winged sun disk carved over the gate: a glowing gold sun between lapis and gold wings.
    static void WingedSun(Transform parent, Vector3 position, float size)
    {
        if (Models.Spawn("Sanctum/Akh", parent, position - Vector3.forward * .25f, size, 180f)) return;
        GameObject root = Shapes.Root("Winged sun", parent, position);
        Transform t = root.transform;
        Shapes.Part(PrimitiveType.Cylinder, "Sun", t, Vector3.zero, new Vector3(1.3f, 0.06f, 1.3f) * size, Art.Glow(new Color(1f, 0.7f, 0.25f), 2.5f), false, new Vector3(90, 0, 0));
        Shapes.Part(PrimitiveType.Cylinder, "Sun rim", t, new Vector3(0, 0, 0.02f), new Vector3(1.5f, 0.05f, 1.5f) * size, Art.Gold(), false, new Vector3(90, 0, 0));
        foreach (float side in new[] { -1f, 1f })
            for (int feather = 0; feather < 4; feather++)
            {
                float length = (4.2f - feather * 0.7f) * size, y = (0.35f - feather * 0.28f) * size;
                Vector3 at = new Vector3(side * (0.9f * size + length / 2f), y, 0.03f);
                Shapes.Part(PrimitiveType.Cube, "Wing", t, at, new Vector3(length, 0.22f * size, 0.06f), feather % 2 == 0 ? Art.Gold() : Art.Lapis(), false, new Vector3(0, 0, side * (6f + feather * 3f)));
            }
        // Two rearing cobras either side of the sun.
        foreach (float side in new[] { -1f, 1f })
            Shapes.Part(PrimitiveType.Capsule, "Cobra", t, new Vector3(side * 0.85f * size, -0.6f * size, 0), new Vector3(0.22f, 0.5f, 0.22f) * size, Art.Gold());
    }

    // A low stepped dais of basalt with gold edges: where Anubis rises.
    static void Dais(Transform parent, Vector3 position, float width, float depth)
    {
        GameObject root = Shapes.Root("Dais of Anubis", parent, position);
        Transform t = root.transform;
        for (int step = 0; step < 3; step++)
        {
            float inset = step * 0.6f, top = (step + 1) * 0.15f;
            Vector3 size = new Vector3(width - inset * 2f, 0.15f, depth - step * .56f);
            GameObject slab = Shapes.Part(PrimitiveType.Cube, "Step " + step, t, new Vector3(0, top - 0.075f, 0), size, step == 2 ? Art.Named("royal_basalt") : Art.DarkStone(), true);
            slab.isStatic = true;
            Shapes.Part(PrimitiveType.Cube, "Step edge", t, new Vector3(0, top - .035f, 0), new Vector3(size.x + 0.04f, 0.03f, size.z + 0.04f), Art.Gold());
        }
        TombDetails.Medallion(t, Vector3.up * DaisHeight, depth - 1.27f);
    }

    // ----- Cover -----

    // A waist-high carved wall, broken at one end.
    static void LowWall(Transform parent, Vector3 position, float yaw)
    {
        GameObject root = Shapes.Root("Low wall", parent, position);
        root.transform.localEulerAngles = new Vector3(0, yaw, 0);
        Transform t = root.transform;
        Shapes.Part(PrimitiveType.Cube, "Wall", t, new Vector3(0, 0.75f, 0), new Vector3(3.4f, 1.5f, 0.7f), Art.Carving("glyphs_wall", new Vector2(1, 1)), true);
        Shapes.Part(PrimitiveType.Cube, "Cap", t, new Vector3(-0.3f, 1.55f, 0), new Vector3(2.8f, 0.12f, 0.8f), Art.Stone());
        Shapes.Part(PrimitiveType.Cube, "Broken end", t, new Vector3(1.55f, 1.6f, 0), new Vector3(0.6f, 0.5f, 0.7f), Art.Stone(), false, new Vector3(0, 0, 25));
        Shapes.Part(PrimitiveType.Cube, "Fallen piece", t, new Vector3(2.2f, 0.2f, 0.5f), new Vector3(0.7f, 0.4f, 0.5f), Art.Stone(), true, new Vector3(0, 30, 8));
    }

    // A column drum lying on its side, with a chip broken off.
    static void FallenDrum(Transform parent, Vector3 position, float yaw)
    {
        GameObject root = Shapes.Root("Fallen drum", parent, position);
        root.transform.localEulerAngles = new Vector3(0, yaw, 0);
        Transform t = root.transform;
        Shapes.Part(PrimitiveType.Cylinder, "Drum", t, new Vector3(0, 0.85f, 0), new Vector3(1.7f, 1.3f, 1.7f), Art.Carving("glyphs_column", new Vector2(2, 1)), true, new Vector3(0, 0, 90));
        Shapes.Part(PrimitiveType.Cylinder, "Band", t, new Vector3(0.7f, 0.85f, 0), new Vector3(1.75f, 0.1f, 1.75f), Art.Lapis(), false, new Vector3(0, 0, 90));
        Shapes.Part(PrimitiveType.Cube, "Chip", t, new Vector3(-1.9f, 0.25f, 0.6f), new Vector3(0.6f, 0.5f, 0.5f), Art.Stone(), true, new Vector3(10, 40, 0));
    }

    // Tumbled blocks of a collapsed wall.
    static void Blocks(Transform parent, Vector3 position, float yaw)
    {
        GameObject root = Shapes.Root("Tumbled blocks", parent, position);
        root.transform.localEulerAngles = new Vector3(0, yaw, 0);
        Transform t = root.transform;
        Shapes.Part(PrimitiveType.Cube, "Block", t, new Vector3(0, 0.6f, 0), new Vector3(1.8f, 1.2f, 1.2f), Art.Carving("glyphs_wall", new Vector2(1, 1)), true, new Vector3(0, 0, 4));
        Shapes.Part(PrimitiveType.Cube, "Block", t, new Vector3(1.1f, 0.45f, 0.8f), new Vector3(1.2f, 0.9f, 1.1f), Art.Stone(), true, new Vector3(0, 25, -6));
        Shapes.Part(PrimitiveType.Cube, "Block", t, new Vector3(0.3f, 1.55f, -0.1f), new Vector3(1.1f, 0.7f, 0.9f), Art.Stone(), true, new Vector3(6, -15, 12));
    }

    // The lower part of a column that broke long ago.
    static void Stump(Transform parent, Vector3 position)
    {
        GameObject root = Shapes.Root("Broken column", parent, position);
        Transform t = root.transform;
        Shapes.Part(PrimitiveType.Cube, "Plinth", t, new Vector3(0, 0.25f, 0), new Vector3(2.4f, 0.5f, 2.4f), Art.Stone());
        Shapes.Part(PrimitiveType.Cylinder, "Shaft", t, new Vector3(0, 1.6f, 0), new Vector3(1.8f, 1.1f, 1.8f), Art.Carving("glyphs_column", new Vector2(3, 1)));
        Shapes.Part(PrimitiveType.Cylinder, "Break", t, new Vector3(0.2f, 2.75f, 0), new Vector3(1.6f, 0.25f, 1.6f), Art.Stone(), false, new Vector3(12, 0, 8));
        Shapes.Part(PrimitiveType.Cylinder, "Band", t, new Vector3(0, 1.0f, 0), new Vector3(1.85f, 0.12f, 1.85f), Art.Lapis());
        CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
        collider.radius = 1.0f;
        collider.height = 3f;
        collider.center = new Vector3(0, 1.5f, 0);
    }

    // A tall bronze fire bowl on a stand.
    static void FireBowl(Transform parent, Vector3 position, bool shadows)
    {
        GameObject root = Shapes.Root("Fire bowl", parent, position);
        Transform t = root.transform;
        TombDetails.CeremonialBrazier(t);
        GameObject lightObject = Shapes.Root("Light", t, new Vector3(0, 2.6f, 0));
        Atmosphere.PointLight(lightObject, new Color(1f, 0.58f, 0.28f), 14f, 3f, shadows);
        lightObject.AddComponent<Flicker>();
        CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
        collider.radius = 0.5f;
        collider.height = 2.2f;
        collider.center = new Vector3(0, 1.1f, 0);
    }

    // Level 6: a great gold sun disk hanging high over the throne on chains.
    static void HangingSun(Transform parent, Vector3 position, float drop)
    {
        GameObject root = Shapes.Root("Hanging sun", parent, position);
        Transform t = root.transform;
        float size = drop > 5f ? 1.56f : 1f;
        Shapes.Part(PrimitiveType.Sphere, "Sun", t, Vector3.zero, Vector3.one * (2.2f * size), Art.Glow(new Color(1f, 0.72f, 0.3f), 3f));
        Shapes.Part(PrimitiveType.Cylinder, "Ring", t, Vector3.zero, new Vector3(3.2f, 0.08f, 3.2f) * size, Art.Gold());
        foreach (float angle in new[] { 0f, 120f, 240f })
        {
            Vector3 anchor = Quaternion.Euler(0, angle, 0) * Vector3.right * (1.4f * size);
            Vector3 bottom = size > 1f ? anchor : Vector3.zero;
            Vector3 chain = anchor + Vector3.up * drop - bottom;
            Shapes.Part(PrimitiveType.Cylinder, "Chain", t, bottom + chain * .5f,
                new Vector3(.06f * size, chain.magnitude / 2f, .06f * size), Art.Bronze(), false,
                Quaternion.FromToRotation(Vector3.up, chain.normalized).eulerAngles);
        }
        GameObject glow = Shapes.Root("Light", t, Vector3.zero);
        Atmosphere.PointLight(glow, new Color(1f, 0.78f, 0.45f), 18f, 4f, false);
    }

    // ----- Keeping the way clear -----

    // Places that cover must not block: the hotspots, and the ring of spots where items and
    // enemies are placed (WorldBuilder.NextSpot hands them out in this order).
    static List<Vector3> KeepClear(LevelData level, RoomData room)
    {
        List<Vector3> list = new List<Vector3>();
        float radius = 0.27f * Mathf.Min(room.width, room.depth);
        for (int i = 0; i < 10; i++)
        {
            float angle = (45f + i * 97f) * Mathf.Deg2Rad;
            list.Add(new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius);
        }
        foreach (HotspotData hotspot in level.hotspots)
            if (hotspot.room == room.id) list.Add(hotspot.kind == "throne" ? Vector3.zero : new Vector3(0, 0, room.depth / 2f - 1.6f));
        return list;
    }

    static bool Clear(RoomData room, Vector3 spot, List<(string side, float offset)> openings, List<Vector3> keepClear, List<Vector3> columns, Vector3 dais)
    {
        float halfW = room.width / 2f, halfD = room.depth / 2f;
        if (Mathf.Abs(spot.x) < 3.2f) return false;                                   // The nave, from the door to the gate.
        foreach (Vector3 other in keepClear) if ((other - spot).magnitude < 2.6f) return false;
        foreach (Vector3 column in columns) if ((column - spot).magnitude < 3f) return false;
        if (Mathf.Abs(spot.x - dais.x) < 6f && Mathf.Abs(spot.z - dais.z) < 3.5f) return false;
        // Doorways and hidden openings: keep a lane 5 m deep and 5 m wide in front of each.
        foreach (var opening in openings)
        {
            float along = opening.side == "north" || opening.side == "south" ? spot.x : spot.z;
            float fromWall = opening.side == "north" ? halfD - spot.z : opening.side == "south" ? spot.z + halfD : opening.side == "east" ? halfW - spot.x : spot.x + halfW;
            if (Mathf.Abs(along - opening.offset) < 2.8f && fromWall < 6f) return false;
        }
        return true;
    }

    static bool NearOpening(List<(string side, float offset)> openings, string side, float offset, float distance)
    {
        foreach (var opening in openings) if (opening.side == side && Mathf.Abs(opening.offset - offset) < distance) return true;
        return false;
    }
}
