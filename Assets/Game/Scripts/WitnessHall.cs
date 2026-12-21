using UnityEngine;

// Side encounters use the same persistent object IDs and enemy AI as the rest of the floor.
internal sealed class WitnessHall : MonoBehaviour
{
    const float Size=1.54f;
    Transform star;
    Transform[] shadows;
    GameObject chest;
    Mummy echo;
    static Mesh shaftMesh,capMesh;
    bool opened;
#if PYRAMID_QA
    internal GameObject Cache=>chest;
    internal Mummy Echo=>echo;
#endif
    float align;
    static readonly Color amber=new(1,.71f,.37f);

    internal static void Build(LevelData level, Transform parent)
    {
        if(level.number<3 || level.number>5) return;
        string id=level.number==3?"gallery":level.number==4?"west":"hub";
        var room=LevelLoader.FindRoom(level,id);
        if(room==null)return;
        var prior=Random.state;
        WorldKeys.Area="witness/"+id;
        var centre=WorldBuilder.Center(room);
        var site=Shapes.Root("Witnesses",parent,centre).AddComponent<WitnessHall>();
        if(level.number==3) site.Well(parent,centre);
        if(level.number==4) site.Pool(parent,centre,level);
        if(level.number==5)
        {
            site.Throne(parent,centre,-1,level);
            site.Throne(parent,centre,0,level);
            site.Throne(parent,centre,1,level);
        }
        Random.state=prior;
    }

    static Transform Block(Transform parent,Vector3 at,Vector3 size,Material m,bool solid=false)
        => Shapes.Part(PrimitiveType.Cube,"Carving",parent,at,size,m,solid).transform;

    // Preserve the central east-west aisle and keep the three seats off the door centreline.
    internal static Vector3 Seat(int index) => new(4.84f,.01f,-3.97f+index*1.92f);
    // Keep the pedestal south of the ring of sarcophagi and supplies.
    internal static Vector3 ShrineSpot(Vector3 centre) => centre + new Vector3(-3.1f, 0, -5.9f);

    void Throne(Transform parent,Vector3 centre,int side,LevelData level)
    {
        var spot=Seat(side);
        var seat=Shapes.Root("Seat of judgment",transform,spot).transform;
        seat.localRotation=Quaternion.Euler(0,-90,0);
        Block(seat,new(0,.32f,-.98f),new(1.83f,.64f,1.10f),Art.DarkStone(),true);
        CarvedStone.Block("Witness tablet",seat,new(0,1.62f,-1.37f),new(1.79f,3.24f,.36f),"glyphs_column",true);
        Block(seat,new(0,3.27f,-1.37f),new(1.91f,.14f,.48f),Art.DarkStone());
        // Recess the seat under the thighs. The bronze lip used to bisect the knees.
        Block(seat,new(0,.649f,-.98f),new(1.85f,.028f,1.12f),Art.Bronze());
        for(int i=-1;i<=1;i+=2)
        {
            Block(seat,new(.79f*i,1.68f,-1.16f),new(.082f,2.98f,.06f),Art.Gold());
            Block(seat,new(.81f*i,.88f,-.73f),new(.18f,.5f,1.03f),Art.Stone());
            Block(seat,new(.81f*i,1.14f,-.73f),new(.2f,.035f,1.06f),Art.Bronze());
        }
        for(int i=0;i<3;i++)Block(seat,new(0,3.03f+.07f*i,-1.166f),new(1.48f,.029f,.06f),Art.Gold());
        // A narrow shaft over the throne rakes across the brow and the incised collar.
        var key=Shapes.Root("Witness skylight",seat,new Vector3(-1.83f,4.4f,1.96f));
        key.transform.localRotation=Quaternion.LookRotation(new Vector3(1.83f,-2.2f,-2.2f));
        var beam=Atmosphere.SpotLight(key,new Color(1,.86f,.64f),6.2f,45,side==0?6.8f:5.8f,true);
        Atmosphere.NoHaze(beam);
        Atmosphere.Bounce(seat,new(1.08f,2.49f,1.36f),new Color(.76f,.83f,1),3.6f,1.05f);
        if(side==0 && !GameController.Instance.State.peaceful)
        {
            var judge=Mummy.Spawn(centre+spot,parent,"hub",level.mummyStrength,EnemyKind.Guardian,throne:seat);
            judge.transform.rotation=seat.rotation;
        }
        else
        {
            string model=side>0?"witness_atef":side<0?"witness_blue":"anim_judge";
            var stone=Models.Spawn(model,seat,Vector3.zero,Size);
            if(!stone)return;
            Finish(stone);
            Effigy(seat, stone, side == 0 ? CharacterAnimation.Attach(stone) : null);
        }
    }

