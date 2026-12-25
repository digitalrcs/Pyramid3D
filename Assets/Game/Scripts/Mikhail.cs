using UnityEngine;

// One independent rig per player view. Combat owns the release instant.
// The animation never creates a projectile or applies damage by itself.
internal sealed class Mikhail
{
    public const float Recovery = 1.23f;
    public const float Windup=1.12f;
    public readonly MikhailModel model;
    readonly Transform[] joints;
    readonly Transform root;
    internal bool casting;
    float windup,dazed;
    bool awake;
    internal const float ReachTime=.68f;
    readonly Transform wine;
    readonly Light reflection;
    internal const uint FestivalLayer=16u;
    readonly RoyalStride gait;
    float quiet;
    int sound;
    float sway,thrown,flinch,sip;
    bool toasted;
    public bool Drinking=>sip>0;
    internal float SipTime
    {
        get=>sip;
        set{sip=Mathf.Clamp(value,0,1.21f);if(sip>0)toasted=true;}
    }
    public bool Toast()
    {
        if(toasted||!Carrying||windup>0)return false;
        toasted=true;sip=1.21f;return true;
    }
    bool preparing;
    Vector3 aimed;
    public Vector3 Bottle=>wine.position;
    public Quaternion Tilt=>wine.rotation;
    public bool Carrying=>wine.gameObject.activeSelf;
    public Vector3 Aim=>aimed;
    public Mikhail(Transform actor,Transform skin)
    {
        model=MikhailModel.Load();
        root=actor;
        joints=new Transform[model.names.Length];
        for(int i=0;i<joints.Length;i++)
        {
            int parent=model.parents[i];
            var joint=joints[i]=Shapes.Root(model.names[i],parent<0?skin:joints[parent], Vector3.zero).transform;
            joint.localPosition=model.pivot[i]-(parent<0?Vector3.zero:model.pivot[parent]);
        }
        var renderer=skin.gameObject.AddComponent<SkinnedMeshRenderer>();
        renderer.sharedMesh=model.body;
        renderer.bones=joints;
        renderer.rootBone=skin;
        renderer.sharedMaterials=model.Skin;
        renderer.quality=SkinQuality.Bone2;
        renderer.renderingLayerMask=Atmosphere.WorldLayer|Atmosphere.RelicLayer|FestivalLayer;
        renderer.localBounds=new Bounds(new Vector3(0,1.2f,0),new Vector3(2.25f,2.8f,2.5f));
        wine=model.Bottle(joints[4]);
        // A brief green reflection reveals the raised glass against an
        // unlit hall. Light only the man and bottle, never a wall behind him.
        reflection=Atmosphere.Bounce(wine,Vector3.zero,new Color(.41f,.95f,.77f),1.35f,.15f);
        reflection.shapeRadius=.32f;
        Atmosphere.LightLayers(reflection,FestivalLayer);
        reflection.enabled=false;
        gait=new RoyalStride(actor,joints,model);
        Reset();
    }
    internal void Pose(float dt, bool active, float attack, float stagger)
    {
        awake=active;
        windup=attack;
        dazed=stagger;
        Animate(dt);
    }
    public void Reset()
    {
        thrown=flinch=sway=sip=quiet=windup=dazed=0;sound=0;preparing=toasted=casting=awake=false;
        gait.Reset();
        wine.gameObject.SetActive(true);
        Animate(0);
    }
    public void AimAt(Vector3 torso)
    {
        aimed=torso;
        preparing=true;
    }
    public void Released()
    {
        thrown=1;wine.gameObject.SetActive(false);
    }
    public void Flinch(){flinch=.37f;sip=0;}
    Vector3 hipAtDeath;
    Quaternion[] collapse;
    internal void Fall(float age)
    {
        if (collapse == null)
        {
            hipAtDeath=joints[0].localPosition;
            collapse=System.Array.ConvertAll(joints, j=>j.localRotation);
        }
        float f=Mathf.SmoothStep(0,1,age/.84f);
        float tilt=Mathf.Clamp01(f+Mathf.Sin(f*Mathf.PI)*.07f);
        wine.gameObject.SetActive(false);
        joints[0].localPosition=Vector3.Lerp(hipAtDeath,new Vector3(0,.232f,-.312f),f);
        for(int i=0;i<joints.Length;i++)
        {
            var angles=i switch
            {
                0=>new Vector3(-85,12,5),1=>new Vector3(3,0,-8),
                2=>new Vector3(12,-28,4),3=>new Vector3(0,0,49),4=>new Vector3(-22,0,6),
                5=>new Vector3(0,0,-62),6=>new Vector3(-8,0,-9),
                7=>new Vector3(-8,0,7),10=>new Vector3(-16,0,-9),
                8=>new Vector3(7,0,0),11=>new Vector3(24,0,0),_=>Vector3.zero
            };
            joints[i].localRotation=Quaternion.Slerp(collapse[i],Quaternion.Euler(angles),tilt);
        }
    }
    static float Ease(float start,float end,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,v));
    static readonly Vector3 Grip=new(-.012f,-.348f,.004f);
    void RaiseCup(float amount)
    {
        // Solve the two arm lengths at the grip. Tilting the head and
        // rotating the forearm should never detach glass from fingers.
        var head=joints[2];var upper=joints[3];var lower=joints[4];
        head.localRotation*=Quaternion.Euler(-19*amount,7*amount,0);
        Vector3 mouth=head.TransformPoint(new Vector3(0,.053f,.165f));
        Vector3 axis=root.TransformDirection(new Vector3(-.38f,-.18f,-.91f).normalized);
        Vector3 goal=mouth-axis*.095f;
        Vector3 arm=lower.position-upper.position;
        Vector3 forearm=lower.TransformVector(Grip);
        float a=arm.magnitude,b=forearm.magnitude;
        Vector3 line=goal-upper.position;
        float c=Mathf.Clamp(line.magnitude,.08f,a+b-.002f);
        float d=(a*a+c*c-b*b)/(2*c);
        Vector3 elbow=Vector3.ProjectOnPlane(root.right-Vector3.up*.83f,line).normalized;
        Vector3 bend=line.normalized*d+elbow*Mathf.Sqrt(Mathf.Max(0,a*a-d*d));
        var q=Quaternion.FromToRotation(arm,bend);
        upper.rotation=Quaternion.Slerp(Quaternion.identity,q,amount)*upper.rotation;
        var wrist=Quaternion.FromToRotation(q*forearm,line-bend)*q;
        lower.rotation=Quaternion.Slerp(lower.rotation,wrist*Quaternion.Inverse(q)*lower.rotation,amount);
        wine.rotation=Quaternion.Slerp(wine.rotation,Quaternion.FromToRotation(wine.up,axis)*wine.rotation,amount);
    }
    void Animate(float dt)
    {
        gait.Tick(dt);sway+=dt*2.57f;
        float rock=gait.Rock,balance=gait.Balance,pace=gait.Support;
        float lurch=Mathf.Sin(sway)+.31f*Mathf.Sin(1.76f*sway);
        bool winding=casting&&windup>0;
        // On the last frame of a cast, leave the bottle attached until the
        // host has sampled the palm. A stun or a lost target cancels cleanly.
        if(preparing&&(!casting||dazed>0))preparing=false;
        if(winding)preparing=true;
        float u=preparing?Mathf.Clamp01(1-windup/Windup):0;
        float cock=Ease(.03f,.62f,u);
        float pitch=Ease(.71f,1,u);
        float jab=windup>0&&!casting?Ease(.5f,.95f,1-windup/ReachTime):0;
        thrown=Mathf.Max(0,thrown-dt*.97f);flinch=Mathf.Max(0,flinch-dt);
        float after=Ease(.38f,.95f,thrown);
        float reload=1-Ease(.10f,.43f,thrown);
        float recoil=dazed>0&&awake?Mathf.Clamp01(dazed*1.6f):flinch/.37f;
        float wobble=lurch*(1-.8f*cock);
        float bend=cock*(1-pitch);
        float lean=pitch+after;
        float rest=1-Mathf.Clamp01(cock+after);
        if(!Carrying&&thrown<.26f)wine.gameObject.SetActive(true);
        gait.Pose(new Vector3(.023f*wobble+.056f*balance,
            -.036f-.022f*pace+.036f*gait.Rise-.044f*recoil,-.018f+.013f*rock),
            Quaternion.Euler(0,-7*rock,2.6f*balance));
        // Quiet, positional foley follows actual landings. A tiny pivot or
        // an interpolated correction does not retrigger a step.
        quiet=Mathf.Max(0,quiet-dt);
        if(gait.Landed>=0&&quiet<=0)
        {
            string clip=(sound++%3) switch{0=>"footstep2",1=>"footstep0",_=>"footstep1"};
            Sound.PlayAt(clip,joints[gait.Landed==0?9:12].position,gait.Landed==0?.20f:.16f,.04f);
            quiet=.225f;
        }
        joints[1].localRotation=Quaternion.Euler(8+4*Mathf.Sin(.73f*sway)+3*pace-14*bend+15*lean-17*recoil,
            12*rock+28*bend-22*lean-16*jab,-7*wobble-6*balance-7*bend+9*lean);
        joints[2].localRotation=Quaternion.Euler(-5+5*Mathf.Cos(sway)-3*rock-6*lean+12*recoil,
            -4*rock-26*bend+20*lean+7*Mathf.Sin(sway*.79f),4*wobble+2*balance+5*bend-8);
        // Shoulder winds back, elbow leads, forearm snaps over the top.
        float lift=Mathf.Lerp(-9+rock*14+3*balance,-140,cock);
        float elbow=Mathf.Lerp(-58+9*lurch-6*balance,-83,cock);
        lift=Mathf.Lerp(lift,-103,pitch);elbow=Mathf.Lerp(elbow,-32,pitch);
        lift=Mathf.Lerp(lift,-66,after);elbow=Mathf.Lerp(elbow,-8,after);
        if(thrown>0)elbow=Mathf.Lerp(-10,elbow,reload+after);
        joints[3].localRotation=Quaternion.Euler(lift,11*rest-17*cock,14+21*bend);
        joints[4].localRotation=Quaternion.Euler(elbow,0,-7*rest);
        joints[5].localRotation=Quaternion.Euler(-10-20*rock-62*bend-56*jab,4,-16-7*lurch-10*balance);
        joints[6].localRotation=Quaternion.Euler(-24-7*rock-23*bend-11*jab,-9,7);
        // Keep the neck in the curled fingers at all times.
        wine.localRotation=Quaternion.Euler(79+8*lurch-29*pitch,0,-8);
        if(sip>0)
        {
            if(windup>0||!Carrying||!awake)sip=0;
            else
            {
                sip=Mathf.Max(0,sip-dt);
                RaiseCup(Ease(0,.39f,sip)*Ease(0,.42f,1.21f-sip));
            }
        }
        wine.localPosition=Grip-wine.localRotation*Vector3.up*.158f;
        float light=casting ? Ease(.02f,.56f,u)*(1-Ease(.76f,1,u)) : .31f*Ease(0,.5f,sip)*Ease(0,.41f,1.21f-sip);
        if(reflection.enabled!=(light>0))reflection.enabled=light>0;
        if(light>0)
        {
            reflection.transform.position=wine.position+root.forward*.24f-root.right*.116f;
            reflection.intensity=Atmosphere.Brightness(.205f*light);
        }
    }
}
