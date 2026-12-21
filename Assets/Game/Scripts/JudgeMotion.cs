using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Only the living member of the court records a route. Retracing the path
// he actually walked keeps his return inside the aisles, even if lured away.
internal sealed class JudgeMotion
{
    readonly Transform seat, body;
    readonly CharacterAnimation actor;
    readonly List<Vector3> steps = new(64);

    internal JudgeMotion(Transform seat, Transform body, CharacterAnimation actor)
    {
        this.seat = seat;
        this.body = body;
        this.actor = actor;
        steps.Add(seat.position);
    }

    internal void RecordStep()
    {
        Vector3 at = body.position;
        if ((steps[^1] - at).sqrMagnitude < .09f) return;
        // Cut loops out of the return trip if the judge has circled a pillar.
        for (int i = 0; i < steps.Count - 1; i++)
            if ((steps[i] - at).sqrMagnitude < .16f)
            {
                steps.RemoveRange(i + 1, steps.Count - i - 1);
                return;
            }
        steps.Add(at);
    }

    internal IEnumerator Return()
    {
        Sound.PlayAt("blade_stone", body.position + Vector3.up, .68f, .05f);
        // Up close, give the explorer a view of the bow. Back up only on
        // the straight, unobstructed approach we just walked. Never back
        // round a corner or through a throne to make space.
        var visitor = Coop.TargetFor(body.position);
        if (visitor && (body.position-visitor.position).sqrMagnitude < 3.3f*3.3f)
        {
            var start = body.position;
            while (steps.Count > 1)
            {
                var back = steps[^1] - start;
                if (back.sqrMagnitude > 1.42f*1.42f ||
                    (back.sqrMagnitude > .09f && Vector3.Dot(back.normalized, -body.forward)<.8f)) break;
                var target = steps[^1];
                if (actor.Current != "withdraw") actor.Play("withdraw", .15f, 1.2f, true);
                while ((target-body.position).sqrMagnitude > .0001f)
                {
                    body.position = Vector3.MoveTowards(body.position, target, 1.4f * Time.deltaTime);
                    yield return null;
                }
                steps.RemoveAt(steps.Count-1);
            }
        }
        actor.Play("concede", .15f, 1f, true);
        yield return new WaitForSeconds(actor.Length("concede"));
        actor.Release("concede");
        actor.Loop("walk", .18f, 1.25f);
        for (int i = steps.Count - 1; i >= 0; i--)
        {
            var leg = steps[i] - body.position;
            leg.y = 0;
            if (leg.sqrMagnitude < .004f) continue;
            var heading = Quaternion.LookRotation(leg);
            while ((body.position - steps[i]).sqrMagnitude > .0001f)
            {
                float dt = Time.deltaTime;
                body.rotation = Quaternion.RotateTowards(body.rotation, heading, dt * 205f);
                if (Quaternion.Angle(body.rotation, heading) < 37)
                    body.position = Vector3.MoveTowards(body.position, steps[i], dt * 1.55f);
                yield return null;
            }
        }
        while (Quaternion.Angle(body.rotation, seat.rotation) > .1f)
        {
            body.rotation = Quaternion.RotateTowards(body.rotation, seat.rotation, Time.deltaTime * 195f);
            yield return null;
        }
        body.SetPositionAndRotation(seat.position, seat.rotation);
        Sound.PlayAt("door_grind", seat.position + Vector3.up, .48f, .03f);
        actor.Play("sit", .22f, 1f, true);
        yield return new WaitForSeconds(actor.Length("sit"));
        WitnessHall.Dust(seat);
        Sound.PlayAt("floor_crack", seat.position + Vector3.up, .44f, .04f);
    }

    internal void Petrify() => WitnessHall.Effigy(seat, actor.gameObject, actor);
}
