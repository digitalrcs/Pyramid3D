using UnityEngine;

// The treasury fits under the entry landing. It never obstructs the separate
// flooded tunnel to the crystal. All measurements are local to the arch.
internal sealed class FloodTreasury
{
    internal const string Title = "Sunken Treasury";
    internal readonly Transform Frame;
    internal readonly Bounds Pool, Vault;
    internal readonly HiddenWall Seal;
    internal readonly Mummy[] Eels = new Mummy[2];
    internal GameObject Chest { get; private set; }
    internal bool Guarded => Alive(Eels[0]) || Alive(Eels[1]);
    static bool Alive(Mummy eel) => eel && eel.gameObject.activeInHierarchy && !eel.IsDead;
    readonly Vector3 pedestal;

    internal FloodTreasury(Transform frame, float front, float end, Material floor, Material dark)
    {
        Frame = frame;
        float rear = front - 4.28f;
        const float w = 2.84f, half = 1.2f;
        const float roof = -.77f, ground = -4f, lintel = ground + Secrets.OpeningHeight;
        Bounds Area(Vector3 from, Vector3 to)
        {
            Bounds bounds = new(frame.TransformPoint(from),Vector3.zero);
            bounds.Encapsulate(frame.TransformPoint(to));
            return bounds;
        }
        Pool = Area(new(-4,ground,front),new(4,Underworld.WaterLevel,end));
        Vault = Area(new(-w,ground,rear),new(w,roof,front-.22f));
        Secrets.Chambers.Add(Vault);

        GameObject Block(string label,Vector3 a,Vector3 b,Material material) =>
            Underworld.Solid(frame,label,a,b,material);
        void Inlay(Vector3 point,Vector3 size,Material material) =>
            Shapes.Part(PrimitiveType.Cube,"Treasury inlay",frame,point,size,material);

        Block("Walkway",new(-4,roof,front-2f),new(4,0,front),floor);
        Block("Coffer vault",new(-w,roof,rear),new(w,-.55f,front-2f),dark);
        Block("Treasury floor",new(-w,-4.5f,rear),new(w,ground,front),floor);
        Block("Offering scene",new(-w,ground,rear-.32f),new(w,roof,rear),
            Art.Inlay("Coronation"));
        var lapis = Art.Lapis();
        var gold = Art.Named("gilt");
        var faience = Art.Carving("BlueFaience",Vector2.one);
        for (int s=-1; s<=1; s+=2)
        {
            float left = s<0 ? -4f : w;
            float right = s<0 ? -w : 4f;
            Block("Treasury flank",new(left,ground,rear),new(right,roof,front),dark);
            Block("Gate pier",new(s<0 ? -w:half,ground,front-.41f),new(s<0 ? -half:w,roof,front),dark);
            Inlay(new(s*(half+.143f),-2.7f,front+.008f),new(.23f,2.6f,.042f),faience);
            Inlay(new(s*(half+.018f),-2.7f,front+.016f),new(.044f,2.6f,.049f),gold);
            Inlay(new(s*(w-.15f),-2.4f,rear+.12f),new(.26f,3.25f,.22f),lapis);
            for(int i=0;i<6;i++)
                Inlay(new(s*(w-.15f),ground+.23f+i*.54f,rear+.12f),new(.31f,.06f,.25f),gold);
            for (int i=0;i<2;i++)
                Inlay(new(s*(w-.017f),ground+.32f+i*2.39f,rear+1.94f),new(.06f,.084f,3.87f),gold);
        }
        Block("Gate lintel",new(-half,lintel,front-.41f),new(half,roof,front),lapis);
        Inlay(new(0,lintel+.26f,front+.015f),new(2.98f,.41f,.05f),Art.TempleBand(true,2.98f,.41f));
        var slab = Shapes.Root("Seal of the river",frame,new(0,ground+Secrets.OpeningHeight*.5f,front-.214f));
        Shapes.Part(PrimitiveType.Cube,"Submerged tablet",slab.transform,Vector3.zero,
            new Vector3(2*half,Secrets.OpeningHeight,.40f),Art.Carving("glyphs_painted",Vector2.one));
        slab.AddComponent<BoxCollider>().size = new Vector3(2*half,Secrets.OpeningHeight,.4f);
        slab.AddComponent<Interactable>().kind = InteractKind.FloodSeal;
        Seal = slab.AddComponent<HiddenWall>();
        Seal.discovery = Title;
        Seal.vault = this;
        // A twin seal in raised gold, readable in a moving pool.
        for(int s=-1; s<=1; s+=2)
        {
            var centre = new Vector3(.288f*s,.03f,.218f);
            Shapes.Part(PrimitiveType.Cylinder,"Seal rim",slab.transform,centre,
                new(.519f,.029f,.519f),gold,false,new(90,0,0));
            Shapes.Part(PrimitiveType.Cylinder,"Seal stone",slab.transform,centre+Vector3.forward*.029f,
                new(.455f,.018f,.455f),lapis,false,new(90,0,0));
            Shapes.Part(PrimitiveType.Sphere,"Seal boss",slab.transform,centre+Vector3.forward*.063f,
                new(.31f,.31f,.132f),gold);
        }
        Atmosphere.Bounce(frame,new(0,-2.37f,front+1.33f),new(.41f,.91f,1f),4.1f,1.35f);
        Atmosphere.Bounce(frame,new(.76f,-1.43f,rear+1.53f),new(1f,.73f,.35f),4.09f,2.8f);
        Atmosphere.Bounce(frame,new(-1.6f,-2.13f,rear+1.03f),new(.23f,.93f,.91f),4f,1.65f);
        Block("Low altar",new(-.82f,ground,rear+.29f),new(.82f,ground+.51f,rear+1.48f),lapis);
        Inlay(new(0,ground+.51f,rear+.885f),new(1.72f,.07f,1.29f),gold);
        pedestal = frame.TransformPoint(new(0,ground+.545f,rear+.89f));
        for(int s=-1;s<=1;s+=2)
        {
            Models.Spawn("decor_bastet",frame,new(s*2.07f,ground,rear+.92f),1.23f,-s*19f);
            Models.Spawn("decor_treasure",frame,new(s*1.34f,ground,rear+1.07f),.8f,s*24f);
        }
        Underworld.WaterVolume(frame,"Vault water",w,rear,front,roof);
        Underworld.AddWater(frame,new(-w,ground,rear),new(w,roof,front+.025f));
    }

