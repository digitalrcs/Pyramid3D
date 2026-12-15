using System.Collections.Generic;
using UnityEngine;

// Four shared meshes. The duck faces +Z and rests on its flat underside.
internal static class RubberDuckArt
{
    static readonly Vector3 Jaw = new Vector3(0, .71f, .46f);
    static Shape body, left, right, bill;

    internal static Transform Build(Transform parent)
    {
        if (body == null || !body.mesh) Sculpt();
        var duck = Shapes.Root("Rubber duck", parent, Vector3.zero).transform;
        body.Attach(duck);
        left.Attach(duck);
        right.Attach(duck);
        bill.Attach(duck);
        return duck;
    }

    static void Sculpt()
    {
        var yellow = Art.Plain("Duck yellow", new Color(1f, .795f, .041f), 0, .655f);
        var orange = Art.Plain("Duck tangerine", new Color(1f, .314f, .025f), 0, .625f);
        var coral = Art.Plain("Duck coral", new Color(.93f, .198f, .038f), 0, .58f);
        var cocoa = Art.Plain("Duck cocoa", new Color(.145f, .042f, .018f), 0, .44f);
        var black = Art.Plain("Duck glass", new Color(.023f, .016f, .037f), 0, .865f);
        var glint = Art.Glow(new Color(1f, .984f, .921f), .84f);
        var gold = Art.Plain("Duck gold", new Color(1f, .685f, .12f), .64f, .736f);
        var blue = Art.Plain("Duck lapis", new Color(.025f, .17f, .602f), .13f, .696f);
        var jewel = Art.Plain("Duck scarab", new Color(.036f, .822f, .782f), .16f, .81f);

        var shell = new Surface();
        // A single sweep from the lifted tail through the belly to the breast.
        // Each section gives Z, height of its centre, half width and half height.
        shell.Loft(yellow, 40, p => new Vector3(p.x, Mathf.Max(0, p.y), p.z),
            new(-.742f,.719f,0,0), new(-.728f,.706f,.083f,.031f),
            new(-.69f,.625f,.167f,.091f), new(-.629f,.476f,.248f,.17f),
            new(-.53f,.378f,.35f,.249f), new(-.369f,.327f,.437f,.311f),
            new(-.166f,.316f,.479f,.361f), new(.04f,.333f,.46f,.358f),
            new(.23f,.355f,.418f,.326f), new(.405f,.39f,.318f,.288f),
            new(.511f,.428f,.189f,.184f), new(.555f,.464f,0,0));
        // A soft pear-shaped head, a little wider at the cheeks.
        shell.Round(yellow, 24, 40, p => new Vector3(.378f*p.x*(1-.094f*p.y),
            .854f+.36f*p.y, .221f+.354f*p.z-.018f*p.y));

        foreach (int sign in new[] { -1, 1 })
        {
            var at = new Vector3(sign*.209f, .926f, .499f);
            var gaze = Quaternion.Euler(-11f, sign*34f, -sign*4f);
            shell.Oval(black, at, new Vector3(.069f,.081f,.033f), gaze);
            shell.Oval(glint, at + gaze*new Vector3(-.018f,.028f,.028f), Vector3.one*.017f);
            shell.Oval(glint, at + gaze*new Vector3(.019f,-.013f,.031f), Vector3.one*.007f);
            // One inquisitively raised brow.
            shell.Oval(cocoa, new Vector3(sign*.193f, sign < 0 ? 1.051f : 1.035f, sign < 0 ? .436f : .447f),
                new Vector3(.048f,.011f,.016f), Quaternion.Euler(-29f,sign*35f,sign < 0 ? 12f : -5f));
        }

        // The edges of the two lips turn up around a recessed mouth. The
        // underside of the top lip is almost flat to leave room for the jaw.
        float Smile(Vector3 p) => .714f + .82f*p.x*p.x + .22f*(p.z-.61f)*(p.z-.61f);
        shell.Loft(orange, 32, p => new Vector3(p.x, Smile(p)+.011f+Mathf.Max(p.y,.14f*p.y), p.z),
            new(.442f,0,0,0), new(.492f,0,.157f,.096f), new(.549f,0,.21f,.095f),
            new(.609f,0,.201f,.068f), new(.694f,0,.158f,.041f),
            new(.734f,0,.078f,.026f), new(.746f,0,0,0));
        shell.Loft(cocoa, 24, p => new Vector3(p.x, Smile(p)+p.y, p.z),
            new(.458f,0,0,0), new(.554f,0,.205f,.023f), new(.642f,0,.181f,.019f),
            new(.699f,0,.142f,.016f), new(.734f,0,0,0));
        foreach (int sign in new[] { -1, 1 })
            shell.Oval(cocoa, new Vector3(sign*.059f,.796f,.603f), new Vector3(.012f,.006f,.021f),
                Quaternion.Euler(24f, sign*12f, 0));
        var lower = new Surface();
        lower.Loft(coral, 32, p => new Vector3(p.x, Smile(p)-.011f+Mathf.Min(p.y,.16f*p.y), p.z),
            new(.45f,0,0,0), new(.551f,0,.196f,.079f), new(.611f,0,.192f,.068f),
            new(.692f,0,.147f,.044f), new(.726f,0,.069f,.022f), new(.735f,0,0,0));
        bill = lower.Finish("Bill", Jaw);

        // A crooked, flared blue crown with rolled gold edges and a scarab cabochon.
        var crown = new Vector3(.037f,1.105f,.188f);
        var tilt = Quaternion.Euler(-7,-11,-9);
        Vector3 Hat(Vector3 p) => crown + tilt * new Vector3(p.x,p.z,-p.y);
        shell.Loft(blue, 32, Hat, new(0,0,0,0), new(.02f,0,.196f,.192f),
            new(.093f,0,.191f,.182f), new(.177f,0,.213f,.201f),
            new(.196f,0,.187f,.176f), new(.195f,0,0,0));
        foreach (float band in new[] { .042f, .178f })
        {
            float r = band < .1f ? .211f : .222f;
            shell.Loft(gold, 32, Hat, new(band-.015f,0,0,0),
                new(band-.014f,0,r-.009f,r-.018f), new(band,0,r,r-.009f),
                new(band+.014f,0,r-.009f,r-.018f), new(band+.015f,0,0,0));
        }
        shell.Oval(gold, crown+tilt*new Vector3(0,.109f,.195f), new Vector3(.063f,.079f,.026f), tilt);
        shell.Oval(jewel, crown+tilt*new Vector3(0,.111f,.21f), new Vector3(.046f,.06f,.026f), tilt);
        shell.Oval(gold, crown+tilt*new Vector3(0,.197f,0), new Vector3(.098f,.029f,.098f), tilt);
        body = shell.Finish("Pharaoh", Vector3.zero);
        left = Wing(yellow, -1);
        right = Wing(yellow, 1);
    }

