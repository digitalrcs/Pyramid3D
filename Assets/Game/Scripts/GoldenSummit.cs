using System.Collections.Generic;
using UnityEngine;

// Open optional ascent. The landing is part of the floor mesh, so movement,
// sight lines, weapon hits and third-person camera collision use the same geometry.
internal sealed class GoldenSummit : MonoBehaviour
{
    // The sand on the other side of the pyramid must clear even the
    // 25 m roof of Anubis's hall. Keep each step under the controller limit.
    internal const int Flights=3, Steps=52;
    internal const float Rise=.28f, Run=.36f, Landing=1.4f, First=1.9f;
    const float Altitude=Steps*Flights*Rise, Flight=Steps*Run;
    internal const float Radius=7.5f, Peak=11.6f;
    internal const float Threshold=First + Flights*Flight + (Flights-1)*Landing;
    const float Slope=Radius/Peak;
    const float Sill=.38f, Head=4.18f, Window=3.54f;
    internal string Approach {get; private set;}
    internal Transform Room {get; private set;}
    internal SummitView Vista {get; private set;}
    internal Vector3 Centre => Room.position;
    internal Vector3 Span => Room.forward*(Threshold+.6f);
    internal Vector3 Start => transform.position-transform.forward*.6f;
    internal bool Revealed => GameController.Instance.State.flags.Contains(Seen);
    internal const string Seen="golden-summit";
    static readonly Dictionary<(float,float,float,float,float,float), Mesh> pieces = new();

    // Prefer a north-facing climb in the Chamber of the Rising Sun. Never
    // move a puzzle, another secret, or a passage to fit the observation room.
    internal static SecretPlan FindClimb(LevelData level,List<SecretPlan> candidates,List<SecretPlan> plan)
    {
        var options = new List<SecretPlan>(candidates);
        int Rank(SecretPlan p) => (p.room=="x-chamber" ? 0 : 4) +
            (p.side=="north" ? 0 : p.side=="west" ? 1 : p.side=="south" ? 2 : 3);
        options.Sort((a,b)=> {
            int difference = Rank(a).CompareTo(Rank(b));
            return difference!=0 ? difference : string.CompareOrdinal(a.room,b.room);
        });
        foreach (var door in options)
        {
            if (door.room=="gate" || FindOccupied(door)) continue;
            var room=LevelLoader.FindRoom(level,door.room);
            var forward=Secrets.Out(door.side);
            bool horizontal=forward.z!=0;
            float depth=(horizontal ? room.depth : room.width)/2f;
            Vector3 origin=WorldBuilder.Center(room)+forward*(depth+.5f);
            Vector3 side=Vector3.Cross(Vector3.up,forward);
            Vector3 a=origin+forward*1.6f-side*2.26f;
            Vector3 b=origin+forward*Threshold+side*2.26f;
            Vector3 c=origin+forward*(Threshold-.3f)-side*(Radius+.5f);
            Vector3 d=origin+forward*(Threshold+2*Radius+.7f)+side*(Radius+.5f);
            if (!Layout.Free(a,b) || !Layout.Free(c,d)) continue;
            Layout.Reserve(a,b);
            Layout.Reserve(c,d);
            return new SecretPlan { kind="summit", room=door.room, side=door.side, origin=origin, outward=forward };
        }
        return null;

        bool FindOccupied(SecretPlan door) => Secrets.Find(plan,door.room,door.side)!=null ||
            System.Array.Exists(level.hotspots,h=>h.room==door.room && h.slot==door.side.Substring(0,1));
    }

    internal static GoldenSummit Build(SecretPlan plan,Transform parent)
    {
        var state=Random.state;
        var climb=Shapes.Root("Stair of the morning sun",parent,plan.origin).AddComponent<GoldenSummit>();
        climb.transform.rotation=Quaternion.LookRotation(plan.outward);
        climb.Approach=plan.room;
        climb.Room=Shapes.Root("The Golden Summit",climb.transform,new(0,Altitude,Threshold+Radius)).transform;
        climb.Stairs();
        climb.Chamber();
        climb.Vista=SummitView.Create(climb.Room);
        Underworld.AddNotice(climb.transform,new(0,1.4f,1.42f),new(2.98f,3.6f,2.53f),
            "STAIR OF THE MORNING SUN","Climb above the tomb to the windows of the Golden Summit.");
        Underworld.AddNotice(climb.Room,new(0,2,0),new(13,5,13),
            "THE GOLDEN SUMMIT","Across the dunes below, your camp still stands.");
        Random.state=state;
        return climb;
    }

