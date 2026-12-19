using System.Collections.Generic;
using UnityEngine;

// Only the group ahead of the local camera needs an animated mesh. The room
// selection is deterministic and independent of combat, treasure and the
// solitary cat's timer. The existing visited-room save prevents repeat scares.
internal sealed class RoomCats : MonoBehaviour
{
    const int RoomsPerFloor = 6, MaxCats = 5;
    sealed class Visitor
    {
        internal Transform body;
        internal TempleCatArt art;
        internal Vector3 perch, destination;
        internal float speed, delay, duration, turn, fade;
        internal int coat;
    }

    readonly Visitor[] cats = new Visitor[MaxCats];
    readonly List<Door> doors = new();
    readonly HashSet<string> scattered = new();
    System.Random rng;
    RoomData room;
    Vector3 doorway;
    float nextCheck, age, flight, nextSight;
    bool outOfSight;
    bool called, leaving;
    int count;
    internal bool Active => room != null;
#if PYRAMID_QA
    internal int Count => count;
    internal bool Scattering => Active && leaving;
    internal string Room => room?.id;
    internal Transform Member(int index) => cats[index].body;
    internal IReadOnlyList<Door> Doors => doors;
#endif

    internal static RoomCats Install(Transform parent, int seed)
    {
        var group = Shapes.Root("Cats of the pharaoh", parent, Vector3.zero).AddComponent<RoomCats>();
        group.rng = new System.Random(seed ^ 0x5b13d);
        // The first hall always has cats. Split the rest between the open
        // branches and the inner shrines, leaving camp and the boss in peace.
        var chosen = new HashSet<string> { "hub" };
        var open = new List<string> { "west", "east", "x-store", "study", "x-levers" };
        var inner = new List<string> { "west-shrine", "east-shrine", "north-shrine", "x-treasury", "x-vault", "x-chamber" };
        while (chosen.Count < RoomsPerFloor)
        {
            var pool = chosen.Count <= 3 ? open : inner;
            int i = group.rng.Next(pool.Count);
            chosen.Add(pool[i]);
            pool.RemoveAt(i);
        }
        foreach (var route in Layout.Routes)
        {
            if (chosen.Contains(route.a.room)) group.doors.Add(route.a);
            if (chosen.Contains(route.b.room)) group.doors.Add(route.b);
        }
        for (int i = 0; i < MaxCats; ++i)
        {
            var body = Shapes.Root("Temple cat " + (i+1), group.transform, Vector3.zero).transform;
            group.cats[i] = new Visitor { body = body, art = new TempleCatArt(body, i * 1.41f) };
        }
        return group;
    }

    float Range(float min, float max) => Mathf.Lerp(min, max, (float)rng.NextDouble());

    static bool InsidePartner(RoomData chamber) => Coop.Active && Coop.Partner &&
        Coop.Partner.gameObject.activeInHierarchy && !Coop.Partner.Fallen &&
        GameController.InsideRoom(chamber, Coop.Partner.transform.position);

    void Approach(GameController game, Vector3 player)
    {
        if (game.Player.HeadUnderwater || game.View.haunting?.Figure) return;
        foreach (var door in doors)
        {
            if (game.State.visited.Contains(door.room) || scattered.Contains(door.room)) continue;
            var edge = door.face - door.outward * Layout.WallThickness;
            var delta = player - edge;
            float distance = Vector3.Dot(delta, door.outward);
            if (distance < .1f || distance > 14 || Mathf.Abs(delta.y) > 2.7f ||
                Mathf.Abs(Vector3.Dot(delta, Vector3.Cross(Vector3.up, door.outward))) > 2.8f) continue;
            var chamber = LevelLoader.FindRoom(game.Level, door.room);
            if (InsidePartner(chamber) || !FloorRoute.Clear(player, edge)) continue;
            if (Gather(chamber, edge, -door.outward)) return;
        }
    }

