using System.Collections.Generic;
using UnityEngine;

// Woven feed pouch and the short spray of millet at a successful landing.
// All held and thrown pouches share one mesh. No grain needs a collider.
internal sealed class IbisGrain : MonoBehaviour
{
    static Mesh pouch;
    internal static GameObject Pouch(Transform parent)
    {
        if (!pouch) pouch = Weave();
        var bag = Shapes.Root("Ibis feed", parent, Vector3.zero);
        bag.AddComponent<MeshFilter>().sharedMesh = pouch;
        bag.AddComponent<MeshRenderer>().sharedMaterials = new[] {
            Art.Named("w_linen"), Art.Named("canopy"), Art.Named("hem"),
            Art.Named("w_cord"), Art.Named("w_gold")
        };
        return bag;
    }

    static Mesh Weave()
    {
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var tris = new List<int>[5];
        for (int i = 0; i < tris.Length; ++i) tris[i] = new();
        void Strip(int start, int count, int material)
        {
            for (int i = start; i < start + count; ++i)
            {
                int j = i + count + 1;
                tris[material].AddRange(new[] { i, i+1, j, i+1, j+1, j });
            }
        }
        // A rounded base, a pleated neck under two cords, then the
        // turned-in edge. The seed bag sits in the palm at local y = 0.
        (float y, float radius, float fold, int mat)[] rings = {
            (-86,0,0,0),(-85,45,2,0),(-80,63,3,0),(-68,72,3,0),(-57,74,2,0),
            (-54,75,2,2),(-48,76,1,1),(-46,76,1,2),(-17,75,2,0),
            (5,69,3,0),(23,59,5,0),(30,53,6,2),(39,43,6,1),(44,36,5,2),
            (51,26,2,0),(59,24,1,0),(66,31,3,0),(76,41,7,0),(89,45,9,1),
            (93,46,9,2),(92,42,9,2),(85,37,8,0),(71,20,4,1),(69,0,0,1)
        };
        const int sides = 84;
        for (int row = 0; row < rings.Length; ++row)
        {
            var r = rings[row];
            int first = v.Count;
            for (int j = 0; j <= sides; ++j)
            {
                float u = j / (float)sides, a = u * Mathf.PI*2;
                float fold = Mathf.Sin(11*a + .012f*r.y) + .37f*Mathf.Sin(19*a - .019f*r.y);
                float size = (r.radius + r.fold * fold) * .001f;
                float seam = (.001f + (row >= 17 ? .004f : 0)) * Mathf.Sin(5*a+.6f);
                v.Add(new(size * Mathf.Sin(a), r.y*.001f + seam, size * .82f * Mathf.Cos(a)));
                uv.Add(new(2*u, r.y*.006f));
            }
            if (row > 0) Strip(first - sides - 1, sides, r.mat);
        }

        void Cord(Vector3[] path, float width, int material)
        {
            for (int i = 0; i < path.Length; ++i)
            {
                var axis = (path[Mathf.Min(i+1,path.Length-1)]-path[Mathf.Max(0,i-1)]).normalized;
                var side = Vector3.Cross(axis, Mathf.Abs(axis.y)<.85f ? Vector3.up : Vector3.forward).normalized;
                var other = Vector3.Cross(axis, side);
                for (int j=0;j<=8;j++)
                {
                    float a = j * Mathf.PI / 4;
                    v.Add(path[i] + width*(side*Mathf.Cos(a)+other*Mathf.Sin(a)));
                    uv.Add(new(j/8f, i*.14f));
                }
                if (i>0) Strip(v.Count-18,8,material);
            }
        }
        var winding = new Vector3[129];
        for(int i=0;i<winding.Length;i++)
        {
            float a = i*Mathf.PI/32;
            winding[i] = new(.028f*Mathf.Sin(a),.052f+.0000625f*i,-.023f*Mathf.Cos(a));
        }
        Cord(winding,.0037f,3);
        Cord(new Vector3[]{new(-.006f,.058f,-.025f),new(.003f,.056f,-.027f),new(.008f,.052f,-.024f)},.005f,4);
        Cord(new Vector3[]{new(0,.058f,-.023f),new(.018f,.045f,-.036f),new(.026f,.026f,-.049f),new(.035f,.013f,-.052f)},.003f,3);
        Cord(new Vector3[]{new(0,.054f,-.024f),new(-.008f,.043f,-.036f),new(-.017f,.022f,-.05f)},.0027f,3);

        // Follow the woven surface itself so the embroidered ibis bends
        // over the folds without a rectangular decal or a floating badge.
        Vector3 OnCloth(Vector2 p, float raised)
        {
            int row = 0;
            while (rings[row+1].y < p.y) row++;
            float y = Mathf.InverseLerp(rings[row].y, rings[row+1].y, p.y);
            float angle = Mathf.PI + .17f - p.x / 74;
            float column = sides * angle / (2*Mathf.PI);
            int j = Mathf.FloorToInt(column);
            Vector3 Sample(int r)
            {
                int k = r*(sides+1)+j;
                return Vector3.Lerp(v[k],v[k+1],column-j);
            }
            return Vector3.Lerp(Sample(row),Sample(row+1),y)
                + new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*raised;
        }

        void Stitch(int ink, float relief, params (float x,float y,float width)[] path)
        {
            Vector2 At(int i) => new(path[i].x,path[i].y);
            for (int i=0;i<path.Length;i++)
            {
                var tangent = (At(Mathf.Min(path.Length-1,i+1))-At(Mathf.Max(0,i-1))).normalized;
                var width = new Vector2(tangent.y,-tangent.x)*path[i].width;
                // Densely sample wide feather strokes across the curved belly.
                int first=v.Count;
                for (int j=0;j<=6;j++)
                {
                    var pt=At(i)+width*(1f-j/3f);
                    v.Add(OnCloth(pt,relief));
                    uv.Add(pt*.018f);
                }
                if(i>0) Strip(first-7,6,ink);
            }
        }

        // Black-headed sacred ibis embroidered in indigo and ochre.
        Stitch(1,.0009f,(-12,-11,.6f),(-8,-10,5),(-3,-11,8),(4,-11,10),(12,-10,10),(19,-10,8),(27,-11,5),(36,-15,.4f));
        Stitch(1,.0014f,(-4,-16,3),(-10,-12,4),(-16,-7,3.6f),(-19,0,3),(-18,6,3),(-21,11,3.5f),(-25,12,4.5f),(-29,11,2),(-35,8,1.35f),(-40,4,1),(-45,-3,.15f));
        Stitch(2,.0022f,(-6,-10,.5f),(1,-7,2.6f),(9,-6,3.4f),(16,-7,3.3f),(24,-10,1.8f),(31,-13,.15f));
        Stitch(2,.0022f,(-3,-13,.2f),(3,-12,.95f),(12,-12,1.2f),(22,-13,.2f));
        Stitch(4,.0024f,(-26.6f,13f,.3f),(-25.4f,13f,1.2f),(-24.2f,13f,.2f));
        for (int leg=0;leg<=1;++leg)
        {
            float x=2+leg*9;
            Stitch(1,.0012f,(x,-19,1.5f),(x,-24,1.1f),(x-3,-29,1.4f),(x-2,-37,1),(x-9,-38,.25f));
        }
        Stitch(2,.0014f,(-32,-40,.3f),(-19,-40,.95f),(-7,-40,1),(5,-40,1),(18,-40,.9f),(28,-40,.3f));

        var mesh = new Mesh { name = "Gathered linen and braided cord" };
        mesh.SetVertices(v);
        mesh.SetUVs(0,uv);
        mesh.subMeshCount = tris.Length;
        for(int i=0;i<tris.Length;i++) mesh.SetTriangles(tris[i],i);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);
        return mesh;
    }

    const int Count = 72;
    static readonly Vector3[] seed = { Vector3.up*.006f, Vector3.right*.006f, Vector3.forward*.013f,
        Vector3.left*.006f, Vector3.back*.013f, Vector3.down*.006f };
    readonly Vector3[] positions = new Vector3[Count*6], ends = new Vector3[Count];
    readonly float[] times = new float[Count];
    Mesh grains;
    float age;

    internal static void Scatter(Transform root, Vector3 spot)
    {
        var obj = Shapes.Root("Scattered ibis feed", root, spot);
        obj.AddComponent<IbisGrain>().Begin();
    }

    void Begin()
    {
        var rng = new System.Random(463);
        var triangles = new int[Count*24];
        for(int i=0; i<Count; i++)
        {
            float a = i * 2.399963f;
            var ray = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            var at = transform.position + ray*(.035f + .46f*(float)rng.NextDouble());
            if (FloorRoute.Ground(at,out var floor) && Mathf.Abs(floor.y - transform.position.y)<.19f)
                ends[i]=floor-transform.position;
            times[i]=.19f+.46f*(float)rng.NextDouble();
            for(int j=0; j<4; j++)
            {
                int b=i*6, t=i*24+j*6, p=b+1+j, q=b+1+(j+1)%4;
                triangles[t]=b; triangles[t+1]=q; triangles[t+2]=p;
                triangles[t+3]=b+5; triangles[t+4]=p; triangles[t+5]=q;
            }
        }
        grains=new Mesh {name="Millet"};
        grains.MarkDynamic();
        grains.vertices=positions;
        grains.triangles=triangles;
        gameObject.AddComponent<MeshFilter>().sharedMesh=grains;
        gameObject.AddComponent<MeshRenderer>().sharedMaterial=Art.Plain("ripe millet",new Color(.99f,.71f,.25f),.06f,.27f);
        Draw();
    }

    void Update()
    {
        float previous=age;
        age+=Time.deltaTime;
        if(age>=4f) { Destroy(gameObject); return; }
        if(previous<.7f || age>3f) Draw();
    }

    void Draw()
    {
        for(int i=0;i<Count;i++)
        {
            float t=Mathf.Min(times[i],age);
            var centre=ends[i]*(t/times[i])+Vector3.up*(.007f+4.905f*t*(times[i]-t));
            var turn=Quaternion.Euler(0,i*137.5f,t<times[i]?t*720f:0);
            for(int j=0;j<6;j++) positions[6*i+j]=centre+turn*seed[j]*Mathf.Clamp01(4f-age);
        }
        grains.vertices=positions;
        grains.RecalculateNormals();
        grains.RecalculateBounds();
    }

    void OnDestroy() { if (grains) Destroy(grains); }
}
