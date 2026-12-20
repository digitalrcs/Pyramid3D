using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Shallow sheet water never enters Underworld.InWater. Walking, jumping, aiming and
// breath still use the original solid stair geometry. Only the wetted cells splash.
internal sealed class Shallows : MonoBehaviour
{
    Route stair;
    Vector3 centre, half;
    float firstWet;
    Mesh sheet, springs;
    Texture3D impact;
    Material surface, spray;
    Light fill;
    readonly Vector4[] steps = new Vector4[4], drips = new Vector4[4];
    int nextFoot, nextDrop;
    WallTorch[] bowls;
    readonly List<AudioSource> ripples = new();
    static readonly int Steps = Shader.PropertyToID("_Steps");
    static readonly int Lamps = Shader.PropertyToID("_Lantern");
    static readonly int Warmth = Shader.PropertyToID("_Warmth");
    static readonly int Drips = Shader.PropertyToID("_Drips");
    static readonly int Flame = Shader.PropertyToID("_Bowl");

    internal static Shallows Install(LevelData level, Transform parent, WallTorch[] bowls, Light bounce, SurveySupplies supplies)
    {
        if (level.number != 1) return null;
        var run = Layout.Routes.Find(r => r.DeepStair);
        if (run == null) return null;
        var room = LevelLoader.FindRoom(level,run.exit.to);
        var water = Shapes.Root("Seepage",parent,Vector3.zero).AddComponent<Shallows>();
        water.stair = run;
        water.bowls = bowls;
        water.fill = bounce;
        water.centre = WorldBuilder.Center(room);
        water.half = new Vector3(room.width*.5f,.1f,room.depth*.5f);
        water.firstWet = water.centre.y*.63f;
        water.Build(supplies);
        return water;
    }

    internal bool OnDescent(Vector3 foot) =>
        (foot-stair.a.face).sqrMagnitude < 1.44f ||
        (stair.floor.TryGetValue(Layout.Cell(foot),out float floor) && Mathf.Abs(foot.y-floor)<1.8f);

    internal bool Wet(Vector3 foot)
    {
        var d = foot-centre;
        if (Mathf.Abs(d.x)<half.x+.03f && Mathf.Abs(d.z)<half.z+.03f && Mathf.Abs(d.y)<.27f)
            return true;
        return stair.floor.TryGetValue(Layout.Cell(foot),out float h) && h<=firstWet && Mathf.Abs(foot.y-h)<.31f;
    }

#if PYRAMID_QA
    internal int StairJets {get; private set;}
    internal Vector3 StairSpot {get; private set;}
    internal Vector3 StairInward {get; private set;}
    internal bool SpringAudible => ripples.Exists(sound=>sound.isPlaying && sound.volume>0);
    internal bool SpringReady => springs && springs.vertexCount>1000 && spray && spray.shader.isSupported && spray.GetTexture("_Rock")
        && impact && impact.width==64 && impact.depth==90 && spray.GetTexture("_Impact")==impact;
#endif

    internal int DripCount => nextDrop;
    internal Vector3 StoreCentre => centre;
    // Choose a clear view, away from wall furniture at the two corners.
    internal Vector3 DripSpot
    {
        get
        {
            var point=centre+Vector3.right*1000;
            for(int i=0;i<nextDrop;i++)
                if(Mathf.Abs(drips[i].x-centre.x)<Mathf.Abs(point.x-centre.x))
                    point=new Vector3(drips[i].x,centre.y,drips[i].y);
            return point;
        }
    }

    internal bool Step(Vector3 foot, bool running)
    {
        if (!Wet(foot)) return false;
        steps[nextFoot] = new Vector4(foot.x,foot.z,Time.time,running ? 1.3f : 1f);
        nextFoot = (nextFoot+1)%steps.Length;
        if (surface) surface.SetVectorArray(Steps,steps);
        return true;
    }

