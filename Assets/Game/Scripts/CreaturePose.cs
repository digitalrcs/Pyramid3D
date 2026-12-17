using UnityEngine;

// Direct children of the imported FBX keep their local joint origins. Bind
// once per animal. Nothing in a leg cycle should allocate or read object names.
internal sealed class CreaturePose
{
    readonly Transform[] legs, arms, fingers, neck;
    readonly Transform head, tail;
    readonly CobraSpine spine;
    readonly float phase;
    float stride, spread;

    internal CreaturePose(Transform rig, EnemyKind kind)
    {
        phase = Mathf.Repeat(rig.position.x * 1.7f + rig.position.z * 2.3f, Mathf.PI * 2f);
        if (kind == EnemyKind.Cobra)
        {
            spine = new CobraSpine(rig);
            neck = new Transform[6];
            for (int i = 1; i < neck.Length; ++i) neck[i] = rig.Find("Body" + i);
            head = rig.Find("Head");
            return;
        }

        bool beetle = kind == EnemyKind.Scarab;
        legs = new Transform[beetle ? 6 : 8];
        for (int i = 0; i < legs.Length; ++i) legs[i] = rig.Find("Leg" + i);
        arms = new Transform[2];
        if (!beetle)
        {
            tail = rig.Find("Tail");
            fingers = new Transform[2];
        }
        for (int i = 0; i < arms.Length; ++i)
        {
            string side = i == 0 ? "L" : "R";
            arms[i] = rig.Find((beetle ? "Wing" : "Claw") + side);
            if (beetle) continue;
            fingers[i] = rig.Find("Thumb" + side);
            if (fingers[i] && arms[i]) fingers[i].SetParent(arms[i], true);
        }
    }

    internal void Animate(bool walking, float cycle, float raise, bool preparing)
    {
        // Retain the attack's real wind-up and recovery time. The strike
        // happens once, just as the enemy switches back to pursuing.
        float ready = Mathf.Clamp01(raise);
        float release = preparing ? Mathf.SmoothStep(0f, 1f, (ready - .78f) / .22f) : ready;
        float pull = preparing ? Mathf.SmoothStep(0f, 1f, ready / .57f) * (1f - release) : 0f;
        if (neck != null)
        {
            spine.Move();
            float sway = Mathf.Sin(cycle * .62f + phase);
            for (int i = 1; i < neck.Length; i++)
                if (neck[i]) neck[i].localRotation = Quaternion.Euler(0, sway * i * (walking ? .85f : .5f), 0);
            if (head) head.localRotation = Quaternion.Euler(-12f * pull + 19f * release, 6f * sway, -2.8f * sway);
            return;
        }

        bool beetle = fingers == null;
        stride = Mathf.MoveTowards(stride, walking ? 1f : 0f, 10f * Time.deltaTime);
        float gait = cycle * (beetle ? 1.26f : 2.02f) + phase;
        float step = Mathf.Sin(gait) * stride;
        float lift = Mathf.Cos(gait) * stride;
        for (int i = 0; i < legs.Length; i++)
        {
            Transform leg = legs[i];
            if (!leg) continue;
            float side = Mathf.Sign(leg.localPosition.x);
            // Alternating tripods on a beetle, alternating groups of four
            // on a scorpion. Only the foot swinging forward lifts off the floor.
            float beat = (i % (legs.Length / 2) % 2 == 0 ? 1f : -1f) * side;
            float up = Mathf.Max(0, lift * beat);
            leg.localRotation = Quaternion.Euler(0, -side * beat * step * (beetle ? 21f : 15f),
                                                side * up * (beetle ? 13f : 8f));
        }
        if (beetle)
        {
            spread = Mathf.MoveTowards(spread, Mathf.Max(.33f * stride, ready), Time.deltaTime * 5f);
            float flap = spread * (20f + 17f * Mathf.Sin(Time.time * 52f + phase));
            foreach (var wing in arms)
                if (wing) wing.localRotation = Quaternion.Euler(0, -Mathf.Sign(wing.localPosition.x) * 85f * spread, 0)
                                             * Quaternion.Euler(flap, 0, 0);
            return;
        }

        float breathe = Mathf.Sin(cycle * .54f + phase);
        if (tail) tail.localRotation = Quaternion.Euler(2f * breathe - 17f * pull + 21f * release, 4f * breathe, 0);
        for (int i = 0; i < arms.Length; ++i)
        {
            Transform claw = arms[i];
            if (!claw) continue;
            float side = Mathf.Sign(claw.localPosition.x);
            claw.localRotation = Quaternion.Euler(-8f * pull - 3f * release, side * (2f * breathe + 8f * pull - 6f * release), 0);
            if (fingers[i]) fingers[i].localRotation = Quaternion.Euler(0, side * (2f * breathe - 10f * pull + 11f * release), 0);
        }
    }
}
