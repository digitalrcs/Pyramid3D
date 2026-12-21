using UnityEngine;

// Shared by the local body (including reflections) and the other explorer.
// Work in the wrist frame after Legacy animation has sampled this frame.
// No camera shake, inventory updates or network authority belongs here.
internal sealed class ExplorerHands
{
    internal static readonly Vector3 PistolBrace = new(-.006f,-.018f,.009f);
    internal const float GripHeight = .345f, FlameHeight = .135f;
    readonly GameObject model;
    readonly Transform frame, right, left, upper, lower, hip, thighL, thighR;
    readonly Transform upperR, lowerR;
    readonly ExplorerStance stance;
    readonly GameObject shield;
    string blade;
    float bladeStart = float.NegativeInfinity, guard;
    bool heavyBlade;
    internal BladeMotion Motion => new BladeMotion(Time.time - bladeStart, heavyBlade, guard);

    internal void BeginCut(string id, bool heavy)
    {
        bladeStart = Time.time;
        blade = id;
        heavyBlade = heavy;
    }
    float punchStart = float.NegativeInfinity;
    bool heavyPunch;
    GameObject beltLoop;
    public readonly Fingers Left, Right;

    public ExplorerHands(GameObject model, CharacterAnimation acting)
    {
        this.model = model;
        frame = model.transform;
        right = ExplorerModel.RightHand(acting, model);
        left = ExplorerModel.LeftHand(acting, model);
        hip = acting.Bone("pelvis") ?? acting.Bone("hips") ?? acting.Bone("Hips");
        if (!ExplorerModel.IsRealistic(model)) return;
        stance = new ExplorerStance(frame,acting);
        shield = Models.Spawn("weapon_shield", frame, Vector3.zero);
        if (shield) shield.SetActive(false);
        Right = new Fingers(model, false);
        Left = new Fingers(model, true);
        upper = acting.Bone("upperarm_l");
        lower = acting.Bone("lowerarm_l");
        upperR = acting.Bone("upperarm_r");
        lowerR = acting.Bone("lowerarm_r");
        thighL = acting.Bone("thigh_l");
        thighR = acting.Bone("thigh_r");
    }

    // Fallback rigid model, without an armature.
    public ExplorerHands(Transform frame, Transform left, Transform hip)
    {
        this.frame = frame;
        this.left = left;
        this.hip = hip;
    }

    internal static bool NeedsBelt(string id, bool blocking) =>
        blocking || Weapons.TwoHanded(id) || (!string.IsNullOrEmpty(id) && ExplorerModel.SupportGrips.ContainsKey(id));

    internal bool CanPunch => upperR && lowerR && right && Right != null;

    internal void BeginPunch(bool heavy)
    {
        punchStart = Time.time;
        heavyPunch = heavy;
    }

