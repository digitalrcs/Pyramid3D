using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

// The pose atlas carries all three clips for one shared mesh. Only a pair
// of uniforms changes per frame. No animation sampling work while absent.
internal sealed class TempleCatArt
{
    static Mesh cat;
    static Texture2D poses;
    static Material material;
    static readonly int Frames = Shader.PropertyToID("_Frames");
    static readonly int Look = Shader.PropertyToID("_Look");
    readonly MaterialPropertyBlock values = new();
    readonly MeshRenderer skin;
    readonly float phase;
    float pace, walking, running, glance, lookTime;

    static bool Load()
    {
        if (cat && poses && material) return true;
        var source = Resources.Load<TextAsset>("Models/TempleCats");
        var shader = Resources.Load<Shader>("Materials/TempleCat");
        if (!source || !shader || !shader.isSupported) return false;
        using var stream = new MemoryStream(source.bytes, false);
        using var reader = new BinaryReader(stream);
        if (reader.ReadUInt32() != 0x54534142) return false; // BAST
        int count = reader.ReadUInt16(), indices = reader.ReadUInt16();
        int width = reader.ReadUInt16(), rows = reader.ReadUInt16();
        if (width != 1536 || rows != 3 || count > rows * width ||
            stream.Length != 12 + count * 16 + indices * 2 + width * rows * 2 * 62 * 8) return false;
        var vertices = new Vector3[count];
        var texels = new Vector2[count];
        var tint = new Color32[count];
        for (int i = 0; i < count; ++i)
        {
            vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            texels[i] = new Vector2(i % width, i / width);
        }
        for (int i = 0; i < count; ++i)
            tint[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
        var faces = new int[indices];
        for (int i = 0; i < indices; ++i) faces[i] = reader.ReadUInt16();
        cat = new Mesh { name = "Temple cat", hideFlags = HideFlags.DontSave,
            vertices = vertices, colors32 = tint, uv = texels, triangles = faces };
        cat.bounds = new Bounds(Vector3.up * .28f, new Vector3(.72f, .95f, 1.22f));
        cat.UploadMeshData(true);
        poses = new Texture2D(width, rows * 2 * 62, TextureFormat.RGBAHalf, false, true)
            { name = "Cat poses", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Point };
        poses.LoadRawTextureData(reader.ReadBytes((int)(stream.Length - stream.Position)));
        poses.Apply(false, true);
        material = new Material(shader) { name = "Royal cats", hideFlags = HideFlags.DontSave };
        material.SetTexture("_Poses", poses);
        return true;
    }

    internal TempleCatArt(Transform animal, float phase = 0)
    {
        this.phase = phase;
        if (!Load()) { Debug.LogWarning("[Cats] Missing temple cat mesh or shader."); return; }
        animal.gameObject.AddComponent<MeshFilter>().sharedMesh = cat;
        skin = animal.gameObject.AddComponent<MeshRenderer>();
        skin.sharedMaterial = material;
        skin.shadowCastingMode = ShadowCastingMode.Off;
        skin.receiveShadows = false;
        skin.lightProbeUsage = LightProbeUsage.Off;
        skin.reflectionProbeUsage = ReflectionProbeUsage.Off;
        skin.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        skin.enabled = false;
    }

    static float Peek(float clock, float start, float period, float duration)
    {
        float t = Mathf.Repeat(clock - start, period) / duration;
        return Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(t * 4, (1 - t) * 3)));
    }

    internal void Pose(int coat, float opacity, float distance, bool trot)
    {
        if (!skin) return;
        skin.enabled = opacity > .001f;
        if (!skin.enabled) { walking = running = pace = glance = lookTime = 0; return; }
        float dt = Time.deltaTime;
        walking = Mathf.MoveTowards(walking, distance > .00001f ? 1 : 0, dt * 6f);
        running = Mathf.MoveTowards(running, trot ? 1 : 0, dt * 8f);
        pace = Mathf.Repeat(pace + distance / Mathf.Lerp(.88f, 1.66f, running), 1);
        lookTime += dt;
        float clock = lookTime + phase;
        // Two short, irregular glances in a longer watch. Bodies stay planted.
        float turn = Peek(clock, .94f, 9.3f, 1.42f) * .47f - Peek(clock, 5.4f, 9.3f, .94f) * .38f;
        glance = Mathf.MoveTowards(glance, turn * (1f - walking), 1.75f * dt);
        values.SetVector(Frames, new Vector4(Mathf.Repeat(clock * .235f, 1), pace, walking, running));
        values.SetVector(Look, new Vector4(clock, opacity, coat, glance));
        skin.SetPropertyBlock(values);
    }
}
