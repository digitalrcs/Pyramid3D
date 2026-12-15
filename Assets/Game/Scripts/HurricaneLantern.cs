using System.Collections.Generic;
using UnityEngine;

// The camp lantern, in metres. All copies use the same meshes, including
// the pedestal, first-person view, reflected body and co-op partner.
internal static partial class TombDetails
{
    static Mesh tank, cage, grip, globe, filler;
    static Material glass;

    public static GameObject Lamp(Transform parent, bool outdoor = false)
    {
        if (!tank) MakeLantern();
        var root = Shapes.Root("Model lamp", parent, Vector3.zero);
        var t = root.transform;
        var brass = Art.Plain("Lantern brass", new Color(.87f,.58f,.235f), .65f, .62f);
        var bronze = Art.Named("w_bronze");
        Attach(t, tank, new[] { brass, Gilt, bronze, Art.Named("iron") });
        Attach(t, cage, new[] { bronze, brass });
        var knob = Attach(t, filler, new[] { brass, Gilt }).transform;
        knob.localPosition = new Vector3(-.012f, .061f, -.048f);
        knob.localRotation = Quaternion.Euler(-24,0,4);
        var handle = Attach(t, grip, new[] { Art.Named("w_walnut"), Gilt }).transform;
        handle.localPosition = Vector3.up * ExplorerHands.GripHeight;
        handle.localRotation = Quaternion.Euler(0, 0, -90);
        // Never substitute an opaque material over the flame.
        if (glass)
        {
            var chimney = Attach(t, globe, new[] { glass }).GetComponent<MeshRenderer>();
            chimney.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            chimney.receiveShadows = false;
        }
        // The flame origin is at the wick; the volume centre is at 135 mm.
        var flame = Firelight.Plume(t, new Vector3(0,.094f,0), .081f,.082f,.15f,1.15f,outdoor ? 52000f : 54f);
        flame.SetActive(outdoor);
        return root;
    }

    static void MakeLantern()
    {
        // Rolled foot, oil reservoir, burner with a blackened wick, then the
        // overhanging hood and recessed vent drum. The zero-radius gap is open.
        tank = Turn("Brass reservoir and hood", 36, 4,
            (0,0,0), (0,.068f,2), (.002f,.072f,2), (.005f,.074f,1),
            (.008f,.074f,0), (.011f,.071f,2), (.015f,.071f,2), (.017f,.0735f,1),
            (.032f,.075f,0), (.039f,.074f,0), (.045f,.071f,0), (.046f,.072f,1),
            (.049f,.071f,1), (.054f,.065f,0), (.061f,.05f,0), (.066f,.035f,0),
            (.068f,.032f,2), (.069f,.035f,1), (.073f,.037f,0), (.076f,.037f,1),
            (.076f,.019f,2), (.082f,.017f,0), (.083f,.0185f,1), (.086f,.0185f,1),
            (.088f,.011f,2), (.09f,.005f,2), (.095f,.005f,3), (.095f,0,3),
            (.206f,0,3), (.206f,.037f,2), (.209f,.041f,0), (.213f,.041f,1),
            (.215f,.038f,2), (.22f,.053f,2), (.223f,.055f,1), (.226f,.054f,0),
            (.231f,.043f,0), (.234f,.032f,0), (.237f,.032f,1), (.238f,.024f,2),
            (.252f,.024f,3), (.252f,.033f,2), (.255f,.034f,1), (.258f,.031f,0),
            (.263f,.021f,0), (.265f,.012f,0), (.266f,.008f,2), (.269f,.007f,1), (.269f,0,1));
        filler = Turn("Filler cap", 16, 2, (-.003f,0,0), (-.003f,.011f,0),
            (.005f,.011f,0), (.006f,.013f,1), (.012f,.013f,0), (.014f,.01f,1), (.014f,0,0));
        grip = Turn("Polished grip", 20, 2, (-.056f,0,1), (-.056f,.01f,1),
            (-.054f,.013f,1), (-.05f,.013f,1), (-.049f,.011f,1), (-.045f,.012f,0),
            (.045f,.012f,0), (.049f,.011f,0), (.05f,.013f,1), (.054f,.013f,1),
            (.056f,.01f,1), (.056f,0,1));
        cage = LanternFrame();

        var shader = Resources.Load<Shader>("Materials/LanternGlass");
        if (!shader || !shader.isSupported) return;
        glass = new Material(shader) { name = "Blown glass", hideFlags = HideFlags.DontSave };
        const int sides = 36;
        globe = Turn("Hurricane glass", sides, 1, (.073f,.03f,0), (.08f,.037f,0),
            (.09f,.045f,0), (.103f,.051f,0), (.118f,.054f,0), (.136f,.055f,0),
            (.155f,.054f,0), (.173f,.05f,0), (.191f,.043f,0), (.204f,.035f,0), (.21f,.032f,0));
        // Turn splits adjacent rings for crisp metal ledges. On glass, blend
        // their shared normals so the reflection glides across the whole globe.
        var normals = globe.normals;
        int stride = 2*(sides+1);
        for (int row = stride; row < normals.Length; row += stride)
            for (int j = row; j < row+stride; j += 2)
            {
                int previous = j-stride+1;
                normals[previous] = normals[j] = (normals[j] + normals[previous]).normalized;
            }
        globe.normals = normals;
    }

