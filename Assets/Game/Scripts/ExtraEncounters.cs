using System.Collections.Generic;
using UnityEngine;

// A sentry patrols a run of open passage. Each patrol uses the floor planner's
// centre line, including corners and steps, without adding a pathfinder.
internal sealed class ExtraEncounters : MonoBehaviour
{
    Route passage;
    int first, last, target, step = -1;
    float stalled, previousDistance, turn;
    internal float Pace { get; private set; }
    internal Route Passage => passage;
    internal int Corner { get; private set; } = -1;

    // Favour the far side of a turn. Both outgoing cells and the cell on
    // approach must have walkable floor. A straight run retains its roamer.
    static int Bend(Route route, int first, int last)
    {
        int best = -1, score = int.MaxValue;
        for (int i=first; i<last; ++i)
        {
            var from = route.line[i] - route.line[i-1];
            var to = route.line[i+1] - route.line[i];
            if (from.sqrMagnitude != 1 || to.sqrMagnitude != 1 || from == to || from == -to) continue;
            int cost = Mathf.Abs(2*i+1-first-last);
            if (cost < score) { best = i; score = cost; }
        }
        return best;
    }

    // Called last, while building IDs. Only the expedition layout and difficulty
    // select enemies. Local supplies, player position and live physics can differ
    // when a partner joins or an earlier expedition is restored.
    internal static void Build(LevelData level, Transform root, int layoutSeed)
    {
        var main = new List<Route>();
        var side = new List<Route>();
        foreach (Route route in Layout.Routes)
        {
            // Layout gives every sealed or trapped route a straight stretch.
            if (route.straight || route.line.Count < 12 ||
                route.a.room == level.rooms[0].id || route.b.room == level.rooms[0].id ||
                route.a.room == "gate" || route.b.room == "gate") continue;
            (route.b.room.StartsWith("x-", System.StringComparison.Ordinal) ? side : main).Add(route);
        }

        var foes = Codex.FoesOn(level);
        foes.RemoveAll(kind => kind != EnemyKind.Mummy && kind != EnemyKind.Skeleton &&
            kind != EnemyKind.Cobra && kind != EnemyKind.Bat);
        if (foes.Count == 0) return;

        var random = new System.Random(layoutSeed ^ 0x31dc12);
        int next = random.Next(foes.Count);
        int available = main.Count + side.Count;
        int original = Mathf.Min(Difficulty.MaxAttackers + 1, available);
        int existing = Difficulty.MaxAttackers * 2 + (level.number >= 4 ? 1 : 0);
        int wanted = Mathf.Min(available * 2, existing + Difficulty.MaxAttackers);
        var routes = new List<Route>(wanted);
        // Draw the same first routes in the same order as earlier expeditions.
        // Exhaust the available halls before assigning a second, separate beat.
        for (int i = 0; i < Mathf.Min(available, wanted); i++)
        {
            // Include the main journey and a side trip even on Explorer.
            var pool = main.Count == 0 || (i == 1 && side.Count > 0) ? side : main;
            if (i>=existing)
            {
                int bend = main.FindIndex(r => Bend(r,2,r.line.Count-3)>=0);
                if (bend>=0) pool = main;
                else if (side.Exists(r => Bend(r,2,r.line.Count-3)>=0)) pool = side;
            }
            int pick = i>=existing ? pool.FindIndex(r => Bend(r,2,r.line.Count-3)>=0) : -1;
            if (pick<0) pick = random.Next(pool.Count);
            Route route = pool[pick];
            pool.RemoveAt(pick);
            routes.Add(route);
        }
        // Preserve the previous draw and the kinds of existing saves. Give
        // additional posts to bends first, never a third sentry in one hall.
        for (int i = 0; routes.Count < Mathf.Min(existing,wanted); i++) routes.Add(routes[i]);
        for (int bends=1; bends>=0 && routes.Count<wanted; --bends)
            for (int i=0; i<available && routes.Count<wanted; ++i)
            {
                var candidate = routes[i];
                if (routes.LastIndexOf(candidate) != i) continue;
                if (bends == 1 && Bend(candidate,candidate.line.Count/2+1,candidate.line.Count-3) < 0) continue;
                routes.Add(candidate);
            }

        // Append reinforcements after the original draw. This preserves every earlier
        // enemy's key and kind, even on layouts where two posts share a passage.
        int limit = Mathf.Min(available * 2, wanted + Difficulty.MaxAttackers);
        for (int i = routes.Count; i < limit && (main.Count > 0 || side.Count > 0); i++)
        {
            var pool = main.Count == 0 ? side : main;
            int index = 0;
            for (int j = 1; j < pool.Count; j++)
                if (pool[j].line.Count > pool[index].line.Count) index = j;
            routes.Add(pool[index]);
            pool.RemoveAt(index);
        }
        while (routes.Count < limit)
        {
            int longest = -1;
            for (int i = 0; i < available; i++)
                if (routes.LastIndexOf(routes[i]) == i &&
                    (longest < 0 || routes[i].line.Count > routes[longest].line.Count)) longest = i;
            if (longest < 0) break;
            routes.Add(routes[longest]);
        }

        bool peaceful = GameController.Instance.State.peaceful;
        // Mummy.Spawn varies its circling direction. Extra patrols must not
        // advance the random stream used by scarabs or subsequent systems.
        var saved = Random.state;
        for (int i = 0; i < routes.Count; i++)
        {
            Route route = routes[i];
            EnemyKind kind = foes[next++ % foes.Count];
            // Bats hold a fixed altitude and cannot follow a flight of stairs.
            if (kind == EnemyKind.Bat && route.a.face.y != route.b.face.y) kind = foes[next++ % foes.Count];

            string area = "passage/" + route.a.room + "/" + route.b.room;
            WorldKeys.Area = area;
            if (peaceful)
            {
                // A fighting lock can turn an existing save Peaceful. Its
                // defeated sentries still need to resolve, without spawning.
                WorldKeys.Enemy(++Mummy.NextNet, kind);
                continue;
            }
            if (i == original) saved = Random.state;
            int mid = route.line.Count / 2;
            int first = i >= available ? mid + 1 : 2;
            int last = routes.LastIndexOf(route) > i ? mid - 2 : route.line.Count - 3;
            int corner = Bend(route,first,last);
            int index = corner < 0 ? (first + last + 1) / 2 : corner + 1;
            if (corner >= 0)
            {
                // Cover both legs and pause on the blind side of the turn.
                first = Mathf.Max(first,corner-3);
                last = Mathf.Min(last,corner+4);
            }
            var sentry = Mummy.Spawn(Station(route, index), root, area, level.mummyStrength, kind);
            sentry.transform.rotation = Quaternion.LookRotation(Heading(route, index));
            var patrol = sentry.gameObject.AddComponent<ExtraEncounters>();
            patrol.passage = route;
            patrol.Corner = corner;
            patrol.first = first;
            patrol.last = last;
            patrol.target = index;
            patrol.Pace = kind switch
            {
                EnemyKind.Bat => 1.95f,
                EnemyKind.Cobra => 1.4f,
                EnemyKind.Skeleton => 1.16f,
                _ => .84f
            };
            sentry.AssignPatrol(patrol);
        }
        if (!peaceful && routes.Count > original) Random.state = saved;
    }

