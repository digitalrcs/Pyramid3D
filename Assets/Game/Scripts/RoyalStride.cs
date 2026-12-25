using UnityEngine;

// Render the displacement accepted by navigation (or the guest's interpolator).
// A stance is a world-space footprint. Only the unweighted foot can move.
internal sealed class RoyalStride
{
    const float Sole=.104f,Heel=-.099f,Toe=.241f,TurnRadius=.275f;
    static readonly Vector3 Up=Vector3.up;
    readonly Transform root,belt;
    readonly Transform[] joints;
    readonly Vector3[] bind;
    readonly Vector3 thigh,shin;
    readonly float a,b;
    struct Print
    {
        public Vector3 point;
        public Quaternion facing;
        public Vector3 Ankle=>point+facing*(Up*Sole);
    }
    readonly Print[] feet=new Print[2];
    Print projection;
    float clearance;
    Print aim,brake;
    Vector3 previous,previousForward;
    float travel,length,weight,rock,rise,hip,turning,lift,back,sideways,brakeAt;
    int free,beat;
    bool ready,moving,settling,planned;
    public float Rock=>rock;
    public float Support=>weight;
    public float Rise=>rise;
    public float Balance=>hip;
    public int Landed{get;private set;}=-1;
    public RoyalStride(Transform actor, Transform[] bones, MikhailModel rig)
    {
        root=actor;joints=bones;belt=joints[0];bind=rig.pivot;
        thigh=bind[8]-bind[7];shin=bind[9]-bind[8];
        a=thigh.magnitude;b=shin.magnitude;
    }
    static float Side(int i)=>i==0?1:-1;
    static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    Print Floor(Vector3 p,Quaternion q)
    {
        if(Physics.Raycast(p+Up*.48f,-Up,out var hit,.96f,~0,QueryTriggerInteraction.Ignore)&&hit.normal.y>.7f&&!hit.collider.isTrigger&&!hit.collider.GetComponent<CharacterController>())
        {
            p=hit.point;
            q=Quaternion.FromToRotation(Up,hit.normal)*q;
        }
        return new Print{point=p,facing=q};
    }
    public void Reset()
    {
        ready=moving=settling=planned=false;travel=length=weight=rock=rise=hip=turning=back=sideways=0;
        beat=free=0;
    }
    void Plant(Vector3 at,Quaternion facing)
    {
        Reset();
        for(int i=0;i<2;i++)
        {
            float s=Side(i);
            feet[i]=Floor(at+facing*new Vector3(s*.145f,0,s*.046f),facing*Quaternion.Euler(0,s*10,0));
        }
        ready=true;
    }
    // Slow, wide collection step, then a quick catch. Vary the second pair
    // so the character does not limp on every other beat like a metronome.
    void Begin(float corner,float reverse,float cross,float speed,bool first)
    {
        float reach=(beat%6) switch{0=>.525f,1=>.45f,2=>.566f,3=>.423f,4=>.498f,_=>.468f};
        reach+=Mathf.Clamp01((speed-1.1f)*1.6f)*.058f;
        reach*=1-.19f*reverse-.44f*cross;
        turning=corner;sideways=cross;
        length=Mathf.Lerp(first?.56f*reach:reach,.222f,corner);
        lift=((beat%6) switch {2=>.094f,3=>.042f,0=>.079f,_=>.061f})*(1-.30f*corner);
        back=reverse;
        moving=true;settling=planned=false;
    }
    void Target(Vector3 at,Quaternion facing,Vector3 direction,float yawPerMetre,float remaining,float dt)
    {
        float s=Side(free);
        var turn=Quaternion.Euler(0,Mathf.Clamp(yawPerMetre*remaining,-52,52),0);
        float stagger=beat%6==2?.047f:beat%6==3?-.018f:.012f*Mathf.Sin(beat*2.31f);
        float width=.139f+stagger+.024f*turning+.069f*sideways;
        float lead=(.239f+.016f*Mathf.Sin(beat*1.91f))*(1-.23f*back-.53f*sideways);
        var projected=direction*(remaining+lead);
        var centre=at+projected+turn*facing*Vector3.right*(s*width);
        float yaw=s*(beat%6==2?16:7.5f)+4.5f*Mathf.Sin(beat*1.47f);
        var rotation=turn*facing*Quaternion.Euler(0,yaw,0);
        if(planned)
        {
            // A pursuit can turn abruptly, especially on a co-op update.
            // Allow a correction early in flight, then commit to the step.
            float adjust=1-Ease(.30f,.82f,travel/length);
            centre=Vector3.MoveTowards(aim.point,centre,dt*2.6f*adjust);
            rotation=Quaternion.RotateTowards(Quaternion.LookRotation(Vector3.ProjectOnPlane(aim.facing*Vector3.forward,Up)),
                rotation,dt*245*adjust);
        }
        aim=Floor(centre,rotation);
        planned=true;
    }
    public void Tick(float dt)
    {
        Landed=-1;
        Vector3 at=root.position,fwd=root.forward,delta=at-previous;delta.y=0;
        float yaw=Vector3.SignedAngle(previousForward,fwd,Up);
        float distance=delta.magnitude,arc=Mathf.Abs(yaw)*Mathf.Deg2Rad*TurnRadius;
        float amount=Mathf.Sqrt(distance*distance+arc*arc);
        bool reset=!ready||distance>.38f||Mathf.Abs(at.y-previous.y)>.34f||Mathf.Abs(yaw)>65;
        previous=at;previousForward=fwd;
        if(reset){Plant(at,root.rotation);return;}
        if(dt<=0)return;
        bool displaced=amount>dt*.018f;
        if(displaced&&!settling)
        {
            Vector3 dir=delta/amount;
            float corner=arc/(distance+arc),reverse=Mathf.Clamp01(-Vector3.Dot(fwd,dir));
            float cross=Mathf.Abs(Vector3.Dot(root.right,dir));
            if(!moving)
            {
                // Leave the leading foot down when restarting or reversing.
                if(cross>.53f)free=Vector3.Dot(root.right,dir)>0?0:1;
                else if(corner>.65f)free=yaw>0?0:1;
                else free=Vector3.Dot(feet[0].point-feet[1].point,dir)>0?1:0;
                Begin(corner,reverse,cross,distance/dt,true);
            }
            travel+=amount;
            if(travel>=length)
            {
                if(!planned)Target(at,root.rotation,dir,yaw/amount,0,dt);
                Land();
                travel=Mathf.Min(travel-length,.08f);free=1-free;beat++;
                Begin(corner,reverse,cross,distance/dt,false);
            }
            if(!planned||travel<length*.82f)Target(at,root.rotation,dir,yaw/amount,length-travel,dt);
        }
        else if(moving)
        {
            // Finish a real swing on a stop. Don't march against a wall.
            if(!settling)
            {
                // Start from the visible foot, not the launch point. Keep
                // a late heel strike. Shorten an early one to avoid
                // dragging the pelvis down towards a now-distant target.
                brakeAt=travel/length;
                brake=projection;
                if(brakeAt<.88f)
                {
                    var rest=at+root.right*Side(free)*.144f;
                    var near=rest+Vector3.ClampMagnitude(aim.point-rest,.242f);
                    var point=Vector3.Lerp(rest,near,Ease(.08f,.65f,brakeAt));
                    point=Vector3.Lerp(point,aim.point,Ease(.63f,.88f,brakeAt));
                    var q=Quaternion.Slerp(root.rotation*Quaternion.Euler(0,Side(free)*9,0),aim.facing,
                        Ease(.18f,.78f,brakeAt));
                    aim=Floor(point,q);
                }
            }
            settling=true;
            travel+=Mathf.Max(length*dt*3.55f,amount);
            if(travel>=length)
            {
                Land();
                travel=0;moving=settling=false;beat++;
            }
        }
        float u=moving?travel/length:0;
        float span=Mathf.Sin(u*Mathf.PI);
        float side=Side(free);
        weight=Mathf.MoveTowards(weight,displaced?1:0,dt*5.3f);
        float wave=side*(-Mathf.Cos(u*Mathf.PI))*(1-2*back)*(1-.6f*turning-.6f*sideways);
        rock=Mathf.Lerp(rock,moving?wave*weight:0,1-Mathf.Exp(-dt*18));
        rise=span*span*weight;
        hip=Mathf.Lerp(hip,-side*span*weight,1-Mathf.Exp(-dt*21));
    }

