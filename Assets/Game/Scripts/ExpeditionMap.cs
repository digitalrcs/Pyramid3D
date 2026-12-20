using System.Collections.Generic;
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
    LevelView chartView;
    bool allRooms, developerChart;
    LevelData previewLevel;
    LevelData ChartLevel => previewLevel ?? game.Level;
    public bool PreviewingNext => previewLevel != null;
    static Key PreviewShortcut => Controls.KeyFor("Map") == Key.N ? Key.P : Key.N;
    internal int MapZoom => zoomStep;
    static readonly Color mapMarker = new Color32(255, 150, 103, 255);
    static readonly Color companion = new Color32(154, 204, 255, 255);
    static readonly Color relicPin = new Color32(255, 211, 91, 255);
    static readonly Color toolPin = new Color32(98, 236, 227, 255);
    static readonly Color hiddenArea = new Color32(177, 131, 216, 255);
    static readonly Color stairsPin = new Color32(219, 236, 255, 255);

    // Required pickups are indexed by the current level, not by the global
    // codex. The latter also contains discoveries from earlier levels.
    sealed class MapGoal
    {
        internal string item, label, letter, detail;
        internal bool relic, guarded, visible;
        internal Transform target;
        internal Vector3 lastPosition;
        internal Vector2 badge;
        internal Color Colour => relic ? relicPin : toolPin;
    }

    readonly List<MapGoal> goals = new List<MapGoal>();
    readonly List<Vector2> badges = new List<Vector2>();
    readonly List<Rect> chamberRects = new List<Rect>();
    bool showGoals;
    MapGoal selectedGoal;

    void IndexGoals()
    {
        goals.Clear();
        selectedGoal = null;
        showGoals = developerChart;
        if (!developerChart) return;
        void Add(string item, bool relic)
        {
            foreach (var entry in goals) if (entry.item == item) return;
            goals.Add(new MapGoal {
                item = item, label = WorldBuilder.Capitalise(item),
                letter = ((char)('A' + goals.Count)).ToString(), relic = relic
            });
        }
        foreach (string relic in game.Level.relics) Add(relic, true);
        foreach (var puzzle in game.Level.puzzles)
            foreach (string item in puzzle.needs)
                if (QuestItems.Required(game.Level, item)) Add(item, false);
    }

    // Resolve from the live scene. Tools can be scattered into alcoves, a
    // guardian can drop the key and a partner can pick things up mid-view.
    void LocateGoals(GameState state)
    {
        foreach (var goal in goals)
        {
            string item = goal.item;
            string status = state.banked.Contains(item) ? "On the altar" : state.Has(item) ? "In your satchel" :
                QuestItems.Consumed(game.Level, item, state.flags) ? "Used in puzzle" : null;
            Transform target = null;
            bool guarded = false;
            if (status == null)
            {
                var pickup = QuestItems.Pickup(item);
                if (pickup) target = pickup.transform;
                if (!target && item == "bronze key")
                    foreach (var enemy in Mummy.All)
                        if (enemy && enemy.carriesKey && !enemy.IsDead)
                        {
                            target = enemy.transform;
                            guarded = true;
                            break;
                        }
            }
            if (!target)
            {
                goal.target = null;
                goal.detail = status ?? (Coop.Active ? "Check partner’s satchel" : "Missing from level");
                if (goal == selectedGoal) selectedGoal = null;
                continue;
            }
            var at = target.position;
            if (goal.target == target && goal.guarded == guarded && Layout.Cell(goal.lastPosition) == Layout.Cell(at)) continue;
            goal.target = target;
            goal.guarded = guarded;
            goal.lastPosition = at;
            goal.detail = (guarded ? "Guardian  ·  " : "") + QuestItems.Location(game.Level, at);
        }
    }

    void OnDestroy()
    {
        if (ink) Destroy(ink);
    }

    static Vector2 Plan(Vector3 p) => new Vector2(p.x, -p.z);

    public void ResetMapPreview()
    {
        previewLevel = null;
        chartFrame = -10; // Even a same-frame reopen must rebuild the live map.
    }

    public void ToggleMapPreview()
    {
        if (!game.MapOpen || !game.Player || DevConsole.FullMap || !game.CanPreviewNextMap) return;
        var state = game.State;
        previewLevel = PreviewingNext ? null : LevelLoader.Load(state.level + 1);
        Survey(state);
        chartFrame = Time.frameCount;
    }

    void Survey(GameState state)
    {
        developerChart = DevConsole.FullMap;
        chartView = game.View;
        IndexGoals();
        allRooms = developerChart || PreviewingNext;
        var level = ChartLevel;
        // Only the floor plan comes from the next level. Never include the live
        // explorer, trail, hidden chambers or collectibles in the preview bounds.
        var routes = PreviewingNext ? Layout.Preview(level, state.layoutSeed) : Layout.Routes;
        Vector2 low = Plan(PreviewingNext ? WorldBuilder.Center(level.rooms[0]) : game.Player.transform.position), high = low;
        void Include(Vector3 point, float width = 0, float length = 0)
        {
            Vector2 half = new Vector2(width, length) * .5f;
            low = Vector2.Min(low, Plan(point) - half);
            high = Vector2.Max(high, Plan(point) + half);
        }
        foreach (RoomData room in level.rooms)
            if (allRooms || state.visited.Contains(room.id))
                Include(WorldBuilder.Center(room), room.width, room.depth);
        if (allRooms)
            foreach (var route in routes)
            {
                foreach (var cell in route.floor.Keys) Include(Layout.CellCentre(cell, 0), 1, 1);
                if (!route.straight) continue;
                Include(route.straightStart, 3, 3);
                Include(route.straightEnd, 3, 3);
            }
        var ascent=PreviewingNext ? null : game.View.summit;
        bool climbed=ascent && (developerChart || ascent.Revealed);
        if (climbed)
        {
            Include(ascent.Start,3,3);
            Include(ascent.Centre,GoldenSummit.Radius*2,GoldenSummit.Radius*2);
        }
        if (developerChart)
        {
            foreach (var area in Secrets.Chambers) Include(area.center, area.size.x, area.size.z);
            foreach (var area in Underworld.Areas) Include(area.center, area.size.x, area.size.z);
            if (Portal.Current) Include(Portal.Current.Centre, 8, 8);
            foreach (var pickup in Interactable.Active)
                if (pickup && pickup.kind == InteractKind.Item) Include(pickup.transform.position);
        }
        if (!PreviewingNext)
        {
            if (Coop.Partner) Include(Coop.Partner.transform.position);
            foreach (Vector3 point in game.Trail) Include(point);
        }
        middle = (high + low) / 2;
        metres = Mathf.Max(32, Mathf.Max(high.x - low.x, (high.y - low.y) * 1.2f) + 12);
        if (developerChart) metres *= 1.06f; // Fit the badges as well as the floors.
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
            if (Portal.Current)
            {
                var portal = Portal.Current;
                Vector3 span = portal.Centre - portal.Foot;
                Mark((portal.Centre + portal.Foot) * .5f, (Mathf.Abs(span.x) + Portal.OpeningWidth) * pixels,
                    (Mathf.Abs(span.z) + Portal.OpeningWidth) * pixels, stairsPin);
                Mark(portal.Centre, 7 * pixels, 7 * pixels, stairsPin);
            }
            foreach (var secret in WorldBuilder.SecretPlans)
                Mark(secret.origin, secret.Width * pixels, secret.Width * pixels, purple);
        }
        if (allRooms)
        {
            var path = new Color32(177, 143, 97, 204);
            // Layout removes floor cells in the walls: the physical doorway
            // supplies those metres. Join both thresholds on the chart too.
            void Threshold(Door door)
            {
                float width = WorldBuilder.DoorWidth * pixels;
                Mark(door.face - door.outward * (Layout.WallThickness * .5f), width, width, path);
            }
            foreach (var route in routes)
            {
                Threshold(route.a);
                Threshold(route.b);
                foreach (var cell in route.floor.Keys)
                    Mark(Layout.CellCentre(cell, 0), pixels, pixels, path);
                if (!route.straight) continue;
                Vector3 size = route.straightEnd - route.straightStart;
                Mark((route.straightStart + route.straightEnd) * .5f,
                    (Mathf.Abs(size.x) + 3) * pixels, (Mathf.Abs(size.z) + 3) * pixels, path);
            }
        }
        if (climbed)
        {
            Vector3 span=ascent.Span;
            Mark(ascent.Start+span*.5f,(Mathf.Abs(span.x)+3)*pixels,
                (Mathf.Abs(span.z)+3)*pixels,stairsPin);
            float edge=2*GoldenSummit.Radius*pixels;
            Mark(ascent.Centre,edge,edge,new Color32(223,166,53,231));
        }
        // A single draw for up to 4,000 individual steps. Never draw a
        // connecting line across a teleport, collapse or hidden area.
        if (!PreviewingNext)
            foreach (Vector3 point in game.Trail) Mark(point, 4, 4, new Color32(255, 219, 132, 213));
        ink.SetPixels32(inkPixels);
        ink.Apply(false);
    }

    float ChartScale => 780 / metres * Mathf.Pow(1.5f, zoomStep);

    void Zoom(int change)
    {
        if (!PreviewingNext && zoomStep == 0 && change > 0) pan = Plan(game.Player.transform.position) - middle;
        zoomStep = Mathf.Clamp(zoomStep + change, 0, 4);
        if (zoomStep == 0) selectedGoal = null;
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
        if (!DevConsole.FullMap && game.CanPreviewNextMap &&
            (keys != null && keys[PreviewShortcut].wasPressedThisFrame || pad != null && pad.buttonNorth.wasPressedThisFrame))
        {
            ToggleMapPreview();
            return;
        }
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

    void DrawGoalList(Rect frame, float s)
    {
        Rect R(float x, float y, float w, float h) => new Rect(frame.x + x*s, frame.y + y*s, w*s, h*s);
        float rowHeight = Mathf.Min(85, 563f / Mathf.Max(1, goals.Count));
        float y = 156;
        for (int i = 0; i < goals.Count; i++)
        {
            MapGoal goal = goals[i];
            if (i == 0 || goals[i-1].relic != goal.relic)
            {
                Label(R(860,y,370,34), goal.relic ? "RELICS" : "PUZZLE TOOLS", 18*s, goal.Colour, true);
                y += 34;
            }
            var row = R(849, y, 392, rowHeight - 3);
            bool hover = false;
            if (goal.target && UiStyle.Hit(row, out hover))
            {
                selectedGoal = goal;
                zoomStep = Mathf.Max(3, zoomStep);
                pan = Plan(goal.target.position) - middle;
                LimitPan();
            }
            if (Event.current.type == EventType.Repaint)
            {
                bool hot = hover || goal == selectedGoal;
                Fill(row, hot ? new Color32(36, 85, 80, 249) : new Color32(6, 17, 19, 158));
                Color tone = goal.target ? goal.Colour : MenuView.Muted;
                ExpeditionMarks.Draw(goal.target ? ExpeditionMarks.Mark.Dot : ExpeditionMarks.Mark.Ring,
                    row.x + 26*s, row.center.y, 39*s, tone);
                Label(new Rect(row.x, row.y, 52*s, row.height), goal.letter, 21*s,
                    goal.target ? MenuView.Ink : tone, true, MiddleCenter);
                float top = y + (rowHeight - 59) * .5f;
                Label(R(903, top, 330, 29), goal.label, 22*s, goal.target ? ivory : tone, true);
                Label(R(903, top+29, 330, 27), goal.detail, 19*s, goal.detail == "Missing from level" ? MenuView.Warning : tone);
            }
            y += rowHeight;
        }
        Label(R(849,797,392,40), "Select a bright row to zoom in.", 19*s, MenuView.Muted, false, MiddleCenter);
    }

    void DrawMap(GameState state)
    {
        if (!game.Player) return;
        bool canSwitch = !DevConsole.FullMap && game.CanPreviewNextMap;
        if (PreviewingNext && (!canSwitch || chartView != game.View || chartFrame < Time.frameCount - 1))
            ResetMapPreview();
        if (!ink || chartView != game.View || chartFrame < Time.frameCount - 1 || developerChart != DevConsole.FullMap)
            Survey(state);
        chartFrame = Time.frameCount;
        var frame = ReadingTable(out float s);
        Rect R(float x, float y, float w, float h) => new Rect(frame.x + x*s, frame.y + y*s, w*s, h*s);
        Rect region = R(47, 142, 780, 650);
        if (canSwitch)
        {
            if (MenuView.Button(R(849,26,199,58), "Current level", !PreviewingNext, 21) && PreviewingNext)
                ToggleMapPreview();
            if (MenuView.Button(R(1054,26,187,58), "Next level", PreviewingNext, 21) && !PreviewingNext)
                ToggleMapPreview();
        }
        var level = ChartLevel;
        var rooms = level.rooms;
        int hot = -1;
        Label(R(47, 22, canSwitch ? 450 : 764, 64), level.name, 36*s, ivory, true);
        Label(canSwitch ? R(505, 28, 313, 57) : R(854, 28, 382, 57),
            PreviewingNext ? "LEVEL " + Number(level.number) + "    /    PREVIEW" :
            "LEVEL " + Number(state.level) + "    /    " + Number(state.visited.Count) + " of " + Number(rooms.Length) + " explored",
            22*s, PreviewingNext ? amber : mint, true, MiddleRight);
        MenuView.Line(frame.x + 44*s, frame.y + 96*s, 1200*s, MenuView.Rule);
        if (developerChart)
        {
            LocateGoals(state);
            Label(R(49, 100, 206, 40), "DEVELOPER MAP", 20*s, ivory, true);
            Label(R(261,100,119,40), "Treasure", 19*s, relicPin);
            Label(R(382,100,112,40), "Supplies", 19*s, companion);
            Label(R(498,100,108,40), "Enemies", 19*s, MenuView.Warning);
            Label(R(611,100,216,40), "Hidden areas", 19*s, hiddenArea);
            if (MenuView.Button(R(849,104,215,46), "Relics & tools", showGoals, 21)) showGoals = true;
            if (MenuView.Button(R(1069,104,172,46), "Chambers", !showGoals, 21)) showGoals = false;
            if (showGoals) DrawGoalList(frame, s);
        }
        else
        {
            if (canSwitch)
            {
                Label(R(49,100,566,40), "Crystal of Thoth   •   Preview ends when you leave level " + Number(state.level) + ".",
                    20*s, amber);
                string key = PadInput.Active ? PadInput.Label("Lamp") : Controls.KeyLabel(PreviewShortcut);
                Label(R(620,100,201,40), key + "   Switch maps", 20*s, ivory, true, MiddleRight);
                if (Coop.Active) Label(R(1060,100,169,40), "Co-op live", 19*s, mint, false, MiddleRight);
            }
            else
                Label(R(49, 100, 777, 40), Coop.Active ? "Co-op continues while you read the map." :
                    "The game is paused while you read the map.", 20*s, Coop.Active ? amber : MenuView.Muted);
            Label(R(866, 100, 363, 40), "CHAMBERS", 19*s, amber, true);
        }

        int shown = 0;
        for (int i = 0; !showGoals && i < rooms.Length; ++i)
        {
            var room = rooms[i];
            bool known = PreviewingNext || state.visited.Contains(room.id);
            if (!known && !allRooms) continue;
            Rect row = R(849, (developerChart ? 155 : 143) + 40*shown++, 392, 39);
            bool selected = UiStyle.Hit(row, out bool hover);
            if (hover) hot = i;
            if (selected)
            {
                selectedGoal = null;
                zoomStep = Mathf.Max(2, zoomStep);
                pan = Plan(WorldBuilder.Center(room)) - middle;
                LimitPan();
            }
            bool current = !PreviewingNext && room.id == state.room;
            if (Event.current.type != EventType.Repaint) continue;
            if (hover || current) Fill(row, hover ? new Color32(98, 79, 45, 245) : new Color32(28, 72, 70, 230));
            Color colour = current ? mint : hover ? amber : known ? ivory : MenuView.Muted;
            Label(new Rect(row.x, row.y, 50*s, row.height), Number(i+1), 20*s, current ? mint : amber, true, MiddleCenter);
            Label(new Rect(row.x + 58*s, row.y, 322*s, row.height), room.name, 22*s, colour, current || hover);
        }
        if (Event.current.type == EventType.Repaint)
        {
            if (!allRooms && shown <= 12)
                MenuView.Text(R(866, 164 + 40*shown, 338, 107),
                    PreviewingNext ? "Select a room to zoom in." : "Amber packs mark fallen explorers with gear. Select a room to zoom in.", 20*s, MenuView.Muted, false, UpperLeft, true);
            PaintChart(region, state, hot, s);
            if (PreviewingNext)
                Label(R(50,799,774,38), "Rooms and passages only. Select a chamber to zoom in.", 21*s, amber);
            else
            {
                Label(R(50, 799, 210, 38), "You", 21*s, mapMarker, true);
                Label(R(145, 799, 205, 38), "Your route", 21*s, amber);
                Label(R(328, 799, 239, 38), "Last chamber", 21*s, mint);
                if (developerChart && Portal.Current) Label(R(517, 799, 136, 38), "Exit stairs", 21*s, stairsPin);
                if (Coop.Active) Label(R(640, 799, 180, 38), Coop.PartnerName, 21*s, companion, true, MiddleRight);
            }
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

    // The chamber boxes and ink are the two layers of the chart. Test both
    // when looking for blank space, without tracing each passage every frame.
    bool ClearBadgeSpace(Vector2 point, Rect inkRect, float s)
    {
        var footprint = new Rect(point - Vector2.one * (20*s), Vector2.one * (40*s));
        foreach (Rect room in chamberRects)
            if (room.Overlaps(footprint)) return false;

        // Sample the footprint in the existing CPU texture, with +Y upwards.
        float texels = InkSize / inkRect.width;
        float cx = (point.x - inkRect.x) * texels;
        float cy = (inkRect.yMax - point.y) * texels;
        for (int y = -20; y <= 20; y += 5)
        {
            int row = Mathf.FloorToInt(cy + y * s * texels);
            if ((uint)row >= InkSize) continue;
            for (int x = -20; x <= 20; x += 5)
            {
                int col = Mathf.FloorToInt(cx + x * s * texels);
                if ((uint)col < InkSize && inkPixels[row * InkSize + col].a != 0) return false;
            }
        }
        return true;
    }

    Vector2 BadgePoint(Vector2 spot, Rect clip, Rect inkRect, float s)
    {
        bool Available(Vector2 p)
        {
            if (p.x < 22*s || p.y < 22*s || p.x > clip.width - 22*s || p.y > clip.height - 22*s) return false;
            foreach (var used in badges)
                if ((p - used).sqrMagnitude < 41*41*s*s) return false;
            return true;
        }
        if (zoomStep >= 2 && Available(spot)) return spot;
        Vector2 fallback = spot;
        for (int ring = 0; ring < 4; ++ring)
            for (int i = 0; i < 16; ++i)
            {
                float angle = (i - 4) * Mathf.PI / 8;
                Vector2 p = spot + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ((44 + 17*ring)*s);
                if (!Available(p)) continue;
                if (fallback == spot) fallback = p;
                if (ClearBadgeSpace(p, inkRect, s)) return p;
            }
        return fallback;
    }

    static void DrawTether(Vector2 spot, Vector2 point, Color colour, float s)
    {
        var delta = point - spot;
        float length = delta.magnitude;
        Matrix4x4 saved = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, spot);
        MenuView.Fill(new Rect(spot.x, spot.y - 2*s, length, 4*s), deep);
        MenuView.Fill(new Rect(spot.x, spot.y - s, length, 2*s), colour);
        GUI.matrix = saved;
        ExpeditionMarks.Draw(ExpeditionMarks.Mark.Dot, spot.x, spot.y, 15*s, deep);
        ExpeditionMarks.Draw(ExpeditionMarks.Mark.Dot, spot.x, spot.y, 10*s, colour);
    }

    void PaintGoals(Vector2 origin, float scale, Rect clip, Rect inkRect, float s)
    {
        foreach (var goal in goals)
        {
            goal.visible = false;
            if (!goal.target) continue;
            var spot = origin + Plan(goal.target.position) * scale;
            if (!clip.Contains(spot)) continue;
            Vector2 point = BadgePoint(spot, clip, inkRect, s);
            badges.Add(point);
            goal.visible = true;
            goal.badge = point;
            if (point != spot) DrawTether(spot, point, goal.Colour, s);
        }
        // Draw every letter above the leader lines, including where several
        // returned items stand together on the same plinth.
        foreach (var goal in goals)
        {
            if (!goal.visible) continue;
            Vector2 point = goal.badge;
            if (goal == selectedGoal)
                ExpeditionMarks.Draw(ExpeditionMarks.Mark.Ring, point.x, point.y, 51*s, ivory);
            ExpeditionMarks.Draw(ExpeditionMarks.Mark.Dot, point.x, point.y, 41*s, MenuView.Ink);
            ExpeditionMarks.Draw(ExpeditionMarks.Mark.Dot, point.x, point.y, 35*s, goal.Colour);
            Label(new Rect(point.x-16*s, point.y-16*s, 32*s, 32*s), goal.letter, 21*s, MenuView.Ink, true, MiddleCenter);
        }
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
        var rooms = ChartLevel.rooms;
        chamberRects.Clear();
        for (int i = 0; i < rooms.Length; i++)
        {
            var room = rooms[i];
            bool known = PreviewingNext || state.visited.Contains(room.id);
            if (!known && !allRooms) continue;
            var size = new Vector2(room.width, room.depth) * scale;
            var rect = new Rect(At(WorldBuilder.Center(room)) - size*.5f, size);
            if (!clip.Overlaps(rect)) continue;
            if (developerChart) chamberRects.Add(rect);
            bool current = !PreviewingNext && room.id == state.room;
            Fill(rect, hot == i ? ivory : current ? mint : known ? amber : MenuView.Muted);
            float edge = Mathf.Max(1, (current || hot == i ? 3 : 1.6f) * s);
            Fill(new Rect(rect.x + edge, rect.y + edge, rect.width - 2*edge, rect.height - 2*edge),
                 hot == i ? new Color32(114, 84, 42, 255) : current ? new Color32(26, 85, 82, 255) :
                 known ? new Color32(78, 63, 43, 238) : new Color32(43, 47, 49, 230));
        }
        float width = metres * scale;
        var inkRect = new Rect(clip.center - pan*scale - .5f*width*Vector2.one, width*Vector2.one);
        GUI.DrawTexture(inkRect, ink);
        if (!PreviewingNext)
            foreach (var cache in game.View.caches)
            {
                if (!cache || cache.Tomb || !cache.Target || !cache.Target.isActiveAndEnabled ||
                    !(allRooms || state.visited.Contains(cache.Room))) continue;
                var at = At(cache.transform.position);
                ExpeditionMarks.Draw(ExpeditionMarks.Mark.Pack, at.x, at.y, 21*s, amber);
            }
        if (!PreviewingNext && Settings.Current.limitedAmmo)
            foreach (var chest in game.View.supplies.Chests)
                if (chest.target && chest.target.isActiveAndEnabled && (allRooms || state.visited.Contains(chest.room)))
                    ExpeditionMarks.Draw(ExpeditionMarks.Mark.Pack, At(chest.target.transform.position).x,
                        At(chest.target.transform.position).y, 18*s, mint);
        if (!PreviewingNext && game.View.summit && (developerChart || game.View.summit.Revealed))
        {
            var centre=At(game.View.summit.Centre);
            Label(new Rect(centre.x-96*s,centre.y-43*s,192*s,28*s),"Golden Summit",17*s,ivory,true,MiddleCenter);
        }
        if (developerChart)
        {
            badges.Clear();
            badges.Add(new Vector2(region.width - 37*s, 27*s));
            badges.Add(At(game.Player.transform.position));
            if (Coop.Partner) badges.Add(At(Coop.Partner.transform.position));
            foreach (var thing in Interactable.Active)
            {
                if (!thing || thing.kind != InteractKind.Item && thing.kind != InteractKind.Ankh) continue;
                string item = thing.itemName ?? "";
                if (QuestItems.Required(game.Level, item)) continue;
                bool treasure = item.StartsWith("gold coin") || item == "coin chest" || item == "golden idol" ||
                    item == "magic armor" || item == "crystal of thoth" || Codex.IsRelic(item);
                Dot(At(thing.transform.position), 10, treasure ? new Color(1f,.82f,.2f) : new Color(.4f,.8f,1f));
            }
            foreach (var enemy in Mummy.All)
                if (enemy && enemy.health > 0) Dot(At(enemy.transform.position), 11, new Color(1f,.36f,.28f));
        }
        Vector2 me = PreviewingNext ? Vector2.zero : At(game.Player.transform.position);
        for (int i = 0; !showGoals && i < rooms.Length; i++)
        {
            var room = rooms[i];
            if (!allRooms && !state.visited.Contains(room.id)) continue;
            Vector2 p = At(WorldBuilder.Center(room));
            if (!PreviewingNext && (p-me).sqrMagnitude < 31*31*s*s) p.y = me.y + 29*s;
            if (!clip.Contains(p)) continue;
            if (developerChart) badges.Add(p);
            Dot(p, 34, deep);
            Label(new Rect(p.x - 17*s, p.y - 16*s, 34*s, 32*s), Number(i+1), 20*s,
                  !PreviewingNext && room.id == state.room ? mint : ivory, true, MiddleCenter);
        }
        if (developerChart) PaintGoals(origin, scale, clip, inkRect, s);
        if (!PreviewingNext)
        {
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
        }
        Label(new Rect(region.width - 61*s, 8*s, 48*s, 38*s), "N ↑", 22*s, ivory, true, MiddleCenter);
        GUI.EndGroup();
    }
}
