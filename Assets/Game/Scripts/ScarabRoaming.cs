// One wandering scarab at a time, separate from authored nests and Anubis's swarm.
// Its short approach follows recent footsteps, including bends in the passages.
using UnityEngine;

internal sealed class ScarabRoaming : MonoBehaviour
{
    RoomData camp, hall;
    float next;
    Mummy beetle;
    ScarabBurrow[] drains;
    internal ScarabBurrow Mouth(Vector3 floor)
    {
        foreach (var hole in drains)
            if ((hole.Landing - floor).sqrMagnitude < .0225f) return hole;
        return null;
    }

    internal static void Install(LevelData level, Transform root)
    {
        var roaming = root.gameObject.AddComponent<ScarabRoaming>();
        roaming.drains = root.GetComponentsInChildren<ScarabBurrow>();
        roaming.camp = level.rooms[0];
        foreach (RoomData room in level.rooms)
            if (GrandHall.Is(level, room)) { roaming.hall = room; break; }
        roaming.next = Random.Range(15f, 28f);
    }

    internal bool Sanctuary(Vector3 point) => GameController.InsideRoom(camp, point) ||
        GameController.InsideRoom(hall, point) || Underworld.InWater(point) ||
        GameController.Instance.View?.summit?.Contains(point) == true;

    // Ghosts and temple cats also ask about sanctuaries. Incense only
    // affects scarabs and must never suppress either kind of visitor.
    internal bool OffLimits(Vector3 point) => Sanctuary(point) || GameController.Instance.View.natron.Repels(point);

    bool Exploring(GameController game) => game && game.Player && game.View?.root == transform &&
        !Coop.IsClient && !game.Paused && !game.LevelFinished && !game.State.peaceful && !Mummy.Frozen;

    void Update()
    {
        GameController game = GameController.Instance;
        if (!Exploring(game) || beetle) return;
        Vector3 focus = game.Player.transform.position;
        if (OffLimits(focus))
        {
            if (!PartnerExploring) return;
            focus = Coop.Partner.transform.position;
        }
        next -= Time.deltaTime;
        if (next > 0f) return;
        // A nest or a battle already in progress is enough company.
        next = Random.Range(4f, 8f);
        foreach (Mummy foe in Mummy.All)
            if (foe && foe.IsHunting && (foe.transform.position - focus).sqrMagnitude < 100f) return;
        TryEncounter();
    }

    bool PartnerExploring => Coop.Active && Coop.Partner && Coop.Partner.gameObject.activeSelf &&
        !Coop.Partner.Fallen && !OffLimits(Coop.Partner.transform.position);

    internal Mummy TryEncounter()
    {
        GameController game = GameController.Instance;
        if (!Exploring(game) || beetle) return null;
        Vector3 here = game.Player.transform.position;
        bool useTrail = !OffLimits(here);
        if (!useTrail)
        {
            if (!PartnerExploring) return null;
            here = Coop.Partner.transform.position;
        }

        // A beetle can now enter in plain view. Pick a real opening with
        // space to crawl out and a clear route, even when the player waits.
        int start = Random.Range(0, drains.Length);
        Vector3 bend = default;
        bool detour = false;
        bool ExitNear(Vector3 focus, float reach, out Vector3 exit)
        {
            for (int index = 0; index < drains.Length; ++index)
            {
                var hole = drains[(start + index) % drains.Length];
                var point = hole.Landing;
                if (Mathf.Abs(focus.y - point.y) > .36f || (point - focus).sqrMagnitude > reach * reach ||
                    (point - here).sqrMagnitude < 25f || !TryFloor(game, point, out var foot) ||
                    Mathf.Abs(foot.y - point.y) > .1f) continue;
                // A straight diagonal from the masonry often grazes a
                // column. Try short, fully supported runs down either aisle.
                detour = !ClearRun(foot, focus);
                if (detour && !RoundColumn(hole, foot, focus, out bend)) continue;
                exit = foot;
                return true;
            }
            exit = default;
            return false;
        }
        if (ExitNear(here, 13, out var direct))
            return Spawn(game, direct, detour ? new[] { bend, here } : new[] { here });

        // Take a snapshot of at most fourteen footprints. A big gap means a teleport,
        // a fall, or an uncharted chamber. Never jump the gap or walk through a wall.
        var trail = game.Trail;
        Vector3 previous = here;
        for (int i = trail.Count - 1; useTrail && i >= 0 && i >= trail.Count - 14; i--)
        {
            Vector3 step = trail[i];
            if ((previous - step).sqrMagnitude > 6.25f || OffLimits(step)) break;
            previous = step;
            if ((here - step).sqrMagnitude < 9f || !ExitNear(step, 6f, out Vector3 floor)) continue;
            int extra = detour ? 1 : 0;
            var route = new Vector3[trail.Count - i + extra];
            if (detour) route[0] = bend;
            trail.CopyTo(i, route, extra, route.Length - extra);
            return Spawn(game, floor, route);
        }

        // No accessible outlet this time. Retry after the explorer moves.
        return null;
    }

