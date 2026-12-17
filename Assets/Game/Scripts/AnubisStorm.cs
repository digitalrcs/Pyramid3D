using UnityEngine;
using UnityEngine.Rendering;

// Anchored to the dais, so the last tatters of smoke can disperse after
// the guardian has already stepped away. One temporary volume per hall.
internal sealed class AnubisStorm : MonoBehaviour
{
    Material smoke;
    Light glow;
    float age, duration;
    static readonly int Flow = Shader.PropertyToID("_Flow");

    internal static bool Begin(Transform parent, Vector3 feet, float height, float duration)
    {
        var centre = feet + Vector3.up * (height * .51f);
        var root = Shapes.Root("Anubis storm", parent, Vector3.zero);
        root.transform.position = centre;
        var storm = root.AddComponent<AnubisStorm>();
        storm.duration = duration;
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
        float t = age / duration;
        float amount = Mathf.SmoothStep(0f, 1f, t * 4.8f) * (1f - Mathf.SmoothStep(0f, 1f, (t - .59f) / 1.14f));
        float peak = Mathf.Exp(-32f * (t - .5f) * (t - .5f));
        glow.intensity = Atmosphere.Brightness((5f + 17f * peak) * amount);
        if (smoke) smoke.SetVector(Flow, new Vector4(t, amount, peak, Settings.Current.volumetricFog ? 24f : 12f));
        if (t >= 1.73f) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (smoke) Destroy(smoke);
    }
}