    void Land()
    {
        if((feet[free].point-aim.point).sqrMagnitude>.026f)Landed=free;
        feet[free]=aim;
    }

    Print Swing()
    {
        float t=travel/length;
        var start=feet[free];
        float slide=Ease(.105f,.885f,t);
        var q=Quaternion.Slerp(start.facing,aim.facing,slide);
        var p=Vector3.Lerp(start.point,aim.point,slide);
        float span=Mathf.Sin(Mathf.PI*slide);
        p+=q*Vector3.right*(span*Side(free)*.038f);
        if(settling)
        {
            float collect=Ease(brakeAt,.93f+.07f*brakeAt,t);
            p=Vector3.Lerp(brake.point,aim.point,collect);
            q=Quaternion.Slerp(brake.facing,aim.facing,collect);
        }
        projection=new Print{point=p,facing=q};
        clearance=span*lift;
        // Roll about the toe on push-off and the heel on landing. Reverse
        // those contact edges as he backs away from the explorer.
        float roll=(Ease(.02f,.28f,t)*18-Ease(.28f,.78f,t)*28+Ease(.79f,.99f,t)*10)
            *(1-2*back)*(1-turning*.78f-.68f*sideways);
        float pivot=roll>=0?Toe:Heel;
        var shoe=q*Quaternion.Euler(roll,0,0);
        p=projection.point+(q*Vector3.forward-shoe*Vector3.forward)*pivot+Up*clearance;
        return new Print{point=p,facing=shoe};
    }
    float MaxHeight(int n,Vector3 ankle,Quaternion rotation,Vector3 pelvis)
    {
        Vector3 socket=rotation*(bind[n]-bind[0]);
        Vector3 d=ankle-socket-pelvis;
        float reach=a+b-.002f;
        return ankle.y-socket.y+Mathf.Sqrt(Mathf.Max(.01f,reach*reach-d.x*d.x-d.z*d.z));
    }
    void Leg(int n,Print foot,float side)
    {
        var upper=joints[n];var lower=joints[n+1];
        var axis=foot.Ankle-upper.position;
        float dist=Mathf.Clamp(axis.magnitude,.10f,a+b-.0001f);
        var yaw=root.rotation*Quaternion.Euler(0,side*7,0);
        var normal=Vector3.ProjectOnPlane(yaw*Vector3.forward,axis).normalized;
        float along=(a*a-b*b+dist*dist)/(2*dist);
        var knee=axis.normalized*along+normal*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
        upper.rotation=Quaternion.FromToRotation(yaw*thigh,knee)*yaw;
        lower.rotation=Quaternion.FromToRotation(yaw*shin,axis-knee)*yaw;
        joints[n+2].rotation=foot.facing;
    }
    public void Pose(Vector3 offset,Quaternion rotation)
    {
        Print r=feet[0],l=feet[1];
        if(moving){if(free==0)r=Swing();else l=Swing();}
        var p=root.TransformPoint(bind[0]+offset);
        var q=root.rotation*rotation;
        // Lower the hips a little at long contacts or on an incline.
        // Keep the actual lengths of both rigid pieces and the planted sole.
        p.y=Mathf.Min(p.y,Mathf.Min(MaxHeight(7,r.Ankle,q,p),MaxHeight(10,l.Ankle,q,p)));
        belt.SetPositionAndRotation(p,q);
        Leg(7,r,1);Leg(10,l,-1);
    }
}
