using UnityEngine;
using UnityEngine.Rendering;

// Anchor the smoke to the room. It can linger after Anubis steps away
// from the dais or vanishes in the middle of the hall.
internal sealed class AnubisStorm : MonoBehaviour
{
    Material smoke;
    Light glow;
    float age, duration;
    internal bool Returning { get; private set; }
    const float Dissipated = 1.73f;
    const float Veiled = .5f;
    static readonly int Flow = Shader.PropertyToID("_Flow");

    // Reverse the same volumetric swirl. Far wisps gather first, the core
    // obscures the guardian, then the remaining smoke folds into the floor.
    internal static float Depart(Transform parent, Vector3 feet, float height)
    {
        const float seconds = 1.86f;
        Begin(parent, feet, height, seconds, true);
        return (Dissipated - Veiled) * seconds;
    }

    internal static bool Begin(Transform parent, Vector3 feet, float height, float duration, bool returning = false)
    {
        var centre = feet + Vector3.up * (height * .51f);
        Sound.PlayAt(returning ? "anubis_return" : "anubis_arrive", centre, .74f, 0);
        var root = Shapes.Root("Anubis storm", parent, Vector3.zero);
        root.transform.position = centre;
        var storm = root.AddComponent<AnubisStorm>();
        storm.duration = duration;
        storm.Returning = returning;
        storm.glow = Atmosphere.PointLight(root, new Color(1f, .063f, .023f), height * 2.25f, 0f, false);
        var shader = Resources.Load<Shader>("Materials/AnubisStorm");
        if (!shader || !shader.isSupported || !Firelight.TryGetVolume(out var mesh, out var noise))
            return false; // The red light still marks the arrival on unsupported hardware.

        var size = new Vector3(1.62f, 1.54f, 1.62f) * height;
        var volume = Shapes.Root("Red and black smoke", root.transform, Vector3.zero);
        volume.transform.localScale = size;
        volume.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = volume.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        storm.smoke = new Material(shader) { name = "Anubis storm", hideFlags = HideFlags.DontSave };
        storm.smoke.SetTexture("_Eddies", noise);
        storm.smoke.SetVector("_Size", new Vector4(size.x, size.y, size.z, 1f / height));
        storm.smoke.SetVector(Flow, Vector4.zero);
        renderer.sharedMaterial = storm.smoke;
        return true;
    }

    void Update()
    {
        age += Time.deltaTime;
        float progress = age / duration;
        float t = Returning ? Mathf.Max(0, Dissipated - progress) : progress;
        float amount = Mathf.SmoothStep(0f, 1f, t * 4.8f) * (1f - Mathf.SmoothStep(0f, 1f, (t - .59f) / 1.14f));
        float peak = Mathf.Exp(-32f * (t - .5f) * (t - .5f));
        glow.intensity = Atmosphere.Brightness((5f + 17f * peak) * amount);
        if (smoke) smoke.SetVector(Flow, new Vector4(t, amount, peak, Settings.Current.volumetricFog ? 24f : 12f));
        if (progress >= Dissipated) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (smoke) Destroy(smoke);
    }
}
