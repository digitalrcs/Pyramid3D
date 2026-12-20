using UnityEngine;
using UnityEngine.Rendering;

// A single small 3D flow field and material serve the entire expedition.
// The GPU samples them only inside the bounds of each visible flame. No
// per-frame mesh edits, simulation allocations or changes to the game RNG.
internal static class Firelight
{
    static Material fire, cut;
    static Mesh box;
    static readonly int Flow = Shader.PropertyToID("_Flow");
    static readonly MaterialPropertyBlock values = new MaterialPropertyBlock();
    static int sequence;
    static bool tried;

    static bool Ready()
    {
        if (fire) return true;
        if (tried) return false;
        tried = true;
        Shader shader = Resources.Load<Shader>("Materials/Firelight");
        if (!shader || !shader.isSupported)
        {
            Debug.LogWarning("[Firelight] Missing or unsupported volume shader.");
            return false;
        }
        fire = new Material(shader) { name = "Flowing fire", hideFlags = HideFlags.DontSave };
        cut = new Material(shader) { name = "Omitted baked flame", hideFlags = HideFlags.DontSave };
        cut.SetVector(Flow, Vector4.zero);
        const int side = 32;
        Texture3D noise = new Texture3D(side, side, side, TextureFormat.RGBA32, false)
        {
            name = "Thermal eddies", wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
        };
        byte[] field = new byte[side * side * side * 4];
        new System.Random(11796).NextBytes(field);
        noise.SetPixelData(field, 0);
        noise.Apply(false, true);
        fire.SetTexture("_Eddies", noise);
        box = new Mesh { name = "Fire volume", hideFlags = HideFlags.DontSave };
        box.vertices = new[]
        {
            new Vector3(-.5f,-.5f,-.5f), new Vector3(-.5f,.5f,-.5f),
            new Vector3( .5f, .5f,-.5f), new Vector3( .5f,-.5f,-.5f),
            new Vector3(-.5f,-.5f, .5f), new Vector3(-.5f,.5f, .5f),
            new Vector3( .5f, .5f, .5f), new Vector3( .5f,-.5f, .5f)
        };
        box.triangles = new[] {
            0,1,2, 0,2,3, 4,7,6, 4,6,5, 4,5,1, 4,1,0,
            3,2,6, 3,6,7, 1,5,6, 1,6,2, 4,0,3, 4,3,7
        };
        box.UploadMeshData(true);
        return true;
    }

    // Mist samples the same tileable noise and closed unit cube as fire.
    // Neither consumer changes the texture or the mesh after creation.
    internal static bool TryGetVolume(out Mesh cube, out Texture flow)
    {
        flow = Ready() ? fire.GetTexture("_Eddies") : null;
        cube = box;
        return cube && flow;
    }

    // The returned root is always at the wick or fire bed, so a change in
    // height cannot pull the fire away from its support.
    public static GameObject Plume(Transform parent, Vector3 foot, float width, float height,
        float turbulence = 1, float speed = 1, float radiance = 36)
    {
        var root = Shapes.Root("Flame", parent, foot);
        if (!Ready())
        {
            Shapes.Part(PrimitiveType.Sphere, "Wick light", root.transform, Vector3.up * height * .25f,
                new Vector3(width * .33f, height * .5f, width * .33f), Art.Glow(new Color(1, .56f, .11f), 7f));
            return root;
        }
        var holder = Shapes.Root("Radiance", root.transform, Vector3.up * (height * .5f));
        holder.transform.localScale = new Vector3(width, height, width);
        holder.AddComponent<MeshFilter>().sharedMesh = box;
        var surface = holder.AddComponent<MeshRenderer>();
        surface.sharedMaterial = fire;
        surface.shadowCastingMode = ShadowCastingMode.Off;
        surface.receiveShadows = false;
        surface.lightProbeUsage = LightProbeUsage.Off;
        surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
        surface.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        values.SetVector(Flow, new Vector4(++sequence * 1.4163f % 32f, turbulence, speed, radiance));
        surface.SetPropertyBlock(values);
        return root;
    }

    // An FBX can contain several materials on the same mesh. Use the original
    // flame submesh as an anchor, preserving the bowl and handles around it.
    public static bool ReplaceFlame(Renderer renderer, int slot, string material, out Material replacement)
    {
        replacement = null;
        if (material != "flame_glow" && material != "flame_core") return false;
        if (!Ready() || !renderer.TryGetComponent(out MeshFilter filter)) return false;
        Mesh mesh = filter.sharedMesh;
        if (!mesh || slot >= mesh.subMeshCount) return false;
        Bounds bounds = mesh.GetSubMesh(slot).bounds;
        if (bounds.size.y < .001f || bounds.size.y > 2f) return false;
        bool camp = material == "flame_core", wick = bounds.size.y < .13f;
        Vector3 foot = bounds.center - Vector3.up * bounds.extents.y;
        Plume(renderer.transform, foot, camp ? 1.08f : wick ? .068f : .33f,
              camp ? 1.12f : wick ? .103f : .49f, camp ? 1.2f : wick ? .17f : .89f,
              camp ? .88f : wick ? 1.2f : 1f, 6400);
        replacement = cut;
        return true;
    }

    // A real bowl and hanging support for lights in the stair and tunnels.
    public static void HangingBowl(Transform light, float drop, float size = 1, string key = null, Light flame = null)
    {
        var body = Shapes.Root("Suspended oil bowl", light, Vector3.down * (.19f * size)).transform;
        body.localScale = size * Vector3.one;
        TombDetails.Bowl(body);
        var fire = Plume(body, Vector3.zero, .47f, .53f, .84f);
        if (key != null)
            WallTorch.Prepare(light,key,body.gameObject,fire,flame,flame.GetComponent<Flicker>(),true);
        if (drop <= 0) return;
        for (int i = 0; i < 3; i++)
        {
            Vector3 rim = Quaternion.Euler(0, i * 120f, 0) * Vector3.forward * .207f;
            Vector3 cord = Vector3.up * (drop / size + .21f) - rim;
            var strand = Shapes.Part(PrimitiveType.Cylinder, "Hanger", body, rim + .5f * cord,
                new Vector3(.011f, .5f * cord.magnitude, .011f), Art.Bronze());
            strand.transform.up = cord.normalized;
            strand.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
