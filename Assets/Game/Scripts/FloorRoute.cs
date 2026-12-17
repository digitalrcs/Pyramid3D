using UnityEngine;

// Small animals have no collider of their own. Probe the real stone floor
// and the space above it so they cannot walk over shafts or through doors.
internal static class FloorRoute
{
    static readonly RaycastHit[] hits = new RaycastHit[12];

    internal static bool Ground(Vector3 guess, out Vector3 feet)
    {
        feet = guess;
        int count = Physics.RaycastNonAlloc(guess + Vector3.up * .55f, Vector3.down, hits, 1.25f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; ++i)
        {
            var hit = hits[i];
            if (hit.distance >= nearest || hit.normal.y < .76f || hit.rigidbody ||
                hit.collider is CharacterController || hit.collider.GetComponentInParent<Interactable>()) continue;
            nearest = hit.distance;
            feet = hit.point;
        }
        return nearest < float.PositiveInfinity && !Underworld.InWater(feet);
    }

    internal static bool Clear(Vector3 from, Vector3 to)
    {
        Vector3 up = Vector3.up * .52f;
        return !Physics.Linecast(from + up, to + up, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    internal static bool Walkable(Vector3 from, Vector3 to)
    {
        if (!Clear(from, to)) return false;
        int steps = Mathf.CeilToInt(Vector3.Distance(from, to) / .57f);
        Vector3 previous = from;
        for (int i = 1; i <= steps; ++i)
        {
            if (!Ground(Vector3.Lerp(from, to, i / (float)steps), out var point) ||
                Mathf.Abs(point.y - previous.y) > .43f) return false;
            previous = point;
        }
        return true;
    }

    internal static bool Step(Transform animal, Vector3 goal, float speed, out float travelled)
    {
        var from = animal.position;
        var next = Vector3.MoveTowards(from, goal, speed * Time.deltaTime);
        travelled = 0;
        if (!Ground(next, out var floor) || Mathf.Abs(floor.y - from.y) > .43f ||
            !Clear(from, floor)) return false;
        travelled = Vector3.ProjectOnPlane(floor - from, Vector3.up).magnitude;
        animal.position = floor;
        return true;
    }

    // Newest visible footprint leads round a corner. A large gap in the
    // trail is a jump or a respawn, never an instruction to cut through stone.
    internal static bool Follow(GameController game, Vector3 from, float gap, out Vector3 goal)
    {
        goal = from;
        var path = game.Trail;
        Vector3 here = game.Player.transform.position, previous = here;
        for (int i = path.Count - 1; i >= 0 && i >= path.Count - 14; --i)
        {
            var step = path[i];
            if ((step - previous).sqrMagnitude > 6.25f) break;
            previous = step;
            float d = (step - from).sqrMagnitude;
            if ((step - here).sqrMagnitude < gap * gap || d > 81 || d < .09f) continue;
            if (!Ground(step, out var foot) || !Walkable(from, foot)) continue;
            goal = foot;
            return true;
        }
        return false;
    }

    internal static void Face(Transform animal, Vector3 look, float degrees)
    {
        look.y = 0;
        if (look.sqrMagnitude > .0001f)
            animal.rotation = Quaternion.RotateTowards(animal.rotation, Quaternion.LookRotation(look), degrees * Time.deltaTime);
    }
}
