using System.Collections.Generic;
using UnityEngine;

// A lone sentry in a passage adds a fight between chambers without packing
// another attacker into a puzzle, shrine or boss encounter.
internal sealed class ExtraEncounters : MonoBehaviour
{
    Route passage;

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
        int count = Mathf.Min(Difficulty.MaxAttackers + 1, main.Count + side.Count);
        for (int i = 0; i < count; i++)
        {
            // Include the main journey and a side trip even on Explorer.
            var pool = main.Count == 0 || (i == 1 && side.Count > 0) ? side : main;
            int pick = random.Next(pool.Count);
            Route route = pool[pick];
            pool.RemoveAt(pick);
            EnemyKind kind = foes[next++ % foes.Count];
            // Bats hold a fixed altitude and cannot follow a flight of stairs.
            if (kind == EnemyKind.Bat && route.a.face.y != route.b.face.y) kind = foes[next++ % foes.Count];

            string area = "passage/" + route.a.room + "/" + route.b.room;
            WorldKeys.Area = area;
            if (GameController.Instance.State.peaceful)
            {
                // A fighting lock can turn an existing save Peaceful. Its
                // defeated sentries still need to resolve, without spawning.
                WorldKeys.Enemy(++Mummy.NextNet, kind);
                continue;
            }
            int index = route.line.Count / 2;
            var sentry = Mummy.Spawn(Station(route, index), root, area, level.mummyStrength, kind);
            sentry.transform.rotation = Quaternion.LookRotation(Heading(route, index));
            sentry.gameObject.AddComponent<ExtraEncounters>().passage = route;
        }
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

    // Older saves can resume right where a sentry now stands. Only move a
    // surviving actor after restoration, preserving its ID and its passage.
    internal static void ClearReturnSpot(Transform root, Vector3 position)
    {
        foreach (var sentry in root.GetComponentsInChildren<ExtraEncounters>())
        {
            if ((sentry.transform.position - position).sqrMagnitude >= 9f) continue;
            Route route = sentry.passage;
            int far = 2, end = route.line.Count - 3;
            if ((Station(route, end) - position).sqrMagnitude > (Station(route, far) - position).sqrMagnitude) far = end;
            var controller = sentry.GetComponent<CharacterController>();
            controller.enabled = false;
            sentry.transform.SetPositionAndRotation(Station(route, far), Quaternion.LookRotation(Heading(route, far)));
            controller.enabled = true;
        }
    }
}
