// IbisLife.cs
// Makes the sacred ibis look alive: it dips its head now and then, preens,
// and shifts its weight from leg to leg. It uses the named parts of the
// ibis_bird model (Neck, LegL, LegR) made by ArtSource/build_props_a.py.

using UnityEngine;

public class IbisLife : MonoBehaviour
{
    Transform neck, legLeft, legRight;
    Quaternion neckRest;
    float clock, nextDip = 2f;

    void Start()
    {
        foreach (Transform part in GetComponentsInChildren<Transform>())
        {
            if (part.name == "Neck") neck = part;
            if (part.name == "LegL") legLeft = part;
            if (part.name == "LegR") legRight = part;
        }
        if (neck != null) neckRest = neck.localRotation;
        clock = Random.Range(0f, 3f);
    }

    void Update()
    {
        clock += Time.deltaTime;
        if (neck != null)
        {
            // A slow look around, and every few seconds a dip toward the floor.
            float dip = 0f;
            float sinceDip = clock - nextDip;
            if (sinceDip > 0f) dip = Mathf.Sin(Mathf.Clamp01(sinceDip / 1.4f) * Mathf.PI) * 40f;
            if (sinceDip > 1.4f) nextDip = clock + Random.Range(3f, 6f);
            neck.localRotation = neckRest * Quaternion.Euler(dip, Mathf.Sin(clock * 0.7f) * 18f, 0);
        }
        float shift = Mathf.Sin(clock * 0.5f) * 3f;
        if (legLeft != null) legLeft.localRotation = Quaternion.Euler(shift, 0, 0);
        if (legRight != null) legRight.localRotation = Quaternion.Euler(-shift, 0, 0);
    }
}
