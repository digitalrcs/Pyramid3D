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
                Require(!CanPreviewNextMap, "No preview carried into a new floor");
                var hud = GetComponent<Hud>();
                var routes = Layout.Routes;
                int visited = State.visited.Count;
                if (number < 6) Require(TakeItem("golden idol") && !CanPreviewNextMap, "Idols leave map locked");
                MapOpen = DevConsole.FullMap = true;
                hud.ToggleMapPreview();
                Require(!hud.PreviewingNext, "Developer chart stays on current level");
                CloseMap();
                DevConsole.FullMap = false;
                MapOpen = true;
                hud.ToggleMapPreview();
                Require(!hud.PreviewingNext, "No chart without the underwater crystal");
                Require(Layout.Routes == routes && State.visited.Count == visited, "Current floor remains intact");
                CloseMap();
                Require(!hud.PreviewingNext && !CanPreviewNextMap, "Current map restored");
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
            if (State.peaceful && !resume) Require(View.arena && !View.arena.Blocked && !View.arena.Shut, "Peaceful guardian leaves the hall open");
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

    IEnumerator CheckHalls()
    {
        Require(Profiles.Create("Architect") && StartExpedition(1), "Start campaign");
        var hud = GetComponent<Hud>();
        DevConsole.God = true;
        var hallProblems = new List<string>();
        Take("lamp");
        State.lampOn = true;
        for (int number = 1; number <= 6; number++)
        {
            if (number > 1) AdvanceLevel();
            yield return new WaitForSeconds(.6f);
            Require(!CanPreviewNextMap && !hud.PreviewingNext, "No reveal on arrival");
            Require(LevelLoader.FindRoom(Level, "west-shrine").chamfered, "Expanded floor " + number);
            Require(LevelLoader.FindRoom(Level, "gate").width == (number == 6 ? 48 : 28), "Hall width");
            var problems = Layout.CheckWalkable();
            foreach (var issue in problems) hallProblems.Add("Level " + number + " " + issue);
            // Check the chart independently of the combat setup below.
            {
                bool grotto = (number & 1) != 0;
                Require(Interactable.Active.Exists(x => x && x.itemName == "crystal of thoth") == grotto, "Grotto pickup placement");
                if (grotto) Require(TakeItem("crystal of thoth") && State.crystalLevel == number, "Crystal gate answer");
                else if (number < 6) Require(TakeItem("golden idol"), "Idol only");
                Require(SaveNow() && ContinueGame() && CanPreviewNextMap == grotto, "Preview survives reload only on crystal floor");
                DevConsole.God = true;
                MapOpen = true;
                yield return new WaitForSecondsRealtime(.45f);
                Require(!hud.PreviewingNext, "Current first");
                ReviewFrame("current-" + number);
                yield return new WaitForSecondsRealtime(.4f);
                var route = Layout.Routes[0];
                float low = Layout.LowestFloor;
                int visited = State.visited.Count;
                hud.ToggleMapPreview();
                yield return new WaitForSecondsRealtime(.5f);
                Require(hud.PreviewingNext == grotto, "Preview availability");
                if (grotto) ReviewFrame("preview-" + (number+1));
                yield return new WaitForSecondsRealtime(.5f);
                hud.ToggleMapPreview();
                Require(!hud.PreviewingNext && Layout.Routes[0] == route && Layout.LowestFloor == low && State.visited.Count == visited, "No map state leak");
                CloseMap();
                yield return null;
            }
            if (number != 1 && number != 6) continue;
            var boss = SealedBoss();
            Require(boss && boss.Sealed && boss.Height == (number == 6 ? 6.5f : 5.2f), "Larger sleeping Anubis");
            var spot = boss.transform.position;
            DevReadyForAnubis();
            DevGoToHall();
            yield return new WaitForSeconds(2.6f);
            Require(boss && !boss.Sealed && boss.GetComponent<CharacterController>().enabled, "Boss emerged");
            ReviewFrame("hall-" + number);
            yield return new WaitForSeconds(.35f);
            Player.TeleportTo(spot + new Vector3(4.2f, .1f, -9.3f));
            Player.transform.rotation = Quaternion.LookRotation(new Vector3(-4.2f, 0, 7));
            Player.Pitch = -13;
            yield return new WaitForSeconds(.8f);
            ReviewFrame("anubis-" + number);
            yield return new WaitForSeconds(.65f);
            Require(Vector3.Distance(spot, boss.transform.position) > .5f, "Anubis advances from dais");
            Debug.Log("[Halls] Level " + number + " Anubis height " + boss.Height + " m, advanced " + Vector3.Distance(spot, boss.transform.position) + " m");
        }
        Require(hallProblems.Count == 0, string.Join(" / ", hallProblems));
    }

    IEnumerator CheckChambers()
    {
        Require(Profiles.Create("Archivist"), "Create explorer");
        var seen = new HashSet<string>();
        for (int level = 1; level <= 6; level++)
        {
            var data = LevelLoader.Load(level);
            for (int trial = 0; trial < 12; trial++)
            {
                int seed = level * 7919 + trial * 307 + RunOptions.Seed;
                Layout.Plan(data, seed);
                var plan = Secrets.Plan(data, seed);
                Require(plan.FindAll(p => p.Collection).Count == 2 &&
                        plan.FindAll(p => p.kind == "coins").Count == Secrets.CoinRoomsPerLevel &&
                        plan.Exists(p => p.idol) == (level <= Secrets.IdolLevels), "Secret distribution " + level + "/" + seed);
            }
            yield return null;
        }
        Settings.Current.limitedAmmo = true;
        Require(StartExpedition(1, true), "Start hidden room checks");
        for (int level = 1; level <= 6; level++)
        {
            if (level > 1) LoadLevel(level);
            if (!State.Has("lamp")) Take("lamp");
            State.lampOn = true;
            yield return new WaitForSeconds(.55f);
            var rooms = WorldBuilder.SecretPlans.FindAll(p => p.Collection);
            Require(rooms.Count == 2, "Two themed rooms on " + level);
            var rewards = new List<int>();
            foreach (var p in rooms)
            {
                Require(p.room != "camp" && p.room != "gate" && p.Hidden, "Optional chamber");
                Player.TeleportTo(p.origin - p.outward * 1.85f + Vector3.up * .08f);
                Player.transform.rotation = Quaternion.LookRotation(p.outward);
                Player.Pitch = 6;
                yield return null;
                Physics.SyncTransforms();
                int before = SecretsFound;
                Player.PushWall();
                Require(SecretsFound == before + 1, "Push wall in " + p.room + " facing " + p.side + " on " + level);
            }
            yield return new WaitForSeconds(2.55f);
            foreach (var p in rooms)
            {
                var controller = Player.GetComponent<CharacterController>();
                Player.TeleportTo(p.origin - p.outward * 1.65f + Vector3.up * .08f);
                Player.transform.rotation = Quaternion.LookRotation(p.outward);
                for (int step = 0; step < 33; step++) controller.Move(.09f * p.outward - .04f * Vector3.up);
                Require(Secrets.InsideAChamber(Player.transform.position + Vector3.up), "Walk into " + p.kind + " on " + level);
                Player.Pitch = 11;
                yield return new WaitForSeconds(.55f);
                if (seen.Add(p.kind)) ReviewFrame("hidden-" + p.kind);
                yield return new WaitForSeconds(.4f);
                Vector3 centre = p.origin + p.outward * 3.9f;
                var items = Interactable.Active.FindAll(t => t && t.kind == InteractKind.Item &&
                    Vector3.Distance(t.transform.position, centre) < 1.6f);
                Require(items.Count == 3, "Three offerings in " + p.kind);
                foreach (var item in items)
                {
                    Require(Weapons.IsSupply(item.itemName) && AimFromFloor(item), "Reach " + item.itemName);
                    rewards.Add(NetIds.IdOf(item.gameObject));
                    Interact(item);
                    Require(!item || !item.isActiveAndEnabled, "Collect " + item.itemName);
                }
            }
            SafeSpot = View.playerStart;
            Require(SaveNow() && ContinueGame() && SecretsFound == 2, "Both walls stay open on " + level);
            foreach (int id in rewards)
                Require(id > 0 && (!NetIds.Find(id) || !NetIds.Find(id).activeSelf), "No duplicate treasure");
            Debug.Log("[Chambers] Floor " + level + " reached, collected and restored both hidden chambers");
        }
        Require(seen.Count == 4, "Four distinct collections");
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
            if (!shape.enabled || shape.isTrigger && obj.kind is not (InteractKind.SupplyChest or InteractKind.Torch or InteractKind.Cache)) continue;
            Vector3 target = shape.bounds.center;
            for (int i = 0; i < 48; ++i)
            {
                Vector3 stand = target + Quaternion.Euler(0, 22.5f * i, 0) * Vector3.forward * (1.3f + i / 16 * .8f);
                if (!Physics.Raycast(stand + Vector3.up * .35f, Vector3.down, out RaycastHit floor, 4f, ~0, QueryTriggerInteraction.Ignore)
                    || floor.normal.y < .85f || Mathf.Abs(floor.point.y - obj.transform.position.y +
                        (obj.kind == InteractKind.Torch ? (obj.GetComponent<WallTorch>().Hanging ? 2.8f : 1.76f) : 0f)) > .5f) continue;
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
