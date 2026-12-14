using UnityEngine;

// Shared by the local body (including reflections) and the other explorer.
// Work in the wrist frame after Legacy animation has sampled this frame.
// No camera shake, inventory updates or network authority belongs here.
internal sealed class ExplorerHands
{
    readonly GameObject model;
    readonly Transform frame, right, left, upper, lower, hip;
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
    }

    // Fallback rigid model, without an armature.
    public ExplorerHands(Transform frame, Transform left, Transform hip)
    {
        this.frame = frame;
        this.left = left;
        this.hip = hip;
    }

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
        bool belt = Weapons.TwoHanded(id) || id == "pistol" || block || !left;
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
            : carrying && !belt ? "round" : id == "fists" ? "fists" : "relax");

        if (!lamp || !carrying) return;
        Vector3 f = frame.forward, r = frame.right;
        Vector3 spot;
        if (!belt && upper && lower && left && Left != null)
        {
            var point = upper.position - r * .09f + f * .423f - Vector3.up * .32f;
            spot = Reach(point, (f + r * .32f).normalized, Vector3.up, "round", .42f);
        }
        else if (belt && hip)
            spot = hip.position - r * .24f + Vector3.down * .12f + f * .05f;
        else
            spot = left ? left.position + Vector3.down * ExplorerModel.LampDrop - r * .12f + f * .06f
                        : frame.position + Vector3.up * 1.1f - r * .35f;
        lamp.transform.SetPositionAndRotation(spot, Quaternion.Euler(0, frame.eulerAngles.y, 0));
    }

    Vector3 Reach(Vector3 point, Vector3 finger, Vector3 palm, string pose, float elbow)
    {
        Vector3 wrist = Left.WristFor(point, finger, palm, pose);
        FirstPersonArms.Reach(upper, lower, left, wrist, Vector3.down - frame.right * elbow);
        Left.Aim(finger, palm);
        return point + (left.position - wrist);
    }
}
