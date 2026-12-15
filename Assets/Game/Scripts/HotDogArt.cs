using System.Collections.Generic;
using UnityEngine;

// Three draws per runner. The bun, frank, mustard, eyes and grin share one
// mesh. Both little sneakers use the same geometry, pivoting at the hip.
internal static class HotDogArt
{
    const float Hip = .35f;
    static Mesh body, sneaker;
    static Material finish;

    internal static Transform Build(Transform parent)
    {
        if (!finish) finish = Bake();
        if (!body) body = Body();
        if (!sneaker) sneaker = Shoe();
        Transform model = Part("Hot dog", parent, Vector3.zero, body);
        Part("FootL", model, new Vector3(-.24f, Hip, 0), sneaker);
        Part("FootR", model, new Vector3(.24f, Hip, 0), sneaker);
        return model;
    }

    static Transform Part(string name, Transform parent, Vector3 at, Mesh mesh)
    {
        var part = Shapes.Root(name, parent, at);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial = finish;
        return part.transform;
    }

    // The lettering-sized details use solid swatches at the foot of the
    // atlas. The two larger strips shade the crust and the grilled casing.
    enum Paint { White, Black, Mustard, Rose, Red, Blue, Crumb, Mouth, Bun, Frank }
    static Material Bake()
    {
        Color[] swatches = {
            new Color(1,.99f,.94f), new Color(.075f,.035f,.029f), new Color(1,.87f,.015f), new Color(1,.32f,.42f),
            new Color(.88f,.045f,.02f), new Color(.055f,.28f,.44f), new Color(1,.87f,.52f), new Color(.22f,.024f,.032f)
        };
        var atlas = new Texture2D(256, 256, TextureFormat.RGBA32, true)
            { name = "Toast and grill", wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[256 * 256];
        var random = new System.Random(328);
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                int i = y * 256 + x;
                if (y < 64) { pixels[i] = swatches[x / 64 + 4 * (y / 32)]; continue; }
                float fleck = (float)random.NextDouble() - .5f;
                float toast = Mathf.PerlinNoise(x * .072f, y * .075f) - .5f;
                Color shade;
                if (y < 160)
                {
                    float h = (y - 112) / 42f;
                    float baked = .52f + .55f * h + toast * .6f + fleck * .23f;
                    shade = Color.Lerp(new Color(1,.82f,.44f), new Color(.78f,.31f,.054f), baked);
                    // Soft split edge at the top of both halves.
                    shade = Color.Lerp(shade, swatches[(int)Paint.Crumb], Mathf.SmoothStep(0,1,(h - .76f) * 4.5f));
                }
                else
                {
                    float h = (y - 208) / 42f;
                    float sear = Mathf.Abs(Mathf.Sin((x - .44f * y + toast * 2) * .11f));
                    shade = Color.Lerp(new Color(.69f,.066f,.025f), new Color(.98f,.245f,.083f), .51f + h * .34f + toast * .42f);
                    shade = Color.Lerp(shade, new Color(.34f,.053f,.016f), Mathf.Clamp01(1 - sear * 4) * .85f);
                }
                pixels[i] = shade * (1 + fleck * .085f);
            }
        atlas.SetPixels32(pixels);
        atlas.Apply(true, true);
        Material m = Art.Plain("Hot dog", Color.white, 0, .39f);
        m.SetTexture("_BaseColorMap", atlas);
        return m;
    }

    const float FrankY = .835f, Radius = .217f, Bow = .082f;
    static Mesh Body()
    {
        var m = new Model();
        // A low continuous heel under two puffy, slightly splayed halves.
        m.Oval(Paint.Bun, 0,.416f,0, .61f,.124f,.284f, core:.405f);
        m.Oval(Paint.Frank, 0,FrankY,0, .846f,Radius,Radius, core:.629f, bend:Bow);
        m.Mustard();
        for (int side = -1; side <= 1; side += 2)
        {
            m.Oval(Paint.Bun, 0,.54f,side*.197f, .658f,.235f,.202f, core:.435f, bend:.034f);
            // A few angled sesame seeds set into each toasted shoulder.
            for (int i = 0; i < 9; i++)
            {
                float x = (i - 4) * .105f;
                float angle = .59f + .28f * ((i * 5) % 3);
                m.Oval(Paint.Crumb, x,.54f + .235f * Mathf.Cos(angle) + .034f * x * x / (.658f * .658f),
                    side * (.197f + .202f * Mathf.Sin(angle)), .027f,.011f,.011f, tilt:(i%2 == 0 ? 25 : -35));
            }

            // Mismatched eyes, crossed pupils, little pin-lights and a
            // determined scowl. Front is +Z, length runs across X.
            float eye = .866f + side * .019f, pupil = eye + side * .013f;
            m.Oval(Paint.White, side*.137f,eye,.238f, .129f,.15f,.113f, tilt:-side*8);
            m.Oval(Paint.Blue, side*.106f,pupil,.332f, .074f,.086f,.033f);
            m.Oval(Paint.Black, side*.102f,pupil,.355f, .052f,.066f,.021f);
            m.Oval(Paint.White, side*.102f-.018f,pupil+.032f,.372f, .018f,.019f,.01f);
            m.Oval(Paint.Black, side*.143f,eye+.125f,.292f, .144f,.033f,.038f, tilt:side*24);
        }
        m.Oval(Paint.Mouth, 0,.546f,.389f, .221f,.097f,.032f, bend:.058f);
        m.Oval(Paint.Rose, -.024f,.501f,.414f, .109f,.04f,.015f, tilt:-4);
        m.Oval(Paint.White, -.067f,.629f,.412f, .036f,.044f,.017f, tilt:8);
        m.Oval(Paint.White, .01f,.626f,.412f, .034f,.035f,.017f, tilt:-5);
        return m.Finish("Grilled runner");
    }