    void WaterSound(Vector4 hit,float y)
    {
        if (Sound.Muted) return;
        var clip=Sound.Clip("spring");
        if (!clip) return;
        var source=Shapes.Root("Spring",transform,new Vector3(hit.x,y+.37f,hit.y)).AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.loop=true;
        source.clip=clip;
        source.volume=0;
        source.pitch=.87f+.17f*hit.z;
        source.dopplerLevel=0;
        source.spatialBlend=.89f;
        source.rolloffMode=AudioRolloffMode.Linear;
        source.minDistance=1.8f;
        source.maxDistance=6.75f;
        ripples.Add(source);
    }

    void Listen(GameController game)
    {
        if (ripples.Count==0) return;
        Vector3 foot=game.Player.transform.position;
        float fx=game.Paused || IntroFilm.Playing ? 0 :
            Settings.Current.ambience*(Voice.Speaking ? .66f : 1);
        // At most the nearby jets can play. Keep the other rooms silent
        // even in layouts where a different passage passes over these stairs.
        var delta=foot-centre;
        bool local=(Mathf.Abs(delta.x)<half.x && Mathf.Abs(delta.z)<half.z && Mathf.Abs(delta.y)<1.8f) ||
            (stair.floor.TryGetValue(Layout.Cell(foot),out float h) && Mathf.Abs(foot.y-h)<1.8f);
        foreach(var source in ripples)
        {
            float d=(foot-source.transform.position).sqrMagnitude;
            if(fx<=0 || !local || d>45.6f)
            {
                if(source.isPlaying)
                {
                    source.volume=Mathf.MoveTowards(source.volume,0,Time.unscaledDeltaTime*.79f);
                    if(fx<=0 || source.volume<=0) { source.Stop(); source.volume=0; }
                }
                continue;
            }
            if(!source.isPlaying)
            {
                source.time=Mathf.Repeat(source.pitch*Time.time,source.clip.length);
                source.Play();
            }
            float gain=fx*.21f*(1-Mathf.SmoothStep(0,1,d/45.6f));
            source.volume=Mathf.MoveTowards(source.volume,gain,Time.unscaledDeltaTime*.58f);
        }
    }