    // Both rigs use the hit clock. Retract slightly, accelerate through the
    // centre, linger for a couple of frames at contact, then ease back to rest.
    internal (float load, float extension) PunchPose()
    {
        float age = Time.time - punchStart;
        float end = PlayerController.MeleeDuration(heavyPunch);
        if (age < 0 || age >= end) return default;
        float hit = PlayerController.MeleeContact(heavyPunch);
        float windup = heavyPunch ? .135f : .024f;
        float drive = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(windup, hit, age));
        float load = Mathf.SmoothStep(0, heavyPunch ? 1f : .27f, age / windup) * (1 - drive);
        float recover = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(hit + .042f, end, age));
        return (load, drive * recover);
    }

    void PosePunch()
    {
        var (load, extension) = PunchPose();
        if (load + extension <= 0) return;
        // Blend from this frame's walk or idle pose. The arm remains jointed,
        // including in reflections and when a partner sees the punch side-on.
        Vector3 f = frame.forward, side = frame.right;
        Vector3 guard = upperR.position + f * .23f + side * .095f - Vector3.up * .12f;
        Vector3 outstretched = upperR.position + f * .60f - side * .14f + Vector3.up * .045f;
        Vector3 target = right.position * (1 - load - extension) + guard * load + outstretched * extension;
        Quaternion rest = right.rotation;
        FirstPersonArms.Reach(upperR, lowerR, right, target, Vector3.down + side * .55f);
        Right.Aim(right.position - lowerR.position, Vector3.down - side * .16f);
        right.rotation = Quaternion.Slerp(rest, right.rotation, load + extension);
    }

    // Local X runs along the handle. A folded keeper wraps around it while
    // the longer strap runs back to the belt just behind the satchel.
    internal GameObject CreateLamp(Transform parent)
    {
        var lamp = Shapes.ItemModel("lamp", parent);
        beltLoop = Shapes.Root("Lamp belt loop", lamp.transform, Vector3.up * GripHeight);
        var loop = beltLoop.transform;
        var leather = Art.Named("w_leather");
        var brass = Art.Named("gilt");
        var tab = new Vector3(0, .103f, -.212f);
        var fold = new Vector3(0, .029f, -.012f);
        Shapes.Part(PrimitiveType.Cube, "Belt tab", loop, tab, new Vector3(.052f, .068f, .015f), leather);
        var hanger = Shapes.Part(PrimitiveType.Cube, "Leather hanger", loop, (tab + fold) * .5f,
            new Vector3(.036f, (tab - fold).magnitude, .009f), leather);
        hanger.transform.localRotation = Quaternion.FromToRotation(Vector3.up, tab - fold);
        for (int side = -1; side <= 1; side += 2)
            Shapes.Part(PrimitiveType.Cube, "Handle keeper", loop, new Vector3(0, .009f, side * .014f),
                new Vector3(.033f, .049f, .008f), leather);
        Shapes.Part(PrimitiveType.Cube, "Brass clip", loop, new Vector3(0, -.015f, 0),
            new Vector3(.036f, .008f, .038f), brass);
        Shapes.Part(PrimitiveType.Cube, "Clasp", loop, new Vector3(0, .024f, 0),
            new Vector3(.04f, .012f, .04f), brass);
        Shapes.Part(PrimitiveType.Cylinder, "Stud", loop, tab + Vector3.forward * .012f,
            new Vector3(.015f, .005f, .015f), brass, false, new Vector3(90, 0, 0));
        beltLoop.SetActive(false);
        return lamp;
    }

    // Use the thigh joints to follow pelvis yaw without tipping the lantern
    // with every stride. Hang it behind the bag, visible over the shoulder.
    Vector3 WaistRight
    {
        get
        {
            if (!thighL || !thighR) return frame.right;
            var side = Vector3.ProjectOnPlane(thighR.position - thighL.position, Vector3.up);
            return side.sqrMagnitude > .0001f ? side.normalized : frame.right;
        }
    }

    Vector3 BeltPosition(out Quaternion turn)
    {
        Vector3 waist = thighL && thighR ? (thighL.position + thighR.position) * .5f : hip ? hip.position : frame.position;
        // The old rigid explorer can have its torso pivot on the floor.
        if (waist.y - frame.position.y < .55f) waist = frame.position + Vector3.up * .99f;
        Vector3 side = WaistRight, front = Vector3.Cross(side, Vector3.up);
        turn = Quaternion.LookRotation(-front - side * .76f, Vector3.up);
        return waist - side * .271f - front * .258f - Vector3.up * (GripHeight - .006f);
    }

#if PYRAMID_QA
    internal bool OnBelt => beltLoop && beltLoop.activeInHierarchy &&
        Vector3.Dot(beltLoop.transform.position - (hip ? hip.position : frame.position), WaistRight) < -.15f &&
        (beltLoop.transform.parent.position - BeltPosition(out _)).sqrMagnitude < .0001f;
