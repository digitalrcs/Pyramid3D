// FirstPersonArms.cs
// Version 2.17: Oklahoma's own arms and hands in first person, holding the weapon and the
// lamp. A second copy of the explorer model (ExplorerModel.cs) rides with the camera; its
// head and legs are folded away, and after each animation frame both arms are bent by a
// simple two-bone reach ("inverse kinematics") so that:
//   - the right hand closes on the weapon at the same grip used in third person
//     (ExplorerModel.Grips), so both views agree;
//   - the left hand holds the lamp, or steadies the shotgun under the barrel,
//     holds the bow, or the shield while blocking.
// If the model is missing, nothing is shown and the weapons float as before.

using UnityEngine;

public class FirstPersonArms : MonoBehaviour
{
    // Where the model stands relative to the camera (its eyes are about 1.62 m up).
    public static Vector3 BodyOffset = new Vector3(0f, -1.6f, -0.14f);
    // The shoulders are brought this far forward (metres) so the arms reach what the hands
    // hold; moving the whole body instead puts the shirt collar in front of the eye.
    public static float ShoulderReach = 0.15f;

    CharacterAnimation acting;
    Transform upperR, lowerR, handR, upperL, lowerL, handL;
    Transform clavicleR, clavicleL;
    Vector3 clavicleRestR, clavicleRestL;
    Fingers fingersR, fingersL;
    Renderer[] parts;
    bool showing = true;
    public string Describe() => "Camera " + fingersR?.Describe() + "\nCamera " + fingersL?.Describe();
    Camera view;
    internal Vector3 GripCorrection { get; private set; }

    public static FirstPersonArms Build(Camera camera)
    {
        GameObject model = ExplorerModel.Spawn(camera.transform, BodyOffset);
        if (model == null || !ExplorerModel.IsRealistic(model)) { if (model != null) Destroy(model); return null; }
        Fingers right = new Fingers(model, false), left = new Fingers(model, true);   // Before the animation moves them.
        model.name = "First-person arms";
        CharacterAnimation acting = CharacterAnimation.Attach(model);
        if (acting == null) { Destroy(model); return null; }
        FirstPersonArms arms = model.AddComponent<FirstPersonArms>();
        arms.acting = acting;
        arms.view = camera;
        arms.fingersR = right; arms.fingersL = left;
        arms.upperR = acting.Bone("upperarm_r"); arms.lowerR = acting.Bone("lowerarm_r"); arms.handR = acting.Bone("hand_r");
        arms.upperL = acting.Bone("upperarm_l"); arms.lowerL = acting.Bone("lowerarm_l"); arms.handL = acting.Bone("hand_l");
        if (arms.upperR == null || arms.lowerR == null || arms.handR == null) { Destroy(model); return null; }
        arms.clavicleR = acting.Bone("clavicle_r"); arms.clavicleL = acting.Bone("clavicle_l");
        if (arms.clavicleR != null) arms.clavicleRestR = arms.clavicleR.localPosition;
        if (arms.clavicleL != null) arms.clavicleRestL = arms.clavicleL.localPosition;

        // Fold away what the camera must not see from inside: the head and the legs.
        foreach (string bone in new[] { "head", "neck_01", "thigh_l", "thigh_r" })
        {
            Transform part = acting.Bone(bone);
            if (part != null) part.localScale = Vector3.zero;
        }
        arms.parts = model.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer part in arms.parts)
        {
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            part.renderingLayerMask = Atmosphere.HeldLayer;          // Lit by the gentle hand light, like the weapons.
            if (part is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
        }
        // Version 2.17: the arms stand still in the first frame of the idle pose. The idle's
        // breathing moved the shoulders, so the hand slid in and out along a still weapon.
        acting.Loop("idle", 0f, 0f);
        return arms;
    }

    public void Show(bool visible)
    {
        if (showing == visible) return;
        showing = visible;
        foreach (Renderer part in parts) part.enabled = visible;
    }

