#if PYRAMID_QA
using System.Collections;
using UnityEngine;

// Observe the actual sampled skeleton after animation and IK, in each wrist's
// own space. These checks work with the lower detail meshes too.
public partial class GameController
{
    Vector3[] HandJoints(bool left, bool body = false)
    {
        return HandJointsOf(body ? Player.Acting.transform : Player.Arms.transform, left);
    }

    static Vector3[] HandJointsOf(Transform root, bool left)
    {
        string suffix = left ? "_l" : "_r";
        var bones = root.GetComponentsInChildren<Transform>(true);
        Transform Bone(string name) => System.Array.Find(bones,
            b => b.name == name + suffix || b.name.EndsWith(":" + name + suffix));
        var wrist = Bone("hand");
        var joints = new Vector3[15];
        int i = 0;
        foreach (string digit in new[] { "index", "middle", "ring", "pinky", "thumb" })
            for (int j = 1; j <= 3; ++j)
            {
                var p = wrist.InverseTransformPoint(Bone(digit + "_0" + j).position);
                joints[i++] = new Vector3(left ? -p.x : p.x, p.y, p.z);
            }
        return joints;
    }

    static bool SameHand(Vector3[] a, Vector3[] b, float tolerance = .001f)
    {
        for (int i = 0; i < a.Length; ++i)
            if (!(Vector3.Distance(a[i], b[i]) < tolerance)) return false;
        return true;
    }

    void CheckFist(Vector3[] hand)
    {
        // The thumb must cross over the curled fingers. The four middle joints
        // should remain distinct and on the palm side of the hand.
        Vector3 across = (hand[0] - hand[9]).normalized;
        Vector3 palm = Vector3.Cross(hand[0] + hand[9], across).normalized;
        Require(Vector3.Dot(hand[14] - hand[0], palm) > .035f &&
            Vector3.Distance(hand[14], hand[1]) < .055f, "Thumb opposed and outside the fist");
        float pad = Vector3.Distance(hand[14], hand[2]);
        Require(pad > .012f && pad < .021f, "Thumb rests against the curled index finger");
        for (int i = 0; i < 12; i += 3)
        {
            Require(Vector3.Dot(hand[i + 1] - hand[i], palm) > .018f, "Knuckle flexes into palm " + i);
            float bend = Vector3.Angle(hand[i + 1] - hand[i], hand[i + 2] - hand[i + 1]);
            Require(bend > 60 && bend < 112, "Middle joint does not double back " + i);
            if (i > 0)
            {
                float spacing = Vector3.Dot(hand[i - 1] - hand[i + 2], across);
                Require(spacing > .012f && spacing < .025f, "Curled fingers gather without crossing " + i);
            }
        }
    }

