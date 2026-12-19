using UnityEngine;

// Four poses on the same clock as the hit test. The sword travels through
// centre at contact, then decelerates on the far side of the stroke.
internal readonly struct BladeMotion
{
    readonly float load, strike, follow, guard;
    internal readonly float Extension;
    internal float Brace => Mathf.Clamp01(load + strike + follow + guard);
    internal float Twist => 17 * load - 18 * strike - 28 * follow + 8 * guard;

    internal BladeMotion(float age, bool heavy, float block)
    {
        float hit = PlayerController.MeleeContact(heavy);
        float end = PlayerController.MeleeDuration(heavy);
        float top = hit * (heavy ? .55f : .30f);
        float through = hit + (end - hit) * .35f;
        float wind = Mathf.SmoothStep(0, heavy ? 1 : .65f, age / top);
        float drive = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(top, hit, age));
        float cut = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(hit, through, age));
        float recover = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(through, end, age));
        guard = block;
        load = wind * (1 - drive) * (1 - guard);
        strike = drive * (1 - cut) * (1 - guard);
        follow = cut * (1 - recover) * (1 - guard);
        Extension = strike + .48f * follow;
    }

    internal void FirstPerson(Transform pivot, Vector3 rest)
    {
        // Move the hilt as well as the point. The first-person IK then
        // brings the elbow and fingers along the same arc.
        pivot.localPosition = rest + new Vector3(.105f, .16f, -.048f) * load
            + new Vector3(-.146f, .089f, .154f) * strike
            + new Vector3(-.332f, -.035f, .098f) * follow
            + new Vector3(-.055f, .137f, .084f) * guard;
        Quaternion swing = Quaternion.Euler(new Vector3(-34,28,-16) * load
            + new Vector3(44,11,23) * strike + new Vector3(78,-7,32) * follow);
        Quaternion across = Quaternion.Euler(9,-8,69) * Quaternion.Inverse(PlayerController.BladeRest);
        pivot.localRotation = Quaternion.Slerp(swing,across,guard);
    }

    internal void Arm(Transform body, Transform upper, Transform elbow, Transform hand, Transform prop)
    {
        Vector3 offset = new Vector3(.119f, -.298f, .277f)
            + new Vector3(.116f, .423f, -.095f) * load
            + new Vector3(-.252f, .261f, .31f) * strike
            + new Vector3(-.473f, .057f, .078f) * follow
            + new Vector3(-.015f,.263f,.163f) * guard;
        Quaternion turn = Quaternion.Euler(new Vector3(29,-16,-7)
            + new Vector3(-55,34,-19) * load
            + new Vector3(47,10,10) * strike
            + new Vector3(69,-33,24) * follow
            + new Vector3(-19,14,67) * guard);
        FirstPersonArms.Reach(upper, elbow, hand, upper.position + body.rotation * offset,
            body.right * (.8f + load) - Vector3.up);
        hand.rotation = body.rotation * turn * Quaternion.Inverse(prop.localRotation);
    }
}
