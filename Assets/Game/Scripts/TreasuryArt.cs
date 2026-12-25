using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The cabinet is scenery in the room. Every visible moving part, label, sight
// and light shares its local frame, including the rotated second-floor room.
internal sealed partial class TreasuryArt
{
    readonly TreasuryMechanism room;
    readonly Transform face, stone;
    readonly List<Mesh> owned = new();
    readonly Material gold = Art.Gold(), brass = Art.Bronze(), blue = Art.Lapis(),
        rock = Art.DarkStone(), night = Art.Plain("Inlaid onyx", new Color(.054f,.075f,.102f), .04f,.28f),
        faience = Art.Plain("Faience",new Color(.022f,.42f,.42f),.28f,.73f),
        green = Art.Glow(new Color(.06f,.83f,.67f),1.28f),
        red = Art.Glow(new Color(1,.23f,.048f),.78f),
        yellow = Art.Glow(new Color(1,.6f,.12f),1.5f);
    readonly Color ivory = new(1f,.91f,.68f), mint = new(.43f,1,.86f);
    readonly Font serif, sans;
    readonly RectTransform canvas;
    readonly Text line;
    readonly Transform cursor;
    readonly Transform[] frame = new Transform[4];
    readonly Dictionary<int, Transform> actuators = new();
    TreasuryPlay P => room.Play;
    TreasuryState S => P.state;
    float impulse, time;
    int pressed = -1;
    static readonly Vector3 Z = Vector3.forward, Y = Vector3.up, X = Vector3.right;
    const float Density = 480;
    internal TreasuryArt(TreasuryMechanism cabinet, string title)
    {
        room = cabinet;
        face = Root(room.transform, "Reliquary", default);
        stone = Root(face, "Masonry", default);
        serif = Resources.Load<Font>("Title/CinzelDecorative-Black");
        sans = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var panel = new GameObject("Gold leaf", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        panel.renderMode = RenderMode.WorldSpace;
        canvas = (RectTransform)panel.transform;
        canvas.SetParent(face, false);
        canvas.localScale = Vector3.one / Density;
        canvas.sizeDelta = new Vector2(6 * Density, 8 * Density);
        BuildCase();
        Words(title.ToUpperInvariant(), 0, 3.14f, .244f, -.45f, true);
        line = Words("", 0, .329f, .139f, -.49f);
        switch (P.Floor)
        {
            case 1: BuildDawn(); break;
            case 2: BuildHours(); break;
            case 3: BuildBeacon(); break;
            case 4: BuildWitnesses(); break;
            case 5: BuildCapstan(); break;
        }
        TreasuryBronze.Bake(stone, owned);
        cursor = Root(face, "Aim", default);
        for(int i=0;i<4;i++)
        {
            frame[i] = Root(cursor, "Corner", default);
            frame[i].localRotation = Quaternion.Euler(0,0,90*i);
            Box(frame[i], new Vector3(.032f,0,0),new Vector3(.081f,.014f,.008f),green);
            Box(frame[i], new Vector3(0,.032f,0),new Vector3(.014f,.081f,.008f),green);
        }
        cursor.gameObject.SetActive(false);
        var key = Atmosphere.Bounce(face, new Vector3(-1.28f,2.86f,-1.94f),new Color(1,.78f,.5f),5.7f,3.85f);
        var rim = Atmosphere.Bounce(face, new Vector3(1.82f,1.82f,-1.56f),new Color(.52f,.77f,1),4.8f,2.15f);
        key.shapeRadius = 1.12f;
        rim.shapeRadius = .85f;
    }

    static Transform Root(Transform t, string name, Vector3 p) => Shapes.Root(name,t,p).transform;
    static Transform Part(Transform t, PrimitiveType kind, Vector3 p, Vector3 scale, Material m, float roll = 0) =>
        Shapes.Part(kind, "Metalwork", t, p, scale, m, rotation: Z*roll).transform;
    static Transform Box(Transform t, Vector3 p, Vector3 size, Material m, float a=0) =>
        Part(t,PrimitiveType.Cube,p,size,m,a);
    static Transform Gem(Transform t, Vector3 p, float radius, Material m, float depth=.58f) =>
        Part(t,PrimitiveType.Sphere,p,new Vector3(2,2,depth*2)*radius,m);
    static Transform Rim(Transform t, Vector3 p, float radius, float width, Material m, float depth=.035f, int teeth=0, int sides=60)
    {
        var part = Root(t, "Chased rim",p);
        part.gameObject.AddComponent<MeshFilter>().sharedMesh = TreasuryBronze.Die(sides, Mathf.Clamp(1-width/radius, .002f,.975f),teeth);
        part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = m;
        part.localScale = new Vector3(radius,radius,depth);
        return part;
    }
    static Transform Disc(Transform t, Vector3 p, float r, Material m, float depth=.05f) => Rim(t,p,r,r,m,depth);
    static Transform Rod(Transform t, Vector3 a, Vector3 b, float diameter, Material mat)
    {
        var link = Part(t,PrimitiveType.Cylinder,default,Vector3.one,mat);
        Link(link,a,b,diameter);
        return link;
    }
    static void Link(Transform rod,Vector3 a,Vector3 b,float d)
    {
        var v = b-a;
        rod.localPosition = (a+b)*.5f;
        if (v.sqrMagnitude>.000001f) rod.localRotation = Quaternion.FromToRotation(Y,v);
        rod.localScale = new Vector3(d,v.magnitude*.5f,d);
    }
    static void Finish(Transform t, Material m) => t.GetComponent<Renderer>().sharedMaterial = m;
    Text Words(string text, float x, float y, float size=.125f, float z=-.58f, bool heading=false)
    {
        var ui = new GameObject("Legend", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        ui.rectTransform.SetParent(canvas, false);
        ui.rectTransform.sizeDelta = new Vector2(Density * 5.3f,Density * size * 1.6f);
        ui.rectTransform.localPosition = new Vector3(x,y,z) * Density;
        ui.alignment = TextAnchor.MiddleCenter;
        ui.horizontalOverflow = HorizontalWrapMode.Overflow;
        ui.verticalOverflow = VerticalWrapMode.Overflow;
        ui.raycastTarget = false;
        ui.supportRichText = false;
        ui.font = heading && serif ? serif : sans;
        ui.fontSize = Mathf.RoundToInt(Density*size);
        if (!heading) ui.fontStyle = FontStyle.Bold;
        ui.color = ivory;
        ui.text = text;
        return ui;
    }

    Interactable Handle(Transform root,int id,Vector3 at,Vector3 size)
    {
        var hit = Shapes.Root("Control " + id, root, at);
        var shape = hit.AddComponent<BoxCollider>();
        shape.isTrigger = true;
        shape.size = size;
        var use = hit.AddComponent<Interactable>();
        use.kind = InteractKind.Mechanism;
        use.control = id;
        room.buttons.Add(id,use);
        return use;
    }
    void Hit(int id, float x, float y, float w, float h, float z=-.65f)
        => Handle(face,id,new Vector3(x,y,z),new Vector3(w,h,.085f));

    Text Key(int id, string label, float x, float y, float w, float h, float font=.128f)
    {
        Hit(id,x,y,w,h);
        var key = actuators[id] = Root(face, "Key", new Vector3(x,y,-.348f));
        Box(key,default,new Vector3(w-.028f,h-.031f,.157f),brass);
        Box(key,-.084f*Z,new Vector3(w-.044f,h-.047f,.024f),gold);
        Box(key,-.104f*Z,new Vector3(w-.075f,h-.077f,.022f),night);
        return Words(label,x,y,font,-.476f);
    }

    void BuildCase()
    {
        Box(stone,new Vector3(0,1.74f,.08f),new Vector3(5.32f,3.46f,.58f),rock);
        Box(stone,new Vector3(0,1.83f,-.222f),new Vector3(4.92f,2.83f,.054f),night);
        Box(stone,new Vector3(0,1.86f,.376f),new Vector3(5.13f,2.94f,.032f),Art.GoldRelief("Registry",2));
        Box(stone,Y*.094f,new Vector3(5.65f,.188f,1.15f),rock);
        Box(stone,new Vector3(0,.33f,-.321f),new Vector3(5.28f,.292f,.216f),night);
        Box(stone,new Vector3(0,3.143f,-.272f),new Vector3(5.28f,.4f,.225f),blue);
        for(int side=-1;side<=1;side+=2)
        {
            float x = side*2.568f;
            Box(stone,new Vector3(x,1.77f,-.241f),new Vector3(.32f,3.08f,.22f),Art.GoldRelief("TwinDoors"));
            for(int i=0;i<2;i++)
                Rod(stone,new Vector3(x+(i-.5f)*.288f,.44f,-.365f),new Vector3(x+(i-.5f)*.288f,3.16f,-.365f),.046f,gold);
            for(int i=0;i<3;i++)
            {
                float y=.7f+1.036f*i;
                Box(stone,new Vector3(x,y,-.382f),new Vector3(.22f,.22f,.045f),brass,45);
                Box(stone,new Vector3(x,y,-.409f),new Vector3(.17f,.17f,.024f),gold,45);
                Gem(stone,new Vector3(x,y,-.43f),.08f,i==1?faience:blue);
            }
            foreach(float y in new[]{.488f,3.22f,3.32f})
                Box(stone,new Vector3(x,y,-.22f),new Vector3(.416f,.075f,.478f),gold);
        }
        foreach(float y in new[]{.18f,.478f,2.947f,3.353f})
            Box(stone,new Vector3(0,y,-.387f),new Vector3(5.37f,.034f,.09f),gold);
        Box(stone,Y*3.467f,new Vector3(5.6f,.183f,.97f),Art.GoldRelief("Uraei",3));
        Box(stone,Y*3.586f,new Vector3(5.71f,.056f,1.058f),gold);
        for(int i=-15;i<=15;i++)
            Box(stone,new Vector3(i*.176f,3.379f,-.49f),new Vector3(.149f,.034f,.026f),i%3==0?faience:blue);
    }

    internal GameObject Prize(Transform parent, Vector3 at, Quaternion rotation)
    {
        var plinth = Root(parent,"Seal stand",at);
        plinth.rotation = rotation;
        Part(plinth,PrimitiveType.Cylinder,Y*.42f,new Vector3(.52f,.42f,.52f),rock);
        foreach(float y in new[]{.07f,.16f,.76f,.845f})
            Part(plinth,PrimitiveType.Cylinder,Y*y,new Vector3(.696f,.034f,.696f),gold);
        var collider = plinth.gameObject.AddComponent<BoxCollider>();
        collider.center = Y*.44f;
        collider.size = new Vector3(.55f,.88f,.55f);
        var seal = Root(plinth,"Sun seal",Y*1.22f);
        seal.localRotation = Quaternion.Euler(0,180,0);
        Disc(seal,default,.288f,gold,.076f);
        Disc(seal,-Z*.051f,.252f,blue);
        Rim(seal,-Z*.084f,.22f,.074f,gold,.026f,24);
        Gem(seal,-Z*.089f,.14f,yellow);
        Handle(seal,TreasuryState.Prize,default,new Vector3(.66f,.648f,.47f));
        Atmosphere.Bounce(seal,-.47f*Z,new Color(1,.68f,.22f),2.3f,1.62f);
        return seal.gameObject;
    }

    internal void Refresh(bool animate)
    {
        impulse = animate ? 1 : 0;
        pressed = animate ? P.last : -1;
        line.text = Feedback();
        line.color = Fault(P.result) ? new Color(1,.6f,.32f) : S.released ? mint : ivory;
        switch(P.Floor)
        {
            case 1: ShowDawn(animate); break;
            case 2: ShowHours(); break;
            case 3: ShowBeacon(animate); break;
            case 4: ShowWitnesses(animate); break;
            case 5: ShowCapstan(animate); break;
        }
    }

    internal void Animate(PlayerController player,float dt)
    {
        var offset = player.transform.position-room.transform.position;
        bool near = offset.sqrMagnitude < 24*24;
        if (face.gameObject.activeSelf != near) face.gameObject.SetActive(near);
        if (!near) return;
        time += dt;
        impulse = Mathf.Max(0,impulse-dt*2.6f);
        var target = player.Target;
        bool mark = target && target.kind == InteractKind.Mechanism && target.control != TreasuryState.Prize && target.enabled;
        if (cursor.gameObject.activeSelf != mark) cursor.gameObject.SetActive(mark);
        if (mark)
        {
            var size = ((BoxCollider)target.Shape).size * .5f;
            cursor.localPosition = target.transform.localPosition - Z*.072f;
            for(int i=0;i<4;i++)
                frame[i].localPosition = new Vector3(i is 0 or 3 ? -size.x : size.x, i < 2 ? -size.y : size.y,0);
        }
        foreach(var pair in actuators)
        {
            var pos = pair.Value.localPosition;
            pos.z = -.348f+(pressed==pair.Key?.047f*Mathf.Sin(impulse*Mathf.PI):0);
            pair.Value.localPosition = pos;
        }
        switch(P.Floor)
        {
            case 1: MoveDawn(dt); break;
            case 2: MoveHours(); break;
            case 3: MoveBeacon(dt); break;
            case 4: MoveWitnesses(player,dt); break;
            case 5: MoveCapstan(dt); break;
        }
    }

    internal void Dispose()
    {
        foreach(var mesh in owned) if(mesh) Object.Destroy(mesh);
    }
}
