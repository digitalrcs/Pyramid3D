using UnityEngine;

// The overlook sits above the caravan route, looking across both faces of
// the pyramid. The camera and actor can move independently of the foreground.
internal sealed class VistaSet
{
    public readonly Transform Gate;
    readonly Transform[] birds = new Transform[7];
    readonly Vector3[] start = new Vector3[7];
    readonly Transform[] wings = new Transform[14];
    readonly Transform flock;
    ExplorerHands arms;
    GameObject lamp;
    Transform shoulder, elbow, wrist, body;

    public VistaSet(Transform set, System.Func<Vector3, float> sand)
    {
        Gate = Shapes.Root("Eastern overlook", set, new Vector3(173, 18.5f, 89)).transform;
        Gate.localRotation = Quaternion.Euler(0, 201.4f, 0);
        Models.Spawn("Vista/Causeway", Gate, Vector3.zero);
        Models.Spawn("Vista/Watchman", Gate, new Vector3(8.58f,.938f,15.66f),3.16f,-72);
        // Carving in shadow behind the titles. Offset enough to clear the
        // hand-cut stone and let the right edge of the column catch the light.
        Shapes.Part(PrimitiveType.Quad, "Guardian relief", Gate, new Vector3(-6.6f,3.24f,5.59f),
            new Vector3(10.8f,6.57f,1),Art.Tinted(Art.Carving("Registry",new Vector2(1.6f,1)),
                new Color(.47f,.55f,.62f),"west-pylon"));
        var post = Shapes.Root("Pylon drum", Gate, new Vector3(-1.24f,0,6.73f));
        Models.Spawn("pillar",post.transform,Vector3.zero);
        TombDetails.Collar(post.transform,8f);
        post.transform.localScale = 1.44f * Vector3.one;
        Models.Spawn("Vista/Horizon", set, Vector3.zero);
        Gate.gameObject.SetActive(false);
        // Ruins and palms stand on the actual dune surface. Positions in
        // the middle distance give parallax during the opening crane move.
        Vector3 Place(float x, float z)
        {
            var local = new Vector3(x,0,z);
            local.y = sand(local) - .26f;
            return local;
        }
        void Ruin(float x, float z, float scale, float yaw) =>
            Models.Spawn("Vista/Ruin", set, Place(x,z), scale, yaw);
        void Dates(float x, float z, float scale, float yaw) =>
            Models.Spawn("Vista/Palm", set, Place(x,z), scale, yaw);
        Ruin(112,-31,1.27f,19);
        Ruin(132,-46,.76f,-47);
        Ruin(76,-21,.7f,68);
        Ruin(49,-62,.61f,-19);
        Ruin(-71,-30,1.27f,165);
        Ruin(-29,-71,.77f,11);
        Ruin(178,-49,.72f,18);
        Ruin(131,18,.59f,29);
        Ruin(122,11,.44f,21);
        Ruin(96,10,.58f,-51);
        Dates(135,-10,1.19f,134);
        Dates(143,-13,1.41f,226);
        Dates(119,-35,1.24f,210);
        Dates(146,7,1.09f,170);
        Dates(157,12,.94f,244);
        Dates(89,-11,1.26f,35);
        Dates(84,-16,1.48f,-78);
        Dates(61,-22,1.55f,142);
        Dates(53,-44,1.21f,12);
        Dates(39,-57,.79f,-9);
        Dates(21,-66,.92f,33);
        Dates(-24,-55,.83f,73);
        Dates(-19,-52,1.14f,202);

        flock = Shapes.Root("Ibis flight",set,Vector3.zero).transform;
        var feathers = Art.Basalt();
        for (int i = 0; i < birds.Length; ++i)
        {
            var bird = birds[i] = Shapes.Root("Ibis",flock,Vector3.zero).transform;
            start[i] = new Vector3(-20 - 2.7f*i, 6 + Mathf.Sin(i*2.05f)*1.7f, 91+Mathf.Abs(i-3)*3.6f);
            Shapes.Part(PrimitiveType.Sphere,"Body",bird,Vector3.zero,new Vector3(.21f,.18f,.75f),feathers);
            for (int j = 0; j < 2; ++j)
            {
                float side = j*2-1;
                var wing = wings[i*2+j] = Shapes.Root("Wing",bird,Vector3.zero).transform;
                var inner = Shapes.Part(PrimitiveType.Sphere,"Wing",wing,new Vector3(side*.32f,.084f,0),
                    new Vector3(.69f,.081f,.42f),feathers);
                inner.transform.localEulerAngles = Vector3.forward * (side*17);
                var outer = Shapes.Part(PrimitiveType.Sphere,"Flight feathers",wing,new Vector3(side*.965f,.062f,-.095f),
                    new Vector3(.88f,.062f,.353f),feathers);
                outer.transform.localEulerAngles = new Vector3(0,side*19,-side*17);
            }
        }
        flock.gameObject.SetActive(false);
    }

