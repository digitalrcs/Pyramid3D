// Passages.cs
// Builds the passages that Layout.cs has routed: floor, ceiling and walls on a
// grid of 1 m squares. Each floor square has its own height, so a passage
// between rooms at different levels becomes a stairway, one step per square.
//
// Every edge between a floor square and solid rock becomes wall, except at the
// doorways and above a hidden chamber's false wall. Floor and ceiling squares
// in a row at the same height are merged into longer blocks.

using System.Collections.Generic;
using UnityEngine;

public static class Passages
{
    public const float Height = 3.6f;

    static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    public static void Build(Route route, Transform parent)
    {
        GameObject root = Shapes.Root("Passage " + route.exit.from + " to " + route.exit.to, parent, Vector3.zero);
        Transform t = root.transform;
        var stone = new PassageStone.Builder(t);
        bool stairs = false;

        // Floor and ceiling, merged along each row of squares at one height.
        Dictionary<(int row, float h), List<int>> rows = new Dictionary<(int, float), List<int>>();
        foreach (var pair in route.floor)
        {
            float h = Mathf.Round(pair.Value * 100f) / 100f;
            if (!rows.TryGetValue((pair.Key.y, h), out List<int> xs)) { xs = new List<int>(); rows[(pair.Key.y, h)] = xs; }
            xs.Add(pair.Key.x);
            if (Mathf.Abs(h - route.a.face.y) > 0.01f) stairs = true;
        }
        foreach (var pair in rows)
        {
            List<int> xs = pair.Value;
            xs.Sort();
            for (int k = 0; k < xs.Count; k++)
            {
                int first = xs[k];
                while (k + 1 < xs.Count && xs[k + 1] == xs[k] + 1) k++;
                float length = xs[k] - first + 1;
                float h = pair.Key.h;
                Vector3 centre = new Vector3(first + length / 2f, h, pair.Key.row + 0.5f);
                stone.Course("Floor", centre + Vector3.down * 0.5f, new Vector3(length, 1f, 1f), false);
                stone.Course("Ceiling", centre + Vector3.up * (Height + 0.25f), new Vector3(length, 0.5f, 1f), true);
            }
        }

        // Walls: each rock square beside the floor, tall enough for every floor square it borders.
        Dictionary<Vector2Int, Vector2> walls = new Dictionary<Vector2Int, Vector2>();
        foreach (var pair in route.floor)
            foreach (Vector2Int side in Sides)
            {
                Vector2Int rock = pair.Key + side;
                if (route.floor.ContainsKey(rock) || route.open.Contains(rock)) continue;
                float bottom = pair.Value - 1f, top = pair.Value + Height + 0.5f;
                if (walls.TryGetValue(rock, out Vector2 extent)) walls[rock] = new Vector2(Mathf.Min(extent.x, bottom), Mathf.Max(extent.y, top));
                else walls[rock] = new Vector2(bottom, top);
            }
        foreach (var pair in walls)
        {
            float bottom = pair.Value.x, top = pair.Value.y;
            if (route.gaps.TryGetValue(pair.Key, out float gapTop)) bottom = gapTop;   // Only the part above a hidden chamber's opening.
            if (top - bottom < 0.05f) continue;
            int visible = 0;
            for (int i = 0; i < Sides.Length; i++)
            {
                var adjacent = pair.Key + Sides[i];
                if (route.floor.ContainsKey(adjacent) || !walls.ContainsKey(adjacent) || route.gaps.ContainsKey(adjacent))
                    visible |= 1 << i;
            }
            stone.Wall(new Vector3(pair.Key.x + .5f, (bottom + top) / 2, pair.Key.y + .5f),
                new Vector3(1, top - bottom, 1), pair.Value.x + 1, visible);
        }
        stone.Finish();

        // Lock each oil bowl to a passage slot for saves and partner joins.
        int count = stairs ? (route.line.Count > 8 ? 2 : 0) : Mathf.Min(3, (route.line.Count + 6) / 14);
        for (int i = 0; i < count; i++)
        {
            int index = (i + 1) * route.line.Count / (count + 1);
            Vector2Int cell = route.line[index];
            if (route.floor.TryGetValue(cell, out float h))
                LightWay(t, Layout.CellCentre(cell, h), stairs, route.exit, i);
        }
    }

    internal static void LightWay(Transform parent, Vector3 floor, bool stairs, ExitData exit, int index)
    {
        var torch = Shapes.Root(stairs ? "Stair light" : "Passage light", parent, floor + Vector3.up * 2.8f);
        var glow = Shapes.Root("Brazier light", torch.transform, Vector3.zero);
        var light = Atmosphere.PointLight(glow, new Color(1f, .66f, .36f), stairs ? 7f : 5.9f, stairs ? 2.5f : 1.12f, false);
        if (!stairs) Atmosphere.NoHaze(light);
        glow.AddComponent<Flicker>();
        string key = WallTorch.Key("passage-" + exit.from + "-" + exit.to, index.ToString());
        Firelight.HangingBowl(torch.transform, Height - 2.8f, stairs ? .82f : .72f, key, light);
    }
}
