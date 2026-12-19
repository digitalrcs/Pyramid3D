using UnityEngine;

// A local apparition. No collider, combat target, loot, warning, map marker,
// shared pickup ID or change to the random stream used by puzzles and enemies.
internal sealed class TempleCat : MonoBehaviour
{
    internal const float FirstVisit = 105f;
    const float Shy = 6.7f, Vanish = 4.7f, FollowGap = 8.25f;
    TempleCatArt art;
    System.Random rng;
    ScarabRoaming grounds;
    Vector3 goal, lastObserver;
    Transform observer;
    float age, linger, rethink, fade, escape, next;
    bool meowed, leaving, following;
    int coat;
    internal bool Visiting { get; private set; }
    internal bool Fleeing => escape > 0;
#if PYRAMID_QA
    internal bool Called => meowed;
#endif

    internal static TempleCat Install(Transform parent, int floorSeed)
    {
        var actor = Shapes.Root("Pharaoh’s cat", parent, Vector3.zero);
        var cat = actor.AddComponent<TempleCat>();
        cat.grounds = parent.GetComponent<ScarabRoaming>();
        cat.rng = new System.Random(floorSeed ^ 0x50ba);
        cat.art = new TempleCatArt(actor.transform);
        return cat;
    }

    float Range(float low, float high) => Mathf.Lerp(low, high, (float)rng.NextDouble());

    Transform Nearest(GameController game, Vector3 point)
    {
        var me = game.Player.transform;
        if (!Coop.Active || !Coop.Partner || !Coop.Partner.gameObject.activeInHierarchy || Coop.Partner.Fallen) return me;
        var partner = Coop.Partner.transform;
        return (partner.position - point).sqrMagnitude < (me.position - point).sqrMagnitude ? partner : me;
    }

    bool Quiet(GameController game)
    {
        if (game.View.roomCats.Active || grounds.Sanctuary(game.Player.transform.position) || game.View.haunting?.Figure ||
            game.Player.HeadUnderwater || Voice.Speaking) return false;
        foreach (var foe in Mummy.All)
            if (foe && foe.IsHunting && (foe.transform.position - game.Player.transform.position).sqrMagnitude < 81f) return false;
        return true;
    }

