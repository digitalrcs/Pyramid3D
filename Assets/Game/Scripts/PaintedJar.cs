using System.Collections.Generic;
using UnityEngine;

// Each vessel is a turned, hollow mesh. Sample only the painted area of
// the original museum photograph. Photo coordinates below use the reference
// sizes below. See docs/Pottery.md for museum records and source images.
internal static class PaintedJar
{
    readonly struct Sample
    {
        internal readonly int id, form, repeats;
        internal readonly float height, radius;
        internal readonly Vector2 centre, half;
        internal readonly float narrowing;
        internal Sample(int id, int w, int h, int left, int top, int right, int bottom,
            float narrowing, int form, int repeats, float height, float radius)
        {
            this.id = id;
            this.form = form;
            this.repeats = repeats;
            this.height = height;
            this.radius = radius;
            centre = new Vector2((left+right)*.5f/w, 1-(top+bottom)*.5f/h);
            half = new Vector2((right-left)*.5f/w, (bottom-top)*.5f/h);
            this.narrowing = narrowing;
        }

        internal Vector2 UV(float u, float v)
        {
            // Undo some foreshortening from photographing a curved face.
            // Narrow the register over the taper to stay on the original pot.
            float t = v * 2 - 1;
            float x = Mathf.Sin((u - .5f) * 2.1f) / .8674232f;
            return centre + new Vector2(half.x * x * (1 - narrowing * t * t), half.y * t);
        }
    }

    static readonly Sample[] designs = {
        new(547296,467,624, 99,240,365,430, .24f,0,3,.79f,.33f), // palms and boats
        new(547263,467,625,113,231,357,366, .19f,1,3,.67f,.337f), // flamingos
        new(547143,424,625, 64,134,353,491, .14f,0,4,.84f,.307f),
        new(547243,467,625,140,219,383,410, .22f,1,4,.74f,.318f),
        new(545755,467,625, 74,182,378,381, .19f,0,3,.81f,.342f),
        new(552291,600,450,187,205,431,333, .15f,1,3,.63f,.348f),
        new(544507,437,625, 69,183,364,398, .23f,2,3,.94f,.311f), // Malqata
        new(546069,416,625, 66,184,344,375, .42f,3,3,.97f,.312f),
        new(549171,434,625, 89,146,340,384, .19f,2,4,1.02f,.282f),
        new(551117,450,624,117,244,345,418, .63f,4,3,.98f,.299f),
        new(558195,566,625,189,232,379,454, .25f,0,4,.88f,.299f),
        new(551210,356,625, 49,183,302,391, .39f,3,4,1.03f,.297f)
    };
    static readonly Mesh[] shapes = new Mesh[designs.Length];
    static readonly List<(Vector3 place, int choice)> placed = new();
    static readonly int[] used = new int[designs.Length];
    static readonly Dictionary<Material,int> paint = new();
    static System.Random random;

    internal static void Begin(int seed)
    {
        random = new System.Random(seed ^ 0x2a53e7);
        placed.Clear();
        System.Array.Clear(used, 0, used.Length);
    }

    static int Choose(Vector3 place)
    {
        if (random == null) Begin(1);
        // Balance the whole floor, then avoid identical neighbours or a
        // cluster of vessels all thrown to the same profile. Separate stream
        // from the placement and treasure rolls used by saved expeditions.
        int choice = 0;
        double best = double.MaxValue;
        for (int i = 0; i < designs.Length; ++i)
        {
            double cost = used[i] * 3 + random.NextDouble();
            foreach (var other in placed)
            {
                float gap = (other.place - place).sqrMagnitude;
                if (gap < 45 && i == other.choice) cost += 1000;
                if (gap < 7 && designs[i].form == designs[other.choice].form) cost += 12;
            }
            if (cost < best) { choice = i; best = cost; }
        }
        used[choice]++;
        placed.Add((place, choice));
        return choice;
    }

    internal static void Build(GameObject root, float size, float rotation)
    {
        int index = Choose(root.transform.position);
        Sample design = designs[index];
        if (!shapes[index]) shapes[index] = Throw(design);
        Material finish = Art.Earthenware(design.id);
        paint[finish] = index;
        var body = Shapes.Root("Painted clay " + design.id, root.transform, Vector3.zero);
        body.transform.localRotation = Quaternion.Euler(0, rotation, 0);
        body.transform.localScale = Vector3.one * size;
        body.AddComponent<MeshFilter>().sharedMesh = shapes[index];
        body.AddComponent<MeshRenderer>().sharedMaterials = new[] { finish,
            Art.Plain("Umber slip",new Color(.225f,.103f,.052f),0,.22f),
            Art.FiredClay(design.form) };
        var collider = root.AddComponent<CapsuleCollider>();
        collider.radius = Mathf.Min(.30f, design.radius * .948f) * size;
        collider.height = design.height * size;
        collider.center = Vector3.up * (collider.height * .5f);
    }

