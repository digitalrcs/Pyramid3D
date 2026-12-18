using UnityEngine;

// The mirror is held up at the doorway. The raised hood follows the visitor,
// folds at the base of the neck, then leads the coil into a hole in the stone.
internal sealed class SerpentGuardian : MonoBehaviour
{
    internal const float Setback = 1.25f;
    Transform body, hood;
    CobraSpine spine;
    string solved;
    int side;
    float age;
    bool leaving;
    internal bool Leaving => leaving;
    internal Transform Body => body;

    internal static Door DoorFor(LevelData level, HotspotData spot)
    {
        foreach (var puzzle in level.puzzles)
            if (puzzle.hotspot == spot.id)
                foreach (var route in Layout.Routes)
                    if (route.exit.requiresFlag == puzzle.flag && route.a?.room == spot.room)
                        return route.a;
        return null;
    }

    internal static void Build(Transform anchor, RoomData room, string flag)
    {
        var snake = anchor.gameObject.AddComponent<SerpentGuardian>();
        snake.solved = flag;
        anchor.gameObject.AddComponent<VoiceTrigger>().line = "serpent_greet";
        var model = Models.Spawn("enemy_cobra", anchor, Vector3.zero, 1.55f);
        if (!model) model = Models.Spawn("serpent", anchor, Vector3.zero, 1.1f);
        snake.body = model.transform;
        snake.spine = new CobraSpine(snake.body);
        snake.hood = Shapes.Root("Raised neck", snake.body, snake.spine.Anchor).transform;
        for (int i = 1; i <= 6; ++i)
        {
            var joint = snake.body.Find(i == 6 ? "Head" : "Body" + i);
            if (joint) joint.SetParent(snake.hood, true);
        }

        // Choose the longer side of the wall. The opening stays behind
        // after the last length of tail has vanished into the stone.
        snake.side = Vector3.Dot(WorldBuilder.Center(room) - anchor.position, anchor.right) >= 0 ? 1 : -1;
        var hole = Shapes.Root("Serpent burrow", anchor.parent,
            anchor.TransformPoint(new Vector3(snake.side * 3.42f, 0, -Setback + .015f))).transform;
        hole.rotation = anchor.rotation;
        Shapes.Part(PrimitiveType.Sphere, "Crevice", hole, Vector3.up * .18f,
            new Vector3(1.29f, 1.12f, .065f), Art.Named("obsidian"));
        for (int i = -3; i <= 3; i++)
        {
            float turn = i * 27;
            Vector3 at = Quaternion.Euler(0, 0, turn) * Vector3.up * .64f;
            var rotation = new Vector3(0, 0, turn);
            var centre = at + Vector3.up * .16f;
            Shapes.Part(PrimitiveType.Cube, "Carved block", hole, centre,
                new Vector3(.285f, i == 0 ? .25f : .191f, .164f),
                Art.Carving("Registry", new Vector2(.13f, .1f)), false, rotation);
            Shapes.Part(PrimitiveType.Cube, "Bronze lip", hole, centre - at * .115f + Vector3.forward * .079f,
                new Vector3(.26f, .023f, .025f), Art.Bronze(), false, rotation);
        }
        // Reflected light separates the hood and the coil from the dark floor.
        var bounce = Shapes.Root("Amber reflection", hole, new Vector3(-snake.side * 1.42f, 1.55f, .88f));
        Atmosphere.Bounce(bounce.transform, Vector3.zero, new Color(1f, .68f, .38f), 4.7f, 1.35f);
    }

    internal void Check(GameState state, bool restored)
    {
        if (!state.flags.Contains(solved) || leaving) return;
        leaving = true;
        GetComponent<Collider>().enabled = false;
        GetComponent<Interactable>().enabled = false;
        if (restored) gameObject.SetActive(false);
    }

    Vector3 Along(float distance)
    {
        float x = Mathf.Min(3.42f, distance);
        float bend = Mathf.SmoothStep(0, 1, (x - 2.45f) / .97f);
        float wave = Mathf.Sin(distance * 4.45f) * .185f * Mathf.Clamp01(x * 2) * (1 - bend);
        return new Vector3(side * (x + bend * (1 - bend) * .34f), 0,
            wave - .51f * bend - Mathf.Max(0, distance - 3.42f));
    }

    void Update()
    {
        var game = GameController.Instance;
        if (!game || !game.Player || game.View?.root != transform.parent || Time.deltaTime <= 0) return;
        if (!leaving)
        {
            var target = Coop.TargetFor(transform.position);
            var direction = transform.InverseTransformPoint(target.position);
            float yaw = Mathf.Clamp(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, -48, 48);
            hood.localRotation = Quaternion.Slerp(hood.localRotation,
                Quaternion.Euler(4 + 2.3f * Mathf.Sin(Time.time * 1.86f), yaw, -yaw * .085f), 1 - Mathf.Exp(-4 * Time.deltaTime));
            return;
        }

        age += Time.deltaTime;
        // Give the mirror a beat to catch her eye, then lead with the head.
        float bow = Mathf.SmoothStep(0, 1, (age - .42f) / .74f);
        float distance = Mathf.Max(0, age - .89f) * 2.63f;
        Vector3 point = Along(distance);
        var tangent = Along(distance + .042f) - point;
        float turn = Mathf.SmoothStep(0, 1, (age - .58f) / .56f);
        body.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.LookRotation(tangent), turn);
        body.localPosition = point;
        hood.localRotation = Quaternion.Slerp(hood.localRotation,
            Quaternion.Euler(5 + 67 * bow, side * Mathf.Sin(4.45f * distance + .62f) * 11 * bow, 0),
            1 - Mathf.Exp(-12 * Time.deltaTime));
        spine.Move();
        if (distance > 11f) gameObject.SetActive(false);
    }
}
