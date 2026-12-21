using UnityEngine;
using UnityEngine.Rendering;

// Transient volume for a burst. The collider-free box only bounds the shader;
// opaque depth in the active camera clips it against steps, walls and actors.
internal sealed class BurstCloud : MonoBehaviour
{
    static Material master;
    static readonly int Burst = Shader.PropertyToID("_Burst"), Size = Shader.PropertyToID("_Size");
    static readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
    MeshRenderer surface;
    Vector3 bounds;
    float phase;
    bool green, dust;

    // A brief, depth-clipped pressure puff. It is purely visual and can be
    // used with blood disabled. The owner retires the whole effect.
    internal static void Dust(Transform parent, float radius)
    {
        var puff = Attach(parent, radius, radius);
        if (!puff) return;
        puff.name = "Suspended dust";
        puff.dust = true;
        puff.transform.localPosition = Vector3.zero;
        puff.StartCoroutine(puff.Disperse());
    }

    System.Collections.IEnumerator Disperse()
    {
        const float duration = .54f;
        for (float age = 0; age < duration; age += Time.deltaTime)
        {
            Step(age, age/duration);
            yield return null;
        }
        gameObject.SetActive(false);
    }

    internal static BurstCloud Attach(Transform parent, float radius, float height, bool incense = false)
    {
        if (!master)
        {
            var shader = Resources.Load<Shader>("Materials/BurstCloud");
            if (shader && shader.isSupported && Firelight.TryGetVolume(out _, out var field))
            {
                master = new Material(shader) { name = "Flame and incense", hideFlags = HideFlags.DontSave };
                master.SetTexture("_Eddies", field);
            }
        }
        if (!master || !Firelight.TryGetVolume(out var cube, out _)) return null;
        var root = Shapes.Root(incense ? "Rolling incense" : "Burning vapour", parent, Vector3.up * (.35f * height));
        var cloud = root.AddComponent<BurstCloud>();
        root.transform.localScale = cloud.bounds = new Vector3(radius * 2, height * 1.3f, radius * 2);
        root.AddComponent<MeshFilter>().sharedMesh = cube;
        var surface = cloud.surface = root.AddComponent<MeshRenderer>();
        surface.sharedMaterial = master;
        surface.shadowCastingMode = ShadowCastingMode.Off;
        surface.receiveShadows = false;
        surface.lightProbeUsage = LightProbeUsage.Off;
        surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
        surface.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        cloud.green = incense;
        cloud.phase = Mathf.Repeat(Time.time * 7.1f, 32);
        cloud.Step(0, 0);
        return cloud;
    }

    internal void Step(float age, float fraction)
    {
        properties.SetVector(Size, bounds);
        properties.SetVector(Burst, new Vector4(fraction, age, dust ? 2 : green ? 1 : 0, phase));
        surface.SetPropertyBlock(properties);
    }
}