    IEnumerator CheckPartnerHands(bool host)
    {
        bool look = PlayerController.LookEnabled, hide = Hud.Hidden;
        Hud.Hidden = true;
        PlayerController.LookEnabled = false;
        Player.TeleportTo(View.playerStart + Vector3.forward * (host ? .10f : 2.4f));
        Player.transform.rotation = Quaternion.Euler(0, host ? 0 : 180, 0);
        Player.Pitch = 12;
        var equipment = (State.weapon, State.lampOn);
        bool addLamp = !State.Has("lamp");
        bool addBlade = !State.weapons.Contains("khopesh");
        if (addLamp) State.inventory.Add("lamp");
        if (addBlade) State.weapons.Add("khopesh");
        for (int pass = 0; pass < 2; ++pass)
        {
            string item = pass == 0 ? "khopesh" : "fists";
            bool lit = pass == 0;
            State.weapon = item;
            State.lampOn = lit;
            yield return Await(() => Coop.Partner && Coop.Partner.Shows(item, lit), "Partner has " + item);
            yield return new WaitForSecondsRealtime(1.1f);
            yield return new WaitForEndOfFrame();
            var remote = Coop.Partner.transform;
            Require(Coop.Partner.Upright, "Partner is standing after revival");
            Require(SameHand(HandJoints(false, true), HandJointsOf(remote, false)), "Partner matches right hand with " + item);
            Require(SameHand(HandJoints(true, true), HandJointsOf(remote, true)), "Partner matches lamp hand with " + item);
            Require(Coop.Partner.Shows(item, lit), "Partner displays equipment and light for " + item);
            if (!host) ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(RunOptions.DataRoot, "partner-" + item + ".png"));
            yield return new WaitForSecondsRealtime(.5f);
            Signal("pose" + pass);
            yield return SignalFromPeer("pose" + pass);
        }
        (State.weapon, State.lampOn) = equipment;
        if (addBlade) State.weapons.Remove("khopesh");
        if (addLamp) State.inventory.Remove("lamp");
        PlayerController.LookEnabled = look;
        Hud.Hidden = hide;
    }

    IEnumerator CheckHands()
    {
        yield return new WaitForEndOfFrame();
        Require(Player.Arms && Player.Acting && State.weapon == "fists", "Both explorer rigs present");
        var right = HandJoints(false);
        CheckFist(right);
        Require(SameHand(right, HandJoints(true), .002f), "Mirrored bare hands");
        Require(SameHand(right, HandJoints(false, true)) && SameHand(right, HandJoints(true, true), .002f),
            "Body and first-person fists agree");
        var empty = new GameObject("Empty hand fixture");
        var missing = new Fingers(empty, true);
        missing.Close("fists");
        Require(!missing.Directions(out _, out _) && empty.transform.rotation == Quaternion.identity, "Missing rig ignored");
        Destroy(empty);
        yield return new WaitForSecondsRealtime(.3f);
        yield return new WaitForEndOfFrame();
        Require(SameHand(right, HandJoints(false, true)), "No drift across idle animation");
        yield return CheckPunch(false);
        Player.ToggleView();
        yield return CheckPunch(true);
        Player.ToggleView();
        yield return new WaitForEndOfFrame();
    }

    IEnumerator CheckPunch(bool heavy)
    {
        var cameraHand = Player.Arms.GetComponent<CharacterAnimation>().Bone("hand_r");
        var shoulder = Player.Acting.Bone("upperarm_r");
        var wrist = Player.Acting.Bone("hand_r");
        Transform eye = Player.view.transform;
        var ready = eye.InverseTransformPoint(cameraHand.position);
        var endOfFrame = new WaitForEndOfFrame();
        // Exercise the same press/release path as a click or a controller trigger.
        float start = Time.time;
        float previousHit = Player.PunchContact;
        // Even a slow first frame must see the button down once.
        PlayerController.AttackUntil = start + 1f;
        do { yield return endOfFrame; } while (heavy && Time.time < start + .48f);
        bool held = Player.PunchHeld;
        PlayerController.AttackUntil = 0;
        float released = Time.time;
        float maxExtension = 0, maxForward = -1, peakAt = 0;
        Vector3 peakHand = ready;
        bool extended = false;
        while (Time.time < released + .82f)
        {
            yield return endOfFrame;
            var hand = eye.InverseTransformPoint(cameraHand.position);
            float forward = Vector3.Dot(wrist.position - shoulder.position, Player.transform.forward);
            maxForward = Mathf.Max(maxForward, forward);
            if (Player.PunchExtension > maxExtension)
            {
                maxExtension = Player.PunchExtension;
                peakHand = hand;
                peakAt = Time.time - released;
            }
            float contact = Player.PunchContact;
            if (extended || contact <= previousHit || Time.time < contact - .04f || Time.time > contact + .09f) continue;
            if (forward < .40f) continue;
            if (!Player.ThirdPerson && (hand.x > ready.x - .10f || hand.y < ready.y + .10f || hand.z < ready.z + .10f)) continue;
            extended = true;
            CheckFist(HandJoints(false, Player.ThirdPerson));
            ReviewFrame(heavy ? "punch-heavy" : "punch-quick");
        }
        Debug.Log($"[Punch] wantedHeavy={heavy} held={held} hold={released-start:F3} hit={Player.PunchContact-released:F3} " +
            $"actualHeavy={Player.PunchHeavy} peak={maxExtension:F3} at {peakAt:F3} arm={maxForward:F3} " +
            $"ready={ready:F3} peakHand={peakHand:F3} delta={peakHand-ready:F3}");
        Require(held && Player.PunchHeavy == heavy, "Punch hold and release select the expected gesture");
        Require(extended, heavy ? "Third person heavy punch at contact" : "First person jab at contact");
        Require(Vector3.Dot(wrist.position - shoulder.position, Player.transform.forward) < .36f,
            "Body arm recovers after the punch");
        if (!Player.ThirdPerson)
            Require(Vector3.Distance(ready, eye.InverseTransformPoint(cameraHand.position)) < .01f, "Jab returns to guard");
    }
}
#endif
