#if PYRAMID_QA
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class GameController
{
    void CheckToolLocations()
    {
        var sites = new Dictionary<string, string>();
        var seen = new HashSet<string>();
        foreach (var target in Interactable.Active)
        {
            if (!target || target.kind != InteractKind.Item || !QuestItems.Required(Level, target.itemName)) continue;
            string name = target.itemName;
            Vector3 at = target.transform.position;
            var room = QuestItems.RoomAt(Level, at);
            string where = room != null ? room.id : QuestItems.Location(Level, at);
            sites.TryGetValue(where, out string other);
            Require(other == null, $"Shared site {where} on {Level.number} holds {name} and {other}");
            sites[where] = name;
            Require(seen.Add(name), "Duplicate tool " + name);
        }
        foreach (var puzzle in Level.puzzles)
            foreach (string tool in puzzle.needs)
                Require(seen.Contains(tool), "Missing " + tool);
        foreach (string relic in Level.relics) Require(seen.Contains(relic), "Missing " + relic);
        Debug.Log($"[Tools] {State.layoutSeed} floor {Level.number} has {sites.Count} separate quest locations");
    }

    IEnumerator CheckTools()
    {
        Require(Profiles.Create("Rigger") && StartExpedition(1, true), "Tool expedition");
        Take("lamp");
        State.lampOn = true;
        foreach (bool third in new[] { false, true })
        {
            if (Player.ThirdPerson != third) Player.ToggleView();
            foreach (string item in new[] { "khopesh", "bow", "shotgun", "khopesh" })
            {
                State.weapon = item;
                State.lampOn = item != "shotgun";
                yield return new WaitForSeconds(.42f);
                Require(Player.LampAtBelt == (item != "khopesh"), "Lamp location " + item + " third " + third);
                if (item == "shotgun") ReviewFrame(third ? "belt-side" : "belt-view");
                if (item == "khopesh") ReviewFrame(third ? "lantern-carry" : "lantern-hand");
                if (item == "shotgun" && third) ReviewFrame("lantern-dark");
                yield return new WaitForSeconds(.18f);
            }
        }
        Player.ToggleView();
        State.weapon = "fists";
        int original = State.layoutSeed;
        foreach (int seed in new[] { original, 11, 82372, 73991, 240597 })
        {
            State.layoutSeed = seed;
            for (int floor = 1; floor <= 6; ++floor)
            {
                State.inventory.RemoveAll(item => item != "lamp");
                LoadLevel(floor);
                yield return new WaitForSeconds(.35f);
                CheckToolLocations();
                if (seed != original) continue;
                if (floor == 1)
                {
                    Take("bottle");
                    var pool = View.root.Find("Hotspot cistern").GetComponent<Interactable>();
                    Interact(pool);
                    Require(State.Has("bottle") && State.flags.Contains("water"), "Filled bottle still available");
                    Require(pool.GetComponentInChildren<PuzzleDemonstration>(), "Show filling action");
                }
                var span = View.root.GetComponentInChildren<Crossing>();
                if (!span) { Require(floor == 3 || floor == 5 || floor == 6, "Missing bridge"); continue; }
                var puzzle = Array.Find(Level.puzzles, p => p.flag == "north-open");
                Require(puzzle.IsChoice && puzzle.answer.Length >= 2, "Physical steps for " + puzzle.hotspot);
                var barrier = span.transform.parent.Find("Shaft barrier");
                var target = View.root.Find("Hotspot " + puzzle.hotspot).GetComponent<Interactable>();
                Vector3 mid = span.transform.position, forward = span.transform.forward;
                Require(Vector3.Distance(target.transform.position, mid) < 3, "Mechanism beside shaft");
                Require(!span.Ready && barrier.gameObject.activeSelf && AimFromFloor(target), "Closed but usable");
                Interact(target);
                Require(!ChoiceOpen && !State.flags.Contains(puzzle.flag), "Cannot cross empty-handed");
                Take(puzzle.needs[0]);
                Player.TeleportTo(mid - forward * 4.45f + Vector3.up * .08f);
                Player.transform.rotation = Quaternion.LookRotation(forward);
                Player.Pitch = 13;
                yield return new WaitForSeconds(.65f);
                ReviewFrame("shaft-" + floor);
                yield return new WaitForSeconds(.3f);
                Interact(target);
                Require(ChoiceOpen, "Use tool " + puzzle.hotspot);
                Choose(Array.FindIndex(puzzle.options, opt => opt != puzzle.answer[0]));
                Require(!span.Ready && State.Has(puzzle.needs[0]) && !State.flags.Contains(puzzle.flag), "Mistake is recoverable");
                CloseChoice();
                Interact(target);
                yield return new WaitForSecondsRealtime(.3f);
                ReviewFrame("rig-" + floor);
                yield return new WaitForSecondsRealtime(.3f);
                foreach (var action in puzzle.answer) Choose(Array.IndexOf(puzzle.options, action));
                Require(!ChoiceOpen && State.flags.Contains(puzzle.flag), "Steps accepted");
                Require(State.Has(puzzle.needs[0]) == (floor == 4), "Used parts stay fitted and tuning fork remains");
                yield return new WaitForSeconds(.65f);
                Require(!span.Ready && barrier.gameObject.activeSelf, "No walking on incomplete deck");
                ReviewFrame("deploy-" + floor);
                yield return new WaitForSeconds(1.2f);
                Require(span.Ready && !barrier.gameObject.activeSelf, "Complete deck");
                ReviewFrame("crossing-" + floor);
                yield return new WaitForSeconds(.55f);
                Player.TeleportTo(mid + Vector3.up * .08f);
                yield return new WaitForSeconds(.2f);
                Require(Vector3.Distance(mid, SafeSpot) < .5f,
                    $"Bridge save point {SafeSpot} near {mid}, player {Player.transform.position}");
                Require(SaveNow() && ContinueGame(), "Continue on bridge");
                yield return new WaitForSeconds(.25f);
                Require(View.root.GetComponentInChildren<Crossing>().Ready &&
                    Vector3.Distance(mid, Player.transform.position) < .5f,
                    $"Resume on open crossing at {mid}, got {Player.transform.position}");
                Require(!QuestItems.Pickup(puzzle.needs[0]), "No duplicate after reload");
            }
        }
    }
}
#endif