    // A fragment carries a small area of its parent's painting. The generic
    // debris UVs would show the complete museum photograph on every fragment.
    internal static void Shard(MeshRenderer fragment, Material material)
    {
        if (!material || !paint.TryGetValue(material, out int index)) return;
        var d = designs[index];
        int k = (int)((uint)fragment.GetEntityId().GetHashCode() % 9);
        var centre = d.UV(.34f + .16f * (k%3), .34f + .16f * (k/3));
        var data = new MaterialPropertyBlock();
        data.SetVector("_BaseColorMap_ST", new Vector4(d.half.x*.46f,d.half.y*.49f,centre.x,centre.y));
        fragment.SetPropertyBlock(data);
    }

    // Rise and radius fractions. The last two points form a collar above
    // the painted register. Wide bowls have short necks, storage jars tall ones.
    static readonly Vector2[][] profiles = {
        new Vector2[] { new(0,.42f),new(.14f,.63f),new(.36f,.86f),new(.61f,1),new(.77f,.94f),new(.9f,.64f),new(.946f,.52f) },
        new Vector2[] { new(0,.39f),new(.14f,.62f),new(.36f,.91f),new(.56f,1),new(.76f,.95f),new(.89f,.76f),new(.942f,.55f) },
        new Vector2[] { new(0,.49f),new(.16f,.78f),new(.34f,.94f),new(.56f,1),new(.74f,.91f),new(.884f,.75f),new(.937f,.68f) },
        new Vector2[] { new(0,.44f),new(.135f,.75f),new(.30f,.95f),new(.45f,1),new(.61f,.86f),new(.78f,.57f),new(.941f,.55f) },
        new Vector2[] { new(0,.37f),new(.13f,.67f),new(.35f,.95f),new(.51f,1),new(.64f,.85f),new(.745f,.41f),new(.947f,.40f) }
    };

    // Curve a tube around an axis for raised throwing lines and pierced
    // clay lugs. The lugs join the body across the edges of painted panels.
    static void Mould(List<Vector3> points, List<Vector3> normals, List<Vector2> uvs,
        List<int> faces, int steps, int sides, Vector3 centre, Vector3 x, Vector3 y,
        float radius, float gauge, float ratio)
    {
        var z = Vector3.Cross(x,y);
        int first = points.Count;
        for (int i=0; i<=steps; ++i)
        {
            float angle = i * (2*Mathf.PI/steps);
            Vector3 outward = x*Mathf.Cos(angle)+y*Mathf.Sin(angle);
            Vector3 ring = centre + radius*(x*Mathf.Cos(angle)+y*(ratio*Mathf.Sin(angle)));
            for (int k=0; k<=sides; ++k)
            {
                float t = k*(2*Mathf.PI/sides);
                Vector3 direction = outward*Mathf.Cos(t)+z*Mathf.Sin(t);
                points.Add(ring + direction*gauge);
                normals.Add(direction);
                uvs.Add(new Vector2((float)i/steps,(float)k/sides));
                if (i==0 || k==0) continue;
                int r = first + i*(sides+1)+k, q = r-sides-1;
                faces.Add(q-1); faces.Add(r-1); faces.Add(r);
                faces.Add(q-1); faces.Add(r); faces.Add(q);
            }
        }
    }