    public Vector3 Local(Vector3 spot) => Gate.localPosition + Gate.localRotation * spot;

    public void Carry(GameObject actor)
    {
        var action = actor ? actor.GetComponent<CharacterAnimation>() : null;
        if (!action) return;
        arms = new ExplorerHands(actor,action);
        body = actor.transform;
        shoulder = action.Bone("upperarm_r");
        elbow = action.Bone("lowerarm_r");
        wrist = ExplorerModel.RightHand(action,actor);
        lamp = TombDetails.Lamp(Gate);
        Firelight.Plume(lamp.transform, new Vector3(0,.111f,.201f),.16f,.255f,.85f,1.15f,52000);
        var pool = Atmosphere.Bounce(lamp.transform,new Vector3(0,.22f,.16f),new Color(1,.57f,.21f),1.75f,56);
        pool.shapeRadius = .21f;
    }

    public void Pose()
    {
        if (!lamp || !Gate.gameObject.activeSelf) return;
        if (!shoulder || !elbow || !wrist || arms.Right == null)
        {
            arms.Pose("relax",null,lamp,true,false,false,false);
            return;
        }
        // At the overlook the explorer carries the bowl out to the right,
        // silhouetting the wick against the valley. Resolve the grip in the
        // sampled wrist frame, including any reach lost at full extension.
        arms.Left.Close("relax");
        arms.Right.Close("round");
        Vector3 forward = body.forward, side = body.right;
        var hand = shoulder.position + side*.215f + forward*.304f - Vector3.up*.391f;
        var fingers = (forward + side*.54f).normalized;
        var goal = arms.Right.WristFor(hand, fingers, Vector3.up, "round");
        FirstPersonArms.Reach(shoulder,elbow,wrist,goal,Vector3.down + side*.3f);
        arms.Right.Aim(fingers,Vector3.up);
        lamp.transform.SetPositionAndRotation(hand + (wrist.position - goal),
            Quaternion.LookRotation((forward + side*1.45f).normalized,Vector3.up));
    }

    public void Glide(float t, bool title)
    {
        if (!flock.gameObject.activeSelf)
        {
            flock.gameObject.SetActive(true);
            flock.localRotation = Gate.localRotation;
            flock.localPosition = Gate.localPosition + (title ? Vector3.zero : Gate.forward * 106);
        }
        for (int i = 0; i < birds.Length; ++i)
        {
            float phase = 6.7f*t+i*2.41f;
            var bird = birds[i];
            bird.localPosition = start[i] + new Vector3(4.77f*t, .6f*Mathf.Sin(t+i)+t*.25f, .61f*t);
            bird.localRotation = Quaternion.Euler(0,82,Mathf.Sin(t*.9f+i)*11);
            float arc = Mathf.Sin(phase)*Mathf.Max(0, Mathf.Sin(t*1.73f+i)+.21f)*43+7;
            wings[i*2].localRotation = Quaternion.Euler(0,0,-arc);
            wings[i*2+1].localRotation = Quaternion.Euler(0,0,arc);
        }
    }

    public void Clear()
    {
        flock.gameObject.SetActive(false);
        Gate.gameObject.SetActive(false);
    }
}
