using UnityEngine;

// The first pool is a convex swim space. Keep the skull, fins and every
// trailing vertebra inside the water even when a swimmer tucks into a corner.
internal sealed class RiverEel
{
    readonly EelForm form;
    readonly Transform root;
    readonly Bounds pool, water, courseLimits;
    readonly Vector3 right, away;
    readonly float lane;
    float angle, time, gape, speed;
    CharacterController swimmer;
    Collider[] hitAreas;
    internal Mummy Mate;
    internal Vector3 Head => root.position + Vector3.up * .22f;
    internal Vector3 Course { get; private set; }
    internal Vector3 Tail => form.Tail;

    internal RiverEel(Mummy enemy, Transform model, Bounds area, Transform frame, bool pale)
    {
        root = enemy.transform;
        pool = area;
        var limit = area;
        limit.Expand(-.38f);
        water = limit;
        limit.Expand(-.39f);
        courseLimits = limit;
        right = frame.right;
        away = frame.forward;
        lane = pale ? 1f : -1f;
        angle = pale ? Mathf.PI : 0;
        time = pale ? 0f : 3f;
        Course = -right * lane;
        root.rotation = Quaternion.LookRotation(Course);
        form = new EelForm(model, pale);
        form.Swim(Head, Course, water, 0f, 0f);
    }

    internal bool Near(Transform target)
    {
        if (pool.SqrDistance(target.position) > 19*19) return false;
        BindSwimmer();
        return true;
    }

    internal void BindSwimmer()
    {
        // Both peers run hit tests against all seven flank capsules and the
        // head. Keep those queries, but never trap a swimmer against a wall,
        // even when teleport/revive has cycled the controller's enabled flag.
        var player = GameController.Instance.Player;
        if (!swimmer || swimmer.gameObject!=player.gameObject)
            swimmer = player.GetComponent<CharacterController>();
        if (!swimmer || !swimmer.enabled) return;
        hitAreas ??= root.GetComponentsInChildren<Collider>();
        if (!hitAreas[0].enabled || Physics.GetIgnoreCollision(swimmer,hitAreas[0])) return;
        foreach (var part in hitAreas)
            if (part.enabled) Physics.IgnoreCollision(swimmer,part);
    }

    internal bool InPool(Transform target) => pool.Contains(target.position + Vector3.up * .9f);

    internal void Glide(float dt, float pace)
    {
        time += dt;
        angle += dt * pace * .49f;
        var aim = pool.center + right * (Mathf.Sin(angle)*2.84f)
            - away * (Mathf.Cos(angle)*1.9f) + Vector3.up * (Mathf.Sin(1.62f*time)*.9f+.22f*lane);
        if ((aim-Head).sqrMagnitude < .42f) angle += dt * 1.2f;
        Steer(dt, aim, pace, 2.96f, .12f);
    }

    internal void Pursue(float dt, Vector3 aim, float pace)
    {
        Steer(dt, aim, pace, 4.2f, .25f);
    }

    internal void Lunge(float dt, float left, Vector3 aim)
    {
        Steer(dt, aim, left > .21f ? .28f : 5.45f, 5f, left > .07f ? 1f : 0f);
    }

    void Steer(float dt, Vector3 aim, float pace, float turn, float mouth)
    {
        Vector3 direction = courseLimits.ClosestPoint(aim) - Head;
        if (Mate && !Mate.IsDead && mouth <= .25f)
        {
            Vector3 separation = Head - Mate.Eel.Head;
            direction += separation.normalized * Mathf.Max(0, 1.2f-separation.magnitude);
        }
        if (direction.sqrMagnitude > .0001f)
        {
            var wanted = direction.normalized;
            wanted.y = Mathf.Clamp(wanted.y,-.82f,.82f);
            if (new Vector2(wanted.x,wanted.z).sqrMagnitude < .09f)
                wanted += right * lane * .29f;
            Course = Vector3.RotateTowards(Course, wanted.normalized, turn*dt, 0).normalized;
        }
        speed = Mathf.MoveTowards(speed,pace,dt*(pace > 4 ? 65 : 8));
        gape = Mathf.MoveTowards(gape,mouth,dt*6);
        Vector3 skull = courseLimits.ClosestPoint(Head + Course*Mathf.Min(.1f,dt)*speed);
        root.SetPositionAndRotation(skull-Vector3.up*.22f,Quaternion.LookRotation(Course));
        form.Swim(Head, Course, water, speed, gape);
    }

    internal void Pose(bool windUp)
    {
        gape = Mathf.MoveTowards(gape,windUp ? 1 : .1f,Time.deltaTime*6);
        Course = root.forward;
        form.Swim(Head, Course, water, 1.4f, gape);
    }

    internal void Fall()
    {
        form.DisableHits();
        Sound.PlayAt("wade3",Head,.43f,.09f);
    }

    internal void Sink(float age)
    {
        // Roll once, then descend beyond the pool floor.
        float t = Mathf.Clamp01(age / 2.17f);
        Vector3 skull = Head;
        skull.y -= Time.deltaTime * (.19f + 2.65f*t);
        root.position = skull-Vector3.up*.22f;
        var grave = water;
        grave.Encapsulate(pool.center+Vector3.down*8f);
        form.Swim(Head, Course, grave, 0, .55f, 164f*Mathf.SmoothStep(0,1,t*2));
    }
}
