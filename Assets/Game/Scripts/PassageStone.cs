using System.Collections.Generic;
using UnityEngine;

// Each passage has its own renderer, with UVs measured in metres instead of
// stretching a tile over every row of rocks. Collision remains box-based.
// Build one additional moving set of faces on a hidden slab, in the same UV grid.
sealed class PassageStone : MonoBehaviour
{
    Mesh geometry;

    void OnDestroy()
    {
        if (geometry != null) Destroy(geometry);
    }

    internal sealed class Builder
    {
        const int Floor = 0, Ceiling = 1, Carving = 2, Foot = 3, Trim = 4, Recess = 5;
        readonly Transform parent;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector4> tangents = new List<Vector4>();
        readonly List<int>[] faces = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };

        readonly Vector3 origin;
        readonly string pattern;
        readonly bool room;
        public Builder(Transform parent, string wallSurface = null)
        {
            this.parent = parent;
            room = wallSurface != null;
            pattern = wallSurface ?? WorldBuilder.PassageSurface;
            origin = parent.InverseTransformPoint(Vector3.zero);
        }

        // Axes point right and up as seen from the walkable side. All the
        // grids are axis-aligned and unit scale, including a rotated doorway.
        void Face(int surface, Vector3 centre, Vector3 across, Vector3 up, float width, float height, float tile)
        {
            if (height < .0005f || width < .0005f) return;
            Vector3 normal = Vector3.Cross(up, across);
            int first = vertices.Count;
            Vector3 a = centre - .5f * (width * across + height * up);
            Vector2 start = new Vector2(Vector3.Dot(a - origin, across), Vector3.Dot(a - origin, up)) / tile;
            vertices.Add(a);
            vertices.Add(a + up * height);
            vertices.Add(a + up * height + across * width);
            vertices.Add(a + across * width);
            uv.Add(start);
            uv.Add(start + new Vector2(0, height / tile));
            uv.Add(start + new Vector2(width / tile, height / tile));
            uv.Add(start + new Vector2(width / tile, 0));
            for (int i = 0; i < 4; i++)
            {
                normals.Add(normal);
                tangents.Add(new Vector4(across.x, across.y, across.z, -1));
            }
            var indices = faces[surface];
            indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
            indices.Add(first); indices.Add(first + 2); indices.Add(first + 3);
        }

        void Solid(string name, Vector3 centre, Vector3 size)
        {
            // Preserve the original hierarchy for hit tests and hidden walls.
            var box = Shapes.Root(name, parent, centre).AddComponent<BoxCollider>();
            box.size = size;
        }

        // Horizontal floor/ceiling and the four edges (including the risers).
        // The buried side is never visible.
        public void Course(string name, Vector3 centre, Vector3 size, bool ceiling)
        {
            Solid(name, centre, size);
            float sign = ceiling ? -1 : 1;
            int surface = ceiling ? Ceiling : Floor;
            float tile = ceiling ? 4.5f : 3.2f;
            Face(surface, centre + Vector3.up * (sign * size.y / 2), Vector3.right, Vector3.forward * sign,
                size.x, size.z, tile);
            for (int i = -1; i <= 1; i += 2)
            {
                Face(ceiling ? Foot : Floor, centre + Vector3.forward * (i * size.z / 2), -i * Vector3.right, Vector3.up, size.x, size.y, tile);
                Face(ceiling ? Foot : Floor, centre + Vector3.right * (i * size.x / 2), i * Vector3.forward, Vector3.up, size.z, size.y, tile);
            }
        }

        bool pierced;
        public void Wall(Vector3 centre, Vector3 size, float ground, int visible = 15, Vector3 burrow = default)
        {
            Solid("Wall", centre, size);
            WallFaces(centre, size, ground, visible, null, burrow);
        }

