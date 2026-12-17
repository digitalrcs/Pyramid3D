using UnityEngine;

// Work in the bird's axes, independent of the FBX rotations baked into
// each limb. The beak and eye meshes turn together around the neck root.
public class IbisLife : MonoBehaviour
{
    Transform neck, left, right;
    Quaternion neckRest, leftRest, rightRest;
    Vector3 leftHip, rightHip;
    float age, stride, nextDip = 2f, walk, distance, peck, alert;
    bool companion;

    void Start()
    {
        foreach (Transform part in GetComponentsInChildren<Transform>())
        {
            if (part.name == "Neck") neck = part;
            if (part.name == "LegL") left = part;
            if (part.name == "LegR") right = part;
        }
        if (neck) neckRest = neck.localRotation;
        if (left) { leftRest = left.localRotation; leftHip = left.localPosition; }
        if (right) { rightRest = right.localRotation; rightHip = right.localPosition; }
    }

    internal void Motion(float movement, float bow, bool warn)
    {
        companion = true;
        distance += movement;
        peck = bow;
        alert = Mathf.MoveTowards(alert, warn ? 1 : 0, 5 * Time.deltaTime);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        age += dt;
        walk = Mathf.MoveTowards(walk, Mathf.Clamp01(distance / dt * .88f), 7 * dt);
        stride += Mathf.Min(distance, dt * 2.5f) * 8.65f;
        distance = 0;
        float swing = Mathf.Sin(stride) * walk;
        float idle = (1 - walk) * (1 - alert) * (1 - peck);
        float dip = Mathf.Sin(Mathf.Clamp01((age - nextDip) / 1.35f) * Mathf.PI) * 36f;
        if (age > nextDip + 1.35f) nextDip = age + 4f + Mathf.Sin(age * 1.7f);
        float glance = Mathf.Sin(age * .89f) * 20f * idle;
        float pitch = Mathf.Lerp(dip * idle + (9 + 6 * Mathf.Sin(stride * 2)) * walk - 9 * alert, 96, peck);
        if (neck) neck.localRotation = Quaternion.Euler(pitch, glance, 0) * neckRest;
        float shift = Mathf.Sin(age * .8f) * 2.4f * idle;
        Leg(left, leftRest, leftHip, swing, shift);
        Leg(right, rightRest, rightHip, -swing, -shift);
        if (companion)
            transform.localPosition = new Vector3(0, -.026f * swing * swing - .029f * peck, .075f * peck);
    }

    static void Leg(Transform leg, Quaternion rest, Vector3 hip, float swing, float shift)
    {
        if (!leg) return;
        leg.localRotation = Quaternion.Euler(-swing * 23f + shift, 0, 0) * rest;
        leg.localPosition = hip + Vector3.up * (.055f * Mathf.Max(0, swing));
    }
}
