// ExplorerModel.cs
// Version 2.15: the realistic Oklahoma Smith. One place that spawns the explorer for
// the player (third person), the co-op partner and the intro film.
//
// anim_explorer.fbx is a MakeHuman (CC0) man in khaki, rigged with the game-engine
// skeleton (hand_r, hand_l ...) and animated with the Quaternius Universal Animation
// Library (CC0) moves, renamed to the game's clip names (idle, walk, attack_light ...).
// See ArtSource/explorer/README.md for how it is built.
//
// It carries four levels of detail. The graphics preset decides the finest one used:
//   Ultra, High   LOD0 (about 200k triangles) close up, then LOD1..3 with distance
//   Medium        starts at LOD1 (about 50k)
//   Low           starts at LOD2 (about 15k)
// If the file is missing, the older hand-built model (anim_oklahoma.fbx) is used.

using UnityEngine;

public static class ExplorerModel
{
    // True for the realistic model, false for the older one.
    public static bool IsRealistic(GameObject model) => model != null && model.name.EndsWith("anim_explorer");

    public static GameObject Spawn(Transform parent, Vector3 position, float scale = 1f, float yaw = 0f)
    {
        GameObject model = Models.Spawn("anim_explorer", parent, position, scale, yaw);
        if (model != null) { ApplyDetail(model); return model; }
        model = Models.Spawn("anim_oklahoma", parent, position, scale, yaw);
        if (model != null) model.transform.localScale = new Vector3(-scale, scale, scale);   // The old rig's weapon hand is on its left.
        return model;
    }

    // The bone that holds the weapon (and the bow hand).
    public static Transform RightHand(CharacterAnimation acting, GameObject model) =>
        acting == null ? null : IsRealistic(model) ? acting.Bone("hand_r") : acting.Bone("hand.R");

    public static Transform LeftHand(CharacterAnimation acting, GameObject model) =>
        acting == null ? null : IsRealistic(model) ? acting.Bone("hand_l") : acting.Bone("hand.L");

    // Places a held weapon in the fist, for either model.
    // Version 2.17: every weapon has its own grip (Grips below), so guns point forward out of
    // the fist and each blade, haft and bow sits where the hand closes on it. The same grip
    // places the first-person hands on the weapon (FirstPersonArms.cs), so both views agree.
    public static void Grip(GameObject held, GameObject model, string weaponId)
    {
        if (IsRealistic(model))
        {
            GripFor(weaponId, out Vector3 position, out Vector3 angles);
            held.transform.localPosition = position;
            held.transform.localRotation = Quaternion.Euler(angles);
        }
        else
        {
            held.transform.localPosition = new Vector3(-0.04f, 0.126f, 0.01f);
            held.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            if (weaponId == "spear") held.transform.localPosition += held.transform.localRotation * Vector3.forward * -0.5f;
        }
    }