    void Build(SurveySupplies supplies)
    {
        var shader = Resources.Load<Shader>("Materials/Seepage");
        if (!shader || !shader.isSupported || !Firelight.TryGetVolume(out _,out var noise)) return;
        surface = new Material(shader) { name="Water over limestone" };
        surface.SetTexture("_Eddies",noise);
        var points = new List<Vector3>();
        var kind = new List<Vector4>();
        var indices = new List<int>();
        // UV0 carries strength, the local impact centre and phase. The
        // store uses the four world-space impacts shared by its single quad.
        void Quad(Vector3 corner, Vector3 width, Vector3 height, float depth, Vector4 jet)
        {
            int k = points.Count;
            points.Add(corner);
            points.Add(corner+height);
            points.Add(corner+height+width);
            points.Add(corner+width);
            for (int i=0;i<4;i++) kind.Add(new Vector4(depth,jet.x,jet.y,jet.z));
            indices.Add(k); indices.Add(k+1); indices.Add(k+2);
            indices.Add(k); indices.Add(k+2); indices.Add(k+3);
        }

        var springsBuilder=new StoneSpring();
        Physics.SyncTransforms();
        bool SolidAt(Vector3 point,Vector3 side)
        {
            return Physics.Raycast(point-side*.72f,side,out var hit,.78f,~0,QueryTriggerInteraction.Ignore)
                && hit.distance>.66f && hit.collider.name=="Wall" && !hit.collider.GetComponentInParent<HiddenWall>();
        }

        Quad(centre+new Vector3(-half.x,.138f,-half.z), Vector3.right*half.x*2, Vector3.forward*half.z*2,1,new Vector4(0,0,-1,0));
        // Use a clear section of actual masonry, never an open doorway or
        // moving secret panel. Vary the spacing and heights from side to side.
        foreach (int side in new[]{-1,1})
        {
            var dir = Vector3.forward*side;
            int count=0;
            foreach(float offset in new[]{-3.55f,1.42f,4.6f,-.8f,-5.1f,3.18f,-2.17f,.32f,-6.2f,6.2f,2.45f})
            {
                float x=side*offset;
                if(Mathf.Abs(x)>half.x-.91f) continue;
                var at=centre+dir*half.z+Vector3.right*x;
                if(!SolidAt(at+Vector3.up*1.24f,dir) ||
                    !SolidAt(at+Vector3.up*.54f-Vector3.right*.68f,dir) ||
                    !SolidAt(at+Vector3.up*.54f+Vector3.right*.68f,dir)) continue;
                if(Physics.CheckBox(at-dir*.61f+Vector3.up*1.15f,new Vector3(.26f,1.04f,.48f),
                    Quaternion.identity,~0,QueryTriggerInteraction.Ignore)) continue;
                bool near=false;
                foreach(var chest in supplies.Chests)
                    if(chest.room=="x-store" && (chest.target.transform.position-at+dir*.71f).sqrMagnitude<2.75f) near=true;
                foreach(Transform part in transform.parent)
                {
                    if(!part.name.StartsWith("Mural ")) continue;
                    var offsetToPanel=part.position-at;
                    if(Mathf.Abs(offsetToPanel.z)<.4f && Mathf.Abs(offsetToPanel.x)<2.36f && Mathf.Abs(offsetToPanel.y)<3) near=true;
                }
                for(int i=0;i<nextDrop;i++)
                    if((new Vector2(at.x,at.z)-new Vector2(drips[i].x,drips[i].y)).sqrMagnitude<4) near=true;
                foreach(var torch in bowls)
                    if(torch && (torch.transform.position-(at+Vector3.up*2f)).sqrMagnitude<1.42f) near=true;
                if(near) continue;
                bool big=(side>0)==(count==1);
                drips[nextDrop++]=springsBuilder.BuildLeak(at+Vector3.up*.138f,-dir,big?2.1f:1.16f,true,true);
                WaterSound(drips[nextDrop-1],at.y);
                if(++count==2) break;
            }
        }
        // Alternate the stronger springs on the descent. Snap each to a
        // solid outer wall and a flooded tread, even when the route bends.
        var streams=new Dictionary<Vector2Int,Vector2Int>();
        foreach(float depth in new[]{.675f,.796f,.928f})
        {
            var direction=streams.Count%2==0 ? Vector2Int.up : Vector2Int.down;
            float best=float.PositiveInfinity;
            var selected=default(Vector2Int);
            foreach(var entry in stair.floor)
            {
                var cell=entry.Key+direction;
                if(entry.Value>firstWet || stair.floor.ContainsKey(cell) || stair.open.Contains(cell)
                    || stair.gaps.ContainsKey(cell) || streams.ContainsKey(entry.Key)) continue;
                float score=Mathf.Abs(entry.Value/centre.y-depth);
                if(score<best) { selected=entry.Key; best=score; }
            }
            if(best<.08f) streams.Add(selected,direction);
        }
        foreach (var pair in stair.floor)
        {
            float fall = Mathf.InverseLerp(0,centre.y,pair.Value);
            if (fall < .27f) continue;
            var at = Layout.CellCentre(pair.Key,pair.Value);
            float depth = Mathf.InverseLerp(firstWet,centre.y,pair.Value);
            float mm = pair.Value<=firstWet ? Mathf.Lerp(.018f,.138f,depth*depth) : 0;
            var jet=new Vector4(0,0,-2,0);
            foreach (var side in Neighbours)
            {
                var outside = pair.Key + side;
                if (stair.floor.ContainsKey(outside) || stair.open.Contains(outside) || stair.gaps.ContainsKey(outside)) continue;
                int lottery=Mathf.Abs(pair.Key.x*11+pair.Key.y*5+side.y*13+side.x*7);
                bool flowing=streams.TryGetValue(pair.Key,out var flow) && flow==side;
                if(!flowing && lottery%13>(fall>.72f ? 1:0)) continue;
                var face = new Vector3(side.x,0,side.y);
                var basePt=at+face*.5f+Vector3.up*mm;
                var hit=springsBuilder.BuildLeak(basePt,-face,1.04f+.81f*fall+.33f*(lottery%3),false,flowing);
                if(!flowing) continue;
                jet=hit;
                WaterSound(hit,basePt.y);
#if PYRAMID_QA
                if(++StairJets==2)
                {
                    StairSpot=new Vector3(hit.x,at.y,hit.y);
                    StairInward=-face;
                }
#endif
            }
            if(mm>0) Quad(at+new Vector3(-.5f,mm,-.5f),Vector3.right,Vector3.forward,.12f+depth*.88f,jet);
        }

        var springShader=Resources.Load<Shader>("Materials/StoneSpring");
        springs=springsBuilder.Generate();
        if(springs && springShader && springShader.isSupported)
        {
            spray=new Material(springShader){name="Water from the stone"};
            spray.SetTexture("_Eddies",noise);
            impact=StoneSpring.LoadImpact();
            if(impact)
            {
                spray.SetTexture("_Impact",impact);
                spray.SetFloat("_ImpactRate",30f/impact.depth);
            }
            spray.SetTexture("_Rock",Resources.Load<Texture2D>("Textures/wall2_nor"));
            var stream=Shapes.Root("Springs",transform,Vector3.zero);
            stream.AddComponent<MeshFilter>().sharedMesh=springs;
            var display=stream.AddComponent<MeshRenderer>();
            display.sharedMaterial=spray;
            display.shadowCastingMode=ShadowCastingMode.Off;
            display.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }
        sheet = new Mesh { name="Ankle-deep water" };
        sheet.SetVertices(points);
        sheet.SetUVs(0,kind);
        sheet.SetTriangles(indices,0);
        sheet.RecalculateBounds();
        sheet.UploadMeshData(true);
        gameObject.AddComponent<MeshFilter>().sharedMesh = sheet;
        var renderer = gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = surface;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        surface.SetVectorArray(Steps,steps);
        surface.SetVectorArray(Drips,drips);
    }

