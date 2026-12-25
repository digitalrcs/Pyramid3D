using System.Collections.Generic;
using UnityEngine;

// The front is local +Z. Keep the scenery separate from the pickup's collider
// and share the meshes across rooms, even after changing levels.
internal static class SurveyChestArt
{
    const string LidName = "Survey lid", LightName = "Compass light";
    static readonly Vector3 Hinge = new Vector3(0,.692f,-.357f);
    static Mesh chest, lid, survey, patrolChest, patrolLid;
    static Material[] chestFinish, lidFinish, surveyFinish, patrolFinish, patrolLidFinish;

    internal static void Build(Transform root, bool excavation, bool patrol)
    {
        if (patrol)
        {
            if (!patrolChest || !patrolLid) BuildChestMeshes(true, out patrolChest, out patrolFinish, out patrolLid, out patrolLidFinish);
            Attach(root, patrolChest, patrolFinish);
            Attach(root, patrolLid, patrolLidFinish).localPosition = Hinge;
        }
        else
        {
            if (!chest || !lid) BuildChestMeshes(false, out chest, out chestFinish, out lid, out lidFinish);
            Attach(root, chest, chestFinish);
            Attach(root, lid, lidFinish).localPosition = Hinge;
        }
        if (excavation)
        {
            if (!survey) Survey().Finish("Abandoned survey", out survey, out surveyFinish);
            Attach(root, survey, surveyFinish);
        }
        var light = Shapes.Root(LightName, root, new Vector3(0, .91f, .45f));
        Atmosphere.PointLight(light, new Color(1f, .75f, .43f), 2.35f, .58f, false);
    }

    internal static void SetOpen(Transform root, bool open)
    {
        var cover = root.Find(LidName);
        if (cover) cover.localRotation = open ? Quaternion.Euler(-69,0,0) : Quaternion.identity;
        var light = root.Find(LightName);
        if (light) light.gameObject.SetActive(!open);
    }

    static Transform Attach(Transform root, Mesh mesh, Material[] materials)
    {
        var model = Shapes.Root(mesh.name, root, Vector3.zero);
        model.AddComponent<MeshFilter>().sharedMesh = mesh;
        model.AddComponent<MeshRenderer>().sharedMaterials = materials;
        return model.transform;
    }

