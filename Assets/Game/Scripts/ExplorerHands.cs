using UnityEngine;

// Shared by the local body (including reflections) and the other explorer.
// Work in the wrist frame after Legacy animation has sampled this frame.
// No camera shake, inventory updates or network authority belongs here.
internal sealed class ExplorerHands
{
    internal const float GripHeight = .345f, FlameHeight = .135f;
    readonly GameObject model;
    readonly Transform frame, right, left, upper, lower, hip, thighL, thighR;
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
        Right = new Fingers(model, false);
        Left = new Fingers(model, true);
        upper = acting.Bone("upperarm_l");
        lower = acting.Bone("lowerarm_l");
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

    public void Pose(string id, GameObject held, GameObject lamp, bool carrying, bool block, bool drawing, bool fallen)
    {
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
        if (gripping && ExplorerModel.SupportGrips.TryGetValue(id, out Vector3 offset))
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
        Left?.Close(gripping && id == "bow" ? "bow" : support || gripping && id == "pistol" ? "support"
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