    bool RoundColumn(ScarabBurrow hole, Vector3 at, Vector3 focus, out Vector3 bend)
    {
        var front = hole.transform.forward;
        var right = hole.transform.right;
        for (int i = 0; i < 10; i++)
        {
            float width = i < 5 ? 1.65f : 3.1f;
            float depth = (i % 5) switch { 0 => 2.5f, 1 or 2 => .5f, _ => 2.4f };
            float across = i % 5 == 0 ? 0 : (i % 2 == 1 ? -width : width);
            var point = at + front * depth + right * across;
            if (!FloorRoute.Ground(point, out var floor) || OffLimits(floor) || Mathf.Abs(floor.y-at.y) > .26f) continue;
            bend = floor + Vector3.up * .05f;
            if (ClearRun(at, bend) && ClearRun(bend, focus)) return true;
        }
        bend = default;
        return false;
    }

    static bool ClearRun(Vector3 floor, Vector3 here)
    {
        Vector3 toward = here - floor;
        float distance = toward.magnitude;
        if (distance < .85f) return FloorRoute.Clear(floor, here);
        if (Physics.SphereCast(floor + Vector3.up * .28f, .18f, toward, out _, distance - .8f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        // A clear line can still cross an unbridged shaft.
        for (float d = .75f; d < distance - .5f; d += .75f)
        {
            Vector3 point = Vector3.Lerp(floor, here, d / distance);
            if (!Physics.Raycast(point + Vector3.up * .25f, Vector3.down, .75f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        }
        return true;
    }

    bool TryFloor(GameController game, Vector3 step, out Vector3 floor)
    {
        floor = default;
        if (!Physics.Raycast(step + Vector3.up * .45f, Vector3.down, out RaycastHit hit, 1.2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < .85f ||
            hit.rigidbody || hit.collider is CharacterController || hit.collider.GetComponentInParent<Interactable>()) return false;
        floor = hit.point + Vector3.up * .05f;
        if (OffLimits(floor) || (floor - game.Player.transform.position).sqrMagnitude < 25f ||
            Physics.CheckSphere(floor + Vector3.up * .24f, .26f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        if (Coop.Active && Coop.Partner && Coop.Partner.gameObject.activeSelf &&
            (floor - Coop.Partner.transform.position).sqrMagnitude < 25f) return false;
        return true;
    }

    Mummy Spawn(GameController game, Vector3 floor, Vector3[] route)
    {
        next = Random.Range(26f, 52f) * (game.State.difficulty == 0 ? 1.5f : 1f);
        beetle = Mummy.Spawn(floor, transform, game.State.room, 1f, EnemyKind.Scarab, roaming: true);
        if (beetle) beetle.approach = route;
        return beetle;
    }
}
