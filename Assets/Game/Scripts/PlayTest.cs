// PlayTest.cs
// Testing aid. With "-playtest" on the command line, it solves Level 1 by
// calling the same Interact function the player uses, writes every game
// message to the log, reports PASS or FAIL, and quits.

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
        string[] steps =
        {
            "item:lamp", "item:bottle", "item:bronze khopesh",
            "item:grain", "hotspot:ibis",               // Feed the ibis (grain is in the star basin).
            "hotspot:cistern", "hotspot:basin",          // Fill the bottle, pour it into the basin.
            "item:rope", "hotspot:ring",                 // Tie the rope across the shaft.
            "item:golden scarab", "item:ivory ibis", "item:sun disk",
            "hotspot:altar", "hotspot:tablet", "hotspot:gate"
        };
        foreach (string step in steps)
        {
            string[] parts = step.Split(':');
            Interactable target = Find(parts[0], parts[1]);
            if (target == null) { Debug.Log("PLAYTEST FAIL: missing " + step); Quit(); yield break; }
            game.Interact(target);
            yield return new WaitForSeconds(0.6f);  // Let doors and bridges move.
        }
        if (game.WordPromptOpen) game.SubmitWord("Dawn");
        yield return new WaitForSeconds(0.5f);
        Debug.Log(game.LevelFinished ? "PLAYTEST PASS: level complete, score " + game.State.score : "PLAYTEST FAIL: gate did not open");
        Quit();
    }

    static Interactable Find(string kind, string name)
    {
        foreach (Interactable candidate in FindObjectsByType<Interactable>())
        {
            if (kind == "item" && candidate.kind == InteractKind.Item && candidate.itemName == name) return candidate;
            if (kind == "hotspot" && candidate.kind == InteractKind.Hotspot && candidate.hotspotId == name) return candidate;
        }
        return null;
    }

    static void Quit() => Application.Quit();
}