    // Called by PlayerController.LateUpdate, after the animation has posed the bones.
    // right / left: the targets for each hand (null leaves that arm as animated).
    // rightHolds / leftHolds: what each hand closes on (see Fingers.MakePose), or null.
    // leftAim: which way the left fingers point and the palm faces (null: as the arm lands).
    public void Pose(Transform weapon, string weaponId, Vector3? rightTarget, Vector3? leftTarget, Quaternion? leftRotation, string rightHolds, string leftHolds,
        (Vector3 finger, Vector3 palm)? leftAim = null, float extension = 0f, bool heavyPunch = false)
    {
        Vector3 down = -view.transform.up, side = view.transform.right;
        // Shoulders forward (from their rest place each frame, so it never adds up).
        if (clavicleR != null)
        {
            clavicleR.localPosition = clavicleRestR;
            // Roll the shoulder into the blow. The rig is already close to
            // full reach at guard, so a farther wrist target alone falls short.
            float drive = (heavyPunch ? .16f : .12f) * extension;
            clavicleR.position += view.transform.forward * (ShoulderReach + drive)
                                - side * (.04f * extension);
        }
        if (clavicleL != null) { clavicleL.localPosition = clavicleRestL; clavicleL.position += view.transform.forward * ShoulderReach; }
        if (weapon != null)
        {
            // The hand goes where the weapon's grip puts it: invert the grip (weapon in hand).
            ExplorerModel.GripFor(weaponId, out Vector3 gripPosition, out Vector3 gripAngles, weapon.lossyScale.y);
            Quaternion handRotation = weapon.rotation * Quaternion.Inverse(Quaternion.Euler(gripAngles));
            Vector3 handPosition = weapon.position - handRotation * gripPosition;
            Reach(upperR, lowerR, handR, handPosition, down + side * 0.6f);
            handR.rotation = handRotation;
            // Version 2.17: if the arm falls short (a lunge, a kick), the weapon comes back to the
            // hand rather than floating ahead of it: hand and weapon move as one.
            Vector3 gap = handR.position - handPosition;
            if (gap.sqrMagnitude > 0.000001f)
            {
                (weapon.parent != null ? weapon.parent : weapon).position += gap;
                if (leftTarget.HasValue && leftHolds is "support" or "brace") leftTarget = leftTarget.Value + gap;   // The left hand stays under the barrel.
            }
        }
        else if (rightTarget.HasValue)
        {
            Reach(upperR, lowerR, handR, rightTarget.Value, down + side * 0.6f);
            if (rightHolds == "fists")
            {
                // Turn the knuckles forward and line up the wrist with the
                // forearm as the elbow straightens. Preserve the resting fist.
                Vector3 ready = view.transform.forward - side * .42f - down * .62f;
                Vector3 forearm = (handR.position - lowerR.position).normalized;
                fingersR.Aim(Vector3.Lerp(ready, forearm, extension), down - side * (.40f - .32f * extension));
            }
        }

        GripCorrection = Vector3.zero;
        if (leftTarget.HasValue && upperL != null && lowerL != null && handL != null)
        {
            if (leftAim.HasValue && fingersL != null)
            {
                // The palm rests on the point (under a barrel, round the bow, under the lamp).
                Vector3 wrist = fingersL.WristFor(leftTarget.Value, leftAim.Value.finger, leftAim.Value.palm, leftHolds);
                Reach(upperL, lowerL, handL, wrist, down - side * 0.6f);
                GripCorrection = handL.position - wrist;
                fingersL.Aim(leftAim.Value.finger, leftAim.Value.palm);
            }
            else
            {
                Reach(upperL, lowerL, handL, leftTarget.Value, down - side * 0.6f);
                if (leftRotation.HasValue) handL.rotation = leftRotation.Value;
                else if (leftHolds == "fists")
                    fingersL.Aim(view.transform.forward + side * .42f - down * .62f, side * .40f + down);
            }
        }
        fingersR?.Close(rightHolds);
        if (leftTarget.HasValue) fingersL?.Close(leftHolds);
#if PYRAMID_QA
        Review();
#endif
    }

#if PYRAMID_QA
    // Inspect the posed skin without moving the player, wrist or held object.
    // study r 90 20  = right palm, elevated 20 degrees. "study off" restores play.
    Camera detail;
    bool detailLeft;
    float azimuth, elevation;

    internal void Study(string command)
    {
        if (command == "off")
        {
            if (detail != null) detail.enabled = false;
            view.enabled = true;
            return;
        }
        string[] parts = command.Split(' ');
        if (parts.Length != 3 || !int.TryParse(parts[1], out int angle) || !int.TryParse(parts[2], out int tilt)) return;
        detailLeft = parts[0] == "l";
        azimuth = angle * Mathf.Deg2Rad;
        elevation = Mathf.Clamp(tilt, -85, 85) * Mathf.Deg2Rad;
        if (!detail)
        {
            detail = new GameObject("Hand camera").AddComponent<Camera>();
            detail.transform.SetParent(view.transform, false);
            detail.CopyFrom(view);
            detail.cullingMask = 1 << PlayerController.CarriedLayer;
            detail.nearClipPlane = .02f;
            detail.fieldOfView = 36f;
            Atmosphere.SetUpCamera(detail);
        }
        view.enabled = false;
        detail.enabled = true;
    }

    void Review()
    {
        if (!detail || !detail.enabled) return;
        var fingers = detailLeft ? fingersL : fingersR;
        var wrist = detailLeft ? handL : handR;
        if (!fingers.Directions(out Vector3 along, out Vector3 palm)) return;
        Vector3 up = fingers.ThumbSide;
        Vector3 focus = wrist.position + along * .084f + palm * .028f + up * .02f;
        Vector3 towards = along * Mathf.Cos(azimuth) + palm * Mathf.Sin(azimuth);
        Vector3 offset = (towards * Mathf.Cos(elevation) + up * Mathf.Sin(elevation)) * .376f;
        detail.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset, up));
    }
#endif

    // Bends a shoulder-elbow-wrist chain so the wrist reaches the target, with the elbow
    // pointing toward "bend". Works whatever way the model's bones are oriented, because it
    // only turns each bone from where it points now to where it should point.
    public static void Reach(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 bend)
    {
        Vector3 shoulder = upper.position;
        float upperLength = Vector3.Distance(shoulder, lower.position);
        float lowerLength = Vector3.Distance(lower.position, hand.position);
        Vector3 toTarget = target - shoulder;
        float distance = Mathf.Clamp(toTarget.magnitude, 0.05f, (upperLength + lowerLength) * 0.999f);
        Vector3 direction = toTarget.normalized;
        // Law of cosines: the angle at the shoulder between the target line and the upper arm.
        float cosShoulder = Mathf.Clamp((upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2f * upperLength * distance), -1f, 1f);
        Vector3 bendDirection = Vector3.ProjectOnPlane(bend, direction).normalized;
        if (bendDirection.sqrMagnitude < 0.001f) bendDirection = Vector3.down;
        Vector3 elbow = shoulder + direction * (upperLength * cosShoulder) + bendDirection * (upperLength * Mathf.Sqrt(1f - cosShoulder * cosShoulder));
        upper.rotation = Quaternion.FromToRotation(lower.position - shoulder, elbow - shoulder) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, shoulder + direction * distance - lower.position) * lower.rotation;
    }
}
