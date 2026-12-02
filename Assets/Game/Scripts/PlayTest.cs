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
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-playtest") >= 0)
            host.AddComponent<PlayTest>();
    }

    GameController game;

    IEnumerator Start()
    {
        game = GameController.Instance;
        yield return new WaitForSeconds(1f);

        for (int level = 1; level <= 6; level++)
        {
            while (game.State.level != level) yield return new WaitForSeconds(0.5f);
            yield return new WaitForSeconds(0.5f);
            Debug.Log("PLAYTEST level " + level + ": " + game.Level.name);
            string failure = null;
            // Every passage must be walkable from room to room (not only by teleporting).
            System.Collections.Generic.List<string> blocked = Layout.CheckWalkable();
            foreach (string problem in blocked) Debug.Log("PLAYTEST blocked passage: " + problem);
            if (blocked.Count > 0) { Debug.Log("PLAYTEST FAIL: level " + level + ": " + blocked.Count + " blocked passage(s)"); Application.Quit(); yield break; }
            yield return PlayLevel(message => failure = message);
            if (failure != null) { Debug.Log("PLAYTEST FAIL: level " + level + ": " + failure); Application.Quit(); yield break; }
        }
        Debug.Log(game.State.won ? "PLAYTEST PASS: all six levels, score " + game.State.score : "PLAYTEST FAIL: the gods were not invoked");
        Application.Quit();
    }

    IEnumerator PlayLevel(System.Action<string> fail)
    {
        LevelData level = game.Level;

        // Take every item lying in the level.
        foreach (Interactable item in FindObjectsByType<Interactable>())
            if (item.kind == InteractKind.Item) game.Interact(item);
        yield return null;

        // Solve each puzzle in order.
        foreach (PuzzleData puzzle in level.puzzles)
        {
            Interactable hotspot = FindHotspot(puzzle.hotspot);
            if (hotspot == null) { fail("no hotspot " + puzzle.hotspot); yield break; }
            game.Interact(hotspot);
            if (puzzle.IsChoice)
            {
                if (!game.ChoiceOpen) { fail("choice did not open for " + puzzle.action); yield break; }
                foreach (string answer in puzzle.answer) game.Choose(System.Array.IndexOf(puzzle.options, answer));
            }
            if (!game.State.flags.Contains(puzzle.flag)) { fail("puzzle not solved: " + puzzle.action); yield break; }
            yield return new WaitForSeconds(0.3f);
        }

        // Defeat the gate's guardian (the test does not fight, it just settles the matter).
        foreach (Mummy enemy in FindObjectsByType<Mummy>())
            if (enemy.IsBoss) enemy.TakeHit(100000f, enemy.transform.position + Vector3.forward, true);
        yield return new WaitForSeconds(0.2f);

        game.Interact(FindHotspot("altar"));
        game.Interact(FindHotspot("tablet"));
        game.Interact(FindHotspot("gate"));      // Opens the word prompt.
        game.SubmitWord(level.word);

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

    static Interactable FindHotspot(string id)
    {
        foreach (Interactable candidate in FindObjectsByType<Interactable>())
            if (candidate.kind == InteractKind.Hotspot && candidate.hotspotId == id) return candidate;
        return null;
    }
}
