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
            GripFor(weaponId, out Vector3 position, out Vector3 angles, weaponId == "scarabbomb" ? .5f : 1f);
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

    // The leather is 10 cm above the khopesh model's origin. Only that offset
    // scales with the prop. Hand length stays constant in both views.
    static readonly Vector3 KhopeshCentre = new Vector3(0, .102f, .012f);
    static readonly Vector3 PotCentre = new Vector3(0, .10f, 0);
    static Vector3[] InHand(Vector3 centre) => new[] { centre, Fingers.HandleTurn.eulerAngles };
    static Vector3[] Offset(Vector3 pivot, float tilt)
    {
        Quaternion turn = Fingers.HandleTurn * Quaternion.Euler(tilt, 0, 0);
        return new[] { Fingers.Handle - turn * pivot, turn.eulerAngles };
    }

    public static readonly System.Collections.Generic.Dictionary<string, Vector3[]> Grips = new System.Collections.Generic.Dictionary<string, Vector3[]>
    {
        { "khopesh", InHand(Fingers.Handle - Fingers.HandleTurn * KhopeshCentre) },
        { "spear", InHand(Fingers.Handle) }, { "axe", InHand(Fingers.Handle) },
        { "mace", InHand(Fingers.Handle) }, { "bow", InHand(Fingers.Handle) },
        { "flask", InHand(new Vector3(.056f,.092f,.054f)) },
        { "dynamite", InHand(Fingers.Handle) },
        { "scarabbomb", InHand(new Vector3(.056f,.092f,.054f) - Fingers.HandleTurn * PotCentre) },
        { "pistol",  Offset(new Vector3(0, .008f, .0025f), -17.5f) },
        { "shotgun", Offset(new Vector3(0, .012f, -.124f), -56f) },
        { "rifle",   Offset(new Vector3(0, .021f, -.124f), -56f) },
    };

    public static void GripFor(string weaponId, out Vector3 position, out Vector3 angles, float scale = 1f)
    {
        if (!Grips.TryGetValue(weaponId, out Vector3[] grip)) grip = Grips["khopesh"];
        position = grip[0];
        angles = grip[1];
        Vector3 pivot = weaponId == "khopesh" ? KhopeshCentre : weaponId == "scarabbomb" ? PotCentre : Vector3.zero;
        if (scale != 1f) position += Quaternion.Euler(angles) * pivot * (1f - scale);
    }

    // Where the left hand steadies a long gun, in the gun's own space (barrel along +Z).
    public static readonly System.Collections.Generic.Dictionary<string, Vector3> SupportGrips = new System.Collections.Generic.Dictionary<string, Vector3>
    {
        { "shotgun", new Vector3(0f, 0.02f, 0.18f) },
        { "rifle",   new Vector3(0f, 0.02f, 0.22f) },
    };

    // How far below the left hand the carried lamp hangs (third person), in metres.
    public static float LampDrop = ExplorerHands.GripHeight;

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
            case "thumbinfo":
            {
                string t = (player.FingersRight?.Describe() ?? "") + "\n" + (player.FingersLeft?.Describe() ?? "");
                Debug.Log("[Thumb] " + t + "\n" + player.Arms?.Describe());
                return t;
            }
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
        bow.transform.position = wrist.position + finger * .092f + palm * .038f + riser * .020f;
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
