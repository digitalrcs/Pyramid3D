using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// The desert and the chamber use the player's camera. There is no second
// video, view texture or fixed viewpoint. Only the upper flight needs a sky.
internal sealed class SummitView : MonoBehaviour
{
    const uint Daylight = 16u;
    const float Drop=12.8f, CampDistance=34f;
    VolumeProfile air;
    Camera eye;
    HDAdditionalCameraData data;
    HDAdditionalCameraData.ClearColorMode priorMode;
    float priorClip;
    Transform[] flock = new Transform[9];
    Transform[] wings = new Transform[18];
    float clock;
    static Mesh wing;
    Mesh[] summitSand;

    internal static SummitView Create(Transform top)
    {
        var view=Shapes.Root("Desert morning",top,new(0,-Drop,CampDistance)).AddComponent<SummitView>();
        foreach (var piece in top.GetComponentsInChildren<Renderer>(true))
            piece.renderingLayerMask|=Daylight;
        view.Landscape();
        view.Birds();
        foreach (var piece in view.GetComponentsInChildren<Renderer>(true))
            piece.renderingLayerMask=Daylight;
        view.AtmosphereOfDawn();
        view.gameObject.SetActive(false);
        return view;
    }

    internal void Show(bool on)
    {
        if (on==gameObject.activeSelf) return;
        if(on)
        {
            eye=GameController.Instance.Player.view;
            data=eye.GetComponent<HDAdditionalCameraData>();
            priorClip=eye.farClipPlane;
            priorMode=data.clearColorMode;
            eye.farClipPlane=1100f;
            data.clearColorMode=HDAdditionalCameraData.ClearColorMode.Sky;
        }
        gameObject.SetActive(on);
    }

    void OnDisable()
    {
        if (eye) eye.farClipPlane=priorClip;
        if (data) data.clearColorMode=priorMode;
        eye=null;
        data=null;
    }

    void OnDestroy()
    {
        if (summitSand != null)
            foreach (var mesh in summitSand) if (mesh) Destroy(mesh);
        if (!air) return;
        foreach (var item in air.components) if (item) Destroy(item);
        Destroy(air);
    }

    void Landscape()
    {
        var dunes=Models.Spawn("intro_dunes",transform,Vector3.zero);
        Models.Spawn("Vista/Horizon",transform,Vector3.zero);
        Models.Spawn("intro_camp",transform,new(0,.018f,0),1.19f);
        // Query only the film terrain, never a room underneath. Remove the
        // sampling colliders immediately, so they cannot affect play or saves.
        var surfaces=dunes.GetComponentsInChildren<MeshFilter>();
        var ground=new MeshCollider[surfaces.Length];
        for(int i=0;i<surfaces.Length;i++)
        {
            ground[i]=surfaces[i].gameObject.AddComponent<MeshCollider>();
            ground[i].sharedMesh=surfaces[i].sharedMesh;
        }
        Physics.SyncTransforms();
        void Plant(string model,float x,float z,float scale,float yaw,float sink)
        {
            var start=new Vector3(x,86,z);
            var ray=new Ray(transform.TransformPoint(start),Vector3.down);
            foreach(var collider in ground)
            {
                if (!collider.Raycast(ray,out var hit,130)) continue;
                start.y-=hit.distance+sink;
                Models.Spawn("Vista/"+model,transform,start,scale,yaw);
                break;
            }
        }
        Plant("Ruin",-32,-4,.82f,118,.24f);
        Plant("Ruin",24,-7,.63f,206,.24f);
        Plant("Ruin",48,16,1.43f,25,.31f);
        Plant("Ruin",-63,28,1.6f,90,.3f);
        Plant("Ruin",-35,-53,1.03f,5,.23f);
        Plant("Ruin",59,-67,1.4f,-3,.29f);
        Plant("Ruin",89,-21,.74f,11,.22f);
        Plant("Ruin",16,52,.79f,133,.23f);
        Plant("Palm",-18,9,.76f,72,.18f);
        Plant("Palm",-23,6,.89f,95,.18f);
        Plant("Palm",-26,13,.56f,224,.14f);
        Plant("Palm",23,-14,.91f,3,.21f);
        Plant("Palm",18,-15,.76f,83,.17f);
        Plant("Palm",30,-13,1.07f,47,.27f);
        Plant("Palm",-28,-46,1,27,.17f);
        Plant("Palm",-24,-52,.74f,49,.18f);
        Plant("Palm",40,-50,1.1f,98,.18f);
        Plant("Palm",34,-51,.74f,225,.18f);
        foreach (var collider in ground) { collider.enabled=false; Destroy(collider); }
        summitSand=new Mesh[surfaces.Length];
        for(int i=0;i<surfaces.Length;i++)
            summitSand[i]=ClearStairwell(surfaces[i]);

        // Successive courses of casing can be seen immediately below the sill.
        for (int side=0;side<4;side++)
        {
            if(side==2) continue;  // The stair enters here.
            var face=Shapes.Root("Limestone flank",transform,new(0,Drop,-CampDistance)).transform;
            face.localRotation=Quaternion.Euler(0,side*90,0);
            for (int i=0;i<20;i++)
            {
                float outer=GoldenSummit.Radius+(i+1)*.468f;
                Shapes.Part(PrimitiveType.Cube,"Casing stone",face,new(0,-.7f*(i+.56f),outer-.27f),
                    new(outer*2,.723f,.54f),Art.Carving("Ashlar",new(outer*.56f,.33f)));
            }
        }
    }

