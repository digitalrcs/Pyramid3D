using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A single local-space portrait, including the jewellery. One draw per sister.
// +Z faces the explorer. The eyes sit at 1.56 m above the hem.
internal sealed class RoyalSpiritArt : MonoBehaviour
{
    static readonly int Motion = Shader.PropertyToID("_Motion");
    Mesh body;
    Material silk;
    MeshRenderer veil;
    float phase;

    internal static RoyalSpiritArt Build(Transform parent, int sister)
    {
        var root = Shapes.Root("Daughter of the Pharaoh", parent, Vector3.zero);
        var art = root.AddComponent<RoyalSpiritArt>();
        bool moon = sister == 1;
        art.phase = moon ? 2.4f : 0;
        art.body = new Portrait(moon).Create();
        root.AddComponent<MeshFilter>().sharedMesh = art.body;
        var shader = Resources.Load<Shader>("Materials/RoyalSpirit");
        var renderer = art.veil = root.AddComponent<MeshRenderer>();
        if (shader && shader.isSupported)
        {
            art.silk = new Material(shader) { name = "Veil of the sisters", hideFlags = HideFlags.DontSave };
            renderer.sharedMaterial = art.silk;
        }
        else renderer.sharedMaterial = Art.Glow(new Color(.18f, .72f, .84f), 2);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        art.Pose(0, 1, 0);
        return art;
    }

    internal void Pose(float time, float opacity, float hit)
    {
        veil.enabled = opacity > .002f;
        if (!veil.enabled) return;
        if (silk) silk.SetVector(Motion, new Vector4(time + phase, Mathf.Clamp01(opacity), Mathf.Clamp01(hit), phase));
    }

    void OnDestroy()
    {
        if (body) Destroy(body);
        if (silk) Destroy(silk);
    }

    sealed class Portrait
    {
        readonly List<Vector3> points = new();
        readonly List<Color32> pigments = new();
        readonly List<Vector2> weights = new();
        readonly List<int> faces = new();
        // Alpha tags ordinary surfaces, chased metal, luminous eyes and wisps.
        static readonly Color32 Gold = new(250, 166, 48, 80), Light = new(244, 255, 255, 170),
            Kohl = new(5, 7, 16, 0), Hair = new(9, 13, 29, 0), Silk = new(226, 238, 208, 0),
            Lapis = new(10, 40, 97, 0), Jade = new(13, 151, 143, 0), Mist = new(75, 231, 239, 255);
        readonly bool moon;
        readonly Color32 skin, stone;
        bool reaching;

        internal Portrait(bool moon)
        {
            this.moon = moon;
            skin = moon ? new Color32(197, 149, 107, 0) : new Color32(154, 97, 67, 0);
            stone = moon ? new Color32(91, 58, 191, 0) : new Color32(181, 43, 20, 0);
        }

        void Point(Vector3 p, Color32 colour)
        {
            points.Add(p);
            pigments.Add(colour);
            weights.Add(new Vector2(reaching ? Mathf.Clamp01((p.z + .015f) / .48f) : 0, 0));
        }

        // Rings run from the front towards the right. Connect bottom to top.
        void Join(int n)
        {
            int start = points.Count - 2 * n;
            for (int i = 0; i < n; i++)
            {
                int a = start + i, b = start + (i + 1) % n;
                faces.Add(a); faces.Add(b); faces.Add(a + n);
                faces.Add(b); faces.Add(b + n); faces.Add(a + n);
            }
        }

        // A stack of horizontal ovals. A negative sag draws the front of
        // the collar down over the chest. The pleats wind around the skirt.
        void Shape(Color32 colour, params (float y, float rx, float rz, float z)[] rows)
            => Draped(colour, 24, 0, false, rows);

        void Draped(Color32 colour, int n, float sag, bool pleats,
            params (float y, float rx, float rz, float z)[] rows)
        {
            for (int j = 0; j < rows.Length; j++)
            {
                var row = rows[j];
                for (int i = 0; i < n; i++)
                {
                    float a = i * (2 * Mathf.PI / n);
                    float h = Mathf.Clamp01(.94f - row.y);
                    float fold = pleats ? .012f * Mathf.Cos(22 * a) * (.25f + h) : 0;
                    float c = Mathf.Cos(a + h * .34f), s = Mathf.Sin(a + h * .34f);
                    float hem = pleats ? .073f * h * h * Mathf.Sin(7 * a + .65f) : 0;
                    Point(new Vector3((row.rx + fold) * s, row.y + sag * Mathf.Max(c, 0) + hem,
                        row.z + (row.rz + fold) * c), colour);
                }
                if (j > 0) Join(n);
            }
        }

