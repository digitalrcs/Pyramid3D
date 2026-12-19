using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Fit a continuous leather strap to the shipped explorer at import. This
// keeps the original animation clips, satchel and one draw per material.
// No runtime mesh reads, extra skeletons or per-frame uploads are needed.
sealed class ExplorerFit : AssetPostprocessor
{
    // Jacket profile in metres, from the rear loop over the right shoulder
    // to the front loop. Clear the cloth folds as the torso twists.
    static readonly Vector3[] path = {
        new(-.246f,1.012f,-.076f), new(-.205f,1.073f,-.079f), new(-.161f,1.133f,-.088f),
        new(-.110f,1.200f,-.113f), new(-.061f,1.28f,-.124f), new(-.014f,1.36f,-.132f),
        new(.034f,1.44f,-.147f), new(.057f,1.48f,-.148f), new(.081f,1.52f,-.136f),
        new(.105f,1.56f,-.115f), new(.119f,1.58f,-.095f), new(.123f,1.60f,-.071f),
        new(.123f,1.613f,-.045f), new(.123f,1.62f,-.014f), new(.123f,1.618f,.016f),
        new(.123f,1.609f,.044f), new(.117f,1.58f,.083f), new(.105f,1.56f,.097f),
        new(.081f,1.52f,.119f), new(.057f,1.48f,.147f), new(.034f,1.44f,.158f),
        new(.01f,1.4f,.17f), new(-.014f,1.36f,.175f), new(-.061f,1.28f,.172f),
        new(-.110f,1.2f,.164f), new(-.157f,1.12f,.14f), new(-.209f,1.053f,.117f),
        new(-.246f,1.012f,.108f)
    };

    public override uint GetVersion() => 1;

    void OnPostprocessModel(GameObject root)
    {
        if (assetPath != "Assets/Resources/Models/anim_explorer.fbx") return;
        foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            int strap = System.Array.FindIndex(skin.sharedMaterials, m => m && m.name == "explorer_satchel");
            int coat = System.Array.FindIndex(skin.sharedMaterials, m => m && m.name is "explorer_clothes" or "explorer_jacket");
            if (strap < 0 || coat < 0) continue;
            Fit(skin.sharedMesh, root.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix, strap, coat);
        }
    }

    static void Fit(Mesh mesh, Matrix4x4 space, int leather, int jacket)
    {
        var points = new List<Vector3>(mesh.vertices);
        var normals = new List<Vector3>(mesh.normals);
        var tangents = new List<Vector4>(mesh.tangents);
        var weights = new List<BoneWeight>(mesh.boneWeights);
        var uv = new List<Vector2>(mesh.uv);
        int count = points.Count;
        if (count != weights.Count || count != normals.Count || count != tangents.Count || count != uv.Count)
        {
            Debug.LogWarning("Unexpected channels on " + mesh.name);
            return;
        }
        var body = new Vector3[count];
        for (int i=0; i<count; ++i) body[i] = space.MultiplyPoint3x4(points[i]);
        int[] original = mesh.GetTriangles(leather);
        var indices = new List<int>();
        // Keep the two pieces of the bag. The old shoulder ribbon ended
        // partway down the back and crossed the shirt at the shoulder.
        bool Bag(int i) => Mathf.Abs(body[i].x) > .211f && body[i].y < 1.032f;
        for (int i=0; i<original.Length; i+=3)
            if (Bag(original[i]) && Bag(original[i+1]) && Bag(original[i+2]))
                indices.AddRange(new[] {original[i], original[i+1], original[i+2]});
        if (indices.Count == 0 || indices.Count == original.Length)
        {
            Debug.LogWarning("Unexpected satchel bounds on " + mesh.name);
            return;
        }
        float sign = -Mathf.Sign(body[indices[0]].x);
        Matrix4x4 inverse = space.inverse;
        var cloth = new HashSet<int>(mesh.GetTriangles(jacket));
        // Inherit the skinning of the clothing under each edge. Both
        // attachment tabs follow the pouch, which is rigid on the pelvis.
        BoneWeight Follow(Vector3 at, bool tab)
        {
            if (tab) return weights[indices[0]];
            float best = float.PositiveInfinity;
            int nearest = 0;
            foreach (int i in cloth)
            {
                float distance = (body[i] - at).sqrMagnitude;
                if (distance < best) { nearest = i; best = distance; }
            }
            return weights[nearest];
        }

        const int ring = 8;
        float length = 0;
        for (int j=0; j<path.Length; ++j)
        {
            Vector3 direction = (path[Mathf.Min(j+1,path.Length-1)] - path[Mathf.Max(0,j-1)]).normalized;
            Vector3 across = Vector3.ProjectOnPlane(Vector3.right, direction).normalized;
            Vector3 normal = Vector3.Cross(direction, across);
            int start = points.Count;
            if (j>0) length += Vector3.Distance(path[j],path[j-1]);
            for (int k=0; k<ring; ++k)
            {
                float side = k is 0 or 5 or 6 or 7 ? -1 : 1;
                float face = k is 0 or 1 or 2 or 7 ? 1 : -1;
                bool edge = k is 2 or 3 or 6 or 7;
                Vector3 at = path[j] + across * (side * (edge ? .024f : .022f))
                           + normal * (face * (edge ? .0018f : .0038f));
                Vector3 n = edge ? (normal * (.2f * face) + across * side).normalized : normal * face;
                Vector3 Orient(Vector3 p) => new(p.x * sign, p.y, p.z * sign);
                at = Orient(at);
                points.Add(inverse.MultiplyPoint3x4(at));
                normals.Add(inverse.MultiplyVector(Orient(n)).normalized);
                Vector3 tangent = inverse.MultiplyVector(Orient(Vector3.Cross(n,direction))).normalized;
                tangents.Add(new Vector4(tangent.x,tangent.y,tangent.z,-1));
                uv.Add(new Vector2(.5f + side * .25f,length * 5));
                weights.Add(Follow(at, j < 2 || j >= path.Length-2));
                if (j == 0) continue;
                int a = start+k, b = start+(k+1)%ring;
                indices.AddRange(new[] {a-ring, a, b, a-ring, b, b-ring});
            }
        }
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0,uv);
        mesh.boneWeights = weights.ToArray();
        mesh.SetTriangles(indices,leather,true);
        Debug.Log($"[Explorer] Continuous satchel strap on {mesh.name}, {indices.Count/3} leather triangles");
    }
}
