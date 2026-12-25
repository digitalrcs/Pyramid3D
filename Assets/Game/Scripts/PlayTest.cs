// PlayTest.cs
// Testing aid. With "-playtest" on the command line, it plays through all
// six levels using the same Interact and Choose functions the player uses:
// it takes every item, solves each puzzle in order (picking the right
// answers for choice puzzles), lays the relics on the altar, reads the
// tablet, speaks the word and ascends. In the final chamber it sets the
// five gods in order and invokes them. Every game message goes to the
// log, followed by PLAYTEST PASS or PLAYTEST FAIL.

using System.Collections;
using UnityEngine;

public class PlayTest : MonoBehaviour
{
    public static void StartIfRequested(GameObject host)
    {
        if (RunOptions.Playtest)
            host.AddComponent<PlayTest>();
    }

    GameController game;
    float deadline;
    bool finished;

    void Update()
    {
        if (finished || deadline <= 0f || Time.realtimeSinceStartup < deadline) return;
        finished = true;
        Debug.LogError("PLAYTEST FAIL: timed out on level " + game.State.level);
        Application.Quit(2);
    }

    IEnumerator Start()
    {
        if (!RunOptions.Playtest) yield break;
        game = GameController.Instance;
        deadline = Time.realtimeSinceStartup + 150f;
        yield return new WaitForSeconds(1f);

        for (int level = 1; level <= 6; level++)
        {
            while (game.State.level != level || game.Ascending) yield return new WaitForSecondsRealtime(0.5f);
            deadline = Time.realtimeSinceStartup + 150f;
            yield return new WaitForSeconds(0.5f);
            Debug.Log("PLAYTEST level " + level + ": " + game.Level.name);
            string failure = null;
            // Every passage must be walkable from room to room (not only by teleporting).
            System.Collections.Generic.List<string> blocked = Layout.CheckWalkable();
            foreach (string problem in blocked) Debug.Log("PLAYTEST blocked passage: " + problem);
            if (blocked.Count > 0) { Debug.Log("PLAYTEST FAIL: level " + level + ": " + blocked.Count + " blocked passage(s)"); finished = true; Application.Quit(1); yield break; }
            yield return PlayLevel(message => failure = message);
            if (failure != null) { Debug.Log("PLAYTEST FAIL: level " + level + ": " + failure); finished = true; Application.Quit(1); yield break; }
        }
        Debug.Log(game.State.won ? "PLAYTEST PASS: all six levels, score " + game.State.score : "PLAYTEST FAIL: the gods were not invoked");
        finished = true;
        Application.Quit(game.State.won ? 0 : 1);
    }

