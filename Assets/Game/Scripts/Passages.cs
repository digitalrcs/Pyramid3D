// Passages.cs
// Winding corridors. Instead of a straight tunnel, an open passage leaves a
// room, turns aside, runs on, turns back and enters the next room, and a short
// dead-end alcove branches off the middle (a good hiding place for a tool or
// an ankh).
//
// How it works: the passage is laid out on a grid of 1 m squares, in its own
// frame ("along" from the first doorway to the second, "across" sideways).
// Every square on the path is floor; every edge between a floor square and a
// non-floor square becomes wall, except where the doorways are. Neighbouring
// squares and edges are merged into longer blocks so there are few objects.

using System.Collections.Generic;
using UnityEngine;

public static class Passages
{
    const float Height = 3.6f;
    const int HalfWidth = 1;          // Floor squares either side of the centre line (3 m wide).

    // Builds the passage between two doorways and returns the alcove's floor spot.
    public static Vector3 BuildWinding(Vector3 start, Vector3 end, Transform parent, string name, int seed)
    {
        Vector3 along = (end - start); along.y = 0;
        float length = along.magnitude;
        along /= length;
        Vector3 across = new Vector3(along.z, 0, -along.x);
        int cells = Mathf.Max(6, Mathf.RoundToInt(length));
        float step = length / cells;   // Squares stretch slightly so the passage meets both doors exactly.

        System.Random random = new System.Random(seed);
        int side = random.Next(2) == 0 ? 1 : -1;
        int jog = cells >= 14 ? 5 : 4;
        int turnIn = Mathf.Min(3, cells / 4), turnOut = cells - 1 - turnIn;

        // Mark the floor squares: out of the first door, aside, onward, back, into the second door.
        HashSet<Vector2Int> floor = new HashSet<Vector2Int>();
        void Strip(int i0, int i1, int j0, int j1)
        {
            for (int i = Mathf.Min(i0, i1); i <= Mathf.Max(i0, i1); i++)
                for (int j = Mathf.Min(j0, j1); j <= Mathf.Max(j0, j1); j++)
                    floor.Add(new Vector2Int(i, j));
        }
        int offset = side * jog;
        Strip(0, turnIn + HalfWidth, -HalfWidth, HalfWidth);
        Strip(turnIn - HalfWidth, turnIn + HalfWidth, 0, offset + side * HalfWidth);
        Strip(turnIn - HalfWidth, turnOut + HalfWidth, offset - HalfWidth, offset + HalfWidth);
        Strip(turnOut - HalfWidth, turnOut + HalfWidth, 0, offset);
        Strip(turnOut - HalfWidth, cells - 1, -HalfWidth, HalfWidth);
        // A dead-end alcove off the far side of the middle run.
        int middle = (turnIn + turnOut) / 2;
        int alcoveStart = offset + side * (HalfWidth + 1), alcoveEnd = offset + side * (HalfWidth + 4);
        Strip(middle - HalfWidth, middle + HalfWidth, alcoveStart, alcoveEnd);

        GameObject root = Shapes.Root(name, parent, start);
        Transform t = root.transform;
        Vector3 Point(float i, float j) => start + along * (i * step) + across * j;

        // Floor and ceiling: one block per run of squares along each "across" line.
        Material floorMaterial = Art.Floor(new Vector2(1, 1));
        Material ceiling = Art.Ceiling(new Vector2(1, 1));
        foreach (int j in Columns(floor))
            foreach (Vector2Int run in Runs(floor, j))
            {
                Vector3 centre = Point((run.x + run.y + 1) / 2f, j);
                float span = (run.y - run.x + 1) * step;
                Block("Floor", t, centre + Vector3.down * 0.25f, along, across, span, 1f, 0.5f, floorMaterial);
                Block("Ceiling", t, centre + Vector3.up * (Height + 0.25f), along, across, span, 1f, 0.5f, ceiling);
            }

        // Walls on every floor edge that faces solid rock, except the two doorways.
        Material stone = Art.Sandstone(new Vector2(2, 1));
        foreach (Vector2Int cell in floor)
        {
            foreach (Vector2Int dir in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
            {
                Vector2Int next = cell + dir;
                if (floor.Contains(next)) continue;
                bool doorway = (next.x < 0 || next.x >= cells) && Mathf.Abs(cell.y) <= HalfWidth;
                if (doorway) continue;
                // Wall block one square thick on the rock side of the edge.
                Vector3 centre = Point(cell.x + 0.5f + dir.x, cell.y + dir.y) + Vector3.up * (Height / 2f);
                Block("Wall", t, centre, along, across, step, 1f, Height, stone);
            }
        }
        // A carved panel at the end of the alcove.
        Vector3 alcoveSpot = Point(middle + 0.5f, alcoveEnd - side * 0.8f);
        Vector3 panel = Point(middle + 0.5f, alcoveEnd + side * 0.45f) + Vector3.up * 1.8f;
        GameObject relief = Shapes.Part(PrimitiveType.Cube, "Alcove carving", t, Vector3.zero, Vector3.one, Art.Carving("glyphs_painted", new Vector2(1, 1)));
        relief.transform.position = panel;
        relief.transform.rotation = Quaternion.LookRotation(-across * side);
        relief.transform.localScale = new Vector3(2.6f, 2.8f, 0.05f);
        return alcoveSpot;
    }

    static IEnumerable<int> Columns(HashSet<Vector2Int> floor)
    {
        HashSet<int> seen = new HashSet<int>();
        foreach (Vector2Int cell in floor) if (seen.Add(cell.y)) yield return cell.y;
    }

    // Contiguous ranges of "along" positions in one column, as (first, last).
    static List<Vector2Int> Runs(HashSet<Vector2Int> floor, int j)
    {
        List<int> xs = new List<int>();
        foreach (Vector2Int cell in floor) if (cell.y == j) xs.Add(cell.x);
        xs.Sort();
        List<Vector2Int> runs = new List<Vector2Int>();
        for (int k = 0; k < xs.Count; k++)
        {
            int first = xs[k];
            while (k + 1 < xs.Count && xs[k + 1] == xs[k] + 1) k++;
            runs.Add(new Vector2Int(first, xs[k]));
        }
        return runs;
    }

    // A box sized in the passage's own frame (length along, width across, height up).
    static void Block(string name, Transform parent, Vector3 centre, Vector3 along, Vector3 across, float length, float width, float height, Material material)
    {
        GameObject block = Shapes.Part(PrimitiveType.Cube, name, parent, Vector3.zero, Vector3.one, material, true);
        block.transform.position = centre;
        block.transform.rotation = Quaternion.LookRotation(along);
        block.transform.localScale = new Vector3(width, height, length);
    }
}