        // A recessed drain under the carved course. Keep the full collider,
        // which also closes the space behind the tunnel to rays and players.
        const float Span = .84f, Rise = .46f, Depth = .73f;
        void Drain(Vector3 sill, Vector3 across, Vector3 inward)
        {
            var half = sill - inward * (Depth * .5f);
            var centre = half + Vector3.up * (Rise * .5f);
            Face(Recess, centre - inward * (Depth * .5f), across, Vector3.up, Span, Rise, 1);
            Face(Foot, half + Vector3.up * Rise, across, inward, Span, Depth, 1);
            Face(Foot, half + Vector3.up * .006f, across, -inward, Span, Depth, 1);
            for (int side = -1; side <= 1; side += 2)
            {
                Face(Foot, centre + across * (side * Span * .5f), side * inward, Vector3.up, Depth, Rise, 1);
                var jamb = sill + across * (side * (Span * .5f + .043f)) + Vector3.up * (Rise * .5f);
                Face(Foot, jamb + inward * .034f, across, Vector3.up, .086f, Rise, 1);
                Face(Foot, jamb - across * (side * .043f) + inward * .017f,
                    side * inward, Vector3.up, .034f, Rise, 1);
                Face(Foot, jamb + across * (side * .043f) + inward * .017f,
                    -side * inward, Vector3.up, .034f, Rise, 1);
            }
            // The stone lintel projects a little past the jambs.
            var cap = sill + Vector3.up * (Rise + .053f);
            Face(Foot, cap + inward * .065f, across, Vector3.up, 1.04f, .106f, 1);
            Face(Foot, cap + Vector3.up * .053f + inward * .0325f, across, -inward, 1.04f, .065f, 1);
            Face(Foot, cap - Vector3.up * .053f + inward * .0325f, across, inward, 1.04f, .065f, 1);
            for (int side = -1; side <= 1; side += 2)
                Face(Foot, cap + across * (side * .52f) + inward * .0325f, -side * inward, Vector3.up, .065f, .106f, 1);
        }

        void WallFaces(Vector3 centre, Vector3 size, float ground, int visible, Bounds? socket = null, Vector3 burrow = default)
        {
            for (int side = 0; side < 4; side++)
            {
                if ((visible & (1 << side)) == 0) continue;
                // Same order as the four neighbours in Passages.Sides.
                int sign = side < 2 ? 1 : -1;
                bool alongX = (side & 1) == 0;
                var edge = centre + (alongX ? Vector3.forward * size.z : Vector3.right * size.x) * (.5f * sign);
                var across = alongX ? -sign * Vector3.right : sign * Vector3.forward;
                float width = alongX ? size.x : size.z;
                float low = centre.y - .5f * size.y, high = centre.y + .5f * size.y;
                Vector3 inward = Vector3.Cross(Vector3.up, across);
                bool outlet = !pierced && Vector3.Dot(inward, burrow) > .99f &&
                    width > 3.1f && low <= ground + .01f && high > ground + 1.1f;
                float offset = width > 7 ? width * .19f : 0;
                if (outlet)
                {
                    pierced = true;
                    Vector3 sill = edge + across * offset;
                    sill.y = ground;
                    Drain(sill, across, inward);
                    if (!socket.HasValue)
                    {
                        var mark = Shapes.Root("Scarab drain", parent, sill).AddComponent<ScarabBurrow>();
                        mark.transform.localRotation = Quaternion.LookRotation(inward);
                    }
                }
                void Panel(int surface, float bottom, float top, float tile)
                {
                    bottom = Mathf.Max(low, bottom);
                    top = Mathf.Min(high, top);
                    if (top <= bottom) return;
                    if (outlet && bottom < ground + Rise)
                    {
                        float end = Mathf.Min(top, ground + Rise);
                        edge.y = (bottom + end) * .5f;
                        for (int part = -1; part <= 1; part += 2)
                        {
                            float span = (width - Span) * .5f - part * offset;
                            Face(surface, edge + across * (offset + part * (Span + span) * .5f),
                                across, Vector3.up, span, end - bottom, tile);
                        }
                        bottom = end;
                        if (bottom >= top) return;
                    }
                    edge.y = (bottom + top) * .5f;
                    if (surface == Carving && socket is Bounds hole &&
                        Mathf.Abs(Vector3.Dot(edge - hole.center, Vector3.Cross(Vector3.up, across))) < .001f)
                    {
                        // Only the uninterrupted inner panel is cut. Its outer
                        // face, floor trim and single solid wall collider stay put.
                        float w = Mathf.Abs(Vector3.Dot(hole.size, across));
                        float strip = (width - w) * .5f;
                        Face(surface, edge + Vector3.up * ((hole.max.y - bottom) * .5f),
                            across, Vector3.up, width, top - hole.max.y, tile);
                        Face(surface, edge - Vector3.up * ((top - hole.min.y) * .5f),
                            across, Vector3.up, width, hole.min.y - bottom, tile);
                        for (int end = -1; end <= 1; end += 2)
                            Face(surface, hole.center + across * (end * (w + strip) * .5f),
                                across, Vector3.up, strip, hole.size.y, tile);
                        return;
                    }
                    Face(surface, edge, across, Vector3.up, width, top - bottom, tile);
                }
                Panel(Foot, low, ground + .245f, 1);
                Panel(Trim, ground + .245f, ground + .284f, .5f);
                if (room) Panel(Carving, ground + .284f, high, 4.5f);
                else
                {
                    Panel(Carving, ground + .284f, ground + 3.31f, 4);
                    Panel(Trim, ground + 3.31f, ground + 3.362f, .5f);
                    Panel(Foot, ground + 3.362f, high, 1);
                }
            }
            // A covered gap or moving false wall needs a soffit and top edge.
            if (centre.y - .5f * size.y > ground + .01f)
                Face(Foot, centre - Vector3.up * (.5f * size.y), Vector3.right, Vector3.back, size.x, size.z, 1);
            if (centre.y + .5f * size.y < ground + Passages.Height)
                Face(Foot, centre + Vector3.up * (.5f * size.y), Vector3.right, Vector3.forward, size.x, size.z, 1);
        }

