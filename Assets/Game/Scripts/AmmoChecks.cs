#if PYRAMID_QA
using System.Collections;
using System.IO;
using UnityEngine;

public partial class GameController
{
    static void ReviewFrame(string name)
    {
        if (RunOptions.Has("-capturechecks"))
            ScreenCapture.CaptureScreenshot(Path.Combine(RunOptions.DataRoot, name + ".png"));
    }

    IEnumerator CheckAmmo()
    {
        Require(Profiles.Create("Survey") && StartExpedition(1, true), "Start isolated expedition");
        yield return new WaitForSeconds(.8f);
        Require(!Settings.Current.limitedAmmo && !View.supplies.Chests[0].target.isActiveAndEnabled, "Unlimited default");
        State.weapon = "pistol";
        Require(State.ammo.pistol == 20 && State.ammo.shotgun == 20 && State.ammo.rifle == 20, "Twenty per gun at start");
        Require(Player.TryFireGun(State) && State.ammo.pistol == 20, "Unlimited shot");
        yield return new WaitForSeconds(.65f);

        // Exercise migration from an explorer whose save predates the pouch.
        Require(SaveNow(), "Prepare legacy save");
        string old = File.ReadAllText(SnapshotPath).Replace("\"hasAmmo\"", "\"legacyFlag\"").Replace("\"ammo\"", "\"legacyBag\"");
        File.WriteAllText(SnapshotPath, old);
        Require(ContinueGame() && State.ammo.pistol == 20 && State.ammo.shotgun == 20 && State.ammo.rifle == 20, "Starting reserves on upgrade");
        Settings.Current.limitedAmmo = true;
        Settings.Current.cameraShake = false;
        Settings.Save();
        Settings.Load();
        Require(Settings.Current.limitedAmmo, "Reload the gameplay setting");
        SettingsScreen.Show();
        SettingsScreen.Page = SettingsScreen.FindPage("Gameplay");
        yield return new WaitForSecondsRealtime(.8f);
        ReviewFrame("gameplay");
        yield return new WaitForSecondsRealtime(.75f);
        SettingsScreen.Open = false;
        Take("lamp");
        State.lampOn = true;
        State.weapons.Add("shotgun");
        State.weapons.Add("rifle");
        State.ammo.pistol = State.ammo.shotgun = State.ammo.rifle = 1;
        foreach (string id in new[] { "pistol", "shotgun", "rifle" })
        {
            State.weapon = id;
            if (id == "rifle") Player.ToggleView();
            yield return new WaitForSeconds(.6f);
            ReviewFrame(id + "-ready");
            yield return new WaitForSeconds(.3f);
            Require(Player.TryFireGun(State) && State.ammo.Count(id) == 0, id + " spends once");
            Require(!Player.TryFireGun(State), "Cooldown");
            float peak = 0;
            float until = Time.time + Weapons.Get(id).cooldown + .15f;
            while (Time.time < until)
            {
                yield return null;
                float lift = Player.ReticleLift;
                if (lift <= peak) continue;
                if (peak == 0 || peak < .018f && lift >= .018f) ReviewFrame(id + "-kick");
                peak = lift;
                Vector3 screen = Player.view.WorldToViewportPoint(Player.view.transform.position + Player.AimDirection * 5);
                Require(Mathf.Abs(screen.y - .5f - lift) < .001f, id + " follows reticle");
            }
            Require(peak > .005f && Player.ReticleLift == 0, id + " rose and settled");
            Require(!Player.TryFireGun(State) && State.ammo.Count(id) == 0, id + " empty");
            yield return new WaitForSeconds(.08f);
            Require(Player.ReticleLift == 0, "No empty shot recoil");
            Debug.Log("[Ammo] " + id + " peak " + (peak * Screen.height).ToString("0.0") + " px");
        }
        Player.ToggleView();
        State.weapon = "pistol";
        Settings.Current.limitedAmmo = false;
        yield return null;
        Require(Player.TryFireGun(State) && State.ammo.pistol == 0 && !View.supplies.Chests[0].target.isActiveAndEnabled, "Unlimited preserves empty pouch");
        yield return new WaitForSeconds(.6f);
        Settings.Current.limitedAmmo = true;
        Require(SaveNow() && ContinueGame() && State.ammo.pistol == 0 && State.ammo.shotgun == 0 && State.ammo.rifle == 0, "Empty saved pouch stays empty");
        for (int level = 1; level <= 6; level++)
        {
            if (level > 1) LoadLevel(level);
            yield return new WaitForSeconds(.4f);
            Physics.SyncTransforms();
            Require(View.supplies.Chests.Count == 4, "Four chests on " + level);
            Require(!View.root.GetComponentInChildren<ExtraEncounters>() && !View.root.GetComponent<ScarabRoaming>().TryEncounter(), "Peaceful floor");
            foreach (var chest in View.supplies.Chests)
            {
                var target = chest.target;
                Require(target.isActiveAndEnabled && AimFromFloor(target), "Reach " + level + "/" + chest.room);
                bool dig = chest.room == "x-store";
                if (dig && (level == 1 || level == 4))
                {
                    Vector3 front = target.transform.forward;
                    Player.TeleportTo(target.transform.position + front * 2.45f + Vector3.up * .05f);
                    Player.transform.rotation = Quaternion.LookRotation(-front);
                    Player.Pitch = 24f;
                    yield return new WaitForSeconds(.85f);
                    ReviewFrame("excavation-" + level);
                    yield return new WaitForSeconds(.6f);
                    Require(AimFromFloor(target), "Approach dig");
                }
                if (level == 2 && chest.room == "hub")
                {
                    State.ammo.pistol = 120; State.ammo.shotgun = 40; State.ammo.rifle = 40;
                    Interact(target);
                    Require(target.isActiveAndEnabled && View.supplies.Collected == null, "No claim or receipt with a full pouch");
                }
                if (level == 1 && (dig || chest.room == "hub"))
                {
                    var front = target.transform.forward;
                    Player.TeleportTo(target.transform.position + front * 1.45f + Vector3.up * .05f);
                    Player.transform.rotation = Quaternion.LookRotation(-front);
                    Player.Pitch = 38f;
                    yield return new WaitForSeconds(.5f);
                    Require(Player.Target == target, "Looking at chest before opening");
                    ReviewFrame(dig ? "dig-closed" : "chest-closed");
                    yield return new WaitForSeconds(.25f);
                }
                if (level == 2 && chest.room == "study")
                {
                    State.ammo.pistol = 119; State.ammo.shotgun = 40; State.ammo.rifle = 39;
                    Interact(target);
                    string partial = View.supplies.Collected;
                    Require(partial.Contains("Pistol +1") && partial.Contains("Rifle +1") &&
                        !partial.Contains("Shotgun") && State.ammo.Full, "Receipt only lists credited rounds");
                    continue;
                }
                if (level == 3 && dig) State.potions = MaxPotions;
                State.ammo.pistol = State.ammo.shotgun = State.ammo.rifle = 0;
                int arrows = State.arrows, potions = State.potions;
                Interact(target);
                string receipt = View.supplies.Collected;
                Require(receipt.Contains(dig ? "Pistol +22" : "Pistol +14") && receipt.Contains(dig ? "Shotgun +5" : "Shotgun +4")
                    && receipt.Contains(dig ? "Rifle +3" : "Rifle +2") && receipt.Contains("Arrows +6") == dig
                    && receipt.Contains("Potion +1") == (dig && potions < MaxPotions), "Itemised positive gains");
                int journal = Messages.Count;
                Require(Messages[journal-1].text.Contains(receipt) && Messages[journal-1].logOnly, "Receipt kept in Recent events");
                Interact(target);
                Require(Messages.Count == journal && View.supplies.ReceiptUntil > Time.time + 4, "Single receipt");
                if (level == 1 && (dig || chest.room == "hub"))
                {
                    yield return new WaitForSeconds(.45f);
                    ReviewFrame(dig ? "dig-collected" : "chest-collected");
                    yield return new WaitForSeconds(.45f);
                    if (dig)
                    {
                        var hud = GetComponent<Hud>();
                        Require(hud.OpenPage(5), "Open Recent events");
                        yield return new WaitForSecondsRealtime(.45f);
                        ReviewFrame("chest-journal");
                        yield return new WaitForSecondsRealtime(.35f);
                        hud.ClosePage();
                    }
                    else
                    {
                        Say("The corridor is quiet.");
                        yield return new WaitForSeconds(.25f);
                        Require(View.supplies.Collected == receipt, "Room message cannot replace chest receipt");
                    }
                    View.supplies.Show(false, State);
                    View.supplies.Show(true, State);
                    Require(View.supplies.Collected == null && !target.isActiveAndEnabled, "Toggling supplies keeps the empty chest");
                }
                Require(!target.isActiveAndEnabled && (State.ammo.opened & chest.bit) != 0, "Single claim");
                Require(State.ammo.pistol == (dig ? 22 : 14) && State.ammo.shotgun == (dig ? 5 : 4)
                    && State.ammo.rifle == (dig ? 3 : 2), "No duplicate or wrong supplies");
                Require(State.arrows == arrows + (dig ? 6 : 0) && State.potions == Mathf.Min(MaxPotions, potions + (dig ? 1 : 0)), "Survey extras");
            }
            Player.TeleportTo(View.playerStart);
            SafeSpot = View.playerStart;
            Require(SaveNow() && ContinueGame(), "Reload " + level);
            Require(State.ammo.pistol == 22 && State.ammo.opened == (1 << (level * 4)) - 1, "Stored reserves and all prior claims");
            Require(View.supplies.Collected == null, "Reload never replays receipt");
            foreach (var chest in View.supplies.Chests)
            {
                var root = chest.target.transform;
                Require(!chest.target.isActiveAndEnabled && !chest.target.Shape.enabled &&
                    !root.Find("Compass light").gameObject.activeSelf &&
                    Quaternion.Angle(root.Find("Survey lid").localRotation, Quaternion.identity) > 60f, "Remains open and unlit");
            }
            Debug.Log("[Ammo] Floor " + level + " reached and restored all four chests");
        }
        var pouch = new GunAmmo { pistol = 119, shotgun = 39, rifle = 39 };
        pouch.Refill(true);
        Require(pouch.Full, "Limited pouch caps");
        State.ammo = new GunAmmo { pistol = 120, shotgun = 40, rifle = 40 };
        State.potions = MaxPotions;
        LoadLevel(1);
        yield return null;
        var fullDig = View.supplies.Chests.Find(c => c.room == "x-store").target;
        int beforeArrows = State.arrows;
        Interact(fullDig);
        Require(View.supplies.Collected == "Arrows +6" && State.arrows == beforeArrows + 6 &&
            !fullDig.isActiveAndEnabled, "Dig chest lists only arrows with full pouch and belt");
    }