    // The grip of each weapon: where the weapon's origin sits in the hand bone's space
    // (metres) and how it is turned (degrees). hand_r's fingers run along its Y axis.
    // Blades are modelled pointing up their own Y axis; guns with the barrel along their Z
    // axis. Tune in the game with the console: "grip X Y Z AX AY AZ" sets the weapon in hand
    // and prints the line to paste here.
    public static readonly System.Collections.Generic.Dictionary<string, Vector3[]> Grips = new System.Collections.Generic.Dictionary<string, Vector3[]>
    {
        // Measured from the model (console "gripinfo"): hand_r's X points out of the palm, Y
        // along the fingers and Z out through the thumb. A haft runs through the fist along Z;
        // a gun's barrel follows the aiming hand's forward and its top the hand's up.
        // Blades, heads and the spear rise up and forward from the hanging hand (idle pose),
        // a little out from the thigh. Checked from the front and side in the game.
        { "khopesh",    new[] { new Vector3(0.03f, 0.08f, 0f), new Vector3(-65f, 40f, 93f) } },
        { "spear",      new[] { new Vector3(0.03f, 0.08f, 0f), new Vector3(-65f, 40f, 93f) } },
        { "axe",        new[] { new Vector3(0.03f, 0.08f, 0f), new Vector3(-65f, 40f, 93f) } },
        { "mace",       new[] { new Vector3(0.03f, 0.08f, 0f), new Vector3(-65f, 40f, 93f) } },
        { "bow",        new[] { new Vector3(0.03f, 0.08f, 0f), new Vector3(0f, 90f, 0f) } },     // Left hand: limbs upright.
        { "flask",      new[] { new Vector3(0.09f, 0.07f, 0f), new Vector3(0f, 0f, 0f) } },          // Sits in the cupped palm.
        { "dynamite",   new[] { new Vector3(0.035f, 0.08f, 0f), new Vector3(90f, 0f, 0f) } },
        { "scarabbomb", new[] { new Vector3(0.06f, 0.08f, 0f), new Vector3(0f, 0f, 90f) } },
        { "pistol",     new[] { new Vector3(0.035f, 0.075f, 0f), new Vector3(-69f, 164f, -6f) } },
        { "shotgun",    new[] { new Vector3(0.045f, 0.169f, -0.034f), new Vector3(-69f, 164f, -6f) } },
        { "rifle",      new[] { new Vector3(0.046f, 0.178f, -0.037f), new Vector3(-69f, 164f, -6f) } },
    };

    public static void GripFor(string weaponId, out Vector3 position, out Vector3 angles)
    {
        if (!Grips.TryGetValue(weaponId, out Vector3[] grip)) grip = Grips["khopesh"];
        position = grip[0];
        angles = grip[1];
    }

    // Where the left hand steadies a long gun, in the gun's own space (barrel along +Z).
    public static readonly System.Collections.Generic.Dictionary<string, Vector3> SupportGrips = new System.Collections.Generic.Dictionary<string, Vector3>
    {
        { "shotgun", new Vector3(0f, 0.02f, 0.18f) },
        { "rifle",   new Vector3(0f, 0.02f, 0.22f) },
    };

    // How far below the left hand the carried lamp hangs (third person), in metres.
    public static float LampDrop = 0.15f;

