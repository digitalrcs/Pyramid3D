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
        const int Floor = 0, Ceiling = 1, Carving = 2, Foot = 3, Trim = 4;
        readonly Transform parent;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector4> tangents = new List<Vector4>();
        readonly List<int>[] faces = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };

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

        public void Wall(Vector3 centre, Vector3 size, float ground, int visible = 15)
        {
            Solid("Wall", centre, size);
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
                void Panel(int surface, float bottom, float top, float tile)
                {
                    bottom = Mathf.Max(low, bottom);
                    top = Mathf.Min(high, top);
                    if (top <= bottom) return;
                    edge.y = (bottom + top) * .5f;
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

        public void Finish()
        {
            if (vertices.Count == 0) return;
            var owner = parent.gameObject.AddComponent<PassageStone>();
            var mesh = owner.geometry = new Mesh { name = "Passage masonry" };
            if (vertices.Count >= 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTangents(tangents);
            Material[] stone = { Art.Floor(Vector2.one), Art.Carving("Nut", Vector2.one),
                Art.Carving(pattern, Vector2.one), Art.Basalt(), Art.Named("gilt") };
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
            parent.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            parent.gameObject.AddComponent<MeshRenderer>().SetSharedMaterials(materials);
        }
    }
}
