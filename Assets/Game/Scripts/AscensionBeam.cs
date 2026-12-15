using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// This belongs to the persistent game, so the same beam can follow the
// explorer through a level rebuild. All animation is driven by the transfer.
internal sealed class AscensionBeam
{
    const float Height = 5.6f;
    static readonly int Ascent = Shader.PropertyToID("_Ascent");
    readonly GameObject root;
    readonly Light pool, crown;
    readonly Mesh mesh;
    readonly Material material;

    internal AscensionBeam(Transform parent)
    {
        root = Shapes.Root("Solar passage", parent, Vector3.zero);
        var shader = Resources.Load<Shader>("Materials/AscensionBeam");
        if (shader && shader.isSupported)
        {
            material = new Material(shader) { name = "Light of Ra", hideFlags = HideFlags.DontSave };
            mesh = CreateMesh();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var surface = root.AddComponent<MeshRenderer>();
            surface.sharedMaterial = material;
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
            surface.lightProbeUsage = LightProbeUsage.Off;
            surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
            surface.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        // Unshadowed, finite emitters ground the effect on stone and fabric.
        // These remain available even if the transparent shader is unsupported.
        pool = Atmosphere.Bounce(root.transform, Vector3.up * .47f, new Color(.18f, .83f, 1f), 5.2f, 0);
        crown = Atmosphere.Bounce(root.transform, Vector3.up * 2.9f, new Color(1f, .7f, .26f), 6.4f, 0);
        Atmosphere.LightLayers(pool, Atmosphere.WorldLayer | Atmosphere.PartnerLayer);
        Hide();
    }

    internal void Show(Vector3 feet, float time, float strength, bool reduced)
    {
        if (!root) return;
        float energy = Mathf.Clamp01(strength) * (reduced ? .52f : 1f);
        root.transform.position = feet;
        if (material) material.SetVector(Ascent, new Vector4(time, energy, reduced ? .29f : 1f, Height));
        pool.intensity = Atmosphere.Brightness(1.7f * energy);
        crown.intensity = Atmosphere.Brightness(.75f * energy * energy);
        if (!root.activeSelf) root.SetActive(true);
    }

    internal void Hide()
    {
        if (root) root.SetActive(false);
    }

    internal void Dispose()
    {
        if (root) Object.Destroy(root);
        if (material) Object.Destroy(material);
        if (mesh) Object.Destroy(mesh);
    }

    static Mesh CreateMesh()
    {
        const int sides = 96, motes = 156;
        const int count = 5 * (sides + 1) * 2 + motes * 4;
        var points = new List<Vector3>(count);
        var uv = new List<Vector4>(count);
        var triangles = new List<int>((sides * 5 + motes) * 6);
        void Quad(int n)
        {
            triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
            triangles.Add(n + 2); triangles.Add(n + 1); triangles.Add(n + 3);
        }

        // Join two loops. Duplicate the seam to interpolate angles continuously.
        void Strip(float lowerRadius, float upperRadius, float bottom, float top, int kind, int layer)
        {
            for (int j = 0; j <= sides; j++)
            {
                float turn = j / (float)sides;
                float angle = turn * Mathf.PI * 2;
                Vector3 radial = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                points.Add(radial * lowerRadius + Vector3.up * bottom);
                points.Add(radial * upperRadius + Vector3.up * top);
                uv.Add(new Vector4(turn, 0, kind, layer));
                uv.Add(new Vector4(turn, 1, kind, layer));
                if (j > 0) Quad(points.Count - 4);
            }
        }

        Strip(.76f, .98f, 0, Height, 0, 0);
        Strip(1.22f, 1.06f, 0, Height, 1, 1);
        Strip(.94f, .94f, .055f, .33f, 2, 0);
        Strip(1.13f, 1.13f, .37f, .58f, 2, 1);
        Strip(.025f, 1.3f, .024f, .024f, 3, 0);

        // Independent phases never advance the gameplay random stream.
        var random = new System.Random(7321);
        for (int j = 0; j < motes; j++)
        {
            float angle = j * 2.399963f;
            float radius = .52f + .78f * (float)random.NextDouble();
            var centre = new Vector3(Mathf.Sin(angle) * radius, (float)random.NextDouble(), Mathf.Cos(angle) * radius);
            float seed = (float)random.NextDouble();
            for (int k = 0; k < 4; k++)
            {
                points.Add(centre);
                uv.Add(new Vector4((k & 1) * 2 - 1, (k & 2) - 1, 4, seed));
            }
            Quad(points.Count - 4);
        }
        var mesh = new Mesh { name = "Ascent bands, seal and motes", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(points);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0, false);
        // The shader lifts the motes and both inscriptions above their rest positions.
        mesh.bounds = new Bounds(Vector3.up * (Height * .5f), new Vector3(3.2f, Height + .6f, 3.2f));
        mesh.UploadMeshData(true);
        return mesh;
    }
}
