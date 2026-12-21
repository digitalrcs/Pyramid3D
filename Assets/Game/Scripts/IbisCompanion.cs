using UnityEngine;

// The guardian herself leaves the arch. She has no collider once fed. Only
// the host drives her feet and resolves contact, even when a player hides her.
internal sealed class IbisCompanion : MonoBehaviour
{
    IbisLife life;
    Trap[] traps;
    bool guarding, joined, onFloor, remoteReady, retired;
    float farewell, lastBow;
    Material sunDust;
    float nextSearch, nextRoute, nextWarn, warnUntil, cooldown, peckAge, eatingUntil, stuck;
    float bow, travelled, guestBow, guestSpeed;
    Vector3 goal, meal, guestPoint;
    Quaternion guestTurn;
    Mummy beetle;
    Transform alerted;
    internal bool Visible => life && life.gameObject.activeSelf;
    internal bool Joined => joined;

    internal static IbisCompanion Build(GameObject root, bool guardian)
    {
        var bird = root.AddComponent<IbisCompanion>();
        bird.guarding = guardian;
        bird.MakeBird();
        bird.enabled = false;
        return bird;
    }

    void MakeBird()
    {
        var root = gameObject;
        var model = Models.Spawn("ibis_bird", root.transform, Vector3.zero, 1.2f);
        if (!model)
        {
            model = Shapes.Root("Ibis", root.transform, Vector3.zero);
            Shapes.Ibis(model.transform, 1.9f, Art.White());
        }
        life = model.AddComponent<IbisLife>();
    }

