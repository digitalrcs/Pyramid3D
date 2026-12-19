using UnityEngine;

// An empty seal is an unlit stone relief. On offering, replace its face
// with the original inlaid miniature and light the ring around it.
internal sealed class OfferingSeal
{
    readonly GameObject carving, light;
    internal Transform Frame { get; }
    internal string Item { get; }
    internal bool Lit => light.activeSelf;

    internal OfferingSeal(Transform parent, string item, Vector3 centre, float scale)
    {
        Item = item;
        Frame = Shapes.Root("Seal of " + item, parent, centre).transform;
        Frame.localScale = Vector3.one * scale;
        var body = Art.Named("royal_basalt");
        void Disk(string name, Transform t, float diameter, float z, float width, Material mat)
        {
            Shapes.Part(PrimitiveType.Cylinder,name,t,new Vector3(0,0,z),new Vector3(diameter,width,diameter),
                mat,false,new Vector3(90,0,0));
        }
        Disk("Roundel",Frame,.88f,-.045f,.06f,body);
        Disk("Beaten gold",Frame,.842f,.014f,.009f,Art.Bronze());
        Disk("Stone face",Frame,.795f,.027f,.008f,Art.Basalt());
        light = Shapes.Root("Offered",Frame,Vector3.zero);
        Disk("Halo",light.transform,.818f,.038f,.005f,Art.Glow(new Color(1,.63f,.15f),1.85f));
        Disk("Lapis",light.transform,.76f,.048f,.006f,Art.Lapis());
        var model = Shapes.ItemModel(item, light.transform);
        // The FBX origins and extents differ. Centre each visible mesh in
        // its frame using the imported bounds, not its artist's pivot.
        var lo = new Vector3(float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity);
        var hi = -lo;
        foreach(var mesh in model.GetComponentsInChildren<MeshFilter>())
        {
            var box = mesh.sharedMesh.bounds;
            var matrix = Frame.worldToLocalMatrix * mesh.transform.localToWorldMatrix;
            for (int i=0;i<8;i++)
            {
                var point = matrix.MultiplyPoint3x4(box.center + Vector3.Scale(box.extents,
                    new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                lo = Vector3.Min(point,lo);
                hi = Vector3.Max(point,hi);
            }
        }
        var span = hi-lo;
        float factor = .65f / Mathf.Max(span.x,span.y,.05f);
        Vector3 flatten = new Vector3(factor,factor,Mathf.Min(factor,.105f/Mathf.Max(.05f,span.z)));
        model.transform.localScale = Vector3.Scale(model.transform.localScale,flatten);
        model.transform.localPosition = new Vector3(-(lo.x+hi.x)*.5f*factor,-(lo.y+hi.y)*.5f*factor,.066f-lo.z*flatten.z);
        carving = Object.Instantiate(model,Frame,false);
        carving.name = "Carved " + item;
        var relief = Art.Plain("Offering bronze",new Color(.53f,.40f,.24f),.47f,.32f);
        foreach(var renderer in carving.GetComponentsInChildren<Renderer>())
        {
            var mats = renderer.sharedMaterials;
            for(int i=0;i<mats.Length;i++) mats[i]=relief;
            renderer.sharedMaterials=mats;
        }
        Atmosphere.PointLight(Shapes.Root("Offering",light.transform,new Vector3(0,.24f,.58f)),
            new Color(1,.84f,.51f),1.91f,.40f,false);
        Set(false);
    }

    internal void Set(bool offered)
    {
        carving.SetActive(!offered);
        light.SetActive(offered);
    }
}