    // Drive the same colliders and game actions as a player, including the
    // relay's real-time second lap. Never set the room's flag directly.
    internal static IEnumerator VisitTreasury(GameController g,System.Action<string> fail,bool aim=false)
    {
        var m = g.View.mechanism;
        var me = g.Player;
        var old = me.transform.position;
        var turn = me.transform.rotation;
        var pitch = me.Pitch;
        int floor = g.State.level;
        int[] sequence = floor switch
        {
            1 => new[]{0,1,1,0,0,2,2,1,1,0,0,2,2,1,1},
            2 => new[]{10,0,4,21,21,11,5,6,40},
            3 => new[]{0,3,5,1,4,6,2,3,3,7},
            4 when g.State.difficulty>=2 => new[]{0,1,3,0,1,2,3,1,3},
            4 => new[]{0,2,3,0,1,2,3,0,3},
            _ => new[]{1,5,6,7,8,9,0,0,0}
        };
        foreach (int id in sequence)
        {
            var foot = floor==4 ? m.Station(m.Ring) : m.transform.TransformPoint(0,0,-4.09f);
            me.TeleportTo(foot + Vector3.up*.06f);
            var obj = m.buttons[id];
            var d = obj.Shape.bounds.center - foot - Vector3.up*1.6f;
            me.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(d,Vector3.up));
            me.Pitch = -Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(aim?.265f:floor==2?.195f:.048f);
            if(aim)
            {
                me.FindTarget();
                if(me.Target!=obj)
                {
                    fail("Floor "+floor+" cannot aim at "+id+" hit "+(me.Target ? me.Target.label : "nothing"));
                    yield break;
                }
            }
            int rev = m.Play.revision;
            g.Interact(aim?me.Target:obj);
            if(m.Play.revision==rev){fail("Floor "+floor+" control "+id+" did not respond at "+foot);yield break;}
        }
        if(floor==2)
        {
            me.transform.rotation=m.transform.rotation;
            me.Pitch=-2;
            float until=Time.time+16;
            while(m.Play.replay&&Time.time<until)yield return null;
        }
        if (!m.Play.state.released || !g.State.flags.Contains(TreasuryState.Flag))
        { fail("Floor "+floor+" treasury did not release: "+m.Play.result);yield break; }
        if (floor==3 && !m.Play.state.star){fail("Beacon star");yield break;}
        me.TeleportTo(old);
        me.transform.rotation=turn;
        me.Pitch=pitch;
    }

    internal IEnumerator PlayLevel(System.Action<string> fail, bool stopAtGate = false)
    {
        game = GameController.Instance;
        LevelData level = game.Level;

        // Version 2.4: play as a player must. Only items in rooms that are open can be
        // taken, only puzzles whose hotspot is in an open room can be tried, and the
        // guard post's guardian must fall before its key can be picked up. Keep going
        // until nothing more can be done; every puzzle must then be solved.
        foreach (PuzzleData puzzle in level.puzzles)
            if (FindHotspot(puzzle.hotspot) == null) { fail("no hotspot " + puzzle.hotspot); yield break; }
        bool progress = true;
        System.Collections.Generic.Dictionary<Interactable, int> tries = new System.Collections.Generic.Dictionary<Interactable, int>();
        while (progress)
        {
            progress = false;
            // Lay any relics on the altar first, as a player would when the satchel fills.
            game.Interact(FindHotspot("altar"));
            foreach (Interactable item in FindObjectsByType<Interactable>())
            {
                if (item.kind != InteractKind.Item || !IsOpen(level, item.transform.position)) continue;
                tries.TryGetValue(item, out int count);
                if (count >= 3) continue;
                tries[item] = count + 1;
                game.Interact(item);
                progress = true;
            }
            foreach (Mummy enemy in FindObjectsByType<Mummy>())
                if (enemy.carriesKey && !enemy.IsDead && IsOpen(level, enemy.transform.position))
                {
                    enemy.TakeHit(100000f, enemy.transform.position + Vector3.back, true);
                    progress = true;
                }
            yield return new WaitForSeconds(0.3f);
            foreach (PuzzleData puzzle in level.puzzles)
            {
                if (game.State.flags.Contains(puzzle.flag)) continue;
                Interactable hotspot = FindHotspot(puzzle.hotspot);
                if (!IsOpen(level, hotspot.transform.position) || !game.State.FlagsSet(puzzle.requires)) continue;
                bool carried = true;
                foreach (string need in puzzle.needs) if (!game.State.Has(need)) carried = false;
                if (!carried) continue;
                if (puzzle.hotspot == "levers" && game.View.mechanism)
                {
                    string error=null;
                    yield return VisitTreasury(game,message=>error=message);
                    if(error!=null){fail(error);yield break;}
                }
                else if (puzzle.hotspot == "levers")
                {
                    var bank = game.View.levers;
                    if (!bank) { fail("missing physical levers"); yield break; }
                    void Pull(string label) => game.Interact(bank.handles[System.Array.IndexOf(puzzle.options,label)]);
#if PYRAMID_QA
                    if (stopAtGate)
                    {
                        Pull(puzzle.answer[0]); Pull(puzzle.answer[1]); Pull(puzzle.answer[0]);
                        if (bank.Progress != 0 || game.ChoiceOpen || game.State.flags.Contains(puzzle.flag))
                        { fail("lever reset"); yield break; }
                    }
#endif
                    foreach (string step in puzzle.answer) Pull(step);
                }
                else game.Interact(hotspot);
                if (puzzle.IsChoice && puzzle.hotspot != "levers")
                {
                    if (!game.ChoiceOpen) { fail("choice did not open for " + puzzle.action); yield break; }
#if PYRAMID_QA
                    // A mistake even on the final step must allow a complete retry.
                    if (stopAtGate)
                    {
                        int last = puzzle.answer.Length - 1;
                        for (int i = 0; i < last; ++i) game.Choose(System.Array.IndexOf(puzzle.options, puzzle.answer[i]));
                        game.Choose(System.Array.FindIndex(puzzle.options, option => option != puzzle.answer[last]));
                        if (!game.ChoiceOpen || game.State.flags.Contains(puzzle.flag) || game.ChoiceEntries.Count != 0)
                        { fail("cannot retry " + puzzle.action); yield break; }
                    }
#endif
                    foreach (string answer in puzzle.answer) game.Choose(System.Array.IndexOf(puzzle.options, answer));
                }
                if (!game.State.flags.Contains(puzzle.flag)) { fail("puzzle not solved: " + puzzle.action); yield break; }
                progress = true;
                yield return new WaitForSeconds(0.3f);
            }
        }
        foreach (PuzzleData puzzle in level.puzzles)
            if (!game.State.flags.Contains(puzzle.flag)) { fail("puzzle cannot be reached or solved: " + puzzle.action + " (" + puzzle.flag + ")"); yield break; }
        Debug.Log("PLAYTEST level " + level.number + ": " + level.rooms.Length + " rooms, " + level.puzzles.Length + " puzzles solved, score " + game.State.score);

        // Never force the guardian out of the dais. Verify the actual prerequisites,
        // then enter the hall and let CheckAnubis respond to the explorer.
        game.Interact(FindHotspot("altar"));
        game.Interact(FindHotspot("tablet"));
        foreach (string relic in level.relics)
            if (!game.State.banked.Contains(relic)) { fail("missing offering " + relic); yield break; }
        if (level.number == 6 && !game.State.flags.Contains("word"))
        {
            game.Interact(FindHotspot("gate"));
            game.SubmitWord(level.word);
        }
        if (!game.ReadyForAnubis() || game.DevGoToHall() == null)
        { fail("hall prerequisites: " + game.AnubisWaitsFor()); yield break; }
        yield return new WaitForSeconds(.6f);
        if (game.SealedBoss() != null) { fail("Anubis did not rise"); yield break; }
        if (!game.State.peaceful)
        {
            yield return new WaitForSeconds(2.5f);
            foreach (Mummy enemy in FindObjectsByType<Mummy>())
                if (enemy.IsBoss) enemy.TakeHit(100000f, enemy.transform.position + Vector3.forward, true);
        }
        float deadline = Time.time + 12f;
        while (game.BossAlive() && Time.time < deadline) yield return null;
        if (game.BossAlive()) { fail("Anubis still blocks the gate"); yield break; }
        if (level.number != 6)
        {
            game.Interact(FindHotspot("gate"));
            game.SubmitWord(level.word);
        }
        Debug.Log("PLAYTEST altar and guardian cleared on level " + level.number + ": " + string.Join(", ", level.relics));

        if (level.number == 6)
        {
            for (int niche = 1; niche <= 5; niche++)
            {
                game.Interact(FindHotspot("niche" + niche));
                game.Choose(System.Array.IndexOf(GameController.GodNames, game.State.gods[niche - 1]));
            }
            game.Interact(FindHotspot("gate"));  // The throne.
            if (!game.State.won) fail("invoking the gods failed");
            yield break;
        }
        if (!game.LevelFinished) { fail("the gate did not open"); yield break; }
        if (Portal.Current == null) { fail("no portal behind the gate"); yield break; }
        if (stopAtGate) yield break;
        yield return new WaitForSeconds(3.5f);    // The gate leaves slide apart.
        // Nothing may block the way from the gate room up the stair to the portal.
        Vector3 foot = Portal.Current.Foot, portal = Portal.Current.Centre;
        Vector3 ahead = Portal.Current.StairBottom - foot; ahead.y = 0;
        Vector3[] path = { foot - ahead.normalized * 3f, foot, Portal.Current.StairBottom, Portal.Current.StairTop, portal };
        for (int i = 0; i + 1 < path.Length; i++)
        {
            Vector3 from = path[i], to = path[i + 1];
            Vector3 step = to - from; step.y = 0;
            float rise = Mathf.Max(0f, to.y - from.y);
            if (Physics.CapsuleCast(from + Vector3.up * (0.6f + rise), from + Vector3.up * (1.8f + rise), 0.3f, step.normalized, out RaycastHit hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<Breakable>() == null && hit.collider.GetComponentInParent<Mummy>() == null
                && hit.collider.GetComponentInParent<Interactable>() == null)   // Items in the way can simply be picked up.
            { fail("the stair to the portal is blocked by '" + hit.collider.name + "'"); yield break; }
        }
        game.Player.TeleportTo(portal + Vector3.up * 0.2f);
    }

    // True when a point is in a room the player can enter now (or in a passage).
    // A room is closed while the flag on its sealed doorway is not set.
    bool IsOpen(LevelData level, Vector3 point)
    {
        foreach (RoomData room in level.rooms)
        {
            Vector3 c = WorldBuilder.Center(room);
            if (Mathf.Abs(point.x - c.x) > room.width / 2f + 0.5f || Mathf.Abs(point.z - c.z) > room.depth / 2f + 0.5f || Mathf.Abs(point.y - c.y) > 4f) continue;
            foreach (ExitData exit in level.exits)
                if (exit.to == room.id && !string.IsNullOrEmpty(exit.requiresFlag) && !game.State.flags.Contains(exit.requiresFlag)) return false;
            return true;
        }
        return true;
    }

    static Interactable FindHotspot(string id)
    {
        foreach (Interactable candidate in FindObjectsByType<Interactable>())
            if (candidate.kind == InteractKind.Hotspot && candidate.hotspotId == id) return candidate;
        return null;
    }
}
