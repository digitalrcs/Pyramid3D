using System.Collections.Generic;
using UnityEngine;

// A continuous skinned tube, not a train of disconnected capsules. Bone zero
// carries the eyes and hinged jaw. The median fin follows the same spine as
// the flank and narrows to a single ribbon around the point of the tail.
internal sealed class EelForm
{
    internal const int Joints = 30;
    internal const float Length = 2.25f;
    internal const float Link = Length/(Joints-1);
    const int Sides = 22;
    static Mesh body;
    static readonly Color EyeGold = new(.92f,.71f,.19f);
    readonly Transform[] bones = new Transform[Joints];
    readonly Transform jaw;
    readonly Transform[] fins = new Transform[2];
    readonly List<CapsuleCollider> flank = new();
    readonly Vector3[] spine = new Vector3[Joints];
    Vector3 heading;
    float phase;
    bool posed;

    static Mesh Skin()
    {
        if (body) return body;
        var pos=new List<Vector3>();
        var tex=new List<Vector2>();
        var weights=new List<BoneWeight>();
        var faces=new[] {new List<int>(),new List<int>(),new List<int>()};
        var bind=new Matrix4x4[Joints];
        for(int i=0;i<Joints;i++) bind[i]=Matrix4x4.Translate(Vector3.forward*(Link*i));
        void Add(float z,float x,float y,float u)
        {
            float k=Mathf.Clamp(-z/Link,0,Joints-1);
            int j=Mathf.Min(Mathf.FloorToInt(k),Joints-2);
            pos.Add(new Vector3(x,y,z));
            tex.Add(new Vector2(u,z*1.18f));
            weights.Add(new BoneWeight { boneIndex0=j,boneIndex1=j+1,weight0=1-(k-j),weight1=k-j });
        }
        void Quad(int slot,int a,int b,int c,int d,bool reverse=false)
        {
            if(reverse) (b,d)=(d,b);
            var f=faces[slot];
            f.Add(a);f.Add(b);f.Add(c);f.Add(c);f.Add(d);f.Add(a);
        }
        void Ring(float z,float width,float h,float y)
        {
            int at=pos.Count;
            for(int j=0;j<=Sides;j++)
            {
                float theta=(j/(float)Sides)*Mathf.PI*2 - Mathf.PI*.5f;
                Add(z,width*Mathf.Cos(theta),y+h*Mathf.Sin(theta),j/(float)Sides);
                if(at==0 || j==0) continue;
                int k=at+j-1;
                Quad(j<=4 || j>Sides-4 ? 1:0,k-Sides-1,k,k+1,k-Sides);
            }
        }
        Ring(.304f,.005f,.006f,.004f);
        Ring(.298f,.046f,.024f,.012f);
        Ring(.268f,.079f,.043f,.026f);
        Ring(.218f,.098f,.061f,.039f);
        Ring(.157f,.112f,.073f,.052f);
        Ring(.089f,.121f,.093f,.042f);
        Ring(.044f,.132f,.123f,.017f);
        Ring(0,.135f,.146f,0);
        static float Height(float t) =>
            (.146f + .014f*Mathf.Sin(4.35f*t)) * Mathf.Pow(1-t,.58f) + .002f;
        for(int i=1; i<=2*(Joints-1); ++i)
        {
            float t=i/(2f*(Joints-1));
            Ring(-t*Length,Height(t)*Mathf.Lerp(.91f,.35f,t),Height(t),0);
        }
        int end=pos.Count-Sides-1;
        for(int j=1;j<Sides-1;j++)
        {
            faces[0].Add(0);faces[0].Add(j);faces[0].Add(j+1);
            faces[0].Add(end);faces[0].Add(end+j+1);faces[0].Add(end+j);
        }
        foreach(int sign in new[]{1,-1})
        {
            int first=sign==1 ? 7 : 26;
            for(int i=first;i<=58;i++)
            {
                float t=i/58f;
                float fin=i==58 ? .002f : (sign==1 ? .072f : .042f)
                    * Mathf.Pow(Mathf.Sin(Mathf.PI*(i-first)/(58-first)),.56f);
                float h=Height(t);
                int k=pos.Count;
                Add(-t*Length,0,sign*h*.89f,0);
                Add(-t*Length,.003f,sign*(h+fin*.76f),.19f);
                Add(-t*Length,0,sign*(h+fin),.22f);
                Add(-t*Length,-.003f,sign*(h+fin*.76f),.19f);
                if(i==first) continue;
                for(int n=0;n<4;n++)
                {
                    int b=(n+1)%4;
                    Quad(n==0||n==3?2:1,k+n-4,k+n,k+b,k+b-4,sign<0);
                }
            }
        }
        body=new Mesh { name="Nile eel • continuous skin",vertices=pos.ToArray(),uv=tex.ToArray(),
            subMeshCount=faces.Length,bindposes=bind,boneWeights=weights.ToArray() };
        for(int i=0;i<faces.Length;i++) body.SetTriangles(faces[i],i);
        body.RecalculateNormals();
        // Remove the longitudinal highlight seam at the underside of the skin.
        var normals=body.normals;
        for(int i=0;i<66;i++)
        {
            int k=i*(Sides+1);
            normals[k]=normals[k+Sides]=(normals[k]+normals[k+Sides]).normalized;
        }
        body.normals=normals;
        body.RecalculateTangents();
        body.RecalculateBounds();
        return body;
    }

