using System.Collections.Generic;
using UnityEngine;

// A cube's default UVs squeeze a whole inscription around the end of
// a pillar and turn some panels upside down. Keep one texel density
// around the block, with upright signs on all four outward faces.
internal static class CarvedStone
{
    static readonly Dictionary<(Vector3Int size, string pattern),Mesh> blocks = new();

    // Unity's primitive cube unwraps some faces with inverted V. Keep exactly
    // one full image per face on small tablets, secret chambers and lintels.
    static readonly HashSet<Material> directional = new();
    static Mesh uprightCube;
    internal static Material Upright(Material surface)
    {
        directional.Add(surface);
        return surface;
    }

    internal static void Orient(GameObject block,Material surface)
    {
        if (!directional.Contains(surface)) return;
        if (!uprightCube) uprightCube = Build(Vector3.one,Vector2.one);
        block.GetComponent<MeshFilter>().sharedMesh = uprightCube;
    }

    static Vector2 Tile(string pattern) => pattern switch
    {
        "glyphs_column" => new Vector2(.98f,1.96f),
        "glyphs_frieze" => new Vector2(2.04f,.51f),
        "glyphs_painted" => Vector2.one*1.23f,
        _ => Vector2.one*3.74f
    };

    internal static GameObject Block(string name, Transform parent, Vector3 point, Vector3 size,
        string pattern, bool solid=false)
    {
        var obj = Shapes.Part(PrimitiveType.Cube,name,parent,point,size,Art.Carving(pattern,Vector2.one),solid);
        var key = (Vector3Int.RoundToInt(size*1000),pattern);
        if (!blocks.TryGetValue(key,out var mesh) || !mesh)
            blocks[key] = mesh = Build(size,Tile(pattern));
        obj.GetComponent<MeshFilter>().sharedMesh = mesh;
        return obj;
    }

    internal static Mesh Build(Vector3 size, Vector2 tile)
    {
        var vertices = new Vector3[24];
        var uv = new Vector2[24];
        var normals = new Vector3[24];
        var tangents = new Vector4[24];
        var indices = new int[36];
        void Face(int side, Vector3 across, Vector3 up)
        {
            var normal = Vector3.Cross(up,across);
            var u = Vector3.Scale(size,across).magnitude / tile.x;
            var v = Vector3.Scale(size,up).magnitude / tile.y;
            int p = 4*side, k = 6*side;
            for (int i=0; i<4; ++i)
            {
                float x = i>=2 ? .5f : -.5f;
                float y = i==1 || i==2 ? .5f : -.5f;
                vertices[p+i] = .5f*normal + across*x + up*y;
                normals[p+i] = normal;
                tangents[p+i] = new Vector4(across.x,across.y,across.z,-1);
                uv[p+i] = new Vector2(.5f + u*x, .5f + v*y);
            }
            indices[k] = p;
            indices[k+1] = p+1;
            indices[k+2] = indices[k+3] = p+2;
            indices[k+4] = p+3;
            indices[k+5] = p;
        }
        Face(0,Vector3.right,Vector3.up);
        Face(1,Vector3.left,Vector3.up);
        Face(2,Vector3.forward,Vector3.up);
        Face(3,Vector3.back,Vector3.up);
        Face(4,Vector3.right,Vector3.forward);
        Face(5,Vector3.right,Vector3.back);
        var result = new Mesh { name="Carved limestone", vertices=vertices, normals=normals,
            tangents=tangents, uv=uv, triangles=indices };
        result.RecalculateBounds();
        return result;
    }
}