    // The cinematic dunes span the whole pyramid. Cut only the triangles
    // crossing the enclosed stair, on an instance owned by this vista.
    // Stair coordinates work for every orientation of the ascent.
    Mesh ClearStairwell(MeshFilter surface)
    {
        var stair=GetComponentInParent<GoldenSummit>().transform;
        var toStair=stair.worldToLocalMatrix*surface.transform.localToWorldMatrix;
        var vertices=surface.sharedMesh.vertices;
        for(int i=0;i<vertices.Length;i++)
            vertices[i]=toStair.MultiplyPoint3x4(vertices[i]);
        Mesh copy=null;
        var indices=new System.Collections.Generic.List<int>();
        for(int part=0;part<surface.sharedMesh.subMeshCount;part++)
        {
            surface.sharedMesh.GetTriangles(indices,part);
            int keep=0;
            for(int i=0;i<indices.Count;i+=3)
            {
                var a=vertices[indices[i]];
                var b=vertices[indices[i+1]];
                var c=vertices[indices[i+2]];
                var lo=Vector3.Min(a,Vector3.Min(b,c));
                var hi=Vector3.Max(a,Vector3.Max(b,c));
                if(lo.x<=1.55f && hi.x>=-1.55f && lo.z<=GoldenSummit.Threshold && hi.z>=0 &&
                   hi.y>=GoldenSummit.Tread(lo.z)-.1f && lo.y<=GoldenSummit.Tread(hi.z)+4.8f)
                    continue;
                for(int j=0;j<3;j++) indices[keep++]=indices[i+j];
            }
            if(keep==indices.Count) continue;
            if(!copy) copy=surface.mesh;
            copy.SetTriangles(indices,0,keep,part,false);
        }
        return copy;
    }

    void AtmosphereOfDawn()
    {
        var sun=Shapes.Root("Rising sun",transform,Vector3.zero).AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.lightUnit=LightUnit.Lux;
        sun.intensity=134f; // Film sun scaled to the exposure of the playable level.
        sun.color=new Color(1,.953f,.865f);
        sun.transform.localRotation=Quaternion.LookRotation(new Vector3(-.42f,-.24f,-1f));
        sun.shadows=Settings.AllowShadows(true)?LightShadows.Soft:LightShadows.None;
        var hd=sun.gameObject.AddComponent<HDAdditionalLightData>();
        hd.interactsWithSky=true;
        hd.affectsVolumetric=true;
        hd.volumetricDimmer=.38f;
        hd.angularDiameter=.84f;
        hd.flareSize=1.45f;
        hd.flareMultiplier=.15f;
        hd.SetShadowResolutionOverride(true);
        hd.SetShadowResolution(Settings.Current.preset>=2 ? 2048:1024);
        Atmosphere.LightLayers(sun,Daylight);
        var volume=gameObject.AddComponent<Volume>();
        volume.isGlobal=true;
        volume.priority=55;
        air=ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile=air;
        var environment=air.Add<VisualEnvironment>(true);
        environment.skyType.Override((int)SkyType.PhysicallyBased);
        environment.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
        var sky=air.Add<PhysicallyBasedSky>(true);
        sky.aerosolDensity.Override(.019f);
        sky.aerosolTint.Override(new Color(1f,.836f,.64f));
        sky.aerosolAnisotropy.Override(.56f);
        sky.groundTint.Override(new Color(.69f,.55f,.34f));
        sky.exposure.Override(.35f);
        sky.colorSaturation.Override(1.12f);
        sky.zenithTint.Override(new Color(.39f,.84f,1f));
        sky.horizonTint.Override(new Color(1f,.959f,.847f));
        sky.horizonZenithShift.Override(-.69f);
        var clouds=air.Add<VolumetricClouds>(true);
        clouds.enable.Override(Settings.Current.preset!=0);
        clouds.cloudPreset=VolumetricClouds.CloudPresets.Sparse;
        clouds.cloudPreset=VolumetricClouds.CloudPresets.Custom;
        clouds.bottomAltitude.Override(2610f);
        clouds.altitudeRange.Override(670f);
        clouds.densityMultiplier.Override(.36f);
        clouds.shapeFactor.Override(.81f);
        clouds.shapeScale.Override(8.7f);
        clouds.erosionFactor.Override(.93f);
        clouds.erosionScale.Override(141f);
        var fog=air.Add<Fog>(true);
        fog.enabled.Override(true);
        fog.albedo.Override(new Color(1f,.864f,.754f));
        fog.meanFreePath.Override(166);
        fog.baseHeight.Override(7f);
        fog.maximumHeight.Override(75f);
        fog.depthExtent.Override(163f);
        fog.enableVolumetricFog.Override(Settings.Current.volumetricFog);
        fog.anisotropy.Override(.22f);
        var shadows=air.Add<HDShadowSettings>(true);
        shadows.maxShadowDistance.Override(115f);
    }