    internal EelForm(Transform model,bool pale)
    {
        var skin=Art.Named(pale?"eel_olive":"eel_mottle");
        var belly=Art.Named("eel_belly");
        var fin=Art.Named(pale?"eel_fin_olive":"eel_fin");
        for(int i=0;i<Joints;i++)
        {
            bones[i]=Shapes.Root("Spine "+i,model,Vector3.back*(i*Link)).transform;
            // Query the visible spine, including the turning skull and jaw.
            // Overlapping ends leave no gaps through a bend in the body.
            if (i!=0 && i%4!=3) continue;
            var c=bones[i].gameObject.AddComponent<CapsuleCollider>();
            c.direction=2;
            c.center=i==0 ? Vector3.forward*.044f : Vector3.back*(i==27 ? .026f : Link);
            c.radius=i==0 ? .164f : i==27 ? .046f : Mathf.Lerp(.153f,.064f,i/26f);
            c.height=i==0 ? .553f : i==27 ? .336f : 4*Link+1.18f*c.radius;
            flank.Add(c);
        }
        var renderer=model.gameObject.AddComponent<SkinnedMeshRenderer>();
        renderer.sharedMesh=Skin();
        renderer.bones=bones;
        renderer.rootBone=model;
        renderer.localBounds=new Bounds(Vector3.zero,Vector3.one*5.4f);
        renderer.sharedMaterials=new[]{skin,belly,fin};
        renderer.quality=SkinQuality.Bone2;

        var skull=bones[0];
        var mouth=Art.Named("eel_gums");
        var pearl=Art.Named("tusk");
        var ink=Art.Named("obsidian");
        var iris=Art.Plain("Eel eye",EyeGold,.17f,.87f);
        void Oval(Transform joint,string name,Material surface,float x,float y,float z,float w,float h,float d,float pitch=0,float yaw=0,float bank=0)
        {
            Shapes.Part(PrimitiveType.Sphere,name,joint,new Vector3(x,y,z),new Vector3(w,h,d),
                surface,false,new Vector3(pitch,yaw,bank));
        }
        jaw=Shapes.Root("Lower jaw",skull,new Vector3(0,-.037f,.054f)).transform;
        Oval(jaw,"Chin",belly,0,-.022f,.112f,.193f,.078f,.315f,-6);
        Oval(jaw,"Tongue",mouth,0,.008f,.118f,.163f,.026f,.267f,-4);
        Oval(skull,"Palate",mouth,0,-.021f,.172f,.169f,.028f,.242f,-3);
        Oval(skull,"Throat",ink,0,-.032f,.083f,.194f,.109f,.099f);
        foreach(int s in new[]{-1,1})
        {
            Oval(skull,"Eye socket",ink,s*.106f,.063f,.151f,.051f,.061f,.073f);
            Oval(skull,"Amber iris",iris,s*.124f,.064f,.154f,.029f,.042f,.046f);
            Oval(skull,"Pupil",ink,s*.135f,.065f,.157f,.019f,.032f,.034f);
            Oval(skull,"Eye glint",pearl,s*.143f,.073f,.161f,.006f,.009f,.009f);
            Oval(skull,"Nostril",ink,s*.055f,.034f,.276f,.014f,.01f,.019f);
            Oval(skull,"Gill slit",ink,s*.131f,-.02f,-.052f,.012f,.094f,.022f,-24);
            var paddle=Shapes.Root("Pectoral fin",bones[2],new Vector3(s*.114f,-.021f,0)).transform;
            fins[s>0?1:0]=paddle;
            Oval(paddle,"Fin",fin,s*.053f,0,-.078f,.066f,.012f,.211f,8,-s*34,0);
            for(int j=0;j<5;j++)
            {
                float side=s*(.079f-.002f*j*j);
                float z=.137f+.031f*j;
                Oval(skull,"Tooth",pearl,side,-.027f,z,.011f,.029f,.011f,-15);
                Oval(jaw,"Tooth",pearl,side*.94f,.021f,z-.05f,.009f,.024f,.009f,15);
            }
        }
    }

