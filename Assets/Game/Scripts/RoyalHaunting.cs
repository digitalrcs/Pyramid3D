using UnityEngine;

// A haunting belongs to this floor. One sister at a time may pursue an
// explorer. Her apparition has no physical collider, so it can cross stone,
// never blocks a passage and is never a target of area or ranged damage.
internal sealed class RoyalHaunting : MonoBehaviour
{
    internal const float WalkFraction = .24f;
    internal const float ReturnDelay = 60f;
    const float PunchReach = 2.04f;
    // A banishment grants a reprieve. It is never a permanent quest flag.
    readonly float[] returnAt = new float[2];
    float clock, watch;
    Vector3 trail;
    enum Phase { Rest, Pursue, Withdraw, Hidden, Freed }
    Phase phase;
    readonly RoomData[] homes = new RoomData[2];
    readonly RoyalSpiritArt[] figures = new RoyalSpiritArt[2];
    readonly int[] blows = new int[2];
    int sister = -1;
    Transform quarry;
    ScarabRoaming grounds;
    float age, untilWall, opacity, flash, nextHit;
    Vector3 wall, remotePosition;
    Quaternion remoteRotation;
    bool clientSlowed, announced, whispered;
    internal bool Slowed { get; private set; }
    internal bool InStone => phase == Phase.Hidden;
    internal Transform Figure => sister < 0 ? null : figures[sister].transform.parent;

    internal static RoyalHaunting Install(LevelData level, Transform root)
    {
        var haunt = root.gameObject.AddComponent<RoyalHaunting>();
        haunt.grounds = root.GetComponent<ScarabRoaming>();
        // Neither home is a spawn, a trap room, or the great hall.
        haunt.homes[0] = LevelLoader.FindRoom(level, "x-store");
        haunt.homes[1] = LevelLoader.FindRoom(level, "gallery");
        foreach (var trap in level.traps)
            if (trap.room == "gallery") haunt.homes[1] = LevelLoader.FindRoom(level, "x-chamber");
        for (int i = 0; i < 2; i++)
        {
            var actor = Shapes.Root("Pharaoh's daughter " + (i + 1), root, Vector3.zero);
            haunt.figures[i] = RoyalSpiritArt.Build(actor.transform, i);
            actor.SetActive(false);
        }
        return haunt;
    }

    void Select(int index)
    {
        if (sister == index) return;
        if (sister >= 0) Figure.gameObject.SetActive(false);
        sister = index;
        opacity = flash = age = 0;
        Slowed = announced = whispered = false;
        if (index >= 0) Figure.gameObject.SetActive(true);
    }

    void Rest()
    {
        Select(-1);
        quarry = null;
        phase = Phase.Rest;
    }

    void Seek()
    {
        for (int index = 0; index < homes.Length; index++)
        {
            var room = homes[index];
            if (room == null || clock < returnAt[index]) continue;
            bool returning = returnAt[index] > 0;
            Vector3 centre = WorldBuilder.Center(room);
            Transform nearest = Coop.TargetFor(centre);
            if ((!returning && !GameController.InsideRoom(room, nearest.position)) || grounds.Sanctuary(nearest.position)) continue;
            quarry = nearest;
            Select(index);
            returnAt[index] = 0;
            watch = 0;
            trail = -quarry.forward;
            Figure.position = returning ? quarry.position + trail * 4.8f :
                centre + Vector3.right * ((sister == 0 ? -1 : 1) * (room.width * .5f - .5f));
            untilWall = 10 + sister * 2;
            phase = Phase.Pursue;
            Sound.PlayAt("wraith_wail", Figure.position + Vector3.up, .36f, .07f);
            break;
        }
    }

