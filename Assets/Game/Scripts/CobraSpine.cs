using UnityEngine;

// The neck stays attached to the controller. The ground coil follows in world
// space, so a turn changes the head's direction before it reaches the tail.
internal sealed class CobraSpine
{
    const int Count = 33;
    readonly Transform root;
    readonly Transform[] joint = new Transform[Count];
    readonly Vector3[] bind = new Vector3[Count], trail = new Vector3[Count], pose = new Vector3[Count];
    readonly Quaternion[] rotation = new Quaternion[Count];
    readonly float[] length = new float[Count];
    float distance, motion, stopped;
    bool ready;

    internal CobraSpine(Transform model)
    {
        root = model;
        var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
        if (!skin) return;
        foreach (var bone in skin.bones)
        {
            if (!bone) continue;
            string name = bone.name;
            if (name.StartsWith("Spine") && int.TryParse(name.Substring(5), out int i) && i >= 0 && i < Count)
                joint[i] = bone;
        }

        for (int i = 0; i < Count; ++i)
        {
            if (!joint[i]) return;
            bind[i] = root.InverseTransformPoint(joint[i].position);
            rotation[i] = Quaternion.Inverse(root.rotation) * joint[i].rotation;
            if (i > 0) length[i] = Flat(joint[i].position - joint[i - 1].position).magnitude;
        }
        // The straightened body extends well beyond the imported resting bounds.
        var anchor = skin.rootBone ? skin.rootBone : skin.transform;
        var bounds = skin.localBounds;
        for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
                bounds.Encapsulate(anchor.InverseTransformPoint(root.TransformPoint(new Vector3(i * 3.5f, 0, j * 3.5f))));
        skin.localBounds = bounds;
        Reset();
        ready = true;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    void Reset()
    {
        motion = stopped = distance = 0;
        for (int i = 0; i < Count; ++i) trail[i] = root.TransformPoint(bind[i]);
    }

    internal Vector3 Anchor => bind[0];

    internal void Move()
    {
        if (!ready) return;
        Vector3 start = root.TransformPoint(bind[0]);
        Vector3 delta = Flat(start - trail[0]);
        float travel = delta.magnitude;
        // Teleports, respawns and level placement should never draw a stretched tail.
        if (travel > .82f || Mathf.Abs(start.y - trail[0].y) > .6f)
        {
            Reset();
            travel = 0f;
        }

        float dt = Time.deltaTime;
        float speed = travel / Mathf.Max(.001f, dt);
        stopped = speed < .10f ? stopped + dt : 0f;
        motion = Mathf.MoveTowards(motion, Mathf.Clamp01(speed / 1.6f), dt * 5f);
        distance += travel;
        // Substep long frames. Each joint follows the last position of the
        // preceding link, always keeping its measured length.
        int steps = Mathf.Max(1, Mathf.CeilToInt(travel / .044f));
        Vector3 origin = trail[0];
        for (int step = 1; step <= steps; step++)
        {
            trail[0] = Vector3.Lerp(origin, start, (float)step / steps);
            for (int i = 1; i < Count; i++)
            {
                Vector3 dir = Flat(trail[i] - trail[i-1]);
                Vector3 home = Flat(root.TransformDirection(bind[i] - bind[i-1]));
                if (dir.sqrMagnitude < .000001f) dir = home;
                dir.Normalize();
                if (stopped > .21f)
                {
                    // Curl from the base outward after coming to rest.
                    float rate = Mathf.Clamp01((stopped - .21f - i * .014f) * 4f);
                    dir = Vector3.RotateTowards(dir, home.normalized, 4f * rate * dt / steps, 0f);
                }
                trail[i] = trail[i-1] + dir * length[i];
            }
        }

        pose[0] = start;
        float arc = 0f;
        for (int i = 1; i < Count; i++)
        {
            arc += length[i];
            Vector3 dir = Flat(trail[i] - trail[i-1]);
            // A travelling lateral wave, driven by distance, slows naturally
            // at a stop. Bend each link instead of lengthening the skin.
            float turn = motion * Mathf.Clamp01(arc * 3.2f) * 30f * Mathf.Sin(distance * 5.9f - arc * 5.1f);
            pose[i] = pose[i-1] + Quaternion.AngleAxis(turn, Vector3.up) * dir;
            pose[i].y = root.TransformPoint(bind[i]).y;
        }

        for (int i = 1; i < Count; i++)
        {
            int end = Mathf.Min(i+1, Count-1);
            Vector3 rest = Flat(root.TransformDirection(bind[end]-bind[i-1]));
            Vector3 tangent = Flat(pose[end]-pose[i-1]);
            float yaw = Vector3.SignedAngle(rest, tangent, Vector3.up);
            joint[i].SetPositionAndRotation(pose[i], Quaternion.AngleAxis(yaw, Vector3.up) * root.rotation * rotation[i]);
        }
    }
}
