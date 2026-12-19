#if PYRAMID_QA
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class GameController
{
    IEnumerator CheckRoomCats()
    {
        Require(Profiles.Create("Temple keeper") && StartExpedition(1, true), "Peaceful cat expedition");
        PlayerController.LookEnabled = false;
        Hud.Hidden = true;
        Take("lamp");
        State.lampOn = true;
        for (int floor = 1; floor <= 6; ++floor)
        {
            if (floor > 1) JumpToLevel(floor);
            State.catWait = 400;
            yield return new WaitForSeconds(.6f);
            var cats = View.roomCats;
            var rooms = new HashSet<string>();
            foreach (var door in cats.Doors) rooms.Add(door.room);
            Require(rooms.Count == 6 && rooms.Contains("hub") && !rooms.Contains("camp") && !rooms.Contains("gate"),
                "Six cat rooms on floor " + floor);
            Require(!cats.Active && !cats.GetComponentInChildren<Collider>(true) &&
                !cats.GetComponentInChildren<Mummy>(true) && !cats.GetComponentInChildren<Interactable>(true),
                "Room cats do not block, fight or offer loot");
            // Exercise the actual thresholds, including the rooms behind seals.
            foreach (var route in Layout.Routes)
                if (rooms.Contains(route.b.room) && !string.IsNullOrEmpty(route.exit.requiresFlag))
                    ApplyRemoteFlag(route.exit.requiresFlag);
            yield return new WaitForSeconds(1.6f);
            foreach (var route in Layout.Routes)
            {
                var door = route.b;
                if (!rooms.Remove(door.room)) continue;
                string id = floor + "/" + door.room;
                bool first = floor == 1 && door.room == "hub";
                var chamber = LevelLoader.FindRoom(Level, door.room);
                var edge = door.face - door.outward * Layout.WallThickness;
                var outside = edge + door.outward * 1.32f;
                var gaze = edge - door.outward * 5.2f + Vector3.up * .42f;
                WatchFrom(outside, gaze);
                yield return Await(() => cats.Room == door.room, "Cats gather beyond " + id, 5);
                if (first)
                {
                    Vector3[] arrival = new Vector3[cats.Count];
                    for (int i = 0; i < arrival.Length; ++i) arrival[i] = cats.Member(i).position;
                    yield return new WaitForSeconds(.8f);
                    bool walking = false;
                    for (int i = 0; i < arrival.Length; ++i)
                        walking |= Vector3.Distance(arrival[i], cats.Member(i).position) > .15f;
                    Require(walking && !cats.Scattering, "Some cats pace while the player waits outside");
                }
                yield return new WaitForSeconds(.46f);
                int n = cats.Count;
                Require(n >= 3 && n <= 5 && !cats.Scattering && !State.visited.Contains(door.room), "Waiting in " + id);
                Vector3[] before = new Vector3[n];
                for (int i = 0; i < n; ++i)
                {
                    var body = cats.Member(i);
                    before[i] = body.position;
                    Require(Vector3.Dot(edge - before[i], door.outward) >= 5.45f, "Cats wait deep inside " + id);
                    Require(body.GetComponent<MeshRenderer>().enabled && InsideRoom(chamber, before[i]) &&
                        FloorRoute.Ground(before[i], out var ground) && (ground - before[i]).sqrMagnitude < .01f, "Visible on stone " + id);
                    for (int j = 0; j < i; ++j) Require((before[i] - before[j]).sqrMagnitude > 1f, "Clear spacing " + id);
                }
                if (door.room == "hub")
                {
                    ReviewFrame(first ? "room-watch" : "room-watch-" + floor);
                    yield return new WaitForSeconds(.15f);
                }
                if (first)
                {
                    float fov = Player.view.fieldOfView;
                    Player.view.fieldOfView = 36;
                    yield return new WaitForSeconds(.25f);
                    ReviewFrame("room-detail");
                    yield return new WaitForSeconds(.2f);
                    Player.view.fieldOfView = fov;
                }
                var health = State.health;
                if (first)
                {
                    // Advance at walking speed across the physical doorway.
                    float step = 1.32f;
                    while (step > 0)
                    {
                        step -= Time.deltaTime * 4.2f;
                        WatchFrom(edge + door.outward * step, gaze);
                        yield return null;
                    }
                }
                WatchFrom(edge - door.outward * .72f, gaze);
                yield return Await(() => cats.Scattering && State.visited.Contains(door.room), "Threshold at " + id, 1);
                if (first)
                {
                    yield return new WaitForSeconds(.32f);
                    MenuOpen = true;
                    var point = cats.Member(0).position;
                    yield return new WaitForSecondsRealtime(.25f);
                    Require(cats.Scattering && point == cats.Member(0).position, "Pause freezes the scatter");
                    MenuOpen = false;
                }
                yield return new WaitForSeconds(first ? .25f : .59f);
                int moved = 0;
                for (int i = 0; i < n; ++i)
                {
                    var p = cats.Member(i).position;
                    Require(InsideRoom(chamber, p) && FloorRoute.Walkable(before[i], p), "Safe dash " + id);
                    if (Vector3.Distance(before[i], p) > .38f) ++moved;
                }
                var width = cats.Member(n-1).position - cats.Member(0).position;
                Require(moved == n && width.magnitude > Vector3.Distance(before[0], before[n-1]) + .27f, "Fan apart " + id);
                if (first)
                {
                    ReviewFrame("room-scatter");
                    yield return new WaitForSeconds(.52f);
                    ReviewFrame("room-fade");
                }
                yield return Await(() => !cats.Active, "All disappear in " + id, 3);
                Require(State.health == health && !System.Array.Exists(cats.GetComponentsInChildren<Renderer>(true), r => r.enabled), "Empty and harmless " + id);
                Debug.Log("[RoomCats] " + id + " " + n + " visitors, " + moved + " running.");
                if (first)
                {
                    ReviewFrame("room-gone");
                    yield return new WaitForSeconds(.18f);
                    WatchFrom(outside, gaze);
                    yield return new WaitForSeconds(.68f);
                    Require(!cats.Active, "No repeat when backing out of a room");
                }
            }
            Require(rooms.Count == 0, "Visited every group on " + floor);
            if (floor == 1)
            {
                var entrance = Layout.Routes.Find(r => r.b.room == "hub").b;
                SafeSpot = entrance.face + entrance.outward * .65f;
                WatchFrom(SafeSpot, SafeSpot - entrance.outward * 5);
                Require(SaveNow() && ContinueGame() && State.visited.Contains("hub"), "Room saved");
                WatchFrom(SafeSpot, SafeSpot - entrance.outward * 5);
                yield return new WaitForSeconds(.85f);
                Require(!View.roomCats.Active, "No repeat after loading");
            }
        }
        Hud.Hidden = false;
        PlayerController.LookEnabled = true;
    }
}
#endif
