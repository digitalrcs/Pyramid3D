// Poses the explorer's MPFB skeleton in palm coordinates. The FBX has a curved
// bind pose, uneven knuckles and mirrored hands. A curl added to a sampled idle
// frame folds some of those joints twice. Instead author absolute segment
// directions, preserving roll from the skin bind matrices.
using System.Collections.Generic;
using UnityEngine;

public sealed class Fingers
{
    public static bool Enabled = true;
    public static float LeftSign = -1f;
    static readonly string[] Names = { "index", "middle", "ring", "pinky", "thumb" };
    readonly Transform hand;
    readonly Transform[] bones = new Transform[15];
    readonly Quaternion[] bind = new Quaternion[15], pose = new Quaternion[15];
    readonly Vector3[] line = new Vector3[15];
    readonly bool left, ok;
    readonly Vector3 forward, normal, across;
    readonly Quaternion frame;
    string lastPose;

    // From the base of the palm, along the hand, out of the palm, towards the thumb.
    // The centre of the knuckle row is 20 mm to the thumb side of the wrist.
    const float Side = .020f;
    public static readonly Vector3 Handle = new Vector3(.031f, .095f, .019f);
    // On the right wrist the Y axis of a held model runs along the knuckles.
    public static readonly Quaternion HandleTurn = Quaternion.LookRotation(
        new Vector3(.237f,.939f,-.249f), new Vector3(-.735f,.341f,.586f));