    // Sweep the two uprights, the high wire bail and the vent ribs into one
    // mesh. Each path lies in a plane, so its section cannot twist at a bend.
    static Mesh LanternFrame()
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var faces = new[] { new List<int>(), new List<int>() };
        void Tube(int slot, float radius, Vector3 normal, params Vector3[] path)
        {
            const int sides = 10;
            var tris = faces[slot];
            for (int k = 0; k < path.Length; k++)
            {
                var axis = (path[Mathf.Min(k+1,path.Length-1)] - path[Mathf.Max(0,k-1)]).normalized;
                var across = Vector3.Cross(axis, normal);
                for (int i = 0; i <= sides; i++)
                {
                    float u = i/(float)sides, a = u * 2 * Mathf.PI;
                    var radial = normal*Mathf.Cos(a) + across*Mathf.Sin(a);
                    int n = vertices.Count;
                    vertices.Add(path[k] + radius*radial);
                    normals.Add(radial);
                    uv.Add(new Vector2(u, k/(float)(path.Length-1)));
                    if (k == 0 || i == 0) continue;
                    int prev = n-sides-1;
                    tris.Add(prev-1); tris.Add(prev); tris.Add(n);
                    tris.Add(prev-1); tris.Add(n); tris.Add(n-1);
                }
            }
        }
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 P(float x, float y) => new Vector3(side*x,y,0);
            Tube(1, .006f, Vector3.forward, P(.055f,.04f), P(.063f,.06f), P(.066f,.078f),
                P(.066f,.185f), P(.065f,.203f), P(.061f,.215f), P(.054f,.221f), P(.047f,.224f));
            Tube(0, .0036f, Vector3.forward, P(.06f,.212f), P(.072f,.247f),
                P(.076f,.279f), P(.076f,.306f), P(.074f,.321f), P(.07f,.333f),
                P(.064f,.341f), P(.058f,.344f), P(.047f,.345f));
        }
        for (int i = 0; i < 14; i++)
        {
            float a = 2f * Mathf.PI * i / 14;
            var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * .028f;
            Tube(1, .0024f, Vector3.forward, p + Vector3.up*.235f, p + Vector3.up*.254f);
        }
        // The thin guard hoops follow the round shoulders of the glass.
        foreach (float y in new[] { .107f, .174f })
        {
            var hoop = new Vector3[33];
            for (int i = 0; i < hoop.Length; i++)
            {
                float a = 2f*Mathf.PI*i/(hoop.Length-1);
                hoop[i] = new Vector3(.066f*Mathf.Sin(a), y, .057f*Mathf.Cos(a));
            }
            Tube(0, .00145f, Vector3.up, hoop);
        }
        var mesh = new Mesh { name = "Bail and lamp guards" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,uv);
        mesh.SetNormals(normals);
        mesh.subMeshCount = faces.Length;
        for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i, false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }
}
