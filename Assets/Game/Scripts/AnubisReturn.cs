using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Keep the guardian's own route through the colonnade. The return can then
// follow the same gaps even after his combat capsule has been switched off.
internal sealed class AnubisReturn
{
    readonly List<Vector3> trail = new(32);
    readonly RaycastHit[] hits = new RaycastHit[16];
    readonly Transform guardian;
    readonly CharacterAnimation actor;
    readonly float radius, height, stride;
    readonly Quaternion facing;
    readonly Vector3 centre;

    internal AnubisReturn(Transform root, CharacterAnimation actor, CharacterController body, float scale)
    {
        guardian = root;
        this.actor = actor;
        centre = root.position;
        facing = root.rotation;
        radius = body.radius - body.skinWidth;
        height = body.height;
        // The authored 1.4 second walk covers 0.74 metres per second at unit scale.
        stride = .74f * scale;
        trail.Add(centre);
    }

    static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

    // Measure just above the three walkable steps. Ignore the explorers
    // and moving enemies, but leave room for the full width of his shoulders.
    bool Clear(Vector3 from, Vector3 to)
    {
        var leg = Flat(to - from);
        if (leg.sqrMagnitude < .0001f) return true;
        var low = new Vector3(from.x, centre.y + radius, from.z);
        var high = low + Vector3.up * (height - 2 * radius - GrandHall.DaisHeight);
        int count = Physics.CapsuleCastNonAlloc(low, high, radius, leg.normalized, hits,
            leg.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == hits.Length) return false;
        for (int i = 0; i < count; i++)
            if (hits[i].collider is not CharacterController && !hits[i].rigidbody) return false;
        return true;
    }

    internal void Record()
    {
        var at = guardian.position;
        if (Flat(at - trail[^1]).sqrMagnitude < .09f) return;
        // Cut loops out of long fights and retain bends around walls.
        for (int i = 0; i < trail.Count - 1; ++i)
            if (Flat(at - trail[i]).sqrMagnitude < .16f)
            {
                trail.RemoveRange(i + 1, trail.Count - i - 1);
                return;
            }
        if (trail.Count > 1 && Clear(trail[^2], at)) trail[^1] = at;
        else trail.Add(at);
    }

    internal void Begin()
    {
        if (!actor) return;
        actor.Release(actor.Current); // Cancel a wind-up or a hit reaction.
        actor.Loop("idle", .16f);
    }

    // On the guest the host's snapshots also carry the turn at each corner.
    internal void Follow(Vector3 at, float yaw)
    {
        var delta = Flat(at - guardian.position);
        float t = 1 - Mathf.Exp(-13 * Time.deltaTime);
        guardian.SetPositionAndRotation(Vector3.Lerp(guardian.position, at, t),
            Quaternion.Slerp(guardian.rotation, Quaternion.Euler(0, yaw, 0), t));
        if (actor) actor.Loop("walk", .2f, Mathf.Clamp(delta.magnitude * 10 / stride, .8f, 1.9f));
    }

    internal IEnumerator Walk()
    {
        float speed = 0;
        for (int last = trail.Count - 1; last >= 0;)
        {
            // Take the shortest clear leg to a recorded point. The adjacent
            // footprint is the fallback for a very tight squeeze.
            int next = 0;
            while (next < last && !Clear(guardian.position, trail[next])) ++next;
            var goal = trail[next];
            last = next - 1;
            while (true)
            {
                var at = guardian.position;
                var delta = Flat(goal - at);
                if (delta.sqrMagnitude < .0001f) break;
                float dt = Time.deltaTime;
                var heading = Quaternion.LookRotation(delta);
                guardian.rotation = Quaternion.RotateTowards(guardian.rotation, heading, 185 * dt);
                float turn = Quaternion.Angle(guardian.rotation, heading);
                float pace = stride * 1.88f;
                if (next == 0) pace *= Mathf.Lerp(.38f, 1, Mathf.Clamp01(delta.magnitude / 1.15f));
                speed = Mathf.MoveTowards(speed, turn > 40 ? 0 : pace, 9f * dt);
                if (actor) actor.Loop("walk", .18f, Mathf.Max(.74f, speed / stride));
                if (turn <= 40)
                {
                    var p = Vector3.MoveTowards(at, at + delta, speed * dt);
                    // A direct leg can span the entire hall. Follow the
                    // actual risers instead of inclining across the floor.
                    if (FloorRoute.Ground(p, out var floor))
                        p.y = Mathf.MoveTowards(at.y, floor.y + .05f, 1.8f * dt);
                    guardian.position = p;
                }
                yield return null;
            }
        }
        // Plant both feet on the medallion and turn back to face the hall.
        while ((guardian.position - centre).sqrMagnitude > .0001f ||
               Quaternion.Angle(guardian.rotation, facing) > .1f)
        {
            float dt = Time.deltaTime;
            if (actor) actor.Loop("walk", .15f, .85f);
            guardian.SetPositionAndRotation(Vector3.MoveTowards(guardian.position, centre, 1.8f * dt),
                Quaternion.RotateTowards(guardian.rotation, facing, 185f * dt));
            yield return null;
        }
        guardian.SetPositionAndRotation(centre, facing);
    }
}