    bool Gather(RoomData chamber, Vector3 entrance, Vector3 into)
    {
        Vector3 right = Vector3.Cross(Vector3.up, into);
        int wanted = rng.Next(3, MaxCats + 1);
        int firstCoat = rng.Next(3);
        count = 0;
        for (int i = 0; i < wanted; ++i)
        {
            // Offset both the rows and their depth so eyes do not form a line.
            float side = 2f * i / (wanted - 1) - 1;
            for (int attempt = 0; attempt < 18; ++attempt)
            {
                // Watch from behind the threshold. Leave a sight line between
                // groups on either side, with shorter routes in small shrines.
                float wing = Mathf.Abs(side) < .1f ? (firstCoat == 0 ? -1 : 1) : Mathf.Sign(side);
                float across = wing * (.85f + Mathf.Abs(side) * (1.05f + .28f * wanted)) + Range(-.38f, .38f);
                float deep = (attempt < 12 ? Range(6.6f, 8.95f) : Range(5.55f, 7.15f)) + (i % 2) * .67f;
                var guess = entrance + into * deep + right * across;
                if (!FloorRoute.Ground(guess, out var p) || !GameController.InsideRoom(chamber, p) ||
                    Mathf.Abs(p.y - chamber.floor) > .3f ||
                    !FloorRoute.Clear(entrance, p) || !ClearSite(p)) continue;
                var escape = Escape(chamber, p, into, side);
                if (escape == p) continue;
                var cat = cats[count];
                // Some cats amble toward a lookout while others wait. Keep
                // every step on a stretch we already checked for their dash.
                cat.perch = p;
                Vector3 start = p;
                if (i % 2 == 1 || i == 0 && wanted == 3)
                {
                    var step = Vector3.Lerp(p, escape, .24f);
                    if (FloorRoute.Ground(step, out var stroll) && ClearSite(stroll)) start = stroll;
                }
                Vector3 facing = start == p ? entrance - p : p - start;
                cat.body.SetPositionAndRotation(start, Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, Vector3.up)));
                cat.body.localScale = Vector3.one * Range(1.35f, 1.62f);
                cat.coat = (firstCoat + count) % 3;
                cat.speed = Range(3.6f, 4.8f);
                cat.delay = Range(0, .17f);
                cat.turn = Range(-15, 15);
                cat.fade = 0;
                cat.destination = escape;
                ++count;
                break;
            }
        }
        if (count < 3) { count = 0; return false; }
        room = chamber;
        doorway = entrance;
        age = flight = nextSight = 0;
        outOfSight = called = leaving = false;
        return true;
    }

    bool ClearSite(Vector3 p)
    {
        for (int j = 0; j < count; ++j)
            if ((cats[j].perch - p).sqrMagnitude < 1.2f || (cats[j].body.position - p).sqrMagnitude < 1.2f)
                return false;
        return !Physics.CheckCapsule(p + Vector3.up * .2f, p + Vector3.up * .53f, .19f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    Vector3 Escape(RoomData chamber, Vector3 start, Vector3 into, float side)
    {
        // Fan away from the doorway. If a column interrupts a route, shorten
        // or turn it. Reject a cornered spot and try another patch of stone.
        float angle = side * 76 + Range(-10, 10);
        for (int i = 0; i < 12; ++i)
        {
            float offset = i % 3 == 0 ? 0 : i % 3 == 1 ? -24 : 24;
            Vector3 direction = Quaternion.Euler(0, Mathf.Clamp(angle + offset, -89, 89), 0) * into;
            float length = 4.3f - (i / 3) * .96f;
            var point = start + direction * length;
            if (!GameController.InsideRoom(chamber, point + direction * .43f) ||
                !FloorRoute.Ground(point, out var destination) || !FloorRoute.Walkable(start, destination)) continue;
            if (!Physics.SphereCast(start + Vector3.up * .26f, .16f, direction, out _, length + .2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return destination;
        }
        return start;
    }

    void ClearGroup()
    {
        for (int i = 0; i < count; ++i) cats[i].art.Pose(0, 0, 0, false);
        room = null;
        count = 0;
    }

    void Update()
    {
        var game = GameController.Instance;
        if (!game || !game.Player || game.View?.roomCats != this) return;
        if (game.TitleOpen || game.State.won || game.Ascending || game.LevelFinished || game.DeathTimer > 0)
        { if (Active) ClearGroup(); return; }
        if (game.Paused) return;
        var player = game.Player.transform.position;
        float dt = Time.deltaTime;
        if (!Active)
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + .12f;
            Approach(game, player);
            if (!Active) return;
        }

        age += dt;
        if (!leaving && (GameController.InsideRoom(room, player) || InsidePartner(room)))
        {
            scattered.Add(room.id);
            leaving = true;
            for (int i = 0; i < count; ++i)
            {
                var cat = cats[i];
                float distance = Vector3.Distance(cat.body.position, cat.destination);
                cat.duration = Mathf.Clamp(distance / cat.speed + .45f, .83f, 1.58f);
            }
        }
        // Let a player change their mind and take a different corridor. A
        // group behind a wall must not block the next one or meow through it.
        if (!leaving && age >= nextSight)
        {
            nextSight = age + .2f;
            outOfSight = (player - doorway).sqrMagnitude > 17 * 17 || !FloorRoute.Clear(player, doorway);
        }
        bool distant = (!leaving && outOfSight) || game.Player.HeadUnderwater;
        if (!called && !distant && (leaving || age > .82f) && !Voice.Speaking)
        {
            Sound.PlayAt(leaving ? "cat_chirp" : "cat_call", cats[count/2].body.position + Vector3.up * .4f, .68f, .08f);
            called = true;
        }
        if (leaving) flight += dt;
        bool visible = false;
        for (int i = 0; i < count; ++i)
        {
            var cat = cats[i];
            var body = cat.body;
            float elapsed = flight - cat.delay;
            float travelled = 0;
            if (leaving && elapsed > 0)
            {
                var direction = cat.destination - body.position;
                FloorRoute.Face(body, direction, 790);
                if (direction.sqrMagnitude > .0064f && Vector3.Dot(body.forward, direction.normalized) > .77f &&
                    !FloorRoute.Step(body, cat.destination, cat.speed, out travelled))
                    cat.duration = Mathf.Min(cat.duration, elapsed + .37f);
            }
            else if (!leaving && (body.position - cat.perch).sqrMagnitude > .0016f)
            {
                if (!FloorRoute.Step(body, cat.perch, .62f, out travelled)) cat.perch = body.position;
            }
            else
            {
                // Settle the paws. The neck can turn without making the
                // entire animal rotate back and forth on the spot.
                FloorRoute.Face(body, Quaternion.Euler(0, cat.turn, 0) * (doorway - body.position), 54);
            }
            bool gone = distant || (leaving && elapsed >= cat.duration - .45f);
            cat.fade = Mathf.MoveTowards(cat.fade, gone ? 0 : 1, dt * (gone ? 2.2f : 2.8f));
            float shy = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.65f, 5.6f, Vector3.Distance(player, body.position)));
            cat.art.Pose(cat.coat, cat.fade * shy, travelled, leaving);
            visible |= cat.fade > 0;
        }
        if (!visible) ClearGroup();
    }
}