        void Oval(Vector3 centre, Vector3 size, Color32 colour, int sides = 10)
        {
            for (int j = 0; j <= 6; ++j)
            {
                float b = Mathf.PI * (j / 6f - .5f);
                float width = Mathf.Max(.01f, Mathf.Cos(b));
                for (int i = 0; i < sides; i++)
                {
                    float a = i * (2 * Mathf.PI / sides);
                    Point(centre + Vector3.Scale(size,
                        new Vector3(width * Mathf.Sin(a), Mathf.Sin(b), width * Mathf.Cos(a))), colour);
                }
                if (j > 0) Join(sides);
            }
        }

        // Centred, gently tapered strands. Transport the previous tangent
        // frame so bends in a braid never turn a ring inside out.
        void Strand(Color32 colour, int sides, params (Vector3 p, float r)[] keys)
        {
            Vector3 across = Vector3.zero;
            for (int j = 0; j < keys.Length; ++j)
            {
                var axis = (keys[Mathf.Min(j + 1, keys.Length - 1)].p - keys[Mathf.Max(j - 1, 0)].p).normalized;
                if (j == 0) across = Mathf.Abs(axis.x) < .92f ? Vector3.right : Vector3.forward;
                Vector3 normal = Vector3.Cross(across, axis).normalized;
                across = Vector3.Cross(axis, normal);
                for (int k = 0; k < sides; ++k)
                {
                    float a = k * (2 * Mathf.PI / sides);
                    Point(keys[j].p + (across * Mathf.Sin(a) + normal * Mathf.Cos(a)) * keys[j].r, colour);
                }
                if (j > 0) Join(sides);
            }
        }

        void Linen()
        {
            Draped(Silk, 88, 0, true,
                (.035f, .34f, .275f, -.10f), (.24f, .31f, .24f, -.08f),
                (.49f, .25f, .18f, -.044f), (.76f, .20f, .14f, -.025f),
                (.887f, .185f, .137f, -.01f), (.97f, .157f, .114f, 0), (1.04f, .14f, .105f, 0));
            Shape(moon ? Lapis : Jade, (.952f, .164f, .123f, 0), (1.05f, .143f, .107f, 0),
                (1.17f, .17f, .136f, .018f), (1.245f, .175f, .137f, .014f),
                (1.33f, .213f, .112f, 0), (1.374f, .167f, .082f, 0), (1.398f, .072f, .063f, 0));
            Shape(Gold, (.955f, .171f, .131f, 0), (.988f, .16f, .126f, 0), (1.028f, .153f, .116f, 0));
            Shape(Lapis, (.975f, .168f, .133f, 0), (1.014f, .158f, .124f, 0));
            Oval(new Vector3(0, .99f, .134f), new Vector3(.046f, .043f, .012f), Gold);
            Oval(new Vector3(0, .99f, .145f), new Vector3(.029f, .029f, .009f), stone);
            // The usekh collar alternates bands of lapis, faience and gold.
            var bands = new[] { Gold, Lapis, Gold, Jade, Gold, stone, Gold, Lapis, Gold };
            for (int i = 0; i < bands.Length; ++i)
            {
                float k = i / (float)bands.Length, next = (i + 1f) / bands.Length;
                Draped(bands[i], 36, -.12f * (1 - k), false,
                    (1.321f + k * .082f, .227f - k * .155f, .17f - k * .096f, .006f),
                    (1.333f + next * .082f, .227f - next * .155f, .17f - next * .096f, .006f));
            }
            for (int i = -8; i <= 8; ++i)
            {
                float a = i * .157f;
                Oval(new Vector3(.225f * Mathf.Sin(a), 1.315f - .12f * Mathf.Cos(a), .006f + .17f * Mathf.Cos(a)),
                    new Vector3(.008f, .016f, .007f), Gold, 6);
            }
            // Airy trails break up the silhouette below the pleats.
            for (int i = 0; i < 11; ++i)
            {
                float a = i * (Mathf.PI * 2 / 11);
                Vector3 d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                Strand(Mist, 6, (d * .17f + Vector3.up * .68f, .008f),
                    (d * .258f + Vector3.up * .42f, .036f),
                    (d * .326f + new Vector3(.02f, .23f, -.05f), .029f),
                    (d * .416f + new Vector3(.11f, .025f, -.12f), .001f));
            }
        }

