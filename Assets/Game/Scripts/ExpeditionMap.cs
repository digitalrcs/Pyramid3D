using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.TextAnchor;

public partial class Hud
{
    // Keep explored space in metres. The same chart can be enlarged without
    // regenerating the trail or re-querying the scene on every repaint.
    const int InkSize = 1024;
    Texture2D ink;
    Color32[] inkPixels;
    Vector2 middle, pan;
    float metres;
    int zoomStep;
    int chartFrame = -10;
    bool allRooms, developerChart;
    internal int MapZoom => zoomStep;
    static readonly Color mapMarker = new Color32(255, 150, 103, 255);
    static readonly Color companion = new Color32(154, 204, 255, 255);

    void OnDestroy()
    {
        if (ink) Destroy(ink);
    }

    static Vector2 Plan(Vector3 p) => new Vector2(p.x, -p.z);

    void Survey(GameState state)
    {
        developerChart = DevConsole.FullMap;
        allRooms = developerChart || state.peekLevel == state.level && !state.peekUsed;
        Vector2 low = Plan(game.Player.transform.position), high = low;
        void Include(Vector3 point, float width = 0, float length = 0)
        {
            Vector2 half = new Vector2(width, length) * .5f;
            low = Vector2.Min(low, Plan(point) - half);
            high = Vector2.Max(high, Plan(point) + half);
        }
        foreach (RoomData room in game.Level.rooms)
            if (allRooms || state.visited.Contains(room.id))
                Include(WorldBuilder.Center(room), room.width, room.depth);
        if (developerChart)
        {
            foreach (var area in Secrets.Chambers) Include(area.center, area.size.x, area.size.z);
            foreach (var area in Underworld.Areas) Include(area.center, area.size.x, area.size.z);
        }
        if (Coop.Partner) Include(Coop.Partner.transform.position);
        foreach (Vector3 point in game.Trail) Include(point);
        middle = (high + low) / 2;
        metres = Mathf.Max(32, Mathf.Max(high.x - low.x, (high.y - low.y) * 1.2f) + 12);
        pan = Vector2.zero;
        zoomStep = 0;
        if (!ink)
        {
            ink = new Texture2D(InkSize, InkSize, TextureFormat.RGBA32, false)
            {
                name = "Expedition trail", filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            inkPixels = new Color32[InkSize * InkSize];
        }
        else System.Array.Clear(inkPixels, 0, inkPixels.Length);

        void Mark(Vector3 at, float w, float h, Color32 colour)
        {
            Vector2 p = (Plan(at) - middle) * (InkSize / metres);
            float x = p.x + InkSize / 2, y = InkSize / 2 - p.y;
            int x1 = Mathf.Max(0, Mathf.FloorToInt(x - w * .5f));
            int y1 = Mathf.Max(0, Mathf.FloorToInt(y - h * .5f));
            int x2 = Mathf.Min(InkSize, Mathf.CeilToInt(x + w * .5f));
            int y2 = Mathf.Min(InkSize, Mathf.CeilToInt(y + h * .5f));
            for (int row = y1; row < y2; row++)
                for (int col = x1; col < x2; col++) inkPixels[row * InkSize + col] = colour;
        }
        float pixels = InkSize / metres;
        if (developerChart)
        {
            var purple = new Color32(128, 82, 163, 200);
            foreach (var area in Secrets.Chambers) Mark(area.center, area.size.x * pixels, area.size.z * pixels, purple);
            foreach (var area in Underworld.Areas) Mark(area.center, area.size.x * pixels, area.size.z * pixels, purple);
            var path = new Color32(169, 132, 88, 167);
            foreach (var route in Layout.Routes)
            {
                foreach (var cell in route.floor.Keys)
                    Mark(new Vector3(cell.x + .5f, 0, cell.y + .5f), pixels, pixels, path);
                if (!route.straight) continue;
                Vector3 size = route.straightEnd - route.straightStart;
                Mark((route.straightStart + route.straightEnd) * .5f,
                    (Mathf.Abs(size.x) + 3) * pixels, (Mathf.Abs(size.z) + 3) * pixels, path);
            }
        }
        // A single draw for up to 4,000 individual steps. Never draw a
        // connecting line across a teleport, collapse or hidden area.
        foreach (Vector3 point in game.Trail) Mark(point, 4, 4, new Color32(255, 219, 132, 213));
        ink.SetPixels32(inkPixels);
        ink.Apply(false);
    }

    float ChartScale => 780 / metres * Mathf.Pow(1.5f, zoomStep);

    void Zoom(int change)
    {
        if (zoomStep == 0 && change > 0) pan = Plan(game.Player.transform.position) - middle;
        zoomStep = Mathf.Clamp(zoomStep + change, 0, 4);
        LimitPan();
    }

    void LimitPan()
    {
        float limit = Mathf.Max(0, (metres - 780 / ChartScale) * .5f);
        pan.x = Mathf.Clamp(pan.x, -limit, limit);
        pan.y = Mathf.Clamp(pan.y, -limit / 1.2f, limit / 1.2f);
    }

    internal void ReadMapKeys(Keyboard keys, Gamepad pad)
    {
        if (!ink) return;
        var mouse = Mouse.current;
        float wheel = mouse == null ? 0 : mouse.scroll.ReadValue().y;
        if (wheel > 0 || pad != null && pad.rightShoulder.wasPressedThisFrame ||
            keys != null && (keys.equalsKey.wasPressedThisFrame || keys.numpadPlusKey.wasPressedThisFrame)) Zoom(1);
        if (wheel < 0 || pad != null && pad.leftShoulder.wasPressedThisFrame ||
            keys != null && (keys.minusKey.wasPressedThisFrame || keys.numpadMinusKey.wasPressedThisFrame)) Zoom(-1);
        if (zoomStep == 0) return;
        Vector2 v = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
        if (keys != null)
        {
            if (keys.wKey.isPressed) v.y++;
            if (keys.sKey.isPressed) v.y--;
            if (keys.aKey.isPressed) v.x--;
            if (keys.dKey.isPressed) v.x++;
        }
        v = Vector2.ClampMagnitude(v, 1) * (580 * Time.unscaledDeltaTime);
        if (mouse != null && mouse.leftButton.isPressed) v -= mouse.delta.ReadValue() / MenuView.Scale;
        pan += new Vector2(v.x, -v.y) / ChartScale;
        LimitPan();
    }

    void DrawMap(GameState state)
    {
        if (!game.Player) return;
        if (!ink || chartFrame < Time.frameCount - 1 || developerChart != DevConsole.FullMap)
            Survey(state);
        chartFrame = Time.frameCount;
        var frame = ReadingTable(out float s);
        Rect R(float x, float y, float w, float h) => new Rect(frame.x + x*s, frame.y + y*s, w*s, h*s);
        Rect region = R(47, 142, 780, 650);
        var rooms = game.Level.rooms;
        int hot = -1;
        Label(R(47, 22, 764, 64), game.Level.name, 36*s, ivory, true);
        Label(R(854, 28, 382, 57), "LEVEL " + Number(state.level) + "    /    " + Number(state.visited.Count) +
            " of " + Number(rooms.Length) + " explored", 22*s, mint, true, MiddleRight);
        MenuView.Line(frame.x + 44*s, frame.y + 96*s, 1200*s, MenuView.Rule);
        Label(R(49, 100, 777, 40), developerChart ? "DEVELOPER MAP     Gold   treasure      Blue   supplies      Red   enemies" :
            allRooms ? "The idol reveals all chambers until you close the map." :
            Coop.Active ? "Co-op continues while you read the map." : "The game is paused while you read the map.",
            20*s, developerChart || allRooms || Coop.Active ? amber : MenuView.Muted);
        Label(R(866, 100, 363, 40), "CHAMBERS", 19*s, amber, true);

        int shown = 0;
        for (int i = 0; i < rooms.Length; ++i)
        {
            var room = rooms[i];
            bool known = state.visited.Contains(room.id);
            if (!known && !allRooms) continue;
            Rect row = R(849, 143 + 40*shown++, 392, 39);
            bool selected = UiStyle.Hit(row, out bool hover);
            if (hover) hot = i;
            if (selected)
            {
                zoomStep = Mathf.Max(2, zoomStep);
                pan = Plan(WorldBuilder.Center(room)) - middle;
                LimitPan();
            }
            bool current = room.id == state.room;
            if (Event.current.type != EventType.Repaint) continue;
            if (hover || current) Fill(row, hover ? new Color32(98, 79, 45, 245) : new Color32(28, 72, 70, 230));
            Color colour = current ? mint : hover ? amber : known ? ivory : MenuView.Muted;
            Label(new Rect(row.x, row.y, 50*s, row.height), Number(i+1), 20*s, current ? mint : amber, true, MiddleCenter);
            Label(new Rect(row.x + 58*s, row.y, 322*s, row.height), room.name, 22*s, colour, current || hover);
        }
        if (Event.current.type == EventType.Repaint)
        {
            if (shown <= 12)
                MenuView.Text(R(866, 164 + 40*shown, 338, 107),
                    "Select a room to zoom in. New rooms appear as you explore.", 20*s, MenuView.Muted, false, UpperLeft, true);
            PaintChart(region, state, hot, s);
            Label(R(50, 799, 210, 38), "You", 21*s, mapMarker, true);
            Label(R(145, 799, 205, 38), "Your route", 21*s, amber);
            Label(R(328, 799, 239, 38), "Last chamber", 21*s, mint);
            if (Coop.Active) Label(R(557, 799, 263, 38), Coop.PartnerName, 21*s, companion, true, MiddleRight);
            MenuView.Line(frame.x + 43*s, frame.y + 846*s, 1204*s, MenuView.Rule);
            Label(R(45, 858, 621, 59), PadInput.Active ?
                "LB / RB   Zoom       Right stick   Pan       B   Close" :
                "Wheel or + / −   Zoom     Drag or WASD   Pan     " + Controls.Name("Map") + "   Close",
                20*s, MenuView.Muted);
        }
        if (MenuView.Button(R(692,859,65,59), "−", false, 27)) Zoom(-1);
        if (MenuView.Button(R(762,859,148,59), "Fit map", false, 21)) Zoom(-5);
        if (MenuView.Button(R(915,859,65,59), "+", false, 27)) Zoom(1);
        if (MenuView.Button(R(998,859,248,59), "Back to game")) game.CloseMap();
    }

    void PaintChart(Rect region, GameState state, int hot, float s)
    {
        GUI.BeginGroup(region);
        var clip = new Rect(0, 0, region.width, region.height);
        Fill(clip, new Color32(10, 21, 24, 222));
        float scale = ChartScale * s;
        Vector2 origin = clip.center - (middle + pan) * scale;
        Vector2 At(Vector3 world) => origin + Plan(world) * scale;
        void Dot(Vector2 p, float radius, Color c)
        {
            if (clip.Contains(p)) ExpeditionMarks.Draw(ExpeditionMarks.Mark.Dot, p.x, p.y, radius*s, c);
        }
        var rooms = game.Level.rooms;
        for (int i = 0; i < rooms.Length; i++)
        {
            var room = rooms[i];
            bool known = state.visited.Contains(room.id);
            if (!known && !allRooms) continue;
            var size = new Vector2(room.width, room.depth) * scale;
            var rect = new Rect(At(WorldBuilder.Center(room)) - size*.5f, size);
            if (!clip.Overlaps(rect)) continue;
            bool current = room.id == state.room;
            Fill(rect, hot == i ? ivory : current ? mint : known ? amber : MenuView.Muted);
            float edge = Mathf.Max(1, (current || hot == i ? 3 : 1.6f) * s);
            Fill(new Rect(rect.x + edge, rect.y + edge, rect.width - 2*edge, rect.height - 2*edge),
                 hot == i ? new Color32(114, 84, 42, 255) : current ? new Color32(26, 85, 82, 255) :
                 known ? new Color32(78, 63, 43, 238) : new Color32(43, 47, 49, 230));
        }
        float width = metres * scale;
        GUI.DrawTexture(new Rect(clip.center - pan*scale - .5f*width*Vector2.one, width*Vector2.one), ink);
        if (developerChart)
        {
            foreach (var thing in Interactable.Active)
            {
                if (!thing || thing.kind != InteractKind.Item && thing.kind != InteractKind.Ankh) continue;
                string item = thing.itemName ?? "";
                bool treasure = item.StartsWith("gold coin") || item == "golden idol" ||
                    item == "magic armor" || item == "crystal of thoth" || Codex.IsRelic(item);
                Dot(At(thing.transform.position), 10, treasure ? new Color(1f,.82f,.2f) : new Color(.4f,.8f,1f));
            }
            foreach (var enemy in Mummy.All)
                if (enemy && enemy.health > 0) Dot(At(enemy.transform.position), 11, new Color(1f,.36f,.28f));
        }
        Vector2 me = At(game.Player.transform.position);
        for (int i = 0; i < rooms.Length; i++)
        {
            var room = rooms[i];
            if (!allRooms && !state.visited.Contains(room.id)) continue;
            Vector2 p = At(WorldBuilder.Center(room));
            if ((p-me).sqrMagnitude < 31*31*s*s) p.y = me.y + 29*s;
            if (!clip.Contains(p)) continue;
            Dot(p, 34, deep);
            Label(new Rect(p.x - 17*s, p.y - 16*s, 34*s, 32*s), Number(i+1), 20*s,
                  room.id == state.room ? mint : ivory, true, MiddleCenter);
        }
        if (Coop.Partner)
        {
            var partner = At(Coop.Partner.transform.position);
            Dot(partner, 26, deep);
            Dot(partner, 19, companion);
        }
        var facing = Plan(game.Player.transform.forward).normalized;
        Dot(me, 25, deep);
        Dot(me, 19, mapMarker);
        for (int i = 0; i < 4; ++i) Dot(me + facing*((9 + i*3)*s), 11-i*2, mapMarker);
        Label(new Rect(region.width - 61*s, 8*s, 48*s, 38*s), "N ↑", 22*s, ivory, true, MiddleCenter);
        GUI.EndGroup();
    }
}