    internal static void Effigy(Transform seat, GameObject model, CharacterAnimation actor)
    {
        model.transform.SetParent(seat, false);
        model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        if (actor)
        {
            actor.FreezePose("seated");
            // The moving judge's gilding loses its shine as the stone sets.
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == Art.Gold()) materials[i] = Art.Basalt();
                    r.SetPropertyBlock(null, i);
                }
                r.sharedMaterials = materials;
                if (r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = false;
            }
        }
        // Collider dimensions are in room units, independent of the FBX scale.
        var box = model.AddComponent<BoxCollider>();
        box.center = new Vector3(0,1.27f,-.4f) / Size;
        box.size = new Vector3(1.23f,2.54f,1.22f) / Size;
    }

    static Material relief;
    static Material Stone()
    {
        if(relief)return relief;
        relief=new Material(Art.Stone()){name="Weathered granite"};
        relief.SetColor("_BaseColor",new Color(.59f,.57f,.53f));
        relief.SetTexture("_BaseColorMap",Resources.Load<Texture2D>("Textures/rock_diff"));
        relief.SetTexture("_NormalMap",Resources.Load<Texture2D>("Textures/rock_nor"));
        relief.SetTexture("_MaskMap",Resources.Load<Texture2D>("Textures/rock_mask"));
        relief.SetTextureScale("_BaseColorMap",new Vector2(2.6f,2.6f));
        relief.SetFloat("_NormalScale",.33f);
        relief.EnableKeyword("_NORMALMAP");
        relief.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
        return relief;
    }

    internal static void Finish(GameObject stone)
    {
        foreach(var r in stone.GetComponentsInChildren<Renderer>())
        {
            var mats=r.sharedMaterials;
            for(int i=0;i<mats.Length;i++)
            {
                var m=mats[i];
                mats[i]=m==Art.Gold()?Art.Gold():m==Art.White()?Art.Stone():m==Art.Named("obsidian")?Art.Black():
                    m==Art.Bronze()||m==Art.Lapis()||m==Art.Black()?Art.Basalt():Stone();
            }
            r.sharedMaterials=mats;
            if(r is SkinnedMeshRenderer skin)skin.updateWhenOffscreen=true;
        }
    }

    internal static void Dust(Transform t)
    {
        var go=new GameObject("Falling grit");
        go.transform.position=t.position+t.forward*.3f+Vector3.up*1.96f;
        go.transform.SetParent(t.root, true);
        BurstCloud.Dust(go.transform, .76f);
        var ps=go.AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;
        main.loop=false;main.startLifetime=new ParticleSystem.MinMaxCurve(.28f,.7f);
        main.startSize=new ParticleSystem.MinMaxCurve(.008f,.04f);
        main.startSpeed=.58f;main.gravityModifier=.86f;
        var emission=ps.emission;emission.enabled=false;
        var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.58f;
        var rend=ps.GetComponent<ParticleSystemRenderer>();rend.renderMode=ParticleSystemRenderMode.Mesh;
        rend.mesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");rend.sharedMaterial=Art.Stone();
        ps.Play();ps.Emit(115);Destroy(go,1.6f);
    }

    void Well(Transform parent,Vector3 centre)
    {
        Vector3 focus=new(0,.018f,2.3f);
        star=Shapes.Root("Star of dawn",transform,focus).transform;
        shadows=new Transform[2];
        for(int i=0;i<5;i++)
        {
            var ray=Block(star,Vector3.zero,new(.075f,.013f,1.08f),Art.Gold());
            ray.localRotation=Quaternion.Euler(0,72*i,0);
            ray.localPosition=ray.forward*.5f;
        }
        for(int i=0;i<2;i++)
        {
            Vector3 foot=new(i==0?-2.26f:2.26f,0,.85f);
            var ob=Shapes.Root("Inscribed gnomon",transform,foot).transform;
            Block(ob,new(0,.075f,0),new(.8f,.15f,.8f),Art.DarkStone());
            Block(ob,new(0,.158f,0),new(.69f,.026f,.69f),Art.Bronze());
            Block(ob,new(0,.22f,0),new(.62f,.11f,.62f),Stone());
            if(!shaftMesh)
            {
                shaftMesh=Taper(.68f,new(.48f,2.1f,.48f));
                capMesh=Taper(.014f,new(.34f,.27f,.34f));
            }
            var pillar=Block(ob,new(0,1.32f,0),new(.48f,2.1f,.48f),Art.Carving("glyphs_column",Vector2.one),true);
            pillar.GetComponent<MeshFilter>().sharedMesh=shaftMesh;
            Block(ob,new(0,2.38f,0),new(.35f,.03f,.35f),Art.Bronze());
            var tip=Block(ob,new(0,2.52f,0),new(.34f,.27f,.34f),Art.Gold());
            tip.GetComponent<MeshFilter>().sharedMesh=capMesh;
            // The dial rotates the two light shafts around their fixed gnomons.
            var shaft=Shapes.Root("Solar aperture",transform,foot+Vector3.up*4.2f);
            Atmosphere.SpotLight(shaft,amber,6.7f,49,3.6f,true);
            shadows[i]=shaft.transform;
            Atmosphere.Bounce(transform,foot+new Vector3(0,2.5f,-.5f),amber,4,.4f);
        }
        chest=WorldBuilder.PlaceItemAt("coin chest",centre+focus,parent,false);
        chest.SetActive(false);
    }

    void Pool(Transform parent,Vector3 centre,LevelData level)
    {
        Vector3 at=new(-2.65f,.014f,-2.5f);
        var pool=Shapes.Root("Echo pool",transform,at).transform;
        Shapes.Part(PrimitiveType.Cylinder,"Stone lip",pool,Vector3.zero,new(2.92f,.055f,2.92f),Art.DarkStone());
        Shapes.Part(PrimitiveType.Cylinder,"Bronze inlay",pool,Vector3.up*.049f,new(2.76f,.01f,2.76f),Art.Bronze());
        Atmosphere.Bounce(pool,new(.8f,.88f,-.45f),new Color(.5f,.84f,1),2.6f,.91f);
        var surface=Shapes.Root("Water",pool,Vector3.up*.067f);
        wave=new Mesh{name="Reflected bell waves"};
        wave.MarkDynamic();
        points=new Vector3[(Bands+1)*Slices];
        normals=new Vector3[points.Length];
        var triangles=new int[6*Bands*Slices];
        for(int j=0;j<=Bands;j++)
        for(int i=0;i<Slices;i++)
        {
            int a=j*Slices+i,b=j*Slices+(i+1)%Slices;
            points[a]=(Quaternion.Euler(0,360f*i/Slices,0)*Vector3.forward)*(1.31f*j/Bands);
            if(j==Bands)continue;
            int k=a*6;
            triangles[k]=a;triangles[k+1]=a+Slices;triangles[k+2]=b;
            triangles[k+3]=b;triangles[k+4]=a+Slices;triangles[k+5]=b+Slices;
        }
        wave.vertices=points;wave.triangles=triangles;
        wave.bounds=new Bounds(Vector3.zero,new Vector3(2.7f,.13f,2.7f));
        surface.AddComponent<MeshFilter>().sharedMesh=wave;
        water=surface.AddComponent<MeshRenderer>();
        water.sharedMaterial=Art.Water();
        Waves(0);
        if(GameController.Instance.State.peaceful)return;
        echo=Mummy.Spawn(centre+at,parent,"west",level.mummyStrength,EnemyKind.Wraith);
        echo.gameObject.SetActive(false);
    }

    const int Bands=70,Slices=64;
    Mesh wave;
    Vector3[] points,normals;
    MeshRenderer water;
    float lastWave;
    void Waves(float t)
    {
        // Two wavelengths disperse from the bell's reflection. Ring normals
        // catch real lights instead of drawing emissive lines on the floor.
        for(int j=0;j<=Bands;j++)
        {
            float r=j*1.31f/Bands;
            float a=r*26-t*6,b=r*41-t*8.4f;
            float strength=(1-r*.64f)*(opened?.24f:1);
            float h=(.008f*Mathf.Sin(a)+.0035f*Mathf.Sin(b))*strength;
            float slope=(.208f*Mathf.Cos(a)+.1435f*Mathf.Cos(b))*strength/Mathf.Max(.08f,r);
            for(int i=j*Slices;i<(j+1)*Slices;i++)
            {
                points[i].y=h;
                normals[i]=new Vector3(-points[i].x*slope,1,-points[i].z*slope).normalized;
            }
        }
        wave.vertices=points;wave.normals=normals;
    }

    static Mesh Taper(float top, Vector3 size)
    {
        var mesh=CarvedStone.Build(size,new Vector2(.84f,2.1f));
        var v=mesh.vertices;
        for(int k=0;k<v.Length;k++)
            if(v[k].y>0){v[k].x*=top;v[k].z*=top;}
        mesh.vertices=v;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        return mesh;
    }
    void OnDestroy(){if(wave)Destroy(wave);}
    void Update()
    {
        var g=GameController.Instance;
        if(!g || g.State==null || (g.Paused&&!Coop.Active))return;
        if(star && !opened)
        {
            bool solved=g.State.flags.Contains("north-open");
            align=Mathf.MoveTowards(align,solved?1:0,Time.deltaTime*.82f);
            for(int i=0;i<2;i++)
            {
                var foot=new Vector3(i==0?-2.26f:2.26f,.012f,.85f);
                var dir=Quaternion.Euler(0,(1-align)*(i==0?-48:48),0)*(star.localPosition-foot);
                shadows[i].localPosition=foot-dir*.77f+Vector3.up*4.6f;
                shadows[i].localRotation=Quaternion.LookRotation(foot+dir*.34f-shadows[i].localPosition);
            }
            if(align==1 && !opened)
            {
                opened=true;
                if(chest)chest.SetActive(true);
                Atmosphere.Bounce(transform,star.localPosition+Vector3.up*.8f,amber,2.3f,1.25f);
                Debug.Log("[Witness] Mirrors aligned");
                if(chest)Sound.PlayAt("door_grind",star.position,.44f,.04f);
            }
        }
        if(water && water.isVisible && Time.time-lastWave>.032f){lastWave=Time.time;Waves(lastWave);}
        if(water && !opened)
        {
            if(!g.State.flags.Contains("west-open"))return;
            opened=true;
            if(echo && !SaveGame.Defeated.Contains(echo.netId))
            {
                echo.gameObject.SetActive(true);
                Debug.Log("[Witness] Echo released");
                Sound.PlayAt("wade2",echo.transform.position,.63f,.04f);
            }
        }
    }
}