    internal void Recall(GameController game, Vector3 grain)
    {
        // The farewell temporarily replaces every feather material. Restore
        // the original model even if the next call lands during that fade.
        if (sunDust)
        {
            life.gameObject.SetActive(false);
            Destroy(life.gameObject);
            Destroy(sunDust);
            sunDust = null;
            MakeBird();
        }
        retired = remoteReady = false;
        farewell = peckAge = cooldown = nextRoute = warnUntil = eatingUntil = stuck = 0;
        alerted = null;
        beetle = null;
        travelled = bow = 0;
        Join(game, true);
        var explorer = game.Player.transform;
        var toward = Vector3.ProjectOnPlane(explorer.position - grain, Vector3.up).normalized;
        if (toward.sqrMagnitude < .01f) toward = Vector3.back;
        // First try the edge of the grain, then a free spot nearby. If
        // surrounded by obstacles, keep the safe regroup position from Join.
        for (int i = 0; i < 8; ++i)
        {
            var near = grain + Quaternion.AngleAxis(112 + 45 * i, Vector3.up) * toward * .65f;
            if (!FloorRoute.Ground(near, out var feet) || !FloorRoute.Walkable(feet, grain) ||
                Physics.CheckCapsule(feet + Vector3.up * .18f, feet + Vector3.up * .74f, .16f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            transform.SetPositionAndRotation(feet, Quaternion.LookRotation(Vector3.ProjectOnPlane(grain - feet, Vector3.up)));
            meal = grain;
            goal = feet;
            onFloor = true;
            eatingUntil = Time.time + 1.25f;
            Show();
            break;
        }
    }

    internal void Join(GameController game, bool restored)
    {
        if (joined || retired) return;
        if (guarding)
        {
            GetComponent<Interactable>().enabled = false;
            GetComponent<Collider>().enabled = false;
            // The one-shot greeting destroys itself after the explorer approaches.
            if (TryGetComponent<VoiceTrigger>(out var greeting)) greeting.enabled = false;
        }
        // A loaded arch must still be passable after the guardian has left.
        if (game.State.IbisRemaining == 0)
        {
            retired = true;
            life.gameObject.SetActive(false);
            return;
        }
        joined = true;
        enabled = true;
        traps = game.View.root.GetComponentsInChildren<Trap>();
        var dish = guarding && !restored ? game.View.root.Find("Feeding bowl") : null;
        if (dish)
        {
            meal = dish.position;
            goal = meal + (transform.position - meal).normalized * .39f;
            onFloor = true;
            eatingUntil = Time.time + 2.35f;
        }
        else Regroup(game.Player.transform);
        nextWarn = Time.time + 3f;
        Show();
    }

    void Show()
    {
        bool visible = onFloor && !Settings.Current.hideIbis;
        if (life.gameObject.activeSelf != visible) life.gameObject.SetActive(visible);
    }

    // Never put her in a wall when a level starts or an explorer respawns.
    void Regroup(Transform explorer)
    {
        onFloor = false;
        for (int i = 0; i < 8; i++)
        {
            Vector3 away = Quaternion.Euler(0, 28 + i * 45, 0) * -explorer.forward;
            if (!FloorRoute.Ground(explorer.position + away * 1.7f, out var p) ||
                !FloorRoute.Clear(explorer.position, p) ||
                Physics.CheckCapsule(p + Vector3.up * .2f, p + Vector3.up * .7f, .16f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            transform.SetPositionAndRotation(p, explorer.rotation);
            goal = p;
            onFloor = true;
            stuck = 0;
            break;
        }
    }

    void Update()
    {
        var game = GameController.Instance;
        if (!game || !game.Player || game.View?.ibis != this) return;
        Show();
        if (game.TitleOpen || game.State.won || game.Ascending || (game.Paused && !Coop.Active)) return;
        float dt = Time.deltaTime;
        if (retired) { Farewell(dt); return; }
        travelled = bow = 0;
        if (Coop.IsClient && Coop.Active)
        {
            if (!remoteReady) return;
            float mix = 1 - Mathf.Exp(-20 * dt);
            transform.position = Vector3.Lerp(transform.position, guestPoint, mix);
            transform.rotation = Quaternion.Slerp(transform.rotation, guestTurn, mix);
            travelled = guestSpeed * dt;
            bow = guestBow;
        }
        else Move(game, dt);
        if (retired) return;
        Show();
        if (!game.Paused && Time.time >= nextSearch)
        {
            nextSearch = Time.time + .22f;
            Warn(game);
        }
        if (Visible) life.Motion(travelled, bow, Time.time < warnUntil);
    }

    void Move(GameController game, float dt)
    {
        var leader = game.Player.transform;
        if (game.DeathTimer > 0 && Coop.Active && Coop.Partner && !Coop.Partner.Fallen) leader = Coop.Partner.transform;
        if (Underworld.InWater(leader.position))
        {
            onFloor = false;
            beetle = null;
            peckAge = 0;
            return;
        }
        if (!onFloor || (leader.position - transform.position).sqrMagnitude > 19 * 19)
        {
            if (Time.time < nextRoute) return;
            Regroup(leader);
            nextRoute = Time.time + .32f;
            if (!onFloor) return;
        }
        if (Time.time < eatingUntil)
        {
            FloorRoute.Face(transform, meal - transform.position, 300);
            if (eatingUntil - Time.time > 1.35f) FloorRoute.Step(transform, goal, 1.25f, out travelled);
            else bow = Mathf.SmoothStep(0, 1, Mathf.PingPong((eatingUntil - Time.time) * 2.9f, 1));
            return;
        }

        bool combat = !Mummy.Frozen && !game.State.peaceful && !game.LevelFinished;
        if (!combat || !beetle || beetle.IsDead || !beetle.isActiveAndEnabled) beetle = null;
        if (peckAge > 0)
        {
            peckAge += dt;
            bow = Mathf.SmoothStep(0, 1, Mathf.Min(peckAge / .16f, (.48f - peckAge) / .29f));
            if (beetle && peckAge >= .16f)
            {
                Vector3 gap = beetle.transform.position - transform.position;
                if (gap.sqrMagnitude <= .88f * .88f && FloorRoute.Clear(transform.position, beetle.transform.position)
                    && beetle.Peck())
                {
                    RecordHunt(game, game.State.ibisKills + 1);
                    if (Coop.Active) Coop.Send("IBISKILLS", game.State.ibisKills);
                }
                beetle = null;
            }
            if (peckAge >= .48f) { peckAge = 0; cooldown = Time.time + .42f; nextRoute = 0; }
            return;
        }
        if (Time.time >= nextRoute)
        {
            nextRoute = Time.time + .16f;
            beetle = combat && Time.time >= cooldown ? ThreateningScarab(leader) : null;
            if (!beetle) Follow(game, leader);
        }
        if (beetle)
        {
            Vector3 gap = beetle.transform.position - transform.position;
            gap.y = 0;
            FloorRoute.Face(transform, gap, 720);
            if (gap.sqrMagnitude <= .57f * .57f && (gap.sqrMagnitude < .01f || Vector3.Dot(transform.forward, gap.normalized) > .76f))
            {
                peckAge = .001f;
                goal = transform.position;
                return;
            }
            goal = beetle.transform.position - gap.normalized * .4f;
        }
        Vector3 delta = goal - transform.position;
        delta.y = 0;
        if (delta.sqrMagnitude > .013f)
        {
            FloorRoute.Face(transform, delta, 460);
            float speed = beetle ? 5.7f : Mathf.Clamp(delta.magnitude * 2.25f, .75f, 5.3f);
            if (Vector3.Dot(transform.forward, delta) > 0)
                FloorRoute.Step(transform, goal, speed, out travelled);
        }
        else if (!beetle) FloorRoute.Face(transform, leader.position - transform.position, 100);
        stuck = travelled < .001f && (transform.position - leader.position).sqrMagnitude > 25 ? stuck + dt : 0;
        if (stuck > 1.6f && !FloorRoute.Walkable(leader.position, transform.position))
        {
            Regroup(leader);
            stuck = 0;
        }
    }

    // The host counts successful pecks only. A repeated or stale network
    // update must never buy another hunt or play the farewell twice.
    internal void RecordHunt(GameController game, int total)
    {
        var state = game.State;
        if (!joined || total <= state.ibisKills || total > GameState.IbisLimit) return;
        state.ibisKills = total;
        game.SaveSoon();
        if (state.IbisRemaining > 0)
        {
            if (state.IbisRemaining == 1) game.Say("Your ibis will hunt one more scarab.");
            return;
        }
        joined = false;
        retired = true;
        lastBow = bow;
        beetle = null;
        game.Say("Six scarabs slain. Your ibis returns to her shrine. Throw ibis feed to call her back.", true);
        Sound.PlayAt("ibis_call", transform.position + Vector3.up, .44f, .03f);
        if (!Visible) enabled = false;
    }

    // Let her finish the peck and lift her head before her feathers turn
    // to sunlit sand. This is cosmetic. She can no longer hunt or warn.
    void Farewell(float dt)
    {
        farewell += dt;
        if (!Visible || farewell >= 1.68f)
        {
            life.gameObject.SetActive(false);
            enabled = false;
            return;
        }
        life.Motion(0, lastBow * (1 - Mathf.SmoothStep(0, 1, farewell / .33f)), true);
        if (farewell < .46f) return;
        if (!sunDust)
        {
            var shader = Resources.Load<Shader>("Materials/IbisFarewell");
            if (!shader || !shader.isSupported) return;
            sunDust = new Material(shader) { name = "Sunlit feathers", hideFlags = HideFlags.DontSave };
            foreach (var part in life.GetComponentsInChildren<Renderer>())
            {
                var slots = part.sharedMaterials;
                for (int i = 0; i < slots.Length; ++i) slots[i] = sunDust;
                part.sharedMaterials = slots;
            }
        }
        Vector3 p = transform.position;
        sunDust.SetVector("_Return", new Vector4(p.x, p.y, p.z, (farewell - .46f) / 1.22f));
    }

    void OnDestroy() { if (sunDust) Destroy(sunDust); }

    void Follow(GameController game, Transform leader)
    {
        Vector3 here = transform.position;
        goal = here;
        if ((leader.position - here).sqrMagnitude < 2.15f * 2.15f && FloorRoute.Clear(here, leader.position)) return;
        if (leader == game.Player.transform && FloorRoute.Follow(game, here, 1.18f, out goal)) return;
        Vector3 behind = leader.position + (here - leader.position).normalized * 1.5f;
        if (FloorRoute.Ground(behind, out var p) && FloorRoute.Walkable(here, p)) goal = p;
    }

    Mummy ThreateningScarab(Transform leader)
    {
        Mummy chosen = null;
        float nearest = 6f * 6f;
        foreach (var foe in Mummy.All)
        {
            if (!foe || foe.kind != EnemyKind.Scarab || foe.IsDead || foe.Sealed || !foe.isActiveAndEnabled) continue;
            Vector3 at = foe.transform.position;
            float d = (at - transform.position).sqrMagnitude;
            if (d > nearest || (at - leader.position).sqrMagnitude > 4.25f * 4.25f &&
                (!Coop.Active || !Coop.Partner || Coop.Partner.Fallen ||
                 (at - Coop.Partner.transform.position).sqrMagnitude > 4.25f * 4.25f)) continue;
            if (!FloorRoute.Walkable(transform.position, at)) continue;
            nearest = d;
            chosen = foe;
        }
        return chosen;
    }

    void Warn(GameController game)
    {
        if (Time.time < nextWarn || game.LevelFinished || game.DeathTimer > 0 ||
            Underworld.InWater(game.Player.transform.position)) return;
        var me = game.Player.transform;
        Vector3 eyes = me.position + Vector3.up * 1.47f;
        Transform threat = null;
        Vector3 location = default;
        string danger = null;
        float nearest = 8.5f * 8.5f;
        if (!game.State.peaceful && !Mummy.Frozen)
            foreach (var foe in Mummy.All)
            {
                if (!foe || foe.IsDead || foe.Sealed || foe.kind == EnemyKind.Scarab || !foe.IsHunting) continue;
                var pos = foe.transform.position + Vector3.up * Mathf.Min(foe.Height * .65f, 1.6f);
                float d = (pos - eyes).sqrMagnitude;
                if (d >= nearest || !VisibleTo(eyes, pos, foe.transform)) continue;
                nearest = d;
                threat = foe.transform;
                location = pos;
                danger = foe.DisplayName;
            }
        foreach (var trap in traps)
        {
            if (!trap || !trap.isActiveAndEnabled) continue;
            Vector3 centre = trap.transform.position;
            if (trap.length > 0) centre += trap.along * Mathf.Clamp(Vector3.Dot(me.position - centre, trap.along), 0, trap.length);
            float d = (centre - me.position).sqrMagnitude;
            if (d >= Mathf.Min(nearest, 6.2f * 6.2f) || !VisibleTo(eyes, centre + Vector3.up * .35f, trap.transform)) continue;
            nearest = d;
            threat = trap.transform;
            location = centre;
            danger = trap.kind switch
            {
                "firejet" => "Fire vent", "spikes" => "Spikes", "darts" => "Dart trap",
                "boulder" => "Rolling stone", "floor" => "Weak floor", _ => "Trap"
            };
        }
        if (threat == alerted) return;
        if (!threat) { alerted = null; return; }
        if (Voice.Speaking || (game.Messages.Count > 0 && game.Messages[^1].important &&
            Time.time - game.Messages[^1].time < 2.3f)) return;
        alerted = threat;
        warnUntil = Time.time + 1.25f;
        nextWarn = Time.time + 14;
        Vector3 offset = location - me.position;
        float front = Vector3.Dot(me.forward, offset), right = Vector3.Dot(me.right, offset);
        string where = Mathf.Abs(front) + Mathf.Abs(right) < .8f ? "right here" :
            Mathf.Abs(front) >= Mathf.Abs(right) ? (front > 0 ? "ahead" : "behind you") :
            (right > 0 ? "on your right" : "on your left");
        game.Say("Your ibis calls! " + danger + " " + where + ".", true);
        Sound.Play("ibis_call", .47f, .055f);
    }

    static bool VisibleTo(Vector3 from, Vector3 to, Transform subject) =>
        !Physics.Linecast(from, to, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
        || hit.transform == subject || hit.transform.IsChildOf(subject);

    internal void SendPose()
    {
        if (!joined) return;
        Vector3 p = transform.position;
        Coop.Send("IBIS", p.x, p.y, p.z, transform.eulerAngles.y,
            Mathf.Clamp(travelled / Mathf.Max(Time.deltaTime, .0001f), 0, 6), bow, onFloor ? 1 : 0);
    }

    internal void ReceivePose(Vector3 position, float yaw, float speed, float dip, bool shown)
    {
        if (!joined || !(position.sqrMagnitude < 1e8f) || !(Mathf.Abs(yaw) < 1e5f) ||
            !(speed >= 0 && speed <= 6) || !(dip >= 0 && dip <= 1)) return;
        guestPoint = position;
        guestTurn = Quaternion.Euler(0, yaw, 0);
        guestBow = dip;
        guestSpeed = speed;
        if (!remoteReady || !onFloor || (position - transform.position).sqrMagnitude > 16)
            transform.SetPositionAndRotation(guestPoint, guestTurn);
        remoteReady = true;
        onFloor = shown;
    }
}