    internal Vector3 Tail => bones[Joints-1].position;
    internal void DisableHits()
    {
        foreach (var c in flank) c.enabled=false;
    }

    // Aim each link slightly in front of the wall. At oblique angles
    // preserve its full length along the glassy surface instead of stacking
    // the last vertebrae on a single clamped point.
    static Vector3 Follow(Vector3 point,Vector3 tangent,Vector3 last,Bounds water)
    {
        const float ahead = .35f;
        Vector3 look = point - tangent*ahead;
        Vector3 inward = water.ClosestPoint(look)-look;
        if (inward.sqrMagnitude < .000001f) return point-tangent*Link;
        Vector3 along = Vector3.ProjectOnPlane(tangent, inward);
        if (along.sqrMagnitude < .017f) along = Vector3.ProjectOnPlane(last,inward);
        if (along.sqrMagnitude < .001f)
            along = Vector3.Cross(inward,Mathf.Abs(inward.normalized.y)>.86f ? Vector3.right : Vector3.up);
        float k = Mathf.Clamp01(inward.magnitude/ahead);
        tangent = Vector3.Slerp(tangent,along.normalized,Mathf.Sqrt(k));
        var target = point-tangent*Link;
        var safe = water.ClosestPoint(target);
        if ((target-safe).sqrMagnitude<.0000001f) return safe;
        // The second wall of a corner can constrain the first slide.
        Vector3 slide = safe-point;
        if (slide.sqrMagnitude < .00001f) slide = water.center-point;
        return water.ClosestPoint(point+slide.normalized*Link);
    }

    internal void Swim(Vector3 head, Vector3 course, Bounds water, float speed, float gape, float roll=0)
    {
        float dt=Mathf.Min(.06f,Time.deltaTime);
        if(!posed)
        {
            heading=course.normalized;
            for(int i=0;i<Joints;i++) spine[i]=head-heading*(Link*i);
            posed=true;
            phase=head.x;
        }
        else if(course.sqrMagnitude>.001f)
            heading=Vector3.RotateTowards(heading,course.normalized,4.6f*dt,0).normalized;
        phase+=dt*(4.12f+speed*3.28f);
        var point=head;
        var axis=heading;
        var previous=heading;
        spine[0]=head;
        for(int k=0;k<Joints;k++)
        {
            float t=k/(float)(Joints-1);
            if (k>0)
            {
                // Retain the path of the preceding vertebra through a turn. Limit the
                // local curvature so reversing a pursuit cannot fold the eel in half.
                var follow=(spine[k-1]-spine[k]).normalized;
                if (follow.sqrMagnitude>.01f)
                    axis=Vector3.RotateTowards(axis,follow,.181f,0).normalized;
                spine[k]=spine[k-1]-axis*Link;
            }
            // A travelling tangent wave with increasing excursion towards the tail.
            float beat=phase-t*(Mathf.PI*2.17f);
            float sweep=Mathf.Sin(beat)*(.05f+.733f*t*t+.185f*t);
            var tangent=Quaternion.AngleAxis(sweep*Mathf.Rad2Deg,Vector3.up)*axis;
            tangent.y+=.062f*t*Mathf.Cos(beat*.97f+.63f);
            tangent.Normalize();
            if (k>0) tangent=Vector3.RotateTowards(previous,tangent,.3f,0);
            Vector3 next=Follow(point,tangent,previous,water);
            var forward=point-next;
            if(forward.sqrMagnitude<.00001f) forward=tangent;
            previous=forward.normalized;
            bones[k].SetPositionAndRotation(point,Quaternion.LookRotation(forward)*
                Quaternion.Euler(0,0,roll+Mathf.Sin(beat+.84f)*(2+4*t)));
            point=next;
        }
        jaw.localRotation=Quaternion.Euler(4+gape*26+2*Mathf.Sin(phase),0,0);
        for(int i=0;i<2;i++)
            fins[i].localRotation=Quaternion.Euler(12*Mathf.Sin(phase+i), (i==0?1:-1)*17*Mathf.Cos(phase*.6f),0);
    }
}