        static float FaceZ(float x) => .01f + .104f * Mathf.Sqrt(Mathf.Max(0, 1 - x * x / (.094f * .094f)));

        // Follow the curvature of the cheek instead of projecting eye details
        // onto a flat card. Left and right wings have opposite winding.
        void Eye(int side)
        {
            void Almond(float height, float width, float offset, Color32 colour)
            {
                for (int i = 0; i <= 16; i++)
                {
                    float t = i / 16f;
                    float x = side * (.039f + width * (2 * t - 1));
                    float y = 1.56f + .008f * (t - .5f);
                    float half = .0003f + height * Mathf.Sin(Mathf.PI * t);
                    int a = points.Count;
                    Point(new Vector3(x, y - side * half, FaceZ(x) + offset), colour);
                    Point(new Vector3(x, y + side * half, FaceZ(x) + offset), colour);
                    if (i == 0) continue;
                    faces.Add(a - 2); faces.Add(a); faces.Add(a - 1);
                    faces.Add(a - 1); faces.Add(a); faces.Add(a + 1);
                }
            }
            Vector3 At(float x, float y, float lift) => new Vector3(x * side, y, FaceZ(x) + lift);
            Almond(.0125f, .031f, .0028f, Kohl);
            Almond(.0073f, .024f, .0043f, Light);
            Strand(Kohl, 7, (At(.052f, 1.566f, .0035f), .0048f),
                (At(.067f, 1.565f, .003f), .0041f), (At(.083f, 1.574f, .003f), .0003f));
            Strand(Kohl, 8, (At(.014f, 1.581f, .001f), .0028f),
                (At(.035f, 1.586f, .001f), .0046f), (At(.055f, 1.587f, .002f), .0038f),
                (At(.077f, 1.579f, .002f), .0005f));
            Strand(Gold, 6, (At(.057f, 1.551f, .002f), .0026f),
                (At(.056f, 1.539f, .003f), .0014f), (At(.064f, 1.531f, .001f), .0003f));
        }

        void Face()
        {
            Shape(skin, (1.32f, .077f, .064f, -.01f), (1.425f, .057f, .054f, 0),
                (1.49f, .062f, .062f, 0));
            Shape(skin, (1.431f, .014f, .012f, .067f), (1.437f, .038f, .033f, .052f),
                (1.46f, .062f, .071f, .023f), (1.485f, .076f, .087f, .014f),
                (1.533f, .094f, .10f, .012f), (1.561f, .094f, .104f, .01f),
                (1.587f, .094f, .102f, .01f), (1.625f, .092f, .10f, .005f),
                (1.666f, .073f, .082f, 0), (1.687f, .03f, .04f, 0));
            // Bridge, tip, nostrils and the two bows of the upper lip.
            Shape(skin, (1.506f, .006f, .009f, .11f), (1.514f, .015f, .014f, .116f),
                (1.523f, .012f, .017f, .116f), (1.56f, .009f, .009f, .111f),
                (1.58f, .013f, .007f, .108f));
            var lip = new Color32(114, 31, 33, 0);
            foreach (int s in new[] { -1, 1 })
            {
                Eye(s);
                Oval(new Vector3(.011f * s, 1.513f, .119f), new Vector3(.006f, .005f, .006f), skin, 7);
                Strand(lip, 7, (new Vector3(0, 1.49f, .104f), .0039f),
                    (new Vector3(.009f * s, 1.492f, .105f), .0048f),
                    (new Vector3(.024f * s, 1.486f, .099f), .0006f));
            }
            Oval(new Vector3(0, 1.484f, .101f), new Vector3(.022f, .0052f, .006f), lip, 14);
        }