    void Update()
    {
        var game = GameController.Instance;
        if (!game || !game.Player || game.View?.root != transform) return;
        if (game.State.peaceful || game.LevelFinished || game.State.won || game.TitleOpen || game.Ascending)
        {
            Rest();
            return;
        }
        if (game.Paused && !Coop.Active) return;
        if (Mummy.Frozen) { Slowed = false; return; }
        float dt = Time.deltaTime;
        if (Coop.IsClient && Coop.Active)
        {
            if (sister < 0) return;
            Figure.position = Vector3.Lerp(Figure.position, remotePosition, 1 - Mathf.Exp(-16 * dt));
            Figure.rotation = Quaternion.Slerp(Figure.rotation, remoteRotation, 1 - Mathf.Exp(-16 * dt));
            Slowed = clientSlowed;
        }
        else
        {
            clock += dt;
            if (phase == Phase.Rest) Seek();
            if (sister < 0) return;
            if (!quarry || !quarry.gameObject.activeInHierarchy || grounds.Sanctuary(quarry.position) ||
                (quarry == game.Player.transform ? game.DeathTimer > 0 : !Coop.Partner || Coop.Partner.Fallen) ||
                (quarry.position - Figure.position).sqrMagnitude > 36 * 36)
            {
                Rest();
                return;
            }
            age += dt;
            flash = Mathf.MoveTowards(flash, 0, dt * 3);
            MoveSpirit(dt);
            Slowed = sister >= 0 && quarry == game.Player.transform && Binding(quarry);
        }
        if (sister < 0) return;
        figures[sister].Pose(Time.time, opacity, flash);
        // Wait for puzzle dialogue. Slipping into a wall is still the same
        // visit, so only the first binding speaks to the haunted listener.
        if (Slowed && !whispered && !Voice.Speaking && Time.unscaledTime >= Voice.SubtitleUntil)
        {
            Voice.Speak("daughter_haunt");
            whispered = true;
        }
        if (Slowed && !announced)
        {
            announced = true;
            game.Say("A princess haunts your steps. Turn around, close the gap and punch with Fists.", true);
        }
    }

    bool Binding(Transform victim)
    {
        if (phase != Phase.Pursue || opacity < .4f || !victim ||
            (Figure.position - victim.position).sqrMagnitude > 4.1f * 4.1f) return false;
        return Clear(victim.position);
    }