    // Append after all existing objects, keeping co-op/save keys stable.
    internal void Stock(Transform parent,int level)
    {
        WorldKeys.Area = "secret/underwater";
        NetIds.Tag(Seal.gameObject);
        Chest = WorldBuilder.PlaceItemAt("coin chest",pedestal,parent,false);
        Chest.transform.rotation = Frame.rotation;
        var bob = Chest.GetComponentInChildren<Hover>();
        if (bob) Object.Destroy(bob);
        var old = Random.state;
        for(int i=0;i<2;i++)
        {
            if(GameController.Instance.State.peaceful)
            {
                WorldKeys.Enemy(++Mummy.NextNet,EnemyKind.Eel);
                continue;
            }
            int side = i==0 ? 1 : -1;
            var spot = Pool.center + Frame.right*(.93f*side) - Frame.forward*(1.23f*side)
                + Vector3.up*(.47f*side-.22f);
            var eel = Mummy.Spawn(spot,parent,"underwater",1f+.045f*(level-1),EnemyKind.Eel);
            eel.EnterPool(Pool,Frame,i==1);
            Eels[i]=eel;
        }
        Random.state = old;
        for(int i=0;i<2;i++)
            if(Eels[i]) Eels[i].Eel.Mate = Eels[1-i];
    }
}