        // A loose ashlar is chosen after room placement. Recut that one blank
        // wall using its original grid so the carved relief crosses the seams.
        internal static Transform FitStone(Transform wall, string pattern, Vector3 contact, Vector3 inward, Vector2 size)
        {
            const float joint = .008f, depth = .26f, bevel = .015f;
            Vector3 right = Vector3.Cross(inward, Vector3.up);
            Vector3 centre = wall.InverseTransformPoint(contact);
            Vector2 gap = size + Vector2.one * (2 * joint);
            Vector3 across = new Vector3(Mathf.Abs(right.x), 0, Mathf.Abs(right.z));
            var cut = new Bounds(centre, across * gap.x + Vector3.up * gap.y);
            var solid = wall.GetComponentInChildren<BoxCollider>();
            var surround = new Builder(wall, pattern);
            var marker = wall.GetComponentInChildren<ScarabBurrow>();
            surround.WallFaces(solid.transform.localPosition, solid.size, 0, 15, cut,
                marker ? wall.InverseTransformDirection(marker.transform.forward) : Vector3.zero);
            surround.Face(Foot, centre - inward * depth, right, Vector3.up, gap.x, gap.y, 1);

            Transform stone = Shapes.Root("Push stone", wall, centre).transform;
            var block = new Builder(stone, pattern);
            block.Face(Carving, Vector3.zero, right, Vector3.up, size.x - 2 * bevel, size.y - 2 * bevel, 4.5f);
            for (int i = 0; i < 4; i++)
            {
                float sign = i < 2 ? 1 : -1;
                bool horizontal = (i & 1) == 0;
                Vector3 edge = sign * (horizontal ? Vector3.up : right);
                Vector3 along = sign * (horizontal ? right : Vector3.down);
                float span = horizontal ? size.x : size.y;
                float side = horizontal ? size.y : size.x;
                float run = .15f;
                // Inside return of the socket, then the sliding block's edge.
                surround.Face(Foot, centre + edge * (side * .5f + joint) - inward * (depth * .5f),
                    along, inward, span + 2 * joint, depth, 1);
                block.Face(Foot, edge * (side * .5f) - inward * (bevel + run * .5f),
                    along, -inward, span, run, 1);
                // Mitre the bevels at the four corners.
                Vector3 inner = edge * (side * .5f - bevel);
                Vector3 outer = edge * (side * .5f) - inward * bevel;
                int first = block.vertices.Count;
                block.Face(Carving, (inner + outer) * .5f, along, (outer - inner).normalized,
                    span, (outer - inner).magnitude, 4.5f);
                block.vertices[first] += along * bevel;
                block.vertices[first + 3] -= along * bevel;
            }
            surround.Finish();
            block.Finish();
            return stone;
        }

        public void Finish()
        {
            if (vertices.Count == 0) return;
            if (!parent.TryGetComponent(out PassageStone owner))
                owner = parent.gameObject.AddComponent<PassageStone>();
            else if (owner.geometry) Object.Destroy(owner.geometry);
            var mesh = owner.geometry = new Mesh { name = "Passage masonry" };
            if (vertices.Count >= 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTangents(tangents);
            Material[] stone = { Art.Floor(Vector2.one), Art.Carving("Nut", Vector2.one),
                Art.Carving(pattern, Vector2.one), Art.DressedBase(), Art.Named("gilt"), Art.Black() };
            var materials = new List<Material>();
            for (int i = 0; i < faces.Length; i++)
                if (faces[i].Count > 0) materials.Add(stone[i]);
            mesh.subMeshCount = materials.Count;
            for (int i = 0, sub = 0; i < faces.Length; i++)
            {
                if (faces[i].Count == 0) continue;
                mesh.SetTriangles(faces[i], sub++, false);
            }
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            if (!parent.TryGetComponent(out MeshFilter filter)) filter = parent.gameObject.AddComponent<MeshFilter>();
            if (!parent.TryGetComponent(out MeshRenderer renderer)) renderer = parent.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.SetSharedMaterials(materials);
        }
    }
}