    // Developer console commands for checking the model (DevConsole passes on any it does not know):
    //   thirdperson            switch between first and third person
    //   act CLIP               play one of the explorer's moves (act walk, act attack_heavy ...)
    //   spin DEGREES           turn the model alone, to see his face from the third-person camera
    //   grip X Y Z AX AY AZ    move the weapon in hand (metres, degrees) in both views; prints
    //                          the line for Grips above
    //   support X Y Z          where the left hand steadies the shotgun or rifle (gun space)
    //   lampgrip METRES        how far below the left hand the lamp hangs
    //   walk SECONDS           walk straight ahead (to watch the walk, in a mirror too)
    // Returns the reply to print, or null if the command is not one of these.
    public static string Command(string command, string rest)
    {
        PlayerController player = GameController.Instance != null ? GameController.Instance.Player : null;
        if (player == null) return null;
        // The third-person explorer (the first-person arms are a second copy under the camera,
        // and GetComponentInChildren would find those first).
        CharacterAnimation acting = player.Acting;
        string[] n = rest.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        float F(int i) => i < n.Length && float.TryParse(n[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 0f;
        switch (command)
        {
            case "thirdperson": player.ToggleView(); return player.ThirdPerson ? "Third person." : "First person.";
            case "act":
                if (acting == null || !acting.Has(rest)) return "No move called " + rest + ".";
                acting.Play(rest, 0.1f, 1f, false);
                return "Playing " + rest + ".";
            case "spin":
                if (acting == null) return "No model.";
                acting.transform.localEulerAngles = new Vector3(0, F(0), 0);
                return "Model turned " + F(0) + " degrees.";
            case "grip":
            {
                string id = GameController.Instance.State.weapon;
                Vector3 position = new Vector3(F(0), F(1), F(2)), angles = new Vector3(F(3), F(4), F(5));
                Grips[id] = new[] { position, angles };
                foreach (Transform hand in new[] { acting != null ? acting.Bone("hand_r") : null, acting != null ? acting.Bone("hand_l") : null })
                    if (hand != null)
                        foreach (Transform held in hand)
                            if (HeldId(held.name) == id) { held.localPosition = position; held.localRotation = Quaternion.Euler(angles); }
                string line = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{{ \"{0}\", new[] {{ new Vector3({1}f, {2}f, {3}f), new Vector3({4}f, {5}f, {6}f) }} }},", id, position.x, position.y, position.z, angles.x, angles.y, angles.z);
                Debug.Log("Grip: " + line);
                return line;
            }
            case "support":
            {
                string id = GameController.Instance.State.weapon;
                SupportGrips[id] = new Vector3(F(0), F(1), F(2));
                return "Support grip for " + id + ": " + SupportGrips[id].ToString("F3") + ".";
            }
            case "lampgrip":
                LampDrop = F(0);
                return "Lamp hangs " + LampDrop.ToString("F2") + " m below the hand.";
            // Version 2.17: first-person tuning (metres from the eye: right, up, forward).
            case "fphold": PlayerController.MeleeRest = new Vector3(F(0), F(1), F(2)); return "Melee rest " + PlayerController.MeleeRest.ToString("F3") + ".";
            case "fpgun":
                if (GameController.Instance.State.weapon == "pistol") PlayerController.PistolHold = new Vector3(F(0), F(1), F(2));
                else PlayerController.LongGunHold = new Vector3(F(0), F(1), F(2));
                return "Gun hold " + new Vector3(F(0), F(1), F(2)).ToString("F3") + ".";
            case "fpbody":
                FirstPersonArms.BodyOffset = new Vector3(F(0), F(1), F(2));
                if (player.Arms != null) player.Arms.transform.localPosition = FirstPersonArms.BodyOffset;
                return "First-person body at " + FirstPersonArms.BodyOffset.ToString("F3") + ".";
            case "fingers": Fingers.Enabled = !Fingers.Enabled; return "Finger grip " + (Fingers.Enabled ? "on." : "off (as animated).");
            case "leftpalm": Fingers.LeftSign = -Fingers.LeftSign; return "Left palm sign " + Fingers.LeftSign + ".";
            case "flag": GameController.Instance.ApplyRemoteFlag(rest); return "Flag " + rest + " set.";   // For checks: "flag west-open" polishes the level 3 mirror.
            case "thumbinfo": { string t = (player.FingersRight?.Describe() ?? "") + "\n" + (player.FingersLeft?.Describe() ?? ""); Debug.Log("[Thumb] " + t); return t; }
            case "draw": PlayerController.AttackUntil = Time.time + (F(0) > 0f ? F(0) : 2f); return "Drawing.";
            case "bowinfo": { string t = player.BowInfo(); Debug.Log("[Bow] " + t); return t; }
            case "bowaim": PlayerController.BowFinger = new Vector3(F(0), F(1), F(2)); PlayerController.BowPalm = new Vector3(F(3), F(4), F(5)); return "Bow hand finger " + PlayerController.BowFinger + " palm " + PlayerController.BowPalm + ".";
            case "bowturn": PlayerController.BowModelAngles = new Vector3(F(0), F(1), F(2)); player.TurnBowModel(); return "Bow turned " + PlayerController.BowModelAngles + ".";
            case "walk": PlayerController.WalkUntil = Time.time + (F(0) > 0f ? F(0) : 2f); return "Walking forward.";
            case "tpcam": PlayerController.CameraBack = F(0) > 0f ? F(0) : 3f; return "Third-person camera " + PlayerController.CameraBack.ToString("F1") + " m back.";
            case "fpreach": FirstPersonArms.ShoulderReach = F(0); return "Shoulders " + F(0).ToString("F2") + " m forward.";
            case "fplamp": PlayerController.FirstPersonLampHold = new Vector3(F(0), F(1), F(2)); return "Lamp hold " + PlayerController.FirstPersonLampHold.ToString("F3") + ".";
            case "gripinfo":
            {
                // The right hand's axes in the explorer's own space, and the first-person
                // shoulder in eye space: what the grips are worked out from.
                string info = "";
                Transform hand = acting != null ? acting.Bone("hand_r") : null;
                if (hand != null)
                {
                    Transform body = acting.transform;
                    info += string.Format(System.Globalization.CultureInfo.InvariantCulture, "hand_r x {0} y {1} z {2} at {3}. ",
                        body.InverseTransformDirection(hand.right).ToString("F2"), body.InverseTransformDirection(hand.up).ToString("F2"),
                        body.InverseTransformDirection(hand.forward).ToString("F2"), body.InverseTransformPoint(hand.position).ToString("F2"));
                    Transform finger = acting.Bone("middle_01_r");
                    if (finger != null) info += "middle finger at " + body.InverseTransformPoint(finger.position).ToString("F3") + ". ";
                }
                if (player.Arms != null)
                {
                    CharacterAnimation arms = player.Arms.GetComponent<CharacterAnimation>();
                    Transform eye = player.view.transform;
                    foreach (string bone in new[] { "upperarm_r", "lowerarm_r", "hand_r", "upperarm_l" })
                    {
                        Transform b = arms != null ? arms.Bone(bone) : null;
                        if (b != null) info += "fp " + bone + " " + eye.InverseTransformPoint(b.position).ToString("F3") + ". ";
                    }
                }
                Debug.Log("[Grip] " + info);
                return info;
            }
        }
        return null;
    }

    // Version 2.17: which way a bow model's string lies along its own z axis (+1 or -1), from
    // where its limbs and string sit compared with its grip (the model's origin).
    public static float BowStringSign(GameObject bow)
    {
        Bounds all = new Bounds(bow.transform.position, Vector3.zero);
        foreach (Renderer part in bow.GetComponentsInChildren<Renderer>(true)) all.Encapsulate(part.bounds);
        return bow.transform.InverseTransformPoint(all.center).z >= 0f ? 1f : -1f;
    }

    // Version 2.17: the bow in the left fist, as an archer holds it. The riser runs through the
    // fist the way the fingers wrap (so they close round it, and it stands upright when the arm
    // is raised), the thumb end up, and the string toward the archer, back along the forearm.
    // Before, the bow lay along the fingers, the hand on it backwards.
    public static void HoldBow(GameObject bow, Fingers hand)
    {
        if (bow == null || hand == null || !hand.Directions(out Vector3 finger, out Vector3 palm)) return;
        Vector3 riser = Vector3.Cross(finger, palm).normalized;
        if (Vector3.Dot(riser, hand.ThumbSide) < 0f) riser = -riser;
        Vector3 toArcher = -finger;
        float sign = BowStringSign(bow);
        Transform wrist = bow.transform.parent;
        bow.transform.rotation = Quaternion.LookRotation(toArcher * sign, riser);
        bow.transform.position = wrist.position + finger * 0.075f + palm * 0.035f;   // In the middle of the palm.
    }

    // The weapon id of a held model, from its name ("Model weapon_rifle" -> "rifle").
    static string HeldId(string modelName)
    {
        if (modelName.EndsWith("bronze khopesh")) return "khopesh";
        if (modelName.EndsWith("Model shotgun")) return "shotgun";
        if (modelName.EndsWith("scarab bomb")) return "scarabbomb";
        foreach (WeaponInfo weapon in Weapons.All)
            if (!string.IsNullOrEmpty(weapon.model) && modelName.EndsWith(weapon.model)) return weapon.id;
        return "";
    }

    // Chooses the finest level of detail the graphics preset allows.
    public static void ApplyDetail(GameObject model)
    {
        LODGroup group = model.GetComponentInChildren<LODGroup>();
        if (group == null) return;
        int preset = Settings.Current != null ? Settings.Current.preset : 2;
        int finest = preset == 0 ? 2 : preset == 1 ? 1 : 0;      // Low, Medium, High/Ultra/Custom.
        LOD[] lods = group.GetLODs();
        if (finest <= 0 || lods.Length <= finest) return;
        // Hide the finer meshes and let the coarser ones cover the same distances.
        for (int i = 0; i < finest; i++)
            foreach (Renderer r in lods[i].renderers) if (r != null) r.gameObject.SetActive(false);
        LOD[] kept = new LOD[lods.Length - finest];
        for (int i = 0; i < kept.Length; i++)
        {
            kept[i] = lods[i + finest];
            kept[i].screenRelativeTransitionHeight = lods[i].screenRelativeTransitionHeight;
        }
        group.SetLODs(kept);
        group.RecalculateBounds();
    }
}

// Version 2.17: fingers that close around what the hand holds.
// The animations do not know what is in the hand, so after them each finger is set back to
// its straight rest pose and bent at every joint around one shared axis (across the knuckles),
// toward the palm. All four fingers bend the same way, so they stay side by side and never
// cross; the bend is just enough to wrap the handle's thickness. The thumb closes a little.
public class Fingers
{
    public static bool Enabled = true;          // Console "fingers" turns it off, to compare.
    public static float LeftSign = -1f;         // The left hand is the mirror image (console "leftpalm" flips it, to check).
    static readonly string[] Names = { "index", "middle", "ring", "pinky", "thumb" };
    readonly Transform hand;
    readonly bool left;
    readonly Transform[][] joints = new Transform[5][];
    readonly Quaternion[][] rest = new Quaternion[5][];
    readonly bool ok;
    // Version 2.17: the thumb's own hinges. Its middle and end joints bend about an axis worked
    // out at rest from where they are (the line of the thumb, and the way toward the middle of
    // the palm), kept in each bone's own space so it turns with the thumb.
    readonly Vector3[] thumbHinge = new Vector3[3];
    Transform thumbTip;

    // Call straight after the model is spawned, before any animation has moved the fingers.
    public Fingers(GameObject model, bool leftHand)
    {
        left = leftHand;
        string side = leftHand ? "_l" : "_r";
        var bones = new System.Collections.Generic.Dictionary<string, Transform>();
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
        {
            int colon = t.name.LastIndexOf(':');
            bones[colon >= 0 ? t.name.Substring(colon + 1) : t.name] = t;
        }
        bones.TryGetValue("hand" + side, out hand);
        ok = hand != null;
        for (int f = 0; f < 5 && ok; f++)
        {
            joints[f] = new Transform[3];
            rest[f] = new Quaternion[3];
            for (int j = 0; j < 3; j++)
            {
                if (!bones.TryGetValue(Names[f] + "_0" + (j + 1) + side, out joints[f][j])) { ok = false; break; }
                rest[f][j] = joints[f][j].localRotation;
            }
        }
        if (!ok) return;
        thumbTip = joints[4][2].childCount > 0 ? joints[4][2].GetChild(0) : null;
        // Flexing, a thumb joint moves the tip across the palm toward its middle (between the
        // wrist and the middle knuckle). That fixes the hinge: across the thumb's line.
        Vector3 palmMiddle = (hand.position + joints[1][0].position) * 0.5f;
        for (int j = 1; j < 3; j++)
        {
            Vector3 line = (ThumbPoint(j + 1) - joints[4][j].position).normalized;
            Vector3 toward = Vector3.ProjectOnPlane(palmMiddle - joints[4][j].position, line).normalized;
            Vector3 axis = Vector3.Cross(line, toward).normalized;   // Turning about it carries the line toward the palm.
            thumbHinge[j] = Quaternion.Inverse(joints[4][j].rotation) * axis;
        }
    }

    // Points along the thumb: 0-2 its joints, 3 its tip (the end bone, or one more segment).
    Vector3 ThumbPoint(int i)
    {
        if (i < 3) return joints[4][i].position;
        if (thumbTip != null) return thumbTip.position;
        return joints[4][2].position + (joints[4][2].position - joints[4][1].position) * 0.9f;
    }

    // Where the thumb tip goes, and how far its middle and end joints bend (degrees, toward the
    // palm only), for what is held. Worked out after the fingers have closed.
    void ThumbGoal(string holds, Vector3 finger, Vector3 palm, out Vector3 goal, out float middle, out float end)
    {
        Vector3 index1 = joints[0][0].position, index2 = joints[0][1].position, middle2 = joints[1][1].position;
        switch (holds)
        {
            case "fists":       // Folded across the middle of the curled fingers, outside the fist.
                goal = (index2 + middle2) * 0.5f + palm * 0.02f; middle = 25f; end = 30f; break;
            case "pistol": case "rifle": case "shotgun":   // Along the side of the grip, pointing forward.
                goal = index1 + finger * 0.035f + palm * 0.03f; middle = 10f; end = 10f; break;
            case "flask": case "scarabbomb": case "round":  // Spread on the side of the cup.
                goal = index1 + finger * 0.02f + palm * 0.055f; middle = 10f; end = 12f; break;
            case "support":     // Under a barrel: lying along its far side.
                goal = index1 + finger * 0.03f + palm * 0.045f; middle = 8f; end = 10f; break;
            case "draw":        // Pinching the string against the index finger.
                goal = index2 + palm * 0.01f; middle = 15f; end = 20f; break;
            default:            // A haft, a grip, the lamp or the bow: round the handle, over the fingers.
                goal = middle2 + palm * 0.025f; middle = 20f; end = 25f; break;
        }
    }

    // Bends the thumb for what is held: the end joints on their own hinges (never backward),
    // then the base swings the whole thumb across toward its goal (opposition).
    void CloseThumb(string holds, Vector3 finger, Vector3 palm)
    {
        for (int j = 0; j < 3; j++) joints[4][j].localRotation = rest[4][j];
        ThumbGoal(holds, finger, palm, out Vector3 goal, out float middle, out float end);
        joints[4][1].rotation = joints[4][1].rotation * Quaternion.AngleAxis(middle, thumbHinge[1]);
        joints[4][2].rotation = joints[4][2].rotation * Quaternion.AngleAxis(end, thumbHinge[2]);
        Vector3 basePoint = joints[4][0].position;
        Vector3 now = ThumbPoint(3) - basePoint, want = goal - basePoint;
        Quaternion swing = Quaternion.FromToRotation(now, want);
        swing.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f) angle -= 360f;
        joints[4][0].rotation = Quaternion.AngleAxis(Mathf.Clamp(angle, -70f, 70f), axis) * joints[4][0].rotation;
    }

    // Where the thumb is, seen from the wrist (to tell the hand's top from its bottom).
    public Vector3 ThumbSide => ok ? joints[4][0].position - hand.position : Vector3.zero;

    // For checks (console "thumbinfo"): the thumb at rest, in the hand's own space.
    public string Describe()
    {
        if (!ok) return "no hand";
        Quaternion[] now = new Quaternion[3];
        for (int j = 0; j < 3; j++) { now[j] = joints[4][j].localRotation; joints[4][j].localRotation = rest[4][j]; }
        string F(Vector3 v) => v.ToString("F3");
        Vector3 P(Transform t) => hand.InverseTransformPoint(t.position);
        Vector3 D(Vector3 d) => hand.InverseTransformDirection(d);
        Directions(out Vector3 finger, out Vector3 palm);
        string text = (left ? "LEFT" : "RIGHT") + " finger " + F(D(finger)) + " palm " + F(D(palm));
        for (int j = 0; j < 3; j++)
            text += " | thumb_0" + (j + 1) + " at " + F(P(joints[4][j])) + " x " + F(D(joints[4][j].right)) + " y " + F(D(joints[4][j].up)) + " z " + F(D(joints[4][j].forward));
        if (joints[4][2].childCount > 0) text += " | tip " + joints[4][2].GetChild(0).name + " at " + F(P(joints[4][2].GetChild(0)));
        text += " | index_01 " + F(P(joints[0][0])) + " index_02 " + F(P(joints[0][1])) + " middle_01 " + F(P(joints[1][0])) + " middle_02 " + F(P(joints[1][1])) + " pinky_01 " + F(P(joints[3][0]));
        for (int j = 0; j < 3; j++) joints[4][j].localRotation = now[j];
        return text;
    }

    // How far each joint bends (degrees) for what is held: knuckle, middle, tip; the thumb;
    // and the index finger's share (less on a trigger).
    public static void Shape(string holds, out Vector3 bend, out Vector3 thumb, out float index)
    {
        index = 1f;
        switch (holds)
        {
            case "fists": bend = new Vector3(90, 110, 85); thumb = new Vector3(50, 50, 35); break;   // Thumb folded over the fingers.
            case "pistol": case "rifle": case "shotgun": bend = new Vector3(55, 65, 35); thumb = new Vector3(15, 25, 20); index = 0.45f; break;
            case "flask": case "scarabbomb": case "round": bend = new Vector3(30, 35, 25); thumb = new Vector3(10, 15, 10); break;   // Round: cupped.
            case "support": bend = new Vector3(35, 40, 25); thumb = new Vector3(10, 15, 10); break;                     // Under a barrel.
            case "draw": bend = new Vector3(45, 55, 35); thumb = new Vector3(25, 30, 20); break;                        // Drawing the bowstring.
            default: bend = new Vector3(60, 70, 40); thumb = new Vector3(15, 25, 20); break;                             // A haft, grip or lamp handle.
        }
    }

    // The hand's own directions now: along the fingers, and out of the palm.
    public bool Directions(out Vector3 finger, out Vector3 palm)
    {
        finger = palm = Vector3.zero;
        if (!ok) return false;
        finger = (joints[1][0].position - hand.position).normalized;
        Vector3 across = (joints[0][0].position - joints[3][0].position).normalized;
        palm = Vector3.Cross(finger, across).normalized * (left ? LeftSign : 1f);
        return true;
    }

    // Turns the hand so its fingers point along fingerWant and its palm faces palmWant.
    public void Aim(Vector3 fingerWant, Vector3 palmWant)
    {
        if (!Directions(out Vector3 finger, out Vector3 palm)) return;
        hand.rotation = Quaternion.FromToRotation(finger, fingerWant) * hand.rotation;
        Directions(out finger, out palm);
        Vector3 from = Vector3.ProjectOnPlane(palm, finger), to = Vector3.ProjectOnPlane(palmWant, finger);
        if (from.sqrMagnitude > 1e-6f && to.sqrMagnitude > 1e-6f) hand.rotation = Quaternion.FromToRotation(from, to) * hand.rotation;
    }

    // Where the wrist goes so the middle of the palm rests on "point", touching it.
    public static Vector3 WristFor(Vector3 point, Vector3 fingerWant, Vector3 palmWant) => point - fingerWant.normalized * 0.075f - palmWant.normalized * 0.035f;

    // Closes the hand for what it holds; null leaves the animated fingers alone.
    public void Close(string holds)
    {
        if (!ok || !Enabled || string.IsNullOrEmpty(holds)) return;
        Shape(holds, out Vector3 bend, out Vector3 thumbBend, out float index);
        // The palm faces along finger x across (pinky to index); mirrored for the left hand.
        Directions(out Vector3 finger, out Vector3 palm);
        Vector3 axis = Vector3.Cross(finger, palm).normalized;   // Turning about this moves a finger toward the palm.
        for (int f = 0; f < 4; f++)
        {
            float share = f == 0 ? index : 1f;
            for (int j = 0; j < 3; j++) joints[f][j].localRotation = rest[f][j];
            for (int j = 0; j < 3; j++) joints[f][j].rotation = Quaternion.AngleAxis(bend[j] * share, axis) * joints[f][j].rotation;
        }
        CloseThumb(holds, finger, palm);   // Version 2.17: the thumb has its own joints (it bent like a finger before).
    }
}