        void Crown()
        {
            // A rear veil of black hair with heavy temple braids. The front
            // of the cap stops above the brows to leave the face open.
            Shape(Hair, (1.295f, .16f, .075f, -.084f), (1.427f, .14f, .076f, -.077f),
                (1.584f, .117f, .083f, -.061f), (1.674f, .09f, .058f, -.033f));
            Shape(Hair, (1.611f, .116f, .13f, -.008f), (1.653f, .115f, .128f, -.008f),
                (1.692f, .098f, .108f, -.008f), (1.72f, .063f, .076f, -.009f),
                (1.735f, .001f, .001f, -.01f));
            foreach (int s in new[] { -1, 1 })
            {
                for (int j = 0; j < 8; ++j)
                {
                    float d = .063f - .024f * j;
                    float x = .099f + .023f * Mathf.Sin(.46f * j);
                    float end = 1.244f + .015f * Mathf.Cos(.83f * j + (moon ? 1 : 0));
                    var last = new Vector3((x + .039f) * s, end, d * 1.56f);
                    Strand(j % 2 == 0 ? Hair : Kohl, 8,
                        (new Vector3(.069f * s, 1.69f, d * .55f), .013f),
                        (new Vector3(x * s, 1.604f, d), .017f),
                        (new Vector3((x + .008f) * s, 1.535f, d * 1.13f), .015f),
                        (new Vector3((x + .016f) * s, 1.448f, d * 1.34f), .017f),
                        (new Vector3((x + .033f) * s, 1.365f, d * 1.62f), .018f),
                        (last, .016f));
                    Oval(last + Vector3.up * .012f, new Vector3(.0165f, .022f, .0165f), Gold, 7);
                    Oval(last + Vector3.up * .05f, new Vector3(.017f, .005f, .017f), Jade, 7);
                }
                // Lapis drop on a double chain.
                Vector3 lobe = new Vector3(.104f * s, 1.521f, .088f);
                Oval(lobe, new Vector3(.011f, .011f, .006f), Gold);
                Strand(Gold, 6, (lobe, .0029f), (lobe + new Vector3(.008f * s, -.068f, .024f), .002f));
                var gem = lobe + new Vector3(.008f * s, -.082f, .024f);
                Oval(gem, new Vector3(.013f, .025f, .008f), Gold);
                Oval(gem + Vector3.forward * .006f, new Vector3(.009f, .02f, .005f), stone);
            }
            Shape(Gold, (1.608f, .132f, .136f, -.005f), (1.644f, .129f, .135f, -.005f));
            Shape(Lapis, (1.614f, .134f, .138f, -.005f), (1.638f, .131f, .137f, -.005f));
            for (int j = 0; j < 20; ++j)
            {
                float angle = j * (Mathf.PI / 10);
                Oval(new Vector3(.133f * Mathf.Sin(angle), 1.626f, .137f * Mathf.Cos(angle) - .005f),
                    new Vector3(.0072f, .010f, .0072f), j % 2 == 0 ? Jade : Gold, 6);
            }
            // Crescent horns and moonstone for one sister, a solar disc
            // framed by swept falcon feathers for the other.
            foreach (int s in new[] { -1, 1 })
            {
                if (moon)
                {
                    Strand(Gold, 10, (new Vector3(.012f * s, 1.677f, .046f), .02f),
                        (new Vector3(.079f * s, 1.721f, .05f), .018f),
                        (new Vector3(.089f * s, 1.785f, .048f), .013f),
                        (new Vector3(.055f * s, 1.857f, .038f), .001f));
                }
                else for (int j = 0; j < 5; ++j)
                {
                    float h = 1.672f + j * .022f;
                    Strand(j % 2 == 0 ? Gold : Jade, 8, (new Vector3(.035f * s, 1.641f, .083f), .012f),
                        (new Vector3(.095f * s, h, .071f), .012f),
                        (new Vector3((.19f - .016f * j) * s, h + .048f, .019f), .0005f));
                }
            }
            var disk = new Vector3(0, 1.772f, .049f);
            Oval(disk, new Vector3(.074f, .074f, .014f), Gold, 24);
            Oval(disk + Vector3.forward * .011f, new Vector3(.061f, .061f, .012f), moon ? Jade : stone, 24);
            // Uraeus above the centre of the brow.
            Strand(Gold, 10, (new Vector3(0, 1.591f, .117f), .002f),
                (new Vector3(0, 1.632f, .135f), .014f), (new Vector3(0, 1.678f, .13f), .012f));
            Oval(new Vector3(0, 1.674f, .128f), new Vector3(.023f, .035f, .011f), Gold);
            Oval(new Vector3(0, 1.682f, .141f), new Vector3(.013f, .022f, .009f), Jade);
        }