    bool Clear(Vector3 feet) => !Physics.Linecast(feet + Vector3.up * 1.34f,
        Figure.position + Vector3.up * 1.34f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

    void MoveSpirit(float dt)
    {
        var body = Figure;
        if (phase == Phase.Freed)
        {
            opacity = Mathf.MoveTowards(opacity, 0, dt * 1.25f);
            body.position += Vector3.up * (dt * .92f);
            if (opacity <= 0) Rest();
            return;
        }
        if (phase == Phase.Hidden)
        {
            if (age < 2.4f) return;
            phase = Phase.Pursue;
            untilWall = 10 + Random.Range(0f, 4f);
            age = 0;
        }
        if (phase == Phase.Withdraw)
        {
            body.position = Vector3.MoveTowards(body.position, wall, 5.4f * dt);
            opacity = Mathf.Min(opacity, (wall - body.position).magnitude * .7f);
            if (opacity < .01f)
            {
                phase = Phase.Hidden;
                age = opacity = 0;
            }
            return;
        }

        // Trail on a broad arc behind the explorer. The trailing direction
        // changes slowly enough that turning reveals the pursuer. Once seen,
        // she hovers in place instead of backing away as the explorer advances.
        Vector3 focus = quarry.position;
        Vector3 offset = body.position - focus;
        offset.y = 0;
        float gap = offset.magnitude;
        if (gap < 3.65f && gap > .15f && Vector3.Dot(quarry.forward, offset) > .49f * gap &&
            Clear(focus)) watch = 1.15f;
        else watch = Mathf.Max(0, watch - dt);
        if (watch <= 0 || gap > 4f)
        {
            float swing = (sister == 0 ? 1 : -1) * (11 + 41 * Mathf.Sin(.82f * age));
            Vector3 behind = Quaternion.Euler(0, swing, 0) * -quarry.forward;
            trail = Vector3.RotateTowards(trail, behind, .83f * dt, 0);
            float range = 2.67f + .22f * Mathf.Sin(1.27f * age);
            Vector3 shoulder = focus + Vector3.up * 1.34f;
            // In a narrow hall, follow the centre line rather than stepping
            // through the wall whenever her orbit brushes the stone.
            Vector3 path = trail;
            if (Physics.Raycast(shoulder, path, range + .18f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                float best = -1;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 d = Quaternion.Euler(0, i * 45f, 0) * -quarry.forward;
                    if (Physics.Raycast(shoulder, d, range + .18f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    float score = Vector3.Dot(d, trail);
                    if (score > best) { path = d; best = score; }
                }
            }
            body.position = Vector3.MoveTowards(body.position, focus + path * range, dt * (gap > 4 ? 6.8f : 3.45f));
        }
        Vector3 facing = focus - body.position;
        facing.y = 0;
        if (facing.sqrMagnitude > .001f) body.rotation = Quaternion.LookRotation(facing);
        opacity = Mathf.MoveTowards(opacity, 1, dt * 1.5f);
        if (age < untilWall) return;
        untilWall += 1.5f;
        if (!FindStone(body.position)) return;
        phase = Phase.Withdraw;
        Sound.PlayAt("wraith_vanish", body.position + Vector3.up, .32f, .12f);
    }

    bool FindStone(Vector3 at)
    {
        float nearest = 12;
        for (int i = 0; i < 8; i++)
        {
            var direction = Quaternion.Euler(0, 45 * i, 0) * Vector3.forward;
            if (!Physics.Raycast(at + Vector3.up * 2.25f, direction, out var hit, nearest,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            if (hit.collider is CharacterController || Mathf.Abs(hit.normal.y) > .16f) continue;
            nearest = hit.distance;
            wall = at + direction * (nearest + .58f);
        }
        return nearest < 12;
    }

    internal bool Punch(Vector3 point, bool heavy)
    {
        if (sister < 0 || opacity < .4f || GameController.Instance.State.weapon != "fists") return false;
        var player = GameController.Instance.Player.transform;
        Vector3 nearest = Figure.position;
        nearest.y += Mathf.Clamp(point.y - nearest.y, .55f, 1.78f);
        if ((Figure.position - player.position).sqrMagnitude > PunchReach * PunchReach ||
            (point - nearest).sqrMagnitude > 1.02f || !Clear(player.position)) return false;
        if (Coop.IsClient && Coop.Active) { Coop.Send("BANISH", sister, heavy ? 1 : 0); return true; }
        return Strike(heavy);
    }

    internal void PartnerPunch(Transform partner, int index, bool heavy)
    {
        if (index < 0 || index != sister || !partner || opacity < .4f) return;
        Vector3 offset = Figure.position - partner.position;
        if (offset.sqrMagnitude < PunchReach * PunchReach && Vector3.Dot(partner.forward, offset) > 0 && Clear(partner.position))
            Strike(heavy);
    }

    bool Strike(bool heavy)
    {
        if (phase != Phase.Pursue || Time.time < nextHit) return false;
        nextHit = Time.time + .24f;
        flash = 1;
        blows[sister] += heavy ? 2 : 1;
        if (blows[sister] < 2) return true;
        var game = GameController.Instance;
        blows[sister] = 0;
        returnAt[sister] = clock + ReturnDelay;
        Slowed = false;
        phase = Phase.Freed;
        Sound.PlayAt("wraith_vanish", Figure.position + Vector3.up, .55f, .1f);
        game.Say("The princess fades. Your steps are free for now.", true);
        return true;
    }

#if PYRAMID_QA
    internal void AdvanceReprieve(float seconds) => clock += seconds;
#endif

    // The host moves the spirit. Only the haunted explorer is slowed.
    bool sent;
    internal void SendPose()
    {
        if (sister < 0 && !sent) return;
        sent = sister >= 0;
        Vector3 at = sent ? Figure.position : Vector3.zero;
        bool guest = sent && Coop.Partner && quarry == Coop.Partner.transform && Binding(quarry);
        Coop.Send("SPIRIT", sister, at.x, at.y, at.z, sent ? Figure.eulerAngles.y : 0, opacity, flash, guest ? 1 : 0);
    }

    internal void ReceivePose(int index, Vector3 point, float yaw, float alpha, float hit, bool slow)
    {
        if (index < -1 || index >= homes.Length || !(point.sqrMagnitude < 1e8f) || !(Mathf.Abs(yaw) < 1e5f)
            || !(alpha >= 0 && alpha <= 1 && hit >= 0 && hit <= 1)) return;
        if (index < 0) { Rest(); return; }
        bool start = index != sister;
        Select(index);
        remotePosition = point;
        remoteRotation = Quaternion.Euler(0, yaw, 0);
        if (start) Figure.SetPositionAndRotation(point, remoteRotation);
        opacity = alpha;
        flash = hit;
        clientSlowed = slow;
    }
}