    internal bool Contains(Vector3 point)
    {
        var p=transform.InverseTransformPoint(point);
        if (p.z<-.54f || p.z>Threshold+2*Radius) return false;
        return Mathf.Abs(p.x)<(p.z>Threshold-.15f ? Radius : 1.85f);
    }

    internal bool LookingOutside(Transform eye)
    {
        if (!Vista.gameObject.activeSelf) return false;
        Vector3 p=Room.InverseTransformPoint(eye.position);
        if (p.y<0 || p.y>Head) return false;
        Vector3 d=Room.InverseTransformDirection(eye.forward);
        return (p.z>3.87f && Mathf.Abs(p.x)<Window-.09f && d.z>.49f) ||
            (Mathf.Abs(p.x)>3.87f && Mathf.Abs(p.z)<Window-.09f && Mathf.Sign(p.x)*d.x>.49f);
    }

    void Update()
    {
        var game=GameController.Instance;
        if(!game || !game.Player || game.View?.summit!=this) return;
        Vector3 at=game.Player.transform.position;
        bool onStair=Contains(at);
        if (onStair && !Revealed)
        {
            game.State.flags.Add(Seen);
            game.SaveSoon();
        }
        Vista.Show(onStair && transform.InverseTransformPoint(at).z>Threshold-19f);
    }

    static GameObject Block(Transform parent,string name,Vector3 pos,Vector3 size,Material surface,bool solid=false) =>
        Shapes.Part(PrimitiveType.Cube,name,parent,pos,size,surface,solid);

    static void Torch(Transform parent,Vector3 point,float yaw,string key)
    {
        var fixture=Shapes.Root("Lotus torch",parent,point);
        TombDetails.Sconce(fixture.transform,yaw,WallTorch.Key("summit",key));
    }

    internal static float Tread(float z)
    {
        if(z<First) return 0;
        int flight=Mathf.Min(Flights-1,Mathf.FloorToInt((z-First)/(Flight+Landing)));
        int step=Mathf.Min(Steps,Mathf.FloorToInt((z-First-flight*(Flight+Landing))/Run)+1);
        return (flight*Steps+step)*Rise;
    }

    void Stairs()
    {
        var stone=Art.Carving("Ashlar",new(1.36f,1));
        var gold=Art.Named("gilt");
        var top=Art.Floor(new(.85f,.18f));
        var ceiling=Art.Carving("RoughBlocks",new(1,.68f));
        void Hood(float z,float length,float h,float climb)
        {
            float roof=h+3.66f+climb;
            for(int side=-1;side<=1;side+=2)
                Block(transform,"Stair wall",new(side*1.785f,(roof+h-.6f)/2,z),
                    new(.57f,roof-h+.6f,length),stone,true);
            Block(transform,"Vault",new(0,roof+.58f,z),new(4.12f,1.16f,length),ceiling,true);
        }
        for (int flight=0;flight<Flights;flight++)
        {
            float from=First+flight*(Flight+Landing);
            float floor=Steps*flight*Rise;
            float middle=from-Landing*.5f;
            Block(transform,"Landing",new(0,floor-.35f,middle),new(3,.7f,Landing),stone,true);
            Hood(middle,Landing,floor,0);
            for (int i=0;i<Steps;i++)
            {
                float z=from+Run*(i+.5f);
                float foot=floor+(i+1)*Rise;
                Block(transform,"Step",new(0,foot-.345f,z),new(3,.69f,Run),top,true);
                if(i%6==0 || i==Steps-1)
                    Block(transform,"Brass nosing",new(0,foot-.036f,z-Run*.5f),new(2.98f,.035f,.014f),gold);
                if(i%4==0) Hood(z+Run*1.5f,Run*4,foot-Rise,4*Rise);
            }
            foreach (int s in new[]{-1,1})
            {
                float x=s*1.402f;
                Block(transform,"Processional post",new(x,floor+1.83f,middle),new(.19f,3.66f,.58f),
                    Art.GoldRelief("TwinDoors"));
                Block(transform,"Capital",new(x,floor+3.27f,middle),new(.3f,.22f,.74f),gold);
            }
            Torch(transform,new(-1.29f,floor+1.55f,middle),90,"climb-"+flight);
            Block(transform,"Solar lintel",new(0,floor+3.4f,middle),new(2.84f,.39f,.6f),Art.GoldRelief("Marsh",2));
            Atmosphere.Bounce(transform,new(.3f,floor+4.96f,from+Flight*.46f),new(.58f,.71f,.84f),8.86f,.64f);
        }
    }