    // Curved leading edge and separated primary feathers. Both sides of
    // the wing are visible while the flock banks across the windows.
    static Mesh FlightWing()
    {
        if (wing) return wing;
        var pts=new System.Collections.Generic.List<Vector3>();
        var tris=new System.Collections.Generic.List<int>();
        void Blade(Vector3 rootA, Vector3 rootB, Vector3 tipA, Vector3 tipB)
        {
            for (int i=0; i<2; i++)
            {
                int k=pts.Count;
                pts.Add(rootA); pts.Add(i==0?rootB:tipA);
                pts.Add(tipB); pts.Add(i==0?tipA:rootB);
                tris.AddRange(new[]{k,k+1,k+2,k+2,k+3,k});
            }
        }
        Vector3 Front(float t) => new(t*.983f,.19f*Mathf.Sin(3.79f*t),.154f+.081f*Mathf.Sin(4.33f*t)-.165f*t);
        Vector3 Back(float t) => Front(t)-new Vector3(0,.066f,.412f-.151f*t*t);
        for(int i=0;i<12;i++)
        {
            float t=i/12f,p=(i+1f)/12f;
            Blade(Front(t),Back(t),Front(p),Back(p));
        }
        for(int i=0;i<7;i++)
        {
            float t=i/6f;
            var root=Vector3.Lerp(Front(.84f),Back(.84f),t);
            var tip=new Vector3(1.30f-.26f*t*t,-.167f+.083f*t,-.042f-t*.43f);
            Blade(root+Vector3.forward*.046f,root-Vector3.forward*.055f,tip+Vector3.forward*.014f,tip-Vector3.forward*.011f);
        }
        wing=new Mesh {name="Ibis primaries",vertices=pts.ToArray(),triangles=tris.ToArray()};
        wing.RecalculateNormals();
        wing.RecalculateBounds();
        return wing;
    }

    void Birds()
    {
        var feathers=Art.Plain("Ibis flight",new Color(.132f,.114f,.107f),.05f,.25f);
        for(int i=0;i<flock.Length;i++)
        {
            var bird=flock[i]=Shapes.Root("Ibis in flight",transform,Vector3.zero).transform;
            void Detail(string part,Vector3 p, Vector3 size,float pitch=0)
            {
                Shapes.Part(PrimitiveType.Sphere,part,bird,p,size,feathers,false,new(pitch,0,0));
            }
            Detail("Body",Vector3.zero,new(.23f,.215f,.938f));
            Detail("Neck",new(0,.024f,.486f),new(.106f,.107f,.64f),-10);
            Detail("Head",new(0,.084f,.771f),new(.127f,.144f,.184f));
            Detail("Bill",new(0,.036f,.936f),new(.05f,.06f,.29f),22);
            Detail("Feet",new(0,-.046f,-.598f),new(.096f,.039f,.66f));
            for (int j=0;j<2;j++)
            {
                var bone=wings[i*2+j]=Shapes.Root("Wing",bird,Vector3.zero).transform;
                bone.localScale=new(j==0 ? 1f : -1f,1f,1f);
                bone.gameObject.AddComponent<MeshFilter>().sharedMesh=FlightWing();
                bone.gameObject.AddComponent<MeshRenderer>().sharedMaterial=feathers;
            }
        }
        Fly();
    }

#if PYRAMID_QA
    internal void StartFilm() { clock=-5.4f; Fly(); }
#endif

    void Update()
    {
        clock+=Time.deltaTime;
        Fly();
    }

    void Fly()
    {
        // Two loose flights share the updraft, the more distant birds
        // taking a longer path. Altitude and wingbeat drift independently.
        for (int i=0;i<flock.Length;i++)
        {
            int row=i%5;
            float sign=i>=5 ? -1 : 1;
            float spread=i>=5 ? 45 : 25;
            float phase=clock*4.42f + i*2.31f;
            float angle=sign*(clock*(i>=5 ? .157f : .237f)-row*.141f) + (i>=5 ? 1.5f : -.6f);
            float r=spread+Mathf.Abs(row-2)*2.35f+Mathf.Cos(clock*.89f+i);
            var bird=flock[i];
            bird.localPosition=new Vector3(r*Mathf.Sin(angle),Drop+2.7f+sign*1.45f+Mathf.Cos(.74f*clock+i)+row*.47f,
                r*Mathf.Cos(angle)-CampDistance);
            bird.localRotation=Quaternion.Euler(3f*Mathf.Sin(phase*.21f),angle*Mathf.Rad2Deg+90*sign,
                -sign*(15f+8f*Mathf.Cos(.6f*clock+i)));
            float stroke=10+Mathf.Sin(phase*2.13f)*Mathf.Clamp01(Mathf.Sin(clock*1.07f+i*.63f)*2)*43;
            wings[2*i].localRotation=Quaternion.Euler(0,0,stroke);
            wings[2*i+1].localRotation=Quaternion.Euler(0,0,-stroke);
        }
    }
}
