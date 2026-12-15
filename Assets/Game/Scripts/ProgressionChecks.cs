#if PYRAMID_QA
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class GameController
{
    // The solver exercises game logic. Separately verify that a standing player can
    // actually aim at each object, and that the controller can climb the built stairs.
    IEnumerator CheckProgression(bool resume)
    {
        if (resume) Require(ContinueGame(), "Continue the isolated copy");
        else Require(Profiles.Create("Route") && StartExpedition(0, true), "Start peaceful route");
        var solver = gameObject.AddComponent<PlayTest>();
        if (!resume) CheckKeyClearance();
        for (int number = State.level; number <= 6; number++)
        {
            Require(number == Level.number, "Wrong level");
            yield return new WaitForSeconds(.5f);
            if (!resume)
            {
                Require(SaveNow() && ContinueGame(), "Reload the key on level " + number);
                yield return new WaitForSeconds(.5f);
                Require(Interactable.Active.FindAll(x => x && x.itemName == "bronze key").Count == 1, "One key after reload");
                int previous = State.peekLevel;
                bool used = State.peekUsed;
                State.peekLevel = number;
                State.peekUsed = false;
                MapOpen = DevConsole.FullMap = true;
                CloseMap();
                Require(!State.peekUsed, "Developer chart spent the idol");
                DevConsole.FullMap = false;
                MapOpen = true;
                CloseMap();
                Require(State.peekUsed, "Exploration chart did not spend the idol");
                State.peekLevel = previous;
                State.peekUsed = used;
            }
            var problems = Layout.CheckWalkable();
            Require(problems.Count == 0, string.Join(", ", problems));
            foreach (PuzzleData puzzle in Level.puzzles)
            {
                if (State.flags.Contains(puzzle.flag)) continue;
                foreach (string tool in puzzle.needs)
                {
                    if (State.Has(tool)) continue;
                    var live = QuestItems.Pickup(tool);
                    Require(live, "Tool not placed: " + tool);
                    string clue = PuzzleHint(puzzle, 1);
                    Require(clue.Contains(QuestItems.Location(Level, live.transform.position)), "Outdated hint: " + clue);
                    Debug.Log("[Route] " + number + " " + puzzle.hotspot + " — " + clue);
                }
            }
            foreach (string relic in Level.relics)
                Require(State.Has(relic) || State.banked.Contains(relic) || QuestItems.Pickup(relic), "Missing relic " + relic);
            if (!resume) CheckAiming();

            string failure = null;
            yield return solver.PlayLevel(reason => failure = reason, true);
            Require(failure == null && LevelFinished, "Cannot complete level " + number + " " + failure);
            foreach (PuzzleData puzzle in Level.puzzles) Require(State.flags.Contains(puzzle.flag), "Missed " + puzzle.flag);
            foreach (string relic in Level.relics) Require(State.banked.Contains(relic), "Not banked " + relic);
            Require(number == 6 ? State.won : Portal.Current != null, "Exit unavailable");
            if (!resume)
            {
                // Give the last moving stone door time to finish sinking.
                yield return new WaitForSecondsRealtime(1.5f);
                CheckPassages();
            }
            Debug.Log("[Route] Cleared level " + number + " including " + Level.puzzles.Length + " puzzles and " + State.banked.Count + " offerings");
            if (resume || number == 6) yield break;
            AdvanceLevel();
        }
    }

    void CheckKeyClearance()
    {
        Vector3 point = View.playerStart + Vector3.up * 30f;
        var piece = new GameObject("Test fragment");
        piece.transform.position = point + Vector3.up * .6f;
        piece.AddComponent<BoxCollider>();
        piece.layer = LayerMask.NameToLayer("Ignore Raycast");
        Physics.SyncTransforms();
        Require(KeyDropPosition(point) == point, "Temporary fragments sent the key to camp");
        piece.layer = 0;
        Physics.SyncTransforms();
        Require(KeyDropPosition(point) == ReturnSpot(0), "Blocked key was not recovered");
        Destroy(piece);
    }

    void CheckAiming()
    {
        Physics.SyncTransforms();
        Vector3 home = Player.transform.position;
        int tested = 0;
        var missed = new List<string>();
        foreach (var obj in Interactable.Active)
        {
            if (!obj) continue;
            bool hotspot = obj.kind == InteractKind.Hotspot;
            if (!hotspot && (obj.kind != InteractKind.Item || !QuestItems.Required(Level, obj.itemName))) continue;
            tested++;
            if (!AimFromFloor(obj))
                missed.Add((hotspot ? obj.hotspotId : obj.itemName) + " at " + obj.transform.position);
        }
        Player.TeleportTo(home);
        Require(missed.Count == 0, "Cannot target " + string.Join(", ", missed));
        Debug.Log("[Route] Level " + Level.number + " targeted " + tested + " mechanisms and pickups from clear floor");
    }

    bool AimFromFloor(Interactable obj)
    {
        foreach (Collider shape in obj.GetComponentsInChildren<Collider>())
        {
            if (!shape.enabled || shape.isTrigger) continue;
            Vector3 target = shape.bounds.center;
            for (int i = 0; i < 48; ++i)
            {
                Vector3 stand = target + Quaternion.Euler(0, 22.5f * i, 0) * Vector3.forward * (1.3f + i / 16 * .8f);
                if (!Physics.Raycast(stand + Vector3.up * .35f, Vector3.down, out RaycastHit floor, 4f, ~0, QueryTriggerInteraction.Ignore)
                    || floor.normal.y < .85f || Mathf.Abs(floor.point.y - obj.transform.position.y) > .5f) continue;
                stand = floor.point + Vector3.up * .06f;
                if (Physics.CheckCapsule(stand + Vector3.up * .35f, stand + Vector3.up * 1.45f, .35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                Player.TeleportTo(stand);
                Player.view.transform.SetPositionAndRotation(stand + Vector3.up * 1.65f,
                    Quaternion.LookRotation(target - (stand + Vector3.up * 1.65f)));
                Player.FindTarget();
                if (Player.Target == obj) return true;
            }
        }
        return false;
    }

    void CheckPassages()
    {
        Physics.SyncTransforms();
        Vector3 home = Player.transform.position;
        var body = Player.GetComponent<CharacterController>();
        int tested = 0, stairs = 0, sealedPaths = 0;
        foreach (Route route in Layout.Routes)
        {
            var points = new List<Vector3> { route.a.face - route.a.outward * 1.25f };
            if (route.straight)
            {
                Vector3 span = route.straightEnd - route.straightStart;
                int steps = Mathf.CeilToInt(span.magnitude);
                for (int j = 0; j <= steps; j++)
                    points.Add(route.straightStart + span * ((float)j / steps));
            }
            foreach (var cell in route.line) points.Add(Layout.CellCentre(cell, route.floor[cell]));
            points.Add(route.b.face - route.b.outward * 1.25f);
            if (!Mathf.Approximately(route.a.face.y, route.b.face.y)) stairs++;
            if (!string.IsNullOrEmpty(route.exit.requiresFlag)) sealedPaths++;
            foreach (int direction in new[] { 1, -1 })
            {
                int i = direction > 0 ? 0 : points.Count - 1;
                Player.TeleportTo(points[i] + Vector3.up * .12f);
                body.Move(Vector3.down * .25f);
                for (i += direction; i >= 0 && i < points.Count; i += direction)
                {
                    Vector3 goal = points[i];
                    for (int step = 0; step < 25; step++)
                    {
                        Vector3 delta = goal - Player.transform.position;
                        delta.y = 0;
                        if (delta.magnitude < .055f) break;
                        body.Move(Vector3.ClampMagnitude(delta, .09f) + Vector3.down * .04f);
                    }
                    if (Vector3.Distance(Player.transform.position, goal) >= .38f)
                    {
                        var near = new List<string>();
                        foreach (Collider col in Physics.OverlapCapsule(goal + Vector3.up * .5f, goal + Vector3.up * 1.35f,
                            .48f, ~0, QueryTriggerInteraction.Ignore))
                            near.Add(col.transform.parent?.name + "/" + col.name + " " + col.bounds);
                        Require(false, "Blocked passage " + route.exit.from + " to " + route.exit.to + " at " + Player.transform.position + " toward " + goal + " " + string.Join(" | ", near));
                    }
                }
                tested++;
            }
        }
        Player.TeleportTo(home);
        Require(tested == Level.exits.Length * 2, "Missing corridor");
        Debug.Log("[Route] Level " + Level.number + " traversed " + tested + " directions including " + stairs + " stairways and " + sealedPaths + " opened paths");
    }
}
#endif