    // Place trapezoids in the sloping planes, leaving true holes between
    // sill and lintel. UVs run bottom to top on all four interior faces.
    static void Sheet(Transform wall,float y,float top,float left,float right,
        float upperLeft,float upperRight,Material material)
    {
        var key=(y,top,left,right,upperLeft,upperRight);
        if(!pieces.TryGetValue(key,out var mesh) || !mesh)
        {
            mesh = new Mesh {name="Folded gold leaf"};
            mesh.vertices=new Vector3[]{
                new(left,y,-Slope*y),new(upperLeft,top,-Slope*top),
                new(upperRight,top,-Slope*top),new(right,y,-Slope*y)};
            mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            mesh.triangles=new[]{0,1,2,2,3,0};
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            pieces[key]=mesh;
        }
        var panel=Shapes.Root("Chased gold",wall,Vector3.zero);
        panel.AddComponent<MeshFilter>().sharedMesh=mesh;
        panel.AddComponent<MeshRenderer>().sharedMaterial=material;
        panel.AddComponent<MeshCollider>().sharedMesh=mesh;
    }

    static float Extent(float h) => Radius-h*Slope;

    static void Bar(Transform face,Vector3 a,Vector3 b,float width,float depth,Material mat)
    {
        Vector3 along=b-a;
        var beam=Block(face,"Burnished rim",(a+b)*.5f,new(width,along.magnitude,depth),mat);
        beam.transform.localRotation=Quaternion.FromToRotation(Vector3.up,along);
    }

