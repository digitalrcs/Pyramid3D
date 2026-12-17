#if PYRAMID_QA
using System;
using System.Collections;
using UnityEngine;

public partial class GameController
{
    void WatchFrom(Vector3 foot, Vector3 at)
    {
        Player.TeleportTo(foot + Vector3.up * .07f);
        Vector3 d = at - foot - Vector3.up * 1.6f;
        Player.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(d, Vector3.up));
        Player.Pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
    }

    IEnumerator CheckTempleCats()
    {
        Require(Profiles.Create("Reeds") && StartExpedition(1, true), "Peaceful cats");
        PlayerController.LookEnabled = false;
        yield return new WaitForSeconds(.75f);
        var cat = View.cat;
        Require(cat && !cat.GetComponentInChildren<Collider>(true) && !cat.GetComponent<Mummy>() &&
            !cat.GetComponent<Interactable>() && cat.GetComponent<MeshRenderer>().sharedMaterial.shader.isSupported,
            "A rendered visitor cannot interact, block or fight");
        Require(Sound.Clip("cat_call") && Sound.Clip("cat_chirp") && Sound.Clip("ibis_call"), "Animal calls available");
        Require(State.catWait > 90 && !cat.Visiting, "No cat at spawn");
        State.catWait = 0;
        yield return new WaitForSeconds(.35f);
        Require(!cat.Visiting, "No apparition in camp");
        Take("lamp");
        State.lampOn = true;
        Hud.Hidden = true;
        var here = WorldBuilder.Center(LevelLoader.FindRoom(Level, "hub"));
        WatchFrom(here + Vector3.back * 3.8f, here);
        yield return Await(() => cat.Visiting, "Cat enters a room", 15);
        var health = State.health;
        int score = State.score;
        var start = cat.transform.position;
        Vector3 Direction() => Vector3.ProjectOnPlane(View.cat.transform.position - Player.transform.position, Vector3.up).normalized;
        Require((start - Player.transform.position).magnitude >= 6, "First sight at a distance");
        WatchFrom(Player.transform.position, start + Vector3.up * .38f);
        yield return Await(() => cat.Called, "Meow after arriving", 5);
        Require(cat.GetComponent<MeshRenderer>().enabled, "Cat mesh visible");
        ReviewFrame("cat-watching");
        yield return new WaitForSeconds(.12f);
        float normalView = Player.view.fieldOfView;
        Player.view.fieldOfView = 19f;
        yield return new WaitForSeconds(.15f);
        ReviewFrame("cat-eyes");
        yield return new WaitForSeconds(.12f);
        Player.view.fieldOfView = normalView;
        var approach = Direction();
        WatchFrom(start - approach * 5.45f, start + Vector3.up * .36f);
        yield return new WaitForSeconds(.65f);
        ReviewFrame("cat-pacing");
        yield return Await(() => (start - cat.transform.position).sqrMagnitude > .19f, "Cat walks on its own", 12);
        Require(!cat.Fleeing && State.health == health && State.score == score, "Sightings do not harm or reward");
        Player.view.fieldOfView = 28f;
        yield return new WaitForSeconds(.27f);
        WatchFrom(Player.transform.position, cat.transform.position + Vector3.up * .35f);
        yield return new WaitForSeconds(.1f);
        ReviewFrame("cat-detail");
        yield return new WaitForSeconds(.35f);
        Player.view.fieldOfView = normalView;
        var position = cat.transform.position;
        WatchFrom(position - Direction() * 4.2f, position);
        yield return Await(() => cat.Fleeing || !cat.Visiting, "Feral cat retreats", 2f);
        yield return Await(() => !cat.Visiting, "Cat fades away", 3f);
        Require(!cat.GetComponent<MeshRenderer>().enabled && State.catWait >= 180, "Eyes disappear and cooldown starts");
        Require(SaveNow() && ContinueGame() && State.catWait >= 180 && !View.cat.Visiting, "No immediate meow on reload");
        var passage = Array.Find(Level.exits, e => e.from == "east" && e.to == "east-shrine");
        var route = Layout.RouteFor(passage);
        Require(route.straight, "Ibis passage is straight");
        ApplyRemoteFlag("east-open");
        yield return new WaitForSeconds(2);
        var direction = (route.straightEnd - route.straightStart).normalized;
        var foot = route.straightStart + direction * .9f;
        WatchFrom(foot, foot + direction * 7);
        State.catWait = 0;
        yield return Await(() => View.cat.Visiting, "Cat enters a corridor", 16f);
        WatchFrom(foot, View.cat.transform.position + Vector3.up * .32f);
        yield return new WaitForSeconds(1.3f);
        ReviewFrame("cat-in-passage");
        yield return new WaitForSeconds(.3f);

        // Walk backwards along the path at normal speed. This is longer than a
        // sideways patrol, so the cat has to follow the explorer to close the gap.
        var initial = View.cat.transform.position;
        var retreat = -Direction();
        var explorer = Player.transform.position;
        float time = 0;
        while (time < .92f)
        {
            time += Time.deltaTime;
            var destination = explorer + retreat * (4.5f * Mathf.Min(time, .92f));
            if (!FloorRoute.Ground(destination, out var stand) || !FloorRoute.Clear(Player.transform.position, stand)) break;
            WatchFrom(stand, View.cat.transform.position + Vector3.up * .36f);
            yield return null;
        }
        Require((explorer - Player.transform.position).magnitude > 3f, "Open space for a trailing cat");
        yield return Await(() => View.cat.Visiting && Vector3.Dot(View.cat.transform.position - initial, retreat) > 1.25f,
            "The cat follows the retreating explorer at a distance", 5);
        Require((Player.transform.position - View.cat.transform.position).sqrMagnitude > 25,
            "A following cat stays well outside reach");
        WatchFrom(View.cat.transform.position - Direction() * 2.2f, here);
        yield return null;
        Require(!View.cat.Visiting && !View.cat.GetComponent<MeshRenderer>().enabled, "Never approaches to touching distance");
        Hud.Hidden = false;
        PlayerController.LookEnabled = true;
    }

    IEnumerator CheckCompanions()
    {
        Require(Profiles.Create("Lotus keeper") && StartExpedition(1), "Start companion expedition");
        PlayerController.LookEnabled = false;
        yield return new WaitForSeconds(.6f);
        void ClearFoes()
        {
            foreach (var enemy in Mummy.All.ToArray()) if (enemy) enemy.gameObject.SetActive(false);
            View.root.GetComponent<ScarabRoaming>().enabled = false;
            Physics.SyncTransforms();
        }
        ClearFoes();
        var bird = View.root.Find("Hotspot ibis").GetComponent<Interactable>();
        Require(!State.ibisFriend && !View.ibis.Joined, "Ibis waits for grain");
        var torch = View.torches[0];
        var wick = torch.GetComponent<Interactable>();
        Require(AimFromFloor(wick), "Aim at the unlit sconce");
        Interact(wick);
        Require(!torch.Lit && !State.flags.Contains(torch.Flag), "No ignition without a lamp");
        Take("lamp");
        State.lampOn = false;
        Interact(wick);
        Require(!torch.Lit, "A dark lamp cannot light a torch");
        State.lampOn = true;
        yield return new WaitForSeconds(2.7f);
        var sconce = wick.Shape.bounds.center;
        WatchFrom(torch.transform.position + torch.transform.forward * 2.68f - Vector3.up * 1.76f, sconce);
        yield return new WaitForSeconds(.5f);
        Require(Player.Target == wick || AimFromFloor(wick), "Unlit sconce accepts the use action");
        ReviewFrame("torch-before");
        yield return new WaitForSeconds(.32f);
        Interact(wick);
        string flag = torch.Flag;
        yield return new WaitForSeconds(.7f);
        Require(torch.Lit && !wick.enabled && !wick.Shape.enabled && torch.GetComponentInChildren<Light>().intensity > 0,
            "A lit lamp kindles a permanent flame and light");
        ReviewFrame("torch-after");
        yield return new WaitForSeconds(.4f);
        State.lampOn = false;
        Hud.Hidden = true;
        WatchFrom(torch.transform.position + torch.transform.forward * 3.4f + torch.transform.right * 1.2f - Vector3.up * 1.76f, sconce);
        yield return new WaitForSeconds(.85f);
        ReviewFrame("torch-alone");
        yield return new WaitForSeconds(.35f);
        var other = View.torches[1];
        WatchFrom(other.transform.position + other.transform.forward * 2.6f - other.transform.right * .9f - Vector3.up * 1.76f, other.transform.position + Vector3.up * .42f);
        yield return new WaitForSeconds(.7f);
        ReviewFrame("other-before");
        yield return new WaitForSeconds(.25f);
        ApplyRemoteFlag(View.torches[1].Flag);
        Require(View.torches[1].Lit && !View.torches[2].Lit, "Partner lights one torch at a time");
        yield return new WaitForSeconds(1.1f);
        ReviewFrame("other-after");
        yield return new WaitForSeconds(.38f);
        Hud.Hidden = false;
        State.lampOn = true;
        Take("grain");
        Require(AimFromFloor(bird), "Reach the guardian");
        Interact(bird);
        Require(State.ibisFriend && View.ibis.Joined && !bird.Shape.enabled && !bird.enabled, "The same bird leaves the arch and no longer blocks it");
        yield return new WaitForSeconds(3);
        SafeSpot = Player.transform.position;
        Require(SaveNow() && ContinueGame(), "Continue with companion");
        yield return new WaitForSeconds(.35f);
        ClearFoes();
        Require(State.ibisFriend && View.ibis.Visible && View.ibis.Joined, "Continue keeps the bird");
        Require(Array.Find(View.torches, t => t.Flag == flag).Lit, "Continue keeps the flame");
        for (int level = 1; level <= 6; level++)
        {
            if (level > 1) JumpToLevel(level);
            yield return new WaitForSeconds(.28f);
            ClearFoes();
            Require(View.ibis && View.ibis.Joined, "Ibis on floor " + level);
            Require(!State.Warded && View.ward.target && AimFromFloor(View.ward.target), "Reachable ward on " + level);
            var ward = View.ward.target;
            if (level == 2)
            {
                WatchFrom(ward.transform.position + ward.transform.forward * 2.26f, ward.transform.position + Vector3.up * .93f);
                yield return new WaitForSeconds(.6f);
                ReviewFrame("ward");
                yield return new WaitForSeconds(.45f);
            }
            var originalPack = State.inventory;
            if (level == 1)
            {
                State.inventory = new System.Collections.Generic.List<string>(originalPack);
                foreach (var chamber in Level.rooms)
                    foreach (var item in chamber.items)
                        if (State.inventory.Count < GameState.SatchelSize && !State.Has(item)) State.inventory.Add(item);
                Require(State.inventory.Count == GameState.SatchelSize, "Pack all eight spaces");
            }
            int spaces = State.inventory.Count;
            Interact(ward);
            Require(State.Warded && !ward.isActiveAndEnabled && State.inventory.Count == spaces, "Personal ward outside the pack on " + level);
            State.inventory = originalPack;
            Require(View.torches.Length >= 3, "Several torches on " + level);
            foreach (var fixture in View.torches)
            {
                var mount = fixture.transform;
                Vector3 fire = mount.position + mount.forward * .492f + Vector3.up * .55f;
                Require(!Physics.CheckSphere(fire, .27f, ~0, QueryTriggerInteraction.Ignore) &&
                    !Physics.Linecast(fire, fire + mount.forward * 1.35f, ~0, QueryTriggerInteraction.Ignore),
                    "Flame clear of walls and reliefs on " + level + " at " + fixture.Flag);
                if (level == 1 && fixture.Lit) continue;
                Require(!fixture.Lit && AimFromFloor(fixture.GetComponent<Interactable>()), "Reach " + fixture.Flag + " on " + level);
            }
            if (level % 2 != 0) continue;
            var mirror = View.root.Find("Hotspot sunmirror").GetComponent<Interactable>();
            Require(AimFromFloor(mirror) && View.sun && !View.sun.Shining, "Turnable dark mirror");
            var room = LevelLoader.FindRoom(Level, "gallery");
            var here = WorldBuilder.Center(room);
            WatchFrom(here + new Vector3(3.52f, 0, 4.68f), Vector3.Lerp(mirror.transform.position, View.sun.Receiver, .66f));
            Hud.Hidden = true;
            yield return new WaitForSeconds(.6f);
            ReviewFrame("mirror-before-" + level);
            yield return new WaitForSeconds(.32f);
            Interact(mirror);
            var puzzle = Array.Find(Level.puzzles, p => p.hotspot == "sunmirror");
            int key = Array.IndexOf(puzzle.options, puzzle.answer[0]);
            Choose((key+1)%4);
            Require(!View.sun.Shining && !State.flags.Contains(puzzle.flag), "Wrong direction leaves room dark");
            Choose(key);
            yield return new WaitForSeconds(2.3f);
            var lights = mirror.GetComponentsInChildren<Light>();
            Require(View.sun.Shining && State.flags.Contains(puzzle.flag) && lights.Length >= 2 &&
                Array.TrueForAll(lights, l => l.enabled && l.intensity > 0), "Ceiling spot and reflected pool");
            var spot = Array.Find(lights, l => l.type == LightType.Spot);
            Require(spot && Vector3.Angle(spot.transform.forward, View.sun.Receiver - spot.transform.position) < .1f &&
                Mathf.Abs(View.sun.Receiver.y - here.y - room.height) < .15f, "Beam ends on the ceiling");
            var start = spot.transform.position + spot.transform.forward * .86f;
            Require(!Physics.Linecast(start, View.sun.Receiver - spot.transform.forward * .08f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "Mirror path clear of stone");
            ReviewFrame("mirror-after-" + level);
            yield return new WaitForSeconds(.6f);
            if (level == 2)
            {
                var frame = mirror.transform;
                WatchFrom(frame.position + frame.forward * 3.65f, frame.position + Vector3.up * 1.45f);
                yield return new WaitForSeconds(.7f);
                ReviewFrame("mirror-stand");
                yield return new WaitForSeconds(.42f);
            }
            Hud.Hidden = false;
            Debug.Log("[Companions] Checked the sun mirror on floor " + level);
        }
        SafeSpot = Player.transform.position;
        Require(SaveNow() && ContinueGame() && View.sun.Shining && State.Warded && State.ibisFriend, "Restore light, ward and friend");
        yield return new WaitForSeconds(.35f);
        ClearFoes();
        JumpToLevel(2);
        yield return new WaitForSeconds(.3f);
        ClearFoes();
        var centre = WorldBuilder.Center(LevelLoader.FindRoom(Level, "x-store"));
        WatchFrom(centre + Vector3.back * 2.6f, centre + Vector3.up * .45f);
        yield return new WaitForSeconds(1.3f);
        Require((View.ibis.transform.position - Player.transform.position).sqrMagnitude < 12, "Catch up after changing rooms");
        var scarab = Mummy.Spawn(centre, View.root, "x-store", 1, EnemyKind.Scarab);
        yield return Await(() => !scarab || scarab.IsDead, "Bird pecks a scarab", 6f);
        WatchFrom(Player.transform.position, View.ibis.transform.position + Vector3.up * .52f);
        yield return new WaitForSeconds(.12f);
        ReviewFrame("ibis-hunt");
        yield return new WaitForSeconds(.6f);
        Settings.Current.hideIbis = true;
        yield return new WaitForSeconds(.2f);
        Require(!View.ibis.Visible && View.ibis.Joined, "Hide the ibis");
        var second = Mummy.Spawn(centre, View.root, "x-store", 1, EnemyKind.Scarab);
        yield return Await(() => !second || second.IsDead, "A hidden ibis still protects", 6f);
        Settings.Current.hideIbis = false;
        yield return new WaitForSeconds(.25f);
        Require(View.ibis.Visible, "Show the ibis again");
        var mummy = Mummy.Spawn(centre + Vector3.forward * 2.3f, View.root, "x-store", 1, EnemyKind.Mummy);
        mummy.Wake();
        yield return Await(() => Messages.Exists(m => m.text.Contains("Your ibis calls!")), "Ibis warning", 6f);
        Require(!mummy.IsDead && mummy.health == mummy.maxHealth, "No peck damage to other enemies");
        ReviewFrame("ibis-alert");
        yield return new WaitForSeconds(.6f);
        Require(StartExpedition(1) && !State.ibisFriend && !State.Warded && !View.ibis.Joined, "Fresh run resets companion");
        JumpToLevel(2);
        ApplyRemoteFlag("east-open");
        Require(!State.ibisFriend && !View.ibis, "Other east door puzzles cannot give a companion");
        yield return new WaitForSeconds(.4f);
        Require(SaveNow(), "Prepare older expedition");
        var snapshot = JsonUtility.FromJson<SaveGame.SaveData>(System.IO.File.ReadAllText(SnapshotPath));
        // Saves from before the ward have neither a countdown nor a friendship field.
        snapshot.hasHauntClock = snapshot.ibisFriend = false;
        snapshot.hauntWait = snapshot.catWait = 0;
        GameFiles.Write(SnapshotPath, JsonUtility.ToJson(snapshot), false);
        Require(ContinueGame() && State.level == 2 && State.ibisFriend && View.ibis.Joined &&
            !State.Warded && State.hauntWait == RoyalHaunting.FirstDelay && State.catWait == TempleCat.FirstVisit,
            "Later floors from old saves start with a friend and no immediate visit");
        PlayerController.LookEnabled = true;
    }
}
#endif