    static Vector3 Heading(Route route, int index)
    {
        Vector2Int toward = route.line[index - 1] - route.line[index];
        return new Vector3(toward.x, 0, toward.y);
    }

    // Every centre-line cell has a three-cell-wide floor. Keep the middle
    // lane clear and use the actual riser height on a stairway.
    static Vector3 Station(Route route, int index)
    {
        Vector3 point = Layout.CellCentre(route.line[index], 0) + Vector3.Cross(Vector3.up, Heading(route, index)) * .95f;
        point.y = Mathf.Round(route.floor[Layout.Cell(point)] * 100f) / 100f;
        return point;
    }

    // Only pursue explorers in this passage. Room and trap boundaries also
    // apply to pursuit, so a patrol can't follow an explorer back to camp.
    internal bool Contains(Vector3 point)
    {
        return passage.floor.TryGetValue(Layout.Cell(point), out float y) && Mathf.Abs(y - point.y) < 1.8f;
    }

    internal void ReturnToBeat()
    {
        float best = float.PositiveInfinity;
        for (int i = 0; i < passage.line.Count; i++)
        {
            float d = (Layout.CellCentre(passage.line[i], transform.position.y) - transform.position).sqrMagnitude;
            if (d < best) { best = d; target = i; }
        }
        turn = stalled = previousDistance = 0;
    }

    internal Vector3 PatrolStep()
    {
        if (turn > 0) { turn -= Time.deltaTime; return Vector3.zero; }
        Vector3 to = Layout.CellCentre(passage.line[target], transform.position.y) - transform.position;
        float distance = to.magnitude;
        if (previousDistance > 0 && distance > previousDistance - Pace * Time.deltaTime * .12f)
            stalled += Time.deltaTime;
        else stalled = 0;
        previousDistance = distance;

        // A crate or a second actor may block a corner. Turn around instead
        // of pushing through the obstruction or cutting across the rock.
        if (distance < .21f || stalled > .8f)
        {
            if (target <= first || target >= last || stalled > .8f)
            {
                int next = target <= first ? 1 : target >= last ? -1 : -step;
                if (next != step) turn = .32f;
                step = next;
            }
            if (target == Corner + 1 && Corner >= 0 && stalled <= .8f)
                turn = Mathf.Max(turn,.55f + .33f*Difficulty.MaxAttackers);
            if (target < first) step = 1;
            if (target > last) step = -1;
            target += step;
            previousDistance = stalled = 0;
            return Vector3.zero;
        }
        return to * Mathf.Min(Pace / distance, 1 / Mathf.Max(Time.deltaTime, .001f));
    }

    // Older saves can resume right where a sentry now stands. Only move a
    // surviving actor after restoration, preserving its ID and its passage.
    internal static void ClearReturnSpot(Transform root, Vector3 position)
    {
        var sentries = root.GetComponentsInChildren<ExtraEncounters>();
        foreach (var sentry in sentries)
        {
            if ((sentry.transform.position - position).sqrMagnitude >= 9f) continue;
            Route route = sentry.passage;
            // A second sentry can share this route. Never move one onto the
            // other, even for an older save in the middle of a short passage.
            int far = -1;
            float best = 0;
            for (int i = 2; i < route.line.Count - 2; i++)
            {
                var spot = Station(route, i);
                float distance = (spot - position).sqrMagnitude;
                if (distance < 9 || distance <= best) continue;
                bool free = true;
                foreach (var other in sentries)
                    if (other != sentry && (spot - other.transform.position).sqrMagnitude < 1.44f) free = false;
                if (!free) continue;
                far = i;
                best = distance;
            }
            if (far < 0) continue;
            var controller = sentry.GetComponent<CharacterController>();
            controller.enabled = false;
            sentry.transform.SetPositionAndRotation(Station(route, far), Quaternion.LookRotation(Heading(route, far)));
            controller.enabled = true;
            sentry.ReturnToBeat();
        }
    }
}