    static Shape Wing(Material yellow, int side)
    {
        var wing = new Surface();
        // The trailing point wraps in toward the tail. The shoulder stays
        // buried in the body as the wing flaps around its local Z axis.
        Vector3 Wrap(Vector3 p)
        {
            float dz = p.z+.071f;
            return new Vector3(side*(.456f-.63f*dz*dz)+p.x, p.y, p.z);
        }
        wing.Loft(yellow, 24, Wrap, new(-.551f,.564f,0,0),
            new(-.49f,.521f,.062f,.072f), new(-.345f,.429f,.102f,.128f),
            new(-.169f,.387f,.12f,.165f), new(.019f,.368f,.121f,.178f),
            new(.154f,.358f,.097f,.134f), new(.219f,.362f,0,0));
        return wing.Finish(side < 0 ? "WingL" : "WingR", new Vector3(side*.39f,.463f,.057f));
    }

    sealed class Shape
    {
        internal Mesh mesh;
        internal Material[] materials;
        internal Vector3 pivot;

        internal void Attach(Transform parent)
        {
            var part = Shapes.Root(mesh.name, parent, pivot);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }
    }

    sealed class Surface
    {
        readonly List<Material> finishes = new();
        readonly List<List<int>> triangles = new();
        readonly List<Vector3> points = new();

        public void Oval(Material m, Vector3 centre, Vector3 radii, Quaternion? turn = null)
        {
            var rotation = turn ?? Quaternion.identity;
            Round(m, 10, 18, p => centre + rotation * Vector3.Scale(radii, p));
        }

        public void Round(Material m, int rings, int sides, System.Func<Vector3, Vector3> map) =>
            Sweep(m, rings, sides, t => new Vector4(-Mathf.Cos(t*Mathf.PI), 0,
                Mathf.Sin(t*Mathf.PI), Mathf.Sin(t*Mathf.PI)), map);

        // Cubic interpolation keeps the silhouette smooth between authored sections.
        public void Loft(Material m, int sides, System.Func<Vector3, Vector3> map, params Vector4[] profile)
        {
            int last = profile.Length-1;
            Vector4 Interpolate(float t)
            {
                int i = Mathf.Min(last-1, (int)(t*last));
                float u = t*last-i;
                var a = profile[Mathf.Max(0,i-1)];
                var b = profile[i];
                var c = profile[i+1];
                var d = profile[Mathf.Min(last,i+2)];
                return b + .5f*u*((c-a)+u*((2*a-5*b+4*c-d)+u*(3*(b-c)+d-a)));
            }
            Sweep(m, 4*last, sides, Interpolate, map);
        }

        void Sweep(Material m, int rings, int sides, System.Func<float, Vector4> sample, System.Func<Vector3, Vector3> map)
        {
            int slot = finishes.IndexOf(m);
            if (slot < 0)
            {
                slot = finishes.Count;
                finishes.Add(m);
                triangles.Add(new List<int>());
            }
            var faces = triangles[slot];
            int prev = points.Count;
            for (int row = 0; row <= rings; row++)
            {
                Vector4 s = sample(row/(float)rings);
                int start = points.Count;
                bool pole = row == 0 || row == rings;
                for (int i = 0; i < (pole ? 1 : sides); i++)
                {
                    float a = 2*Mathf.PI*i/sides;
                    points.Add(map(new Vector3(s.z*Mathf.Cos(a), s.y+s.w*Mathf.Sin(a), s.x)));
                }
                if (row > 0)
                    for (int i = 0; i < sides; i++)
                    {
                        int j = (i+1)%sides;
                        if (row > 1)
                        {
                            faces.Add(prev+i); faces.Add(prev+j); faces.Add(pole ? start : start+i);
                        }
                        if (!pole)
                        {
                            faces.Add(start+i); faces.Add(row == 1 ? prev : prev+j); faces.Add(start+j);
                        }
                    }
                prev = start;
            }
        }

        public Shape Finish(string name, Vector3 pivot)
        {
            var mesh = new Mesh { name = name };
            for (int i = 0; i < points.Count; i++) points[i] -= pivot;
            mesh.SetVertices(points);
            mesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i], i, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return new Shape { mesh = mesh, materials = finishes.ToArray(), pivot = pivot };
        }
    }
}