    bool Open(Vector3 p) => !grounds.Sanctuary(p) && !Physics.CheckCapsule(
        p + Vector3.up * .17f, p + Vector3.up * .49f, .16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

    bool Arrive(GameController game)
    {
        var me = game.Player.transform;
        // Prefer the fringe of the view. In narrow passages try an
        // offset beside the far jamb before falling back to the centre.
        float side = rng.Next(2) == 0 ? -1 : 1;
        for (int i = 0; i < 32; ++i)
        {
            float angle = i < 10 ? ((i / 2) switch { 0 => 32, 1 => 24, 2 => 16, 3 => 8, _ => 5 })
                * (i % 2 == 0 ? side : -side) : (i - 10) * 18f * side;
            var candidate = me.position + Quaternion.Euler(0, angle, 0) * me.forward *
                (i < 21 ? Range(8.65f, 10.8f) : Range(7.65f, 9.05f));
            if (!FloorRoute.Ground(candidate, out var p) || !Open(p) ||
                (Nearest(game, p).position - p).sqrMagnitude < 57 ||
                !FloorRoute.Clear(me.position, p) || !FloorRoute.Walkable(me.position, p)) continue;
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(me.position - p, Vector3.up)));
            coat = (coat + 1 + rng.Next(2)) % 3;
            transform.localScale = Vector3.one * Range(1.32f, 1.53f);
            Visiting = true;
            observer = null;
            meowed = leaving = following = false;
            fade = age = escape = 0;
            linger = Range(15f, 25f);
            goal = p;
            rethink = 1.45f;
            game.State.catWait = Range(185f, 315f);
            return true;
        }
        return false;
    }

    void Depart()
    {
        if (!Visiting) return;
        Visiting = false;
        escape = 0;
        art.Pose(coat, 0, 0, false);
    }

    void Update()
    {
        var game = GameController.Instance;
        if (!game || !game.Player || game.View?.cat != this) return;
        if (game.TitleOpen || game.State.won || game.Ascending || game.LevelFinished || game.DeathTimer > 0)
        { Depart(); return; }
        if (game.Paused) return;
        float dt = Time.deltaTime;
        if (!Visiting)
        {
            game.State.catWait = Mathf.Max(0, game.State.catWait - dt);
            if (game.State.catWait > 0 || Time.time < next) return;
            next = Time.time + 4;
            if (!Quiet(game) || !Arrive(game)) return;
        }
        age += dt;
        var at = transform.position;
        var nearest = Nearest(game, at);
        bool entered = observer == nearest && !Fleeing && CrossedThreshold(game.Level, lastObserver, nearest.position, at);
        observer = nearest;
        lastObserver = observer.position;
        Vector3 away = Vector3.ProjectOnPlane(at - observer.position, Vector3.up);
        float gap = away.magnitude;
        if (gap <= Vanish || (game.Player.transform.position - at).sqrMagnitude > 22 * 22 ||
            Underworld.InWater(game.Player.transform.position)) { Depart(); return; }
        if ((entered || gap < Shy) && !Fleeing) Scatter(away);
        if (age >= linger || (Fleeing && age - escape > 1.12f) || game.View.haunting?.Figure) leaving = true;
        fade = Mathf.MoveTowards(fade, leaving ? 0 : 1, dt * (leaving ? (Fleeing ? 2.8f : .91f) : 1.24f));
        if (fade <= 0 && leaving) { Depart(); return; }

        if (!meowed && age >= .98f && !Fleeing && !leaving && !Voice.Speaking)
        {
            Sound.PlayAt(rng.Next(2) == 0 ? "cat_call" : "cat_chirp", at + Vector3.up * .37f, .64f, .07f);
            meowed = true;
        }
        // Catch up when the explorer walks away. Keep a larger gap on
        // approach than the flight distance so the cat cannot chase into reach.
        bool track = observer == game.Player.transform && gap > (following ? FollowGap + .4f : FollowGap + 2.4f);
        if (!Fleeing && (age >= rethink || track != following))
        {
            following = track;
            rethink = age + (following ? .28f : Range(1.6f, 3.1f));
            goal = at;
            // Follow footprints from a distance, otherwise pace across the
            // passage and pause to watch with both eyes facing the explorer.
            if (following)
            {
                if (FloorRoute.Follow(game, at, FollowGap, out var step)) goal = step;
                else Stroll(-away.normalized, Mathf.Min(2.8f, gap - FollowGap), false);
            }
            else if (rng.Next(4) != 0)
            {
                Vector3 across = Vector3.Cross(Vector3.up, away.normalized) * (rng.Next(2) == 0 ? 1 : -1);
                Stroll(across, Range(1.25f, 2.65f), false);
            }
        }
        Vector3 to = goal - at;
        to.y = 0;
        float travelled = 0;
        bool moving = to.sqrMagnitude > .018f;
        float pace = Fleeing ? 3.45f : following ? Mathf.Clamp((gap - FollowGap) * 1.28f, .91f, 5.25f) : .97f;
        FloorRoute.Face(transform, moving ? to : -away, Fleeing ? 770 : following ? 365 : 180);
        if (moving && Vector3.Dot(to.normalized, transform.forward) > .8f)
        {
            if (!FloorRoute.Step(transform, goal, pace, out travelled)) goal = at;
        }
        // A sprinting explorer can cross the last metre before a cat turns.
        // The apparition dissolves rather than ever colliding with a player.
        float proximity = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Vanish, Shy, gap));
        art.Pose(coat, fade * proximity, travelled, pace > 1.8f);
    }

    // Re-enabling a controller (for example when restoring a view) can fire
    // a trigger while already inside. Only a real crossing scares the cat.
    static bool CrossedThreshold(LevelData level, Vector3 previous, Vector3 current, Vector3 cat)
    {
        if (previous == current) return false;
        foreach (var chamber in level.rooms)
            if (GameController.InsideRoom(chamber, cat) && GameController.InsideRoom(chamber, current) &&
                !GameController.InsideRoom(chamber, previous)) return true;
        return false;
    }

    void Scatter(Vector3 away)
    {
        escape = Mathf.Max(.001f, age);
        if (!Stroll(away.normalized, 3.8f, true)) leaving = true;
    }

    bool Stroll(Vector3 direction, float length, bool retreat)
    {
        var here = transform.position;
        goal = here;
        for (int i = 0; i < 7; ++i)
        {
            float turn = ((i+1)/2) * (i%2 == 0 ? 1 : -1) * 24;
            var p = here + Quaternion.Euler(0, turn, 0) * direction * length;
            if (!FloorRoute.Ground(p, out var floor) || !Open(floor) || !FloorRoute.Walkable(here, floor)) continue;
            if (!retreat && (Nearest(GameController.Instance, floor).position - floor).sqrMagnitude < 55) continue;
            goal = floor;
            return true;
        }
        return false;
    }
}