    public Fingers(GameObject model, bool leftHand)
    {
        left = leftHand;
        string suffix = leftHand ? "_l" : "_r";
        var lookup = new Dictionary<string, Transform>();
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            lookup[t.name.Substring(t.name.LastIndexOf(':') + 1)] = t;
        if (!lookup.TryGetValue("hand" + suffix, out hand)) return;
        for (int i = 0; i < bones.Length; ++i)
            if (!lookup.TryGetValue(Names[i / 3] + "_0" + (i % 3 + 1) + suffix, out bones[i])) return;

        // All LODs share the skeleton. A lower detail mesh can omit distal bones.
        foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!skin.sharedMesh) continue;
            var joint = skin.bones;
            int wrist = System.Array.IndexOf(joint, hand);
            if (wrist < 0) continue;
            var matrices = skin.sharedMesh.bindposes;
            if (matrices.Length != joint.Length) continue;
            int count = 0;
            for (int i = 0; i < bones.Length; ++i)
            {
                int b = System.Array.IndexOf(joint, bones[i]);
                if (b < 0) break;
                bind[i] = (matrices[wrist] * matrices[b].inverse).rotation;
                count++;
            }
            if (count == bones.Length) { ok = true; break; }
        }
        if (!ok) return;
        for (int i = 0; i < bones.Length; ++i)
        {
            // MPFB's last phalanx has no exported child. Its axis is local Y.
            line[i] = bind[i] * (i % 3 == 2 ? Vector3.up : bones[i + 1].localPosition.normalized);
        }
        across = (bones[0].localPosition - bones[9].localPosition).normalized;
        Vector3 middle = bones[0].localPosition + bones[3].localPosition + bones[6].localPosition + bones[9].localPosition;
        forward = Vector3.ProjectOnPlane(middle, across).normalized;
        normal = Vector3.Cross(forward, across).normalized * (left ? -1 : 1);
        if (normal.sqrMagnitude < .9f) { ok = false; return; }
        frame = Quaternion.Inverse(Quaternion.LookRotation(forward, normal));
    }

    public Vector3 ThumbSide => ok ? hand.rotation * across : Vector3.zero;
    public bool Directions(out Vector3 finger, out Vector3 palm)
    {
        finger = ok ? hand.rotation * forward : Vector3.zero;
        palm = ok ? hand.rotation * normal * (left ? -LeftSign : 1f) : Vector3.zero;
        return ok;
    }

    public void Aim(Vector3 finger, Vector3 palm)
    {
        if (ok && Vector3.Cross(finger, palm).sqrMagnitude > 1e-6f)
            hand.rotation = Quaternion.LookRotation(finger, palm * (left ? -LeftSign : 1f)) * frame;
    }

    public Vector3 WristFor(Vector3 centre, Vector3 finger, Vector3 palm, string holds)
    {
        finger.Normalize();
        palm = Vector3.ProjectOnPlane(palm, finger).normalized;
        Vector3 thumb = Vector3.Cross(palm, finger) * (left ? LeftSign : 1);
        float reach = holds == "round" ? .083f : holds == "lantern" ? .088f : .092f;
        float depth = holds == "round" ? .021f : holds == "lantern" ? .025f : .038f;
        return centre - finger * reach - palm * depth - thumb * Side;
    }

    // The bend values are absolute angles measured in the plane of this finger,
    // not three additive rotations. Separate the digits when supporting a bowl.
    void Curl(int digit, float spread, float knuckle, float middle, float tip)
    {
        Vector3 flat = forward;
        Vector3 hinge = Vector3.Cross(flat, normal);
        Quaternion parent = Quaternion.identity;
        for (int j = 0; j < 3; ++j)
        {
            int i = digit * 3 + j;
            float angle = j == 0 ? knuckle : j == 1 ? middle : tip;
            Quaternion straight = Quaternion.FromToRotation(line[i], flat) * bind[i];
            // Most of the sideways movement is at the knuckle. Avoid
            // reversing the splay as the second joint passes 90 degrees.
            Quaternion curl = Quaternion.AngleAxis(angle, hinge);
            Vector3 axis = curl * flat;
            float lateral = spread * (j == 0 ? 1f : j == 1 ? .29f : .12f);
            Quaternion bent = Quaternion.FromToRotation(axis, axis + across * lateral) * curl * straight;
            pose[i] = Quaternion.Inverse(parent) * bent;
            parent = bent;
        }
    }

    // Opposition is at the base. The two short segments curl over the index
    // towards the middle finger, with the pad outside the curled fingers.
    void Thumb(Vector3 first, Vector3 second, Vector3 last)
    {
        Quaternion parent = Quaternion.identity;
        for (int i = 12; i < 15; ++i)
        {
            Vector3 p = i == 12 ? first : i == 13 ? second : last;
            Vector3 goal = across * p.x + forward * p.y + normal * p.z;
            Quaternion bent = Quaternion.FromToRotation(line[i], goal) * bind[i];
            pose[i] = Quaternion.Inverse(parent) * bent;
            parent = bent;
        }
    }

    void MakePose(string holds)
    {
        switch (holds)
        {
            case "fists":
                Curl(0,-.345f, 85, 177, 233);
                Curl(1, .046f, 89, 182, 239);
                Curl(2, .16f, 89, 185, 239);
                Curl(3, .39f, 92, 182, 226);
                Thumb(new(.58f,.40f,.706f), new(-.22f,.82f,.52f), new(-.96f,.25f,-.07f));
                break;
            case "lantern":
                Curl(0,-.095f, 59,138,202);
                Curl(1, .000f, 64,151,211);
                Curl(2, .045f, 67,151,213);
                Curl(3, .135f, 68,149,207);
                Thumb(new(.61f,.40f,.68f), new(.02f,.82f,.58f), new(-.53f,.82f,-.21f));
                break;
            case "round": // Oil lamp resting on the palm.
                Curl(0, .23f,  8, 32, 48);
                Curl(1, .06f,  7, 33, 54);
                Curl(2,-.06f, 11, 39, 56);
                Curl(3,-.27f, 18, 45, 60);
                Thumb(new(.78f,.50f,.36f), new(.64f,.58f,.51f), new(.2f,.80f,.55f));
                break;
            case "flask": case "scarabbomb": case "ibisfeed":
                Curl(0, .15f, 18, 41, 59);
                Curl(1, .05f, 19, 44, 65);
                Curl(2,-.07f, 24, 48, 69);
                Curl(3,-.21f, 31, 56, 71);
                Thumb(new(.77f,.12f,.62f), new(.53f,.42f,.73f), new(.01f,.69f,.72f));
                break;
            case "brace":
                // Wrap the support hand around the firing knuckles. Keep
                // both thumbs off the hammer and alongside the cylinder.
                Curl(0,-.04f, 34, 79, 111);
                Curl(1,-.015f, 38, 87, 123);
                Curl(2,.005f, 41, 93, 127);
                Curl(3,.041f, 45, 99, 134);
                Thumb(new(.59f,.76f,.23f), new(.16f,.97f,.16f), new(-.17f,.98f,.08f));
                break;
            case "support":
                Curl(0, .12f, 23, 64, 91);
                Curl(1, .04f, 27, 73, 103);
                Curl(2,-.03f, 32, 77, 107);
                Curl(3,-.11f, 35, 82, 105);
                Thumb(new(.78f,.39f,.49f), new(.59f,.53f,.61f), new(.18f,.81f,.55f));
                break;
            case "draw":
                Curl(0,-.045f, 27, 102, 144);
                Curl(1, .000f, 34, 111, 151);
                Curl(2, .020f, 41, 118, 162);
                Curl(3, .075f, 59, 134, 174);
                Thumb(new(.51f,.50f,.7f), new(.07f,.92f,.39f), new(-.33f,.91f,-.22f));
                break;
            case "shotgun":
                Curl(0, .04f, 13, 36, 54);
                Curl(1, .01f, 36, 105, 150);
                Curl(2,-.01f, 38, 109, 150);
                Curl(3, .03f, 44, 103, 141);
                Thumb(new(.78f,.23f,.59f), new(.46f,.38f,.80f), new(.10f,.68f,.73f));
                break;
            case "pistol":
                Curl(0,.31f, 14, 59, 111);
                Curl(1,-.008f, 49, 117, 173);
                Curl(2, .052f, 48, 114, 165);
                Curl(3, .155f, 48, 110, 158);
                Thumb(new(.59f,.44f,.66f), new(.11f,.8f,.59f), new(-.26f,.94f,.21f));
                break;
            case "relax":
                Curl(0, .16f, 17, 32, 42);
                Curl(1, .05f, 20, 41, 53);
                Curl(2,-.05f, 25, 50, 61);
                Curl(3,-.14f, 32, 56, 69);
                Thumb(new(.62f,.47f,.63f), new(.35f,.81f,.48f), new(.04f,.95f,.29f));
                break;
            default:
                Curl(0,-.17f, 40, 103, 147);
                Curl(1,-.01f, 40, 113, 160);
                Curl(2, .06f, 43, 113, 157);
                Curl(3, .215f, 46, 107, 145);
                Thumb(new(.59f,.37f,.71f), new(.13f,.57f,.81f), new(-.65f,.72f,.23f));
                break;
        }
    }

    // Legacy animation samples every frame. A different held object changes the
    // cached pose, but wrist movement and breathing need no new calculations.
    public void Close(string holds)
    {
        if (!ok || !hand || !Enabled || string.IsNullOrEmpty(holds)) return;
        if (lastPose != holds) { MakePose(holds); lastPose = holds; }
        for (int i = 0; i < bones.Length; ++i) bones[i].localRotation = pose[i];
    }

    public string Describe()
    {
        if (!ok) return "No matching skinned hand";
        string result = (left ? "Left" : "Right") + " " + lastPose + " (thumb side, reach, palm) mm";
        for (int i = 0; i < bones.Length; ++i)
        {
            if (i % 3 == 0) result += " | " + Names[i / 3];
            Vector3 p = hand.InverseTransformPoint(bones[i].position) * 1000;
            result += " " + new Vector3(Vector3.Dot(p, across), Vector3.Dot(p, forward), Vector3.Dot(p, normal)).ToString("F0");
        }
        return result;
    }
}
