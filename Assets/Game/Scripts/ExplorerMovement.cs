using UnityEngine;

public partial class PlayerController
{
    internal const float StandingHeight = 1.80f, CrouchDrop = .49f;
    const float JumpVelocity = 4.56f;    // About 52 cm of lift. Locked crossings have full-height barriers.
    const float StickHold = .25f;
    readonly Collider[] ceilingHits = new Collider[12];
    bool stickDown, stickHeld, padJump, jumped;
    float crouch, jumpPose, stickStart;
    float requestUntil = float.NegativeInfinity, groundedUntil = float.NegativeInfinity;
    public bool Crouching => crouch > .001f;
    internal float EyeDrop => CrouchDrop * crouch;
    internal bool Jumping => jumped;
    public bool Aiming { get; private set; }

    // A quick stick click still changes camera. Holding the same button
    // lets the player duck without taking a thumb away from the sticks.
    void ReadPosture()
    {
        bool toggle = Controls.Pressed("View");
        var stick = Pad?.rightStickButton;
        if (stick == null || !stick.isPressed)
        {
            toggle |= stickDown && !stickHeld && stick != null && stick.wasReleasedThisFrame;
            stickDown = stickHeld = false;
        }
        else if (stick.wasPressedThisFrame && !WheelOpen)
        {
            stickDown = true;
            stickStart = Time.unscaledTime;
        }
        else if (stickDown && Time.unscaledTime - stickStart >= StickHold) stickHeld = true;
        if (toggle && !WheelOpen) ToggleView();
    }

    // One short buffer across a landing or the last step of a stair.
    // Consume the press on takeoff, never turn held Space into auto-jump.
    bool TryJump(bool gamepadJump)
    {
        float now = Time.time;
        if (body.isGrounded && !jumped) groundedUntil = now + .075f;
        if (WheelOpen || dodgeTimer > 0 || GameController.Instance.CommandLineOpen)
        {
            requestUntil = float.NegativeInfinity;
            return false;
        }
        if (gamepadJump || Controls.Pressed("Jump / swim up")) requestUntil = now + .12f;
        if (jumped || Crouching || now > requestUntil || now > groundedUntil) return false;
        requestUntil = groundedUntil = float.NegativeInfinity;
        return true;
    }

    void LandingReset()
    {
        requestUntil = groundedUntil = float.NegativeInfinity;
        jumped = false;
        jumpPose = 0;
    }

    bool CanStand()
    {
        // Check just the added head space. Keep the feet anchored, and
        // ignore the controller's own capsule, pickups and trigger volumes.
        float radius = body.radius;
        int count = Physics.OverlapCapsuleNonAlloc(
            transform.position + Vector3.up * (body.height - radius),
            transform.position + Vector3.up * (StandingHeight - radius),
            radius - .005f, ceilingHits, ~0, QueryTriggerInteraction.Ignore);
        if (count >= ceilingHits.Length) return false;
        for (int i=0; i<count; ++i)
            if (!ceilingHits[i].transform.IsChildOf(transform) && !IsPickup(ceilingHits[i])) return false;
        return true;
    }

    void SetCrouch(bool down)
    {
        if (!down && (!Crouching || !CanStand())) return;
        float next = Mathf.MoveTowards(crouch, down ? 1 : 0, Time.deltaTime * 6);
        if (next == crouch) return;
        crouch = next;
        float height = StandingHeight - EyeDrop;
        body.height = height;
        body.center = Vector3.up * (height * .5f);
    }
}

// Apply stance after sampling the walk cycle and before solving the hands.
// The original stride and foot orientation survive the change in hip height.
internal sealed class ExplorerStance
{
    readonly Transform root, hip, spine, neck;
    readonly Leg left, right;

    sealed class Leg
    {
        readonly Transform thigh, knee, ankle;
        readonly float side;
        Quaternion turn;
        Vector3 sole;

        public Leg(CharacterAnimation clips, string suffix, float side)
        {
            thigh = clips.Bone("thigh_" + suffix);
            knee = clips.Bone("calf_" + suffix);
            ankle = clips.Bone("foot_" + suffix);
            this.side = side;
        }

        public bool SaveFoot()
        {
            if (!thigh || !knee || !ankle) return false;
            sole = ankle.position;
            turn = ankle.rotation;
            return true;
        }

        public void Bend(Transform frame, float squat, float lift, float brace)
        {
            Vector3 sideward = frame.right * side;
            Vector3 goal = sole + sideward * (.062f * squat + .034f * brace)
                - frame.forward * ((.069f * squat + .053f * brace) * side + .075f * lift)
                + Vector3.up * ((side < 0 ? .205f : .105f) * lift);
            FirstPersonArms.Reach(thigh, knee, ankle, goal, frame.forward + sideward * (.14f + .36f*squat));
            ankle.rotation = Quaternion.AngleAxis(14 * lift, frame.right) * turn;
        }
    }

    internal ExplorerStance(Transform root, CharacterAnimation clips)
    {
        this.root = root;
        hip = clips.Bone("pelvis");
        spine = clips.Bone("spine_01");
        neck = clips.Bone("neck_01");
        left = new Leg(clips,"l",-1);
        right = new Leg(clips,"r",1);
    }

    internal void Apply(float crouch, float jump, float brace, float twist)
    {
        if (!hip || !spine || crouch + jump + brace <= 0 || !left.SaveFoot() || !right.SaveFoot()) return;
        // Preserve the animated feet through the turn, including on stairs.
        brace *= (1 - jump) * (1 - crouch);
        hip.position -= Vector3.up * (.45f * crouch + .055f * brace) + root.forward * (.16f * crouch - .04f * brace);
        float lean = 24 * crouch + 8 * jump + 7 * brace;
        Quaternion rotation = Quaternion.AngleAxis(twist,Vector3.up) * Quaternion.AngleAxis(lean,root.right);
        spine.rotation = rotation * spine.rotation;
        if (neck) neck.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(rotation),.76f) * neck.rotation;
        left.Bend(root, crouch, jump, brace);
        right.Bend(root, crouch, jump, brace);
    }
}