        void Arm(int side)
        {
            reaching = true;
            float lift = side == (moon ? -1 : 1) ? .065f : -.03f;
            Vector3 shoulder = new Vector3(.188f * side, 1.312f, 0);
            Vector3 elbow = new Vector3(.309f * side, 1.199f + lift, .213f);
            Vector3 wrist = new Vector3(.311f * side, 1.26f + lift, .46f);
            Vector3 upper = elbow - shoulder, lower = wrist - elbow;
            Strand(skin, 14, (shoulder - upper * .14f, .044f), (shoulder, .064f),
                (shoulder + upper * .31f, .052f), (shoulder + upper * .7f, .044f),
                (elbow, .039f), (elbow + lower * .28f, .042f),
                (elbow + lower * .72f, .031f), (wrist, .023f));
            Oval(shoulder, new Vector3(.065f, .061f, .057f), skin, 14);
            Strand(Gold, 14, (shoulder + upper * .29f, .057f), (shoulder + upper * .49f, .055f));
            Strand(Jade, 14, (shoulder + upper * .34f, .059f), (shoulder + upper * .44f, .057f));
            Strand(Gold, 14, (elbow + lower * .68f, .036f), (elbow + lower * .94f, .03f));
            Strand(Lapis, 14, (elbow + lower * .72f, .0365f), (elbow + lower * .89f, .033f));
            Strand(Gold, 14, (elbow + lower * .79f, .037f), (elbow + lower * .82f, .036f));

            // The palm turns up and towards the viewer. Fingertips curl over
            // the last joint with a different reach and fan for each finger.
            var palm = wrist + new Vector3(-side * .004f, .033f, .029f);
            Oval(palm, new Vector3(.042f, .049f, .027f), skin, 12);
            for (int i = 0; i < 4; i++)
            {
                float u = (i - 1.5f) * side;
                float len = i == 3 ? .063f : i == 1 ? .086f : .078f;
                float y = .03f + (i == 3 ? -.006f : 0);
                float r = i == 3 ? .0081f : .0094f;
                Vector3 knuckle = palm + new Vector3(.018f * u, y, .005f);
                Vector3 tip = knuckle + new Vector3(.016f * u, .8f * len, .5f * len);
                Strand(skin, 8, (knuckle, r), (knuckle + new Vector3(.008f * u, .42f * len, .011f), r * .94f),
                    (knuckle + new Vector3(.014f * u, .68f * len, .3f * len), r * .82f),
                    (tip, r * .72f), (tip + new Vector3(0, .002f, .005f), .002f));
            }
            Strand(skin, 9, (palm + new Vector3(-.021f * side, -.018f, 0), .017f),
                (palm + new Vector3(-.042f * side, -.006f, .011f), .014f),
                (palm + new Vector3(-.059f * side, .014f, .021f), .011f),
                (palm + new Vector3(-.067f * side, .034f, .034f), .009f),
                (palm + new Vector3(-.067f * side, .038f, .04f), .002f));
            reaching = false;
        }

        internal Mesh Create()
        {
            Linen();
            Face();
            Crown();
            Arm(-1);
            Arm(1);
            Mesh portrait = new Mesh { name = moon ? "Daughter of the moon" : "Daughter of the sun",
                hideFlags = HideFlags.DontSave };
            portrait.SetVertices(points);
            portrait.SetColors(pigments);
            portrait.SetUVs(0, weights);
            portrait.SetTriangles(faces, 0);
            portrait.RecalculateNormals();
            portrait.bounds = new Bounds(new Vector3(0, .92f, .03f), new Vector3(1.5f, 2.25f, 1.6f));
            portrait.UploadMeshData(true);
            return portrait;
        }
    }
}