    IEnumerator CheckEncounters()
    {
        Require(Profiles.Create("Sentry") && StartExpedition(1), "Start Adventurer");
        for (int i = 1; i <= 10; ++i)
        {
            int level = i <= 6 ? i : i <= 8 ? 1 : 6;
            State.difficulty = i <= 6 ? 1 : i % 2 == 1 ? 0 : 2;
            if (i > 1) LoadLevel(level);
            yield return new WaitForSeconds(.4f);
            var sentries = View.root.GetComponentsInChildren<ExtraEncounters>();
            int expected = (State.difficulty == 0 ? 2 : State.difficulty == 1 ? 4 : 6) + (level >= 4 ? 1 : 0);
            Require(sentries.Length == expected, "Passage enemies on " + level + " count " + sentries.Length);
            Require(Difficulty.MaxAttackers == State.difficulty + 1, "Concurrent attacker cap unchanged");
            var starts = new Vector3[sentries.Length];
            for (int n = 0; n < sentries.Length; n++) starts[n] = sentries[n].transform.position;
            yield return new WaitForSeconds(.88f);
            int moving = 0;
            for (int n = 0; n < sentries.Length; n++)
            {
                var patrol = sentries[n];
                var route = patrol.Passage;
                Require(!route.straight && route.a.room != "camp" && route.b.room != "camp" &&
                    route.a.room != "gate" && route.b.room != "gate", "No hazard, camp or gate patrol");
                Require(patrol.Contains(patrol.transform.position) && !patrol.GetComponent<Mummy>().IsHunting,
                    "Patrol stays in its corridor while the explorer is at camp");
                if (Vector3.Distance(starts[n], patrol.transform.position) > .25f) moving++;
            }
            Require(moving > 0, "Sentries patrol before spotting the player");
            foreach (var actor in sentries)
            {
                var enemy = actor.GetComponent<Mummy>();
                Require(enemy && enemy.netId > 0 && !enemy.carriesKey && !enemy.IsBoss, "Optional sentry");
                Require(Physics.Raycast(actor.transform.position + Vector3.up * .2f, Vector3.down, .85f, ~0, QueryTriggerInteraction.Ignore), "Sentry on floor");
            }
            var roaming = View.root.GetComponent<ScarabRoaming>();
            Require(!roaming.TryEncounter(), "No wandering scarab at camp");
            var hub = LevelLoader.FindRoom(Level, "hub");
            Vector3 centre = WorldBuilder.Center(hub);
            Player.TeleportTo(centre + new Vector3(0,.1f,2f));
            Physics.SyncTransforms();
            Mummy bug = null;
            for (int sample = 0; sample < 8 && !bug; ++sample)
            {
                Player.transform.rotation = Quaternion.Euler(0, sample * 45, 0);
                bug = roaming.TryEncounter();
            }
            Require(bug && bug.Roaming && bug.health <= 13 && !roaming.TryEncounter(), "One wandering scarab on floor " + level);
            if (i == 1)
            {
                Vector3 from = bug.transform.position;
                yield return new WaitForSeconds(.7f);
                Require(bug && Vector3.Distance(from, bug.transform.position) > .1f, "Wanderer moves");
                int before = State.score;
                bug.TakeHit(1000, Player.transform.position, false);
                Require(bug.IsDead && State.score == before, "Roamer cannot farm points");
                Player.TeleportTo(View.playerStart);
                Mummy guard = sentries[0].GetComponent<Mummy>();
                int id = guard.netId;
                guard.TakeHit(1000, Player.transform.position, false);
                SafeSpot = sentries[1].transform.position;
                Require(SaveNow() && ContinueGame(), "Resume next to guard");
                Require(!Mummy.FindNet(id) && View.root.GetComponentsInChildren<ExtraEncounters>().Length == expected - 1, "Defeated sentry stays gone");
                foreach (var actor in View.root.GetComponentsInChildren<ExtraEncounters>())
                    Require((actor.transform.position - Player.transform.position).sqrMagnitude >= 9, "Safe continue");
            }
            else
            {
                Player.TeleportTo(View.playerStart);
                yield return null;
                Require(!bug || bug.Burrowing, "Camp ends pursuit");
            }
            Debug.Log("[Encounters] Floor " + level + " difficulty " + State.difficulty + " sentries " + sentries.Length + " and a wanderer");
        }
        if (RunOptions.Has("-capturechecks"))
        {
            LoadLevel(1);
            PlayerController.LookEnabled = false;
            var patrol = View.root.GetComponentInChildren<ExtraEncounters>();
            Route route = patrol.Passage;
            var body = patrol.GetComponent<CharacterController>();
            body.enabled = false;
            var cell = route.line[3];
            patrol.transform.SetPositionAndRotation(Layout.CellCentre(cell, route.floor[cell]), Quaternion.LookRotation(-route.a.outward));
            body.enabled = true;
            patrol.ReturnToBeat();
            Player.TeleportTo(route.a.face - route.a.outward * 1.25f + Vector3.up * .08f);
            Player.transform.rotation = Quaternion.LookRotation(route.a.outward);
            Player.Pitch = 6;
            yield return new WaitForSeconds(.75f);
            ReviewFrame("patrol-near");
            yield return new WaitForSeconds(2.5f);
            ReviewFrame("patrol-turn");
            yield return new WaitForSeconds(.55f);
        }
        Require(StartExpedition(1, true) && !View.root.GetComponentInChildren<ExtraEncounters>(), "Peaceful has no sentries");
    }
}
#endif
