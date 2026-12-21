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
        Require((start - Player.transform.position).magnitude >= 7.5f, "First sight near the distant doorway");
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
        WatchFrom(start - approach * 8.15f, start + Vector3.up * .36f);
        yield return new WaitForSeconds(.65f);
        ReviewFrame("cat-pacing");
        yield return Await(() => (start - cat.transform.position).sqrMagnitude > .19f, "Cat walks on its own", 12);
        Require(State.health == health && State.score == score, "Sightings do not harm or reward");
        Require(!cat.Fleeing, "A distant observer may watch the cat");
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

    IEnumerator CheckSharedHunts(bool host, int port)
    {
        if (host)
        {
            foreach (var foe in Mummy.All.ToArray()) if (foe) foe.gameObject.SetActive(false);
            View.root.GetComponent<ScarabRoaming>().enabled = false;
            var centre = WorldBuilder.Center(LevelLoader.FindRoom(Level, "x-store"));
            WatchFrom(centre + Vector3.back * 2.6f, centre + Vector3.up * .45f);
            yield return new WaitForSeconds(1.4f);
            while (State.IbisRemaining > 0)
            {
                int previous = State.ibisKills;
                var scarab = Mummy.Spawn(centre, View.root, "x-store", 1, EnemyKind.Scarab, roaming: true);
                yield return Await(() => State.ibisKills > previous, "Co-op hunt", 7);
                Require(State.ibisKills == previous + 1 && (!scarab || scarab.IsDead), "One shared ibis kill");
                yield return new WaitForSeconds(.5f);
            }
        }
        else
        {
            Settings.Current.hideIbis = true;
            Coop.Send("IBISKILLS", 6); // A guest cannot retire the host's bird.
            yield return Await(() => State.ibisKills > 0 && State.IbisRemaining > 0, "Host shares the count", 15);
        }
        yield return Await(() => State.ibisKills == 6 && !View.ibis.Joined && !View.ibis.Visible, "Shared farewell", 28);
        Signal("ibisLeft");
        yield return SignalFromPeer("ibisLeft");
        if (host)
            yield return Await(() => !Coop.Active, "Guest leaves after sixth hunt");
        else
        {
            Coop.Instance.Stop();
            Settings.Current.hideIbis = false;
            yield return new WaitForSecondsRealtime(2);
            Coop.Instance.Join("127.0.0.1", port);
        }
        yield return Await(() => Coop.Active, "Rejoin after sixth hunt");
        Require(State.level == 2 && State.ibisFriend && State.ibisKills == 6 && (!View.ibis || !View.ibis.Joined), "Reconnecting cannot bring the ibis back for free");
        Signal("ibisRejoin");
        yield return SignalFromPeer("ibisRejoin");
        State.purse+=50;
        Shop.Buy(this,"ibisfeed");
        State.weapon="ibisfeed";
        var camp=WorldBuilder.Center(Level.rooms[0]);
        var position=camp+new Vector3(host?-2:2,0,-2);
        WatchFrom(position,position+Vector3.forward*1.7f);
        yield return new WaitForSeconds(.7f);
        Signal("feed-ready");
        yield return SignalFromPeer("feed-ready");
        if (!host) Require(Player.TryThrowFeed(),"Guest throws a pouch");
        yield return Await(() => State.IbisRemaining==6 && View.ibis && View.ibis.Joined, "Guest recall reaches both players",6);
        Require(State.ibisFeed==(host?1:0), "Only the guest paid for the first visit");
        Signal("feed-guest");
        yield return SignalFromPeer("feed-guest");
        if(host)
        {
            IbisFeed.Request(this, camp);
            Require(State.ibisFeed==1 && State.IbisRemaining==6, "Duplicate request keeps both the pouch and the active visit");
            View.ibis.RecordHunt(this,6);
            Coop.Send("IBISKILLS",6);
        }
        yield return Await(() => State.IbisRemaining==0, "Both see the second departure");
        Signal("feed-next");
        yield return SignalFromPeer("feed-next");
        if (host) Require(Player.TryThrowFeed(),"Host throws the remaining pouch");
        yield return Await(() => State.IbisRemaining==6 && View.ibis.Joined, "Host recall reaches both players",6);
        Require(State.ibisFeed==0 && !State.weapons.Contains("ibisfeed"), "Both accounts spent exactly one pouch");
        Signal("feed-host");
        yield return SignalFromPeer("feed-host");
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
        var sconces = Array.FindAll(View.torches, t => t.Reflected);
        var torch = sconces[0];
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
        var other = sconces[1];
        WatchFrom(other.transform.position + other.transform.forward * 2.6f - other.transform.right * .9f - Vector3.up * 1.76f, other.transform.position + Vector3.up * .42f);
        yield return new WaitForSeconds(.7f);
        ReviewFrame("other-before");
        yield return new WaitForSeconds(.25f);
        ApplyRemoteFlag(sconces[1].Flag);
        Require(sconces[1].Lit && !sconces[2].Lit, "Partner lights one torch at a time");
        yield return new WaitForSeconds(1.1f);
        ReviewFrame("other-after");
        yield return new WaitForSeconds(.38f);
        Hud.Hidden = false;
        State.lampOn = true;
        Take("grain");
        Require(AimFromFloor(bird), "Reach the guardian");
        Interact(bird);
        Require(State.ibisFriend && State.IbisRemaining == 6 && View.ibis.Joined && !bird.Shape.enabled && !bird.enabled, "The same bird leaves the arch and no longer blocks it");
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
            Require(!View.root.Find("Spirit ward") && State.Warded == (level > 1), "No free ward on " + level);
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
            if (level == 1)
            {
                State.purse = Shop.NecklacePrice;
                Shop.Buy(this, "ward");
                yield return null;
            }
            Require(State.Warded && Player.Necklace && Player.Necklace.activeSelf && State.inventory.Count == spaces,
                "Personal necklace outside the pack on " + level);
            State.inventory = originalPack;
            Require(View.torches.Length >= 3, "Several torches on " + level);
            foreach (var fixture in View.torches)
            {
                // Pool mounts sit over water and hanging bowls are aimed at from below.
                // Their reach is tested separately in the temple tour.
                if (!fixture.Reflected) continue;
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
        Require(State.IbisRemaining == 5, "Only one hunt spent by a successful peck");
        ReviewFrame("ibis-hunt");
        yield return new WaitForSeconds(.6f);
        Settings.Current.hideIbis = true;
        yield return new WaitForSeconds(.2f);
        Require(!View.ibis.Visible && View.ibis.Joined, "Hide the ibis");
        var second = Mummy.Spawn(centre, View.root, "x-store", 1, EnemyKind.Scarab);
        yield return Await(() => !second || second.IsDead, "A hidden ibis still protects", 6f);
        Settings.Current.hideIbis = false;
        yield return new WaitForSeconds(.25f);
        Require(View.ibis.Visible && State.IbisRemaining == 4, "Hiding the ibis does not change the limit");
        var mummy = Mummy.Spawn(centre + Vector3.forward * 2.3f, View.root, "x-store", 1, EnemyKind.Mummy);
        mummy.Wake();
        yield return Await(() => Messages.Exists(m => m.text.Contains("Your ibis calls!")), "Ibis warning", 6f);
        Require(!mummy.IsDead && mummy.health == mummy.maxHealth, "No peck damage to other enemies");
        ReviewFrame("ibis-alert");
        yield return new WaitForSeconds(.6f);
        ClearFoes();
        var ownKill = Mummy.Spawn(centre, View.root, "x-store", 1, EnemyKind.Scarab);
        ownKill.TakeHit(1000, Player.transform.position, false, "pistol");
        Require(ownKill.IsDead && !ownKill.Peck() && State.IbisRemaining == 4, "Player kills and failed pecks cost nothing");
        SafeSpot = Player.transform.position;
        Require(SaveNow() && ContinueGame() && State.IbisRemaining == 4, "Four hunts on reload");
        yield return new WaitForSeconds(.3f);
        ClearFoes();
        JumpToLevel(3);
        yield return new WaitForSeconds(.3f);
        ClearFoes();
        Require(State.IbisRemaining == 4 && View.ibis.Joined, "A new floor does not refill hunts");
        centre = WorldBuilder.Center(LevelLoader.FindRoom(Level, "x-store"));
        WatchFrom(centre + Vector3.back * 2.6f, centre + Vector3.up * .46f);
        yield return new WaitForSeconds(1.3f);
        for (int count = 3; count <= 6; ++count)
        {
            var foe = Mummy.Spawn(centre, View.root, "x-store", 1, EnemyKind.Scarab, roaming: count == 4);
            yield return Await(() => !foe || foe.IsDead, "Scarab hunt " + count, 7f);
            Require(State.ibisKills == count && View.ibis.Joined == (count < 6), "Exact remaining hunts after " + count);
            if (count == 5)
            {
                Require(GetComponent<Hud>().OpenPage(1), "Read the ibis count in Gear");
                yield return new WaitForSecondsRealtime(.38f);
                ReviewFrame("ibis-last-hunt");
                yield return new WaitForSecondsRealtime(.26f);
                GetComponent<Hud>().ClosePage();
            }
            if (count < 6) yield return new WaitForSeconds(.78f);
        }
        Require(Messages.Exists(m => m.text.Contains("returns to her shrine")), "Farewell explained");
        var returning = View.ibis;
        Vector3 mark = returning.transform.position;
        Vector3 lookout = mark + Vector3.back * 2.85f + Vector3.right * 1.2f;
        WatchFrom(lookout, mark + Vector3.up * .55f);
        var oldFov = Player.view.fieldOfView;
        Player.view.fieldOfView = 36;
        Hud.Hidden = true;
        yield return new WaitForSeconds(.29f);
        ReviewFrame("ibis-sixth");
        yield return new WaitForSeconds(.56f);
        Require(returning.Visible && returning.GetComponentInChildren<Renderer>().sharedMaterial.shader.name == "Pyramid/IbisFarewell",
            "Sunlit feathers");
        ReviewFrame("ibis-departure");
        yield return new WaitForSeconds(.29f);
        ReviewFrame("ibis-fading");
        yield return Await(() => !returning.Visible && !returning.enabled, "She leaves", 3);
        ReviewFrame("ibis-gone");
        yield return new WaitForSeconds(.22f);
        Player.view.fieldOfView = oldFov;
        Hud.Hidden = false;
        var seventh = Mummy.Spawn(mark, View.root, "x-store", 1, EnemyKind.Scarab);
        returning.RecordHunt(this, 3);
        Settings.Current.hideIbis = true;
        RefreshWorld();
        Settings.Current.hideIbis = false;
        yield return new WaitForSeconds(2.4f);
        Require(!seventh.IsDead && seventh.health == seventh.maxHealth && !returning.Visible && !returning.Joined &&
            State.IbisRemaining == 0 && State.ibisKills == 6, "No seventh hunt, even after refresh or an old count");
        Require(SaveNow() && ContinueGame() && !View.ibis && State.ibisKills == 6, "A retired ibis stays gone on reload");
        JumpToLevel(4);
        Require(!View.ibis && State.IbisRemaining == 0, "Does not reappear on a new floor");
        JumpToLevel(1);
        ApplyRemoteFlag("east-open");
        Require(SaveNow() && ContinueGame() && State.ibisKills == 6 && State.flags.Contains("east-open") &&
            !View.ibis.Joined && !View.ibis.Visible && !View.ibis.GetComponent<Collider>().enabled, "The arch stays open after departure");
        Require(StartExpedition(1) && !State.ibisFriend && State.ibisKills == 0 && !State.Warded && !View.ibis.Joined,
            "Fresh run resets companion");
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
        Require(ContinueGame() && State.level == 2 && State.ibisFriend && State.IbisRemaining == 6 && View.ibis.Joined &&
            !State.Warded && State.hauntWait == RoyalHaunting.FirstDelay && State.catWait == TempleCat.FirstVisit,
            "Later floors from old saves start with a friend and no immediate visit");
        PlayerController.LookEnabled = true;
    }
}
#endif
