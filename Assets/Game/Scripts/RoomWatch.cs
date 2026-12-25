using System;
using System.Collections.Generic;
using UnityEngine;

// New posts are appended after the existing world is numbered. Ranking uses the
// level plan, never the set of survivors from an expedition or live physics.
internal sealed class RoomWatch : MonoBehaviour
{
    internal static void Build(LevelData level, Transform parent, int seed, SurveySupplies supplies,
        Func<string, List<Vector3>> occupied)
    {
        var rooms = new List<RoomData>();
        foreach (var r in level.rooms)
            if (r.id is not ("camp" or "gate" or "x-levers" or "x-treasury" or "x-guard"))
                rooms.Add(r);
        int Population(RoomData room)
        {
            int n = room.id == "hub" && level.number == 5 ? 1 : 0;
            foreach (var spawn in level.spawns)
                if (spawn.room == room.id && spawn.kind != "ankh")
                    n += spawn.kind is "scarabs" or "cobras" or "bats" or "skeletons" ? 2 : 1;
            return n;
        }
        var random = new System.Random(unchecked(seed ^ level.number * 30671 ^ 0x5451));
        bool peaceful = GameController.Instance.State.peaceful;
        var saved = UnityEngine.Random.state;
        Physics.SyncTransforms();
        int count = Math.Min(rooms.Count, Difficulty.MaxAttackers * 2);
        for (int i = 0; i < count; i++)
        {
            int index = i, lowest = Population(rooms[i]), ties = 1;
            for (int j = i + 1; j < rooms.Count; j++)
            {
                int n = Population(rooms[j]);
                if (n < lowest) { lowest = n; index = j; ties = 1; }
                else if (n == lowest && random.Next(++ties) == 0) index = j;
            }
            var room = rooms[index];
            rooms[index] = rooms[i];
            rooms[i] = room;
            int start = (int)((uint)seed % 12) + i + level.number;
            var kind = (start & 1) == 0 ? EnemyKind.Mummy : EnemyKind.Skeleton;
            WorldKeys.Area = "watch/" + room.id;
            if (peaceful || !FindSpot(room, start, supplies, occupied(room.id), out var at))
            {
                WorldKeys.Enemy(++Mummy.NextNet, kind);
                if (!peaceful) Debug.LogWarning("[Watch] no safe post in " + room.id);
                continue;
            }
            var guard = Mummy.Spawn(at, parent, room.id, level.mummyStrength, kind);
            guard.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(WorldBuilder.Center(room) - at, Vector3.up));
            guard.gameObject.AddComponent<RoomWatch>();
            occupied(room.id).Add(at);
        }
        UnityEngine.Random.state = saved;
    }

    static bool FindSpot(RoomData room, int start, SurveySupplies supplies, List<Vector3> occupied, out Vector3 best)
    {
        var centre = WorldBuilder.Center(room);
        best = default;
        float high = .88f;
        // Stay away from entrances, trap lips, chests, the revival point and
        // other actors. Score before calling Physics so most candidates are cheap.
        for (int i = 0; i < 48; i++)
        {
            float angle = (i + start) * Mathf.PI / 6 + .23f * (i / 12);
            float radius = (i / 12) switch { 0 => .54f, 1 => .36f, 2 => .67f, _ => .21f };
            var p = centre + new Vector3(Mathf.Sin(angle) * radius * room.width / 2, 0, Mathf.Cos(angle) * radius * room.depth / 2);
            float score = 9;
            foreach (var q in occupied) score = Mathf.Min(score, (p - q).sqrMagnitude);
            foreach (var c in supplies.Chests)
                if (room.id == c.room) score = Mathf.Min(score, (p - c.target.transform.position).sqrMagnitude * .5f);
            if (score <= high ||
                Physics.CheckCapsule(p + Vector3.up * .55f, p + Vector3.up * 1.56f, .51f, ~0, QueryTriggerInteraction.Ignore) ||
                !Physics.Raycast(p + Vector3.up * .35f, Vector3.down, out var hit, .54f, ~0, QueryTriggerInteraction.Ignore) ||
                hit.normal.y < .9f || Mathf.Abs(hit.point.y - p.y) > .15f) continue;
            best = hit.point;
            high = score;
            if (score >= 8) break;
        }
        return high > .88f;
    }
}
