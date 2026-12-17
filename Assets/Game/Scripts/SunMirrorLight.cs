using UnityEngine;
using UnityEngine.Rendering;

// The carved receiver, real ceiling spotlight, visible shaft and reflected
// pool all share a single point on the underside of this particular vault.
internal sealed class SunMirrorLight : MonoBehaviour
{
    string flag;
    Light incident, bounce;
    float hot, reflected, age;
    Quaternion start, aligned;
    Material dust;
    GameObject shaft;
    bool lit;
    internal Vector3 Receiver { get; private set; }
    internal bool Shining => lit && !enabled;

    internal static void Build(Transform post, RoomData room, string flag, string bearing)
    {
        var effect = post.gameObject.AddComponent<SunMirrorLight>();
        effect.flag = flag;
        effect.enabled = false;
        Vector3 side = Layout.Out(bearing.ToLowerInvariant());
        Vector3 centre = WorldBuilder.Center(room);
        Vector3 target = centre + Vector3.up * (room.height - .12f) + side * 1.8f;
        effect.Receiver = target;
        Vector3 origin = post.position + Vector3.up * 1.6f;
        Vector3 ray = target - origin;
        Vector3 horizontal = Vector3.ProjectOnPlane(ray, Vector3.up).normalized;
        effect.aligned = Quaternion.LookRotation(horizontal);
        effect.start = effect.aligned * Quaternion.Euler(0, 52, 0);
        post.rotation = effect.start;

        // The optics stay in world space while the support turns underneath.
        Transform mount = post.parent;
        var iris = Shapes.Root("Lotus of Ra", mount, Vector3.zero).transform;
        iris.SetPositionAndRotation(target + Vector3.up * .12f, Quaternion.identity);
        Rosette(iris);
        var source = Shapes.Root("Reflected sun", mount, Vector3.zero);
        source.transform.SetPositionAndRotation(origin + ray.normalized * .16f, Quaternion.LookRotation(ray));
        float angle = 2f * Mathf.Atan2(1.9f, ray.magnitude) * Mathf.Rad2Deg;
        var sun = effect.incident = Atmosphere.SpotLight(source, new Color(1, .88f, .63f),
            ray.magnitude + 3.8f, angle, 8.8f, true);
        Atmosphere.NoHaze(sun);
        sun.innerSpotAngle = angle * .52f;
        sun.shapeRadius = .19f;
        var fill = effect.bounce = Atmosphere.Bounce(iris, Vector3.down * 1.65f,
            new Color(1, .79f, .5f), Mathf.Min(room.width, room.depth) * 1.1f, 16.8f);
        effect.hot = sun.intensity;
        effect.reflected = fill.intensity;
        sun.enabled = fill.enabled = false;

        var shader = Resources.Load<Shader>("Materials/SunShaft");
        if (!shader || !shader.isSupported || !Firelight.TryGetVolume(out var box, out var flow)) return;
        var beam = effect.shaft = Shapes.Root("Sunlit dust", mount, Vector3.zero);
        beam.transform.SetPositionAndRotation((origin + target) * .5f, Quaternion.LookRotation(ray));
        beam.transform.localScale = new Vector3(2.6f, 2.6f, ray.magnitude);
        beam.AddComponent<MeshFilter>().sharedMesh = box;
        var draw = beam.AddComponent<MeshRenderer>();
        draw.sharedMaterial = effect.dust = new Material(shader) { name = "Sunlit dust", hideFlags = HideFlags.DontSave };
        effect.dust.SetTexture("_Eddies", flow);
        draw.shadowCastingMode = ShadowCastingMode.Off;
        draw.receiveShadows = false;
        draw.lightProbeUsage = LightProbeUsage.Off;
        draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
        beam.SetActive(false);
    }

    static void Rosette(Transform t)
    {
        void Disc(float width, float depth, Material mat) =>
            Shapes.Part(PrimitiveType.Cylinder, "Inlay", t, Vector3.down * (depth * .5f),
                new Vector3(width, depth * .5f, width), mat);
        Disc(2.66f, .03f, Art.Bronze());
        Disc(2.58f, .04f, Art.Gold());
        Disc(2.49f, .05f, Art.Lapis());
        for (int i = 0; i < 16; ++i)
        {
            var turn = Quaternion.Euler(0, i * 22.5f, 0);
            Shapes.Part(PrimitiveType.Sphere, "Lotus petal", t, turn * new Vector3(0, -.055f, .73f),
                new Vector3(.2f, .065f, i % 2 == 0 ? .91f : .73f), i % 2 == 0 ? Art.Gold() : Art.Ivory(), false, turn.eulerAngles);
        }
        Disc(.84f, .09f, Art.Bronze());
        Disc(.74f, .11f, Art.Gold());
    }

    internal void Check(GameState state, bool restored)
    {
        if (lit || !state.flags.Contains(flag)) return;
        lit = true;
        age = restored ? 2f : 0f;
        enabled = true;
        Pose();
    }

    void Update() { age += Time.deltaTime; Pose(); }

    void Pose()
    {
        transform.rotation = Quaternion.Slerp(start, aligned, Mathf.SmoothStep(0, 1, age / .85f));
        float focus = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.72f, 1.16f, age));
        float spill = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.9f, 1.9f, age));
        incident.enabled = focus > 0;
        bounce.enabled = spill > 0;
        incident.intensity = hot * focus;
        bounce.intensity = reflected * spill;
        if (shaft)
        {
            shaft.SetActive(focus > 0);
            dust.SetFloat("_Focus", focus);
        }
        if (age >= 1.9f) enabled = false;
    }

    void OnDestroy() { if (dust) Destroy(dust); }
}
