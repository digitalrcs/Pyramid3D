// One wandering scarab at a time, separate from authored nests and Anubis's swarm.
// Its short approach follows recent footsteps, including bends in the passages.
using UnityEngine;

internal sealed class ScarabRoaming : MonoBehaviour
{
    RoomData camp, hall;
    float next;
    Mummy beetle;

    internal static void Install(LevelData level, Transform root)
    {
        var roaming = root.gameObject.AddComponent<ScarabRoaming>();
        roaming.camp = level.rooms[0];
        foreach (RoomData room in level.rooms)
            if (GrandHall.Is(level, room)) { roaming.hall = room; break; }
        roaming.next = Random.Range(15f, 28f);
    }

    internal bool Sanctuary(Vector3 point) => GameController.InsideRoom(camp, point) ||
        GameController.InsideRoom(hall, point) || Underworld.InWater(point);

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

        // Take a snapshot of at most fourteen footprints. A big gap means a teleport,
        // a fall, or an uncharted chamber. Never jump the gap or walk through a wall.
        var trail = game.Trail;
        Vector3 previous = here;
        for (int i = trail.Count - 1; useTrail && i >= 0 && i >= trail.Count - 14; i--)
        {
            Vector3 step = trail[i];
            if ((previous - step).sqrMagnitude > 6.25f || OffLimits(step)) break;
            previous = step;
            if ((here - step).sqrMagnitude < 36f || !TryFloor(game, step, out Vector3 floor)) continue;
            var route = new Vector3[trail.Count - i - 1];
            trail.CopyTo(i + 1, route, 0, route.Length);
            return Spawn(game, floor, route);
        }

        // An explorer lingering in a chamber may have no usable trail. Only pick a
        // clear, level run from the edges of the room, out of both explorers' view.
        float angle = Random.Range(0f, 360f);
        for (int i = 0; i < 12; i++)
        {
            Vector3 step = here + Quaternion.Euler(0f, angle + i * 30f, 0f) * Vector3.forward * Random.Range(5f, 8f);
            if (!TryFloor(game, step, out Vector3 floor) || Mathf.Abs(floor.y - here.y) > .35f) continue;
            if (!ClearRun(floor, here)) continue;
            return Spawn(game, floor, new[] { here });
        }
        return null;
    }

    static bool ClearRun(Vector3 floor, Vector3 here)
    {
        Vector3 toward = here - floor;
        float distance = toward.magnitude;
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
        Vector3 screen = game.Player.view.WorldToViewportPoint(floor + Vector3.up * .22f);
        if (screen.z > 0 && screen.x > -.1f && screen.x < 1.1f && screen.y > -.1f && screen.y < 1.1f) return false;
        if (Coop.Active && Coop.Partner && Coop.Partner.gameObject.activeSelf)
        {
            Transform partner = Coop.Partner.transform;
            Vector3 delta = floor - partner.position;
            if (delta.sqrMagnitude < 25f || Vector3.Dot(delta.normalized, partner.forward) > -.2f) return false;
        }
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
