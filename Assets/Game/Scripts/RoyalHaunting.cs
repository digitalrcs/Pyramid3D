using UnityEngine;

// Both sisters share an expedition clock. Only the host initiates visits,
// but each explorer's own equipment determines whether the spell binds.
internal sealed class RoyalHaunting : MonoBehaviour
{
    internal const float WalkFraction = .24f;
    internal const float FirstDelay = 600f, MaxDelay = 840f;
    const float PunchReach = 2.04f;
    float watch;
    Vector3 trail;
    enum Phase { Rest, Pursue, Withdraw, Freed }
    Phase phase;
    readonly RoyalSpiritArt[] figures = new RoyalSpiritArt[2];
    int blows;
    int sister = -1;
    Transform quarry;
    ScarabRoaming grounds;
    float age, untilWall, opacity, flash, nextHit;
    Vector3 wall, remotePosition;
    Quaternion remoteRotation;
    bool clientSlowed, announced, whispered;
    bool bound;
    internal bool Slowed => bound && sister >= 0 && !GameController.Instance.State.Warded;
    internal Transform Figure => sister < 0 ? null : figures[sister].transform.parent;

    internal static RoyalHaunting Install(LevelData level, Transform root)
    {
        var haunt = root.gameObject.AddComponent<RoyalHaunting>();
        haunt.grounds = root.GetComponent<ScarabRoaming>();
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
        blows = 0;
        bound = announced = whispered = false;
        if (index >= 0) Figure.gameObject.SetActive(true);
    }

    void Rest()
    {
        if (sister >= 0 && whispered) Voice.EndHaunt();
        Select(-1);
        quarry = null;
        phase = Phase.Rest;
    }

    void Seek(GameController game, float dt)
    {
        var state = game.State;
        state.hauntWait = Mathf.Max(0, state.hauntWait - dt);
        if (state.hauntWait > 0) return;
        Transform local = game.DeathTimer <= 0 && !grounds.Sanctuary(game.Player.transform.position)
            ? game.Player.transform : null;
        Transform visitor = Coop.Active && Coop.Partner && !Coop.Partner.Fallen &&
            Coop.Partner.gameObject.activeInHierarchy && !grounds.Sanctuary(Coop.Partner.transform.position)
            ? Coop.Partner.transform : null;
        if (!local && !visitor) return;
        quarry = !local || (visitor && Random.value < .5f) ? visitor : local;
        Select(Random.Range(0, figures.Length));
        // Reserve the entire break before the first frame of the visit, so
        // a save made during a haunting cannot summon a fresh ghost on load.
        state.hauntWait = Random.Range(FirstDelay, MaxDelay);
        game.SaveSoon();
        watch = 0;
        trail = -quarry.forward;
        Figure.position = quarry.position + trail * 4.8f;
        untilWall = Random.Range(12f, 17f);
        phase = Phase.Pursue;
        Sound.PlayAt("wraith_wail", Figure.position + Vector3.up, .36f, .07f);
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
        if (Mummy.Frozen) { bound = false; return; }
        float dt = Time.deltaTime;
        if (Coop.IsClient && Coop.Active)
        {
            if (sister < 0) return;
            Figure.position = Vector3.Lerp(Figure.position, remotePosition, 1 - Mathf.Exp(-16 * dt));
            Figure.rotation = Quaternion.Slerp(Figure.rotation, remoteRotation, 1 - Mathf.Exp(-16 * dt));
            bound = clientSlowed;
        }
        else
        {
            if (phase == Phase.Rest && !game.Paused) Seek(game, dt);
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
            bound = sister >= 0 && quarry == game.Player.transform && Binding(quarry);
        }
        if (sister < 0) return;
        figures[sister].Pose(Time.time, opacity, flash);
        // Let puzzle dialogue finish. A ward also suppresses the curse line.
        if (Slowed && !whispered && !Voice.Speaking && Time.unscaledTime >= Voice.SubtitleUntil)
        {
            Voice.Speak("daughter_haunt");
            whispered = true;
        }
        if (Slowed && !announced)
        {
            announced = true;
            game.Say("Her curse slows you. Turn and strike with fists, or wear the trader’s Tyet necklace.", true);
        }
    }

    bool Binding(Transform victim)
    {
        // Her first step starts nearly five metres behind the explorer. A
        // sprint used to outrun the approach before she could bind at all.
        if (phase != Phase.Pursue || opacity < .25f || !victim ||
            (Figure.position - victim.position).sqrMagnitude > 6.5f * 6.5f) return false;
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
        if (phase == Phase.Withdraw)
        {
            body.position = Vector3.MoveTowards(body.position, wall, 5.4f * dt);
            opacity = Mathf.Min(opacity, (wall - body.position).magnitude * .7f);
            if (opacity < .01f) Rest();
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
            body.position = Vector3.MoveTowards(body.position, focus + path * range, dt * (gap > 4 ? 9f : 3.45f));
        }
        Vector3 facing = focus - body.position;
        facing.y = 0;
        if (facing.sqrMagnitude > .001f) body.rotation = Quaternion.LookRotation(facing);
        opacity = Mathf.MoveTowards(opacity, 1, dt * 1.5f);
        if (age < untilWall) return;
        // Vanishing into the wall ends this visit, even in a room with
        // no nearby solid wall where she has to fade in place.
        phase = FindStone(body.position) ? Phase.Withdraw : Phase.Freed;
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
        blows += heavy ? 2 : 1;
        if (blows < 2) return true;
        var game = GameController.Instance;
        bound = false;
        phase = Phase.Freed;
        if (whispered) Voice.EndHaunt();
        Sound.PlayAt("wraith_vanish", Figure.position + Vector3.up, .55f, .1f);
        game.Say("The princess fades into the stone.", true);
        return true;
    }

#if PYRAMID_QA
    internal void AdvanceReprieve(float seconds)
    {
        var state = GameController.Instance.State;
        state.hauntWait = Mathf.Max(0, state.hauntWait - Mathf.Max(0, seconds));
    }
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
        if (index < -1 || index >= figures.Length || !(point.sqrMagnitude < 1e8f) || !(Mathf.Abs(yaw) < 1e5f)
            || !(alpha >= 0 && alpha <= 1 && hit >= 0 && hit <= 1)) return;
        if (index < 0) { Rest(); return; }
        bool start = index != sister;
        Select(index);
        remotePosition = point;
        remoteRotation = Quaternion.Euler(0, yaw, 0);
        if (start) Figure.SetPositionAndRotation(point, remoteRotation);
        opacity = alpha;
        flash = hit;
        bound = clientSlowed = slow;
    }
}