    void Chamber()
    {
        var gilt=Art.Named("gilt");
        var electrum=Art.Named("electrum");
        var bronze=Art.Named("w_bronze");
        var floor=Art.GoldRelief("Aswan",4);
        Block(Room,"Gold floor",new(0,-.37f,0),new(Radius*2,.74f,Radius*2),gilt,true);
        // Recessed concentric borders and a sunburst inlay are fixed into
        // the floor. No pedestals, supplies or pickups in this chamber.
        for(int i=0;i<4;i++)
        {
            var side=Shapes.Root("Gold courses",Room,Vector3.zero).transform;
            side.localRotation=Quaternion.Euler(0,i*90,0);
            for(int j=0;j<4;j++)
            {
                float r=5.34f+j*.145f;
                Block(side,"Pavement border",new(0,.002f,r),new(2*r,.007f,j==1?.16f:.059f),
                    j==1? bronze:electrum);
            }
            for(int j=-2;j<=2;j++)
                Block(side,"Repoussé floor",new(2.04f*j,.001f,4.23f),new(2.033f,.005f,1.90f),floor);
        }
        void Disk(float radius,float y, Material mat)
        {
            Shapes.Part(PrimitiveType.Cylinder,"Inlaid sun",Room,new(0,y,0),new(radius*2,.005f,radius*2),mat);
        }
        Disk(1.45f,.003f,bronze);
        Disk(1.38f,.006f,electrum);
        Disk(1.30f,.009f,gilt);
        for(int i=0;i<36;i++)
        {
            var axis=Quaternion.Euler(0,i*10,0);
            var length=i%2==0 ? 1.62f:1.2f;
            var ray=Block(Room,"Inlaid ray",axis*Vector3.forward*(1.55f+.5f*length)+Vector3.up*.003f,
                new(.052f,.007f,length),i%2==0 ? electrum : bronze);
            ray.transform.localRotation=axis;
        }
        string[] relief={"SolarBarge","Weighing","Coronation","Procession"};
        for(int side=0;side<4;side++)
        {
            var yaw=Quaternion.Euler(0,side*90,0);
            var face=Shapes.Root(side==2 ? "Royal entrance" : "Sky window",Room,yaw*Vector3.forward*Radius).transform;
            face.localRotation=yaw;
            bool entry=side==2;
            float half=entry ? 1.5f : Window;
            float bottom=entry ? 0 : Sill;
            float head=entry ? 3.59f : Head;
            Vector3 At(float x,float y,float lip=0) => new(x,y,-Slope*y-lip);
            void Course(float lo,float hi,Material surface) =>
                Sheet(face,lo,hi,-Extent(lo),Extent(lo),-Extent(hi),Extent(hi),surface);
            if(!entry) Course(0,Sill,Art.GoldRelief("Marsh",6));
            float low=Extent(bottom),high=Extent(head);
            Sheet(face,bottom,head,-low,-half,-high,-half,Art.GoldRelief("TwinDoors"));
            Sheet(face,bottom,head,half,low,half,high,Art.GoldRelief("Registry"));
            Course(head,head+.56f,Art.GoldRelief("Uraei",4));
            Course(head+.56f,7.34f,Art.GoldRelief(relief[side]));
            Course(7.34f,8.13f,Art.GoldRelief("Lotus",2));
            Course(8.13f,Peak,Art.GoldRelief("Firmament"));
            foreach(float h in new[]{head,head+.56f,7.34f,8.13f,10.6f})
            {
                float wide=Extent(h);
                Block(face,"Fillet",At(0,h,.036f),new(wide*2,.089f,.12f),electrum);
            }
            foreach(int s in new[]{-1,1})
            {
                // The gilt window return has real thickness, visible at grazing angles.
                float x=half*s;
                Bar(face,At(x,bottom,-.14f),At(x,head,-.14f),.18f,.47f,gilt);
                Bar(face,At(x,bottom,.108f),At(x,head,.108f),.097f,.072f,electrum);
                Bar(face,At(x+s*.151f,bottom,.031f),At(x+s*.151f,head,.031f),.062f,.062f,bronze);
                Bar(face,At(s*Radius,0,.046f),At(0,Peak,.046f),.165f,.165f,electrum);
            }
            if(entry)
            {
                for(int s=-1;s<=1;s+=2)
                    Block(face,"Door jamb",new(s*1.69f,head*.5f,-1.17f),new(.38f,head,2.36f),
                        Art.GoldRelief("TwinDoors"),true);
                Block(face,"Pylon lintel",new(0,head+.015f,-1.14f),new(3.75f,.15f,2.56f),gilt,true);
            }
            else
            {
                Block(face,"Sill",At(0,Sill,.076f),new(2*Window+.33f,.129f,.45f),gilt,true);
                Block(face,"Window head",At(0,head,-.148f),new(2*Window+.12f,.17f,.55f),gilt);
                // Stop at the inner reveal, low enough to look down. Keep
                // jumps, dodge rolls and chase cameras within the pyramid.
                var guard=Shapes.Root("Window boundary",face,new(0,2.18f,-1.09f));
                guard.AddComponent<BoxCollider>().size=new Vector3(2*Window+.14f,4.37f,.06f);
                Atmosphere.Bounce(face,At(0,2.52f,.19f),new(1f,.874f,.64f),7.85f,5.41f);
            }

            float post=entry ? 3.25f : 4.6f;
            foreach(int s in new[]{-1,1})
            {
                // Mount the upright lamp on a projecting gold bracket.
                float z=-1.39f;
                Block(face,"Sconce block",new(s*post,1.44f,z+.29f),new(.68f,.89f,.65f),gilt);
                Torch(face,new(s*post,1.46f,z-.05f),180,side+"-"+s);
            }
        }
        Atmosphere.Bounce(Room,new(0,4.4f,.7f),new(1f,.84f,.54f),12.5f,5.87f);
        Atmosphere.Bounce(Room,new(-1f,2.2f,-3.6f),new(.84f,.89f,1f),8.3f,3.35f);
    }
}