    static void BuildChestMeshes(bool patrol, out Mesh body, out Material[] panels, out Mesh top, out Material[] trims)
    {
        var m = new Model();
        var cover = new Model();
        var wood = Art.Named("w_oldwood");
        var dark = Art.Named("w_walnut");
        var leather = Art.Named(patrol ? "patrol_strap" : "w_leather");
        var bronze = Art.Bronze();
        var brass = Art.Named("gilt");
        var teal = Art.Named("faience");
        var amber = Art.Glow(new Color(1f, .57f, .14f), 1.85f);

        // Recessed joints, two runners, folded corner guards and strap buckles.
        void Rim(Material finish, float y, float height, float w, float d)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(finish, 0,y,side*(d-.06f)*.5f, w,height,.06f);
                m.Box(finish, side*(w-.06f)*.5f,y,0, .06f,height,d-.12f);
            }
        }
        m.Box(dark, 0,.24f,0, 1.064f,.29f,.674f);
        for (int row = 0; row < 4; row++)
            Rim(wood, .173f+row*.122f,.118f,1.084f,.698f);
        Rim(dark, .489f,.226f,1.064f,.674f);
        m.Box(bronze, 0,.094f,0, 1.112f,.047f,.72f);
        Rim(bronze, .596f,.047f,1.115f,.727f);
        Rim(brass, .627f,.016f,1.12f,.73f);
        cover.Box(dark, 0,.681f,0, 1.105f,.09f,.711f);
        cover.Box(leather, 0,.63f,0, .93f,.014f,.532f);
        for (int side = -1; side <= 1; side += 2)
            cover.Box(brass, side*.386f,.619f,0, .019f,.01f,.522f);
        for (int board = -2; board <= 2; board++)
            cover.Box(wood, 0,.745f,.142f*board, 1.103f,.043f,.139f);

        // Opening the lid collects everything. Only the fitted walnut floor
        // belongs in the shared mesh, including when restoring an open chest.
        for (int slat = -2; slat <= 2; slat++)
            m.Box(dark, 0,.389f,.11f*slat, .948f,.014f,.106f);

        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * .365f;
            m.Box(dark, x,.036f,0, .1f,.072f,.664f);
            cover.Box(leather, x,.775f,0, .084f,.019f,.738f);
            cover.Box(bronze, side*.532f,.771f,0, .048f,.016f,.733f);
            m.Prism(bronze, new Vector3(x,.638f,-.366f), new Vector3(.048f,.146f,.048f),
                Quaternion.Euler(0,0,90), 12);
            for (int face = -1; face <= 1; face += 2)
            {
                m.Box(bronze, side*.523f,.35f,face*.339f, .069f,.56f,.055f);
                cover.Box(bronze, side*.523f,.702f,face*.339f, .069f,.132f,.055f);
                m.Box(leather, x,.356f,face*.364f, .084f,.549f,.022f);
                cover.Box(leather, x,.704f,face*.364f, .084f,.136f,.022f);
                for (int i = 0; i < 3; i++)
                    (i == 2 ? cover : m).Prism(brass, new Vector3(x,.163f+i*.266f,face*.376f), new Vector3(.027f,.014f,.027f),
                        Quaternion.Euler(90,0,0), 10);
                m.Box(brass, x,.555f,face*.38f, .119f,.118f,.017f);
                m.Box(leather, x,.555f,face*.391f, .088f,.085f,.01f);
                m.Box(brass, x,.572f,face*.4f, .014f,.064f,.012f);
                m.Box(bronze, side*.565f,.388f,face*.121f, .056f,.079f,.058f);
            }
            m.Box(leather, side*.59f,.384f,0, .047f,.043f,.275f);
        }

        // The same brass compass rose is visible from across a room and directly above.
        void Compass(Model model, Vector3 origin, Quaternion tilt, float radius)
        {
            void Disc(Material metal, float z, float diameter) =>
                model.Prism(metal, origin + tilt * new Vector3(0,0,z),
                    new Vector3(diameter,.014f,diameter), tilt * Quaternion.Euler(90,0,0), 32);
            Disc(bronze, 0, 2*radius);
            Disc(brass, .011f, 1.88f*radius);
            Disc(patrol ? leather : teal, .02f, 1.72f*radius);
            if (patrol)
            {
                // Three embossed rounds on the lid and latch. The relief and
                // contrasting straps read by lamplight without a floating icon.
                for (int i=-1;i<=1;i++)
                {
                    float x=i*radius*.404f, y=i==0?0:-.068f;
                    void Stamp(Material material,float lift,float width,float length,float depth)
                    {
                        var centre=origin+tilt*new Vector3(x,(y+lift)*radius,.029f);
                        model.Prism(material,centre,new Vector3(width*radius,length*radius,depth*radius),tilt,10);
                    }
                    Stamp(brass,-.51f,.308f,.069f,.15f);
                    Stamp(brass,-.095f,.264f,.665f,.15f);
                    Stamp(amber,.29f,.231f,.17f,.106f);
                    Stamp(amber,.406f,.164f,.082f,.074f);
                    Stamp(amber,.452f,.079f,.038f,.055f);
                }
                return;
            }
            for (int i = 0; i < 8; i++)
            {
                Quaternion direction = tilt * Quaternion.Euler(0,0,45*i);
                Vector3 middle = origin + tilt * new Vector3(0,0,.028f);
                Vector3 inner = middle + direction * Vector3.up * (.22f*radius);
                Vector3 across = direction * Vector3.right * (.09f*radius);
                Vector3 tip = middle + direction * Vector3.up * (radius * (i%2 == 0 ? .8f : .5f));
                model.Triangle(i%2 == 0 ? amber : brass, inner - across, inner + across, tip);
            }
            Disc(brass, .036f, .48f*radius);
            Disc(amber, .044f, .24f*radius);
        }
        Compass(m, new Vector3(0,.366f,.355f), Quaternion.identity, .172f);
        Compass(cover, new Vector3(0,.771f,0), Quaternion.Euler(-90,0,0), .202f);
        m.Finish(patrol ? "Patrol magazine" : "Surveyor's trunk", out body, out panels);
        cover.Finish(LidName, out top, out trims, Hinge);
    }

    static Model Survey()
    {
        var m = new Model();
        var wood = Art.Wood();
        var paper = Art.Tinted(Art.Named("w_linen"), new Color(1f,.86f,.59f), "expedition chart");
        var ink = Art.Named("w_walnut");
        var red = Art.Named("w_redlinen");
        var brass = Art.Bronze();
        // A pinned field drawing, curling over its rollers. The plan is a
        // survey of a stepped pyramid in section, independent of this floor.
        for (int side = -1; side <= 1; side += 2)
        {
            m.Box(wood, .39f+side*.36f,.862f,-.642f, .049f,1.724f,.052f);
            m.Box(wood, .39f+side*.36f,.021f,-.57f, .078f,.042f,.32f);
            m.Prism(paper, new Vector3(.39f,1.306f+side*.28f,-.535f), new Vector3(.049f,.92f,.049f),
                Quaternion.Euler(0,0,90), 12);
        }
        m.Box(wood, .39f,1.306f,-.594f, 1f,.704f,.055f);
        m.Box(paper, .39f,1.306f,-.56f, .914f,.563f,.011f);
        for (int course = 0; course < 6; course++)
            m.Box(ink, .39f,1.177f+course*.058f,-.551f, .708f-course*.115f,.009f,.009f);
        m.Box(red, .39f,1.269f,-.544f, .012f,.336f,.006f);
        m.Box(red, .39f,1.27f,-.542f, .111f,.065f,.006f);
        m.Box(ink, .39f,1.115f,-.551f, .802f,.015f,.008f);

        // A striped ranging pole and a brass level on splayed wooden legs.
        for (int i = 0; i < 12; i++)
            m.Box(i%2 == 0 ? red : paper, -1.064f,.085f+i*.17f,-.62f, .049f,.17f,.049f);
        Vector3 top = new Vector3(-.71f,1.16f,-.355f);
        for (int i = 0; i < 3; i++)
        {
            var foot = new Vector3(top.x,.009f,top.z) + Quaternion.Euler(0,120*i,0) * Vector3.forward * .343f;
            m.Prism(wood, (top+foot)*.5f, new Vector3(.041f,(top-foot).magnitude,.041f),
                Quaternion.FromToRotation(Vector3.up,top-foot), 4);
        }
        m.Prism(brass, top, new Vector3(.212f,.05f,.212f), Quaternion.identity, 16);
        m.Box(wood, top.x,1.225f,top.z, .092f,.097f,.068f);
        var axis = Quaternion.Euler(0,-24,90);
        m.Prism(brass, top+Vector3.up*.135f, new Vector3(.084f,.408f,.084f), axis, 16);
        m.Prism(ink, top+Vector3.up*.135f + axis*Vector3.up*.199f, new Vector3(.111f,.041f,.111f), axis, 16);
        return m;
    }

    // Batch the little fittings by surface instead of creating an object per rivet.
    sealed class Model
    {
        readonly List<Material> materials = new();
        readonly List<List<int>> faces = new();
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();

        public void Triangle(Material material, Vector3 a, Vector3 b, Vector3 c)
        {
            int index = materials.IndexOf(material);
            if (index < 0)
            {
                index = materials.Count;
                materials.Add(material);
                faces.Add(new List<int>());
            }
            var triangles = faces[index];
            int first = vertices.Count;
            triangles.Add(first); triangles.Add(first+1); triangles.Add(first+2);
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            var normal = Vector3.Cross(b-a,c-a).normalized;
            Vector3 u = Mathf.Abs(normal.x) > .7f ? Vector3.forward : Vector3.right;
            Vector3 v = Vector3.Cross(normal,u).normalized;
            Vector2 Map(Vector3 p) => new(Vector3.Dot(u,p)+.5f,Vector3.Dot(v,p)+.5f);
            uv.Add(Map(a)); uv.Add(Map(b)); uv.Add(Map(c));
        }

        public void Box(Material material, float x,float y,float z, float w,float h,float d) =>
            Prism(material, new Vector3(x,y,z), new Vector3(w,h,d), Quaternion.identity, 4);

        public void Prism(Material material, Vector3 centre, Vector3 size, Quaternion rotation, int sides)
        {
            Vector3 up = rotation * Vector3.up * (.5f*size.y);
            Vector3 Rim(int i)
            {
                float angle = 2*Mathf.PI*(i+.5f)/sides;
                float radius = sides == 4 ? .70710678f : .5f;
                return rotation * new Vector3(Mathf.Cos(angle)*size.x*radius,0,Mathf.Sin(angle)*size.z*radius);
            }
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = centre + Rim(i), b = centre + Rim(i+1);
                Triangle(material,a-up,a+up,b+up);
                Triangle(material,a-up,b+up,b-up);
                Triangle(material,centre+up,b+up,a+up);
                Triangle(material,centre-up,a-up,b-up);
            }
        }

        public void Finish(string name, out Mesh mesh, out Material[] surfaces, Vector3 pivot = default)
        {
            for (int i = 0; i < vertices.Count; i++) vertices[i] -= pivot;
            mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.subMeshCount = faces.Count;
            for (int i = 0; i < faces.Count; i++) mesh.SetTriangles(faces[i],i,false);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            surfaces = materials.ToArray();
        }
    }
}