    static Mesh Shoe()
    {
        var m = new Model();
        m.Oval(Paint.Blue, 0,.244f-Hip,0, .06f,.141f,.06f);
        m.Oval(Paint.White, 0,.183f-Hip,0, .078f,.041f,.078f);
        m.Oval(Paint.Red, 0,.113f-Hip,.052f, .118f,.088f,.184f);
        m.Oval(Paint.White, 0,.041f-Hip,.057f, .124f,.041f,.192f);
        m.Oval(Paint.Mustard, 0,.104f-Hip,.184f, .102f,.058f,.067f);
        m.Oval(Paint.White, 0,.186f-Hip,.099f, .083f,.014f,.014f);
        return m.Finish("Running shoe");
    }

    sealed class Model
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> triangles = new List<int>();

        void Triangle(int a, int b, int c)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
        }

        // Join consecutive rings. Share seam vertices and a single pole at
        // each end so smooth normals continue around the whole silhouette.
        void Ring(int index, int last, int sides)
        {
            if (index == 0) return;
            int current = vertices.Count - (index == last ? 1 : sides);
            int previous = current - (index == 1 ? 1 : sides);
            for (int j = 0; j < sides; j++)
            {
                int next = (j + 1) % sides;
                if (index > 1) Triangle(previous+j, previous+next, index == last ? current : current+j);
                if (index < last) Triangle(index == 1 ? previous : previous+next, current+next, current+j);
            }
        }

        static Vector2 Swatch(Paint paint) => new Vector2(((int)paint % 4 + .5f) * .25f, ((int)paint / 4 + .5f) * .125f);

        // A central length with oval caps. Small details use just the caps.
        internal void Oval(Paint paint, float x, float y, float z, float rx, float ry, float rz,
            float core = 0, float bend = 0, float tilt = 0)
        {
            int cap = core > 0 ? 7 : rx >= .1f ? 5 : 3;
            int sides = 4 * cap, span = core > 0 ? 18 : 0, last = cap * 2 + span;
            Quaternion roll = Quaternion.Euler(0,0,tilt);
            for (int i = 0; i <= last; i++)
            {
                int step = Mathf.Clamp(i - cap, 0, span);
                float arc = (i - cap - step) * Mathf.PI / (2 * cap);
                float along = (rx - core) * Mathf.Sin(arc) + (span > 0 ? core * (2f * step / span - 1) : 0);
                float u = along / rx;
                int count = i == 0 || i == last ? 1 : sides;
                for (int j = 0; j < count; j++)
                {
                    float angle = 2 * Mathf.PI * j / sides;
                    float v = Mathf.Cos(arc) * Mathf.Cos(angle);
                    vertices.Add(new Vector3(x,y,z) + roll * new Vector3(along, ry * v + bend * u * u,
                        rz * Mathf.Cos(arc) * Mathf.Sin(angle)));
                    uv.Add(paint == Paint.Bun || paint == Paint.Frank
                        ? new Vector2(.5f + .46f * u, ((paint == Paint.Bun ? 112 : 208) + 42 * v) / 256f)
                        : Swatch(paint));
                }
                Ring(i,last,sides);
            }
        }

        // Follow the casing instead of drawing a flat stripe over it.
        static Vector3 Sauce(float t, out Vector3 radial)
        {
            float x = (t - .5f) * 1.29f;
            float angle = .33f + .75f * Mathf.Sin(t * 8 * Mathf.PI);
            radial = new Vector3(0,Mathf.Cos(angle),Mathf.Sin(angle));
            return new Vector3(x,FrankY + Bow * x * x / (.846f * .846f),0) + radial * (Radius + .004f);
        }

        internal void Mustard()
        {
            const int steps = 96, sides = 10;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 centre = Sauce(t, out Vector3 up);
                Vector3 across = Vector3.Cross(Sauce(t + .001f, out _) - Sauce(t - .001f, out _), up).normalized;
                int count = i == 0 || i == steps ? 1 : sides;
                for (int j = 0; j < count; j++)
                {
                    float angle = 2 * Mathf.PI * j / sides;
                    vertices.Add(count == 1 ? centre : centre + .026f * (up * Mathf.Cos(angle) + across * Mathf.Sin(angle)));
                    uv.Add(Swatch(Paint.Mustard));
                }
                Ring(i,steps,sides);
            }
        }

        internal Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
