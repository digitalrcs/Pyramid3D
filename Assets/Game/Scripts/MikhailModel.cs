using UnityEngine;

// Immutable shared mesh data. Only the thirteen transforms, their IK solver
// and the held bottle are per-actor. In-flight bottles reuse the same mesh.
public sealed class MikhailModel : ScriptableObject
{
    [System.Serializable]
    public struct Surface
    {
        public string name;
        public Color32 dye;
        public int family;
        public float gloss, metal;
    }
    public string[] names;
    public Vector3[] pivot;
    public int[] parents, bodyFinish, bottleFinish;
    public Mesh body, bottle;
    public Texture2D complexion;
    public Surface[] palette;
    Material[] skin, wine;
    public Material[] Skin => skin ??= Finishes(bodyFinish);
    internal Material[] Wine => wine ??= Finishes(bottleFinish);
    static MikhailModel shared;
    public static MikhailModel Load()
    {
        if (!shared) shared = Resources.Load<MikhailModel>("Models/Mikhail");
        return shared;
    }
    Material[] Finishes(int[] indices)
    {
        var paints = new Material[indices.Length];
        for (int i=0;i<indices.Length;i++)
        {
            var finish=palette[indices[i]];
            paints[i]=Art.PharaohSurface(finish,complexion);
            if(indices==bottleFinish)paints[i].name=finish.name;
        }
        return paints;
    }
    public Transform Bottle(Transform frame)
    {
        var glass = Shapes.Root("Festival wine",frame,Vector3.zero);
        glass.AddComponent<MeshFilter>().sharedMesh=bottle;
        var renderer=glass.AddComponent<MeshRenderer>();
        renderer.sharedMaterials=Wine;
        renderer.renderingLayerMask=Atmosphere.WorldLayer|Mikhail.FestivalLayer;
        return glass.transform;
    }
}