#endif

    public GameObject Attach(WeaponInfo info)
    {
        if (!right) return null;
        string id = info.id;
        Transform hand = id == "bow" && left ? left : right;
        GameObject held = id switch
        {
            "khopesh" => Shapes.ItemModel("bronze khopesh", hand),
            "shotgun" => Shapes.ItemModel("shotgun", hand),
            "scarabbomb" => Shapes.ItemModel("scarab bomb", hand),
            "ibisfeed" => IbisGrain.Pouch(hand),
            _ => string.IsNullOrEmpty(info.model) ? null : Models.Spawn(info.model, hand, Vector3.zero)
        };
        if (!held) return null;
        ExplorerModel.Grip(held, model, id);
        if (id == "bow") ExplorerModel.HoldBow(held, Left);
        if (id == "scarabbomb") held.transform.localScale = Vector3.one * .5f;
        if (id == "flask") held.transform.localScale = Vector3.one * .82f;
        held.SetActive(false);
        return held;
    }

    // The walk and pistol clips animate the shoulders, but their sampled wrist
    // angle is not a sight line. Solve the firing arm from the intended barrel
    // pose, keeping the prop attached to the existing per-weapon finger grip.
    void AimGun(string id, Transform prop, float elevation)
    {
        Quaternion barrel = Quaternion.LookRotation(frame.forward, Vector3.up)
            * Quaternion.Euler(-Mathf.Asin(Mathf.Clamp(elevation, -1f, 1f)) * Mathf.Rad2Deg, 0, 0);
        Vector3 side = barrel * Vector3.right;
        bool pistol = id == "pistol";
        Vector3 origin;
        if (pistol)
        {
            Vector3 centre = (upperR.position + upper.position) * .5f;
            origin = centre + barrel * new Vector3(.045f, .012f, .572f);
        }
        else
        {
            // Distances from each model's action to the centre of its butt pad.
            Vector3 butt = new Vector3(0, -.03f, -.44f);
            Vector3 pocket = upperR.position - side * .068f + frame.forward * .045f;
            origin = pocket - barrel * butt;
        }

        Quaternion wrist = barrel * Quaternion.Inverse(prop.localRotation);
        Vector3 target = origin - wrist * prop.localPosition;
        FirstPersonArms.Reach(upperR, lowerR, right, target, Vector3.down + side * .72f);
        right.rotation = wrist;

        if (pistol)
        {
            // Brace the firing hand from the left, clear of the cylinder.
            Reach(prop.TransformPoint(PistolBrace), prop.forward, side, "brace", .46f);
            return;
        }

        // The opposite shoulder can be well behind the grip during a stride.
        // Slide the support hand along the wood to stay inside its reach.
        Vector3 support = ExplorerModel.SupportGrips[id];
        Vector3 finger = side * .8f + prop.forward * .6f;
        Vector3 point = prop.TransformPoint(support);
        Vector3 toWrist = Left.WristFor(point, finger, prop.up, "support") - upper.position;
        float span = (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, left.position)) * .99f;
        float along = Vector3.Dot(toWrist, prop.forward);
        float maxAlong = Mathf.Sqrt(Mathf.Max(0, span * span - (toWrist - prop.forward * along).sqrMagnitude));
        point -= prop.forward * Mathf.Clamp(along - maxAlong, 0, support.z - .095f);
        Reach(point, finger, prop.up, "support", .5f);
    }

    public void Pose(string id, GameObject held, GameObject lamp, bool carrying, bool block, bool drawing, bool fallen,
        float crouch, float jump, bool showShield, float elevation = 0f)
    {
        bool edged = id is "khopesh" or "axe";
        if (id != "fists" || fallen || block) punchStart = float.NegativeInfinity;
        if (id != blade || fallen || block) bladeStart = float.NegativeInfinity;
        guard = !edged || fallen ? 0 : Mathf.MoveTowards(guard, block ? 1 : 0, Time.deltaTime * 9);
        if (shield) shield.SetActive(!fallen && showShield);
        if (!fallen)
        {
            var punch = PunchPose();
            var cut = Motion;
            stance?.Apply(crouch, jump, cut.Brace + punch.load + punch.extension,
                cut.Twist + 13 * punch.load - 16 * punch.extension);
            if (id == "fists" && CanPunch) PosePunch();
        }
        if (fallen)
        {
            Left?.Close("relax");
            Right?.Close("relax");
            return;
        }

        bool gripping = held && held.activeInHierarchy;
        // The full-body pistol animation also uses its supporting hand.
        bool belt = NeedsBelt(id, block) || id == "pistol" || !left;
        bool support = false;
        if (gripping && edged && CanPunch) Motion.Arm(frame, upperR, lowerR, right, held.transform);
        if (gripping && !block && Weapons.IsGun(id) && upperR && lowerR && right && upper && lower && left && Left != null)
        {
            AimGun(id, held.transform, elevation);
            support = true;
        }
        else if (gripping && ExplorerModel.SupportGrips.TryGetValue(id, out Vector3 offset))
        {
            support = true;
            if (upper && lower && left && Left != null)
            {
                Transform prop = held.transform;
                Vector3 finger = (prop.right * .8f + prop.forward * .6f).normalized;
                Reach(prop.TransformPoint(offset), finger, prop.up, "support", .5f);
            }
        }
        Right?.Close(id == "fists" ? "fists" : gripping && id != "bow" ? id : drawing ? "draw" : "relax");
        if (showShield && shield && upper && lower && left && Left != null)
        {
            if (block)
            {
                Vector3 centre = Reach(upper.position + frame.forward*.442f + frame.right*.057f - Vector3.up*.123f,
                    frame.forward,frame.right,"shield",.5f);
                shield.transform.SetPositionAndRotation(centre,frame.rotation * Quaternion.Euler(0,-14,4));
            }
            else
            {
                // Sighted guns still need the support hand. Keep the shield
                // alongside the forearm, below the line of the barrel.
                Vector3 tucked = Vector3.Lerp(lower.position,left.position,.37f) - frame.right*.126f - Vector3.up*.19f;
                shield.transform.SetPositionAndRotation(tucked,frame.rotation * Quaternion.Euler(12,-68,15));
            }
        }
        Left?.Close(showShield && block ? "shield" : gripping && id == "bow" ? "bow" : gripping && id == "pistol" ? "brace" : support ? "support"
            : carrying && !belt ? "lantern" : id == "fists" ? "fists" : "relax");

        if (!lamp || !carrying) return;
        if (beltLoop && beltLoop.activeSelf != belt) beltLoop.SetActive(belt);
        if (belt)
        {
            var at = BeltPosition(out var turn);
            lamp.transform.SetPositionAndRotation(at, turn);
            return;
        }
        Vector3 f = Vector3.ProjectOnPlane(frame.forward, Vector3.up).normalized;
        Vector3 grip;
        float drop = GripHeight;
        if (upper && lower && Left != null)
        {
            // Palm down, with the knuckle row parallel to the crossbar.
            var point = upper.position - frame.right * .259f + f * .335f - Vector3.up * .263f;
            grip = Reach(point, f, Vector3.down, "lantern", .42f);
        }
        else
        {
            grip = left.position + f * .05f - frame.right * .018f;
            drop = ExplorerModel.LampDrop;
        }
        lamp.transform.SetPositionAndRotation(grip - Vector3.up * drop, Quaternion.LookRotation(f, Vector3.up));
    }

    Vector3 Reach(Vector3 point, Vector3 finger, Vector3 palm, string pose, float elbow)
    {
        Vector3 wrist = Left.WristFor(point, finger, palm, pose);
        FirstPersonArms.Reach(upper, lower, left, wrist, Vector3.down - frame.right * elbow);
        Left.Aim(finger, palm);
        return point + (left.position - wrist);
    }
}