    static readonly Vector2Int[] Neighbours = {Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
    void LateUpdate()
    {
        var game=GameController.Instance;
        if (!surface || !game || !game.Player) return;
        Listen(game);
        if (game.Player.transform.position.y>1f) return;
        var lamp=game.Player.transform;
        Vector3 light=lamp.position+Vector3.up*1.13f-lamp.right*.34f;
        var lantern=new Vector4(light.x,light.y,light.z,game.State.lampOn ? 1:0);
        float warmth=fill ? Mathf.Clamp01(fill.intensity/Atmosphere.Brightness(3.25f)) : 0;
        float distance=100;
        Vector4 source=Vector4.zero;
        foreach (var torch in bowls)
        {
            if (!torch || !torch.Lit) continue;
            var pt=torch.transform.position+Vector3.up*.34f+torch.transform.forward*.48f;
            float d=(pt-light).sqrMagnitude;
            if (d>=distance) continue;
            distance=d;
            source=new Vector4(pt.x,pt.y,pt.z,1);
        }
        void Illuminate(Material m)
        {
            m.SetVector(Lamps,lantern);
            m.SetFloat(Warmth,warmth);
            m.SetVector(Flame,source);
        }
        Illuminate(surface);
        if(spray) Illuminate(spray);
    }

    void OnDestroy()
    {
        if (spray) Destroy(spray);
        if (springs) Destroy(springs);
        if (impact) Destroy(impact);
        if (surface) Destroy(surface);
        if (sheet) Destroy(sheet);
    }
}