    static Mesh Throw(Sample d)
    {
        var p = profiles[d.form];
        var rings = new List<Vector2>();
        for (int i=0; i < p.Length - 1; ++i)
        {
            var a = p[Mathf.Max(0,i-1)];
            var b = p[i]; var c = p[i+1];
            var e = p[Mathf.Min(i+2,p.Length-1)];
            for (int j=0; j < 4; ++j)
            {
                float f = j * .25f;
                var pt = .5f * (2*b + (c-a)*f + (2*a-5*b+4*c-e)*f*f + (3*b-a-3*c+e)*f*f*f);
                rings.Add(new Vector2(pt.x * d.height, pt.y * d.radius));
            }
        }
        float neck = p[^1].y * d.radius;
        rings.Add(new Vector2(p[^1].x * d.height,neck));
        int outer = rings.Count;
        rings.Add(new Vector2(d.height-.031f,neck+.003f));
        // Rolled lip and a visible return down the inner wall.
        for (int i=0; i<=8; i++)
        {
            float theta = Mathf.Lerp(-1.22f,Mathf.PI, i/8f);
            rings.Add(new Vector2(d.height-.014f+.014f*Mathf.Sin(theta),neck+.004f+.018f*Mathf.Cos(theta)));
        }
        int inside = rings.Count;
        for (int i=outer-1;i>=1;i-=3) rings.Add(new Vector2(rings[i].x,rings[i].y-.021f));
        rings.Add(new Vector2(.026f, .001f));
        rings.Add(new Vector2(0, .001f));
        rings.Add(rings[0]);
        int segments = 60;
        int cols = segments/d.repeats;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var n = new List<Vector3>();
        var tris = new[] { new List<int>(), new List<int>(), new List<int>() };
        float start = d.form == 4 ? .282f : d.form == 3 ? .304f : .192f;
        float end = d.form >= 3 ? p[^2].x : .852f;
        int lip = 0, foot = 0;
        for (int i=1;i<outer;++i)
        {
            if (rings[i].x/d.height <= start) foot = i;
            if (rings[i].x/d.height <= end) lip = i;
        }
        for (int panel=0;panel<d.repeats;++panel)
        {
            int first = v.Count;
            for (int row=0;row<rings.Count;row++)
            {
                Vector2 at = rings[row];
                float y = at.x, radius = at.y;
                var tangent = (rings[Mathf.Min(row+1,rings.Count-1)] - rings[Mathf.Max(0,row-1)]).normalized;
                for (int i=0;i<=cols;i++)
                {
                    float u = i/(float)cols;
                    float angle = -2*Mathf.PI*(panel + u - .5f)/d.repeats;
                    var radial = new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                    float grain = .0019f*Mathf.Sin(3*angle + y*4) + .001f*Mathf.Sin(8*angle + y*.4f);
                    // Slight throw marks and an uneven rim, in millimetres.
                    grain += .0009f*Mathf.Sin(y*215+Mathf.Sin(angle)*.48f);
                    float h = y + Mathf.Clamp01(y*4) * .0027f * Mathf.Sin(3*angle+.53f);
                    v.Add(radial * (radius + grain*Mathf.Clamp01(radius*30)) + Vector3.up*h);
                    n.Add((radial * tangent.x - Vector3.up * tangent.y).normalized);
                    float fraction = Mathf.InverseLerp(rings[foot].x, rings[lip].x,y);
                    uv.Add(row < foot || row > lip
                        ? new Vector2(u, y*2.47f + Mathf.Max(0,row-outer)*.013f)
                        : d.UV(u,fraction));
                    if (row==0 || i==0) continue;
                    int id = first + row*(cols+1)+i;
                    int below = id - cols - 1;
                    var face = tris[row >= inside ? 1 : row <= foot || row > lip ? 2 : 0];
                    face.Add(below-1); face.Add(id-1); face.Add(id);
                    face.Add(below-1); face.Add(id); face.Add(below);
                }
            }
        }
        // The rounded mouldings cover both painted edges, giving a tactile
        // boundary between the decorated and unpainted courses.
        foreach (int row in new[]{foot,lip})
            Mould(v,n,uv,tris[1],60,7,Vector3.up*rings[row].x,Vector3.right,Vector3.forward,rings[row].y,.0067f,1);
        if (d.form == 0 || d.form == 1 || d.form == 4)
        {
            int firstLug = v.Count;
            var seat = rings[lip-1];
            for (int i=0;i<d.repeats;++i)
            {
                float a = (i+.5f)*2*Mathf.PI/d.repeats;
                var side = new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                Mould(v,n,uv,tris[2],19,10,side*(seat.y+.008f)+Vector3.up*seat.x,
                    (side+Vector3.up*.49f).normalized,(Vector3.up-side*.49f).normalized,.038f,.017f,1.29f);
            }
            // A full loop would protrude through the 21 mm wall and show
            // inside the mouth. Bury its inner arc 9 mm into the clay,
            // following the slope of each vessel's shoulder.
            for (int i=firstLug; i<v.Count; ++i)
            {
                var point = v[i];
                int hi = 1;
                while (hi < outer-1 && rings[hi].x < point.y) ++hi;
                var lower = rings[hi-1];
                var upper = rings[hi];
                float t = Mathf.InverseLerp(lower.x,upper.x,point.y);
                float seatRadius = Mathf.Lerp(lower.y,upper.y,t) - .009f;
                var radial = new Vector3(point.x,0,point.z);
                if (radial.sqrMagnitude < seatRadius*seatRadius)
                    v[i] = radial.normalized*seatRadius + point.y*Vector3.up;
            }
        }
        var split = new Dictionary<int,int>();
        for (int j=0;j<tris[2].Count;++j)
        {
            int src = tris[2][j];
            if (src >= d.repeats*(cols+1)*rings.Count) continue;
            int ring = (src/(cols+1))%rings.Count;
            if (ring != lip && ring != foot) continue;
            if (!split.TryGetValue(src,out int duplicate))
            {
                duplicate = v.Count;
                split.Add(src,duplicate);
                v.Add(v[src]);
                n.Add(n[src]);
                uv.Add(new Vector2((src%(cols+1))/(float)cols, rings[ring].x*2.47f));
            }
            tris[2][j]=duplicate;
        }
        var mesh = new Mesh { name = "Earthenware " + d.id, hideFlags = HideFlags.DontSave };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0,uv);
        mesh.subMeshCount = tris.Length;
        for(int i=0;i<tris.Length;i++) mesh.SetTriangles(tris[i], i, false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);
        return mesh;
    }
}
