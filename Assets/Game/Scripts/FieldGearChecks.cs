#if PYRAMID_QA
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public partial class GameController
{
    IEnumerator CheckFieldGear()
    {
        Require(Profiles.Create("Field journal") && StartExpedition(1), "Start field gear expedition");
        PlayerController.LookEnabled = false;
        bool pictures = RunOptions.Has("-capturechecks");
        bool movie = RunOptions.Has("-guardianclip");
        int frame = 0;
        IEnumerator Record(int count)
        {
            for (int i = 0; i < count; i++)
            {
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(RunOptions.DataRoot, $"cobra-{frame++:000}.png"));
                yield return null;
            }
        }
        IEnumerator See(string label, float seconds = .52f)
        {
            if (!pictures) yield break;
            yield return new WaitForSecondsRealtime(seconds);
            ReviewFrame(label);
            yield return new WaitForSecondsRealtime(.18f);
        }
        void Clear()
        {
            foreach (var enemy in Mummy.All.ToArray()) if (enemy) enemy.gameObject.SetActive(false);
            View.root.GetComponent<ScarabRoaming>().enabled = false;
            Physics.SyncTransforms();
        }
        yield return new WaitForSeconds(.6f);
        Clear();
        State.purse = 120;
        Shop.Buy(this, "armour");
        Require(State.hasArmour && State.purse == 0 && State.durability == 100, "Fitted armour");
        Require(!TakeItem("magic armor") && State.armorFound == 0, "A spare suit stays on the stand at full condition");
        float hp = State.health;
        for (int i = 0; i < 10; i++)
            Require(Player.ReceiveHit(11, Vector3.zero, false, null) == HitResult.Blocked, "Armour absorbs a dart");
        Require(State.durability == 50 && State.health == hp, "Half worn, still healthy");
        var repair = Array.Find(Shop.Goods, item => item.id == "repair");
        Require(Shop.Price(State, repair) == 30, "Partial repair price");
        State.purse = 29;
        Shop.Buy(this, "repair");
        Require(State.purse == 29 && State.durability == 50, "Cannot underpay for repairs");
        State.purse++;
        Shop.Buy(this, "repair");
        Require(State.purse == 0 && State.durability == 100, "Repairs restore armour");
        // On Adventurer, raw damage is scaled by .8 before it reaches the scales.
        Player.ReceiveHit(30, Vector3.zero, true, null);
        Require(State.durability == 95, "24 damage after difficulty is still ordinary");
        Player.ReceiveHit(11, Vector3.zero, true, null);
        for (int i = 0; i < 9; i++) Player.ReceiveHit(35, Vector3.zero, true, null);
        Require(State.durability == 0 && State.health == hp, "Broken on the last blow");
        Player.ReceiveHit(8, Vector3.zero, true, null);
        Require(State.health < hp && State.durability == 0, "Exposed after breakage");
        State.purse = 60;
        Shop.Buy(this, "repair");
        Require(State.purse == 0 && State.durability == 100, "Broken armour repair");
        Player.ReceiveHit(1, Vector3.zero, false, null);
        Require(State.durability == 99, "Minor bite only scuffs one scale");

        var keys = InputSystem.AddDevice<Keyboard>();
        IEnumerator TypeKey(Key key)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
            yield return null;
        }
        if (pictures)
        {
            var hud = GetComponent<Hud>();
            Interact(Interactable.Active.Find(i => i.kind == InteractKind.Shop));
            yield return See("trader");
            yield return TypeKey(Key.Tab);
            yield return See("trader-weapons");
            hud.ClosePage();
            yield return null;
            hud.OpenPage(1);
            yield return TypeKey(Key.End);
            yield return See("gear-guide");
            hud.ClosePage();
            yield return null;
            State.purse = Shop.NecklacePrice;
            Shop.Buy(this, "ward");
            Player.ToggleView();
            Hud.Hidden = true;
            var start = Player.transform.position;
            for (int i = 0; i < 64; ++i)
            {
                var camera = Player.view.transform;
                if (i == 24) PlayerController.WalkUntil = Time.time + 1.5f;
                camera.localPosition = i < 24 ? new Vector3(.15f, 1.51f, .95f) :
                    i < 48 ? new Vector3(.45f, 1.51f, .89f) : new Vector3(-.70f, 1.51f, .53f);
                camera.LookAt(Player.transform.position + Vector3.up * 1.48f);
                if (i == 20 || i == 44 || i == 60)
                {
                    var chain = Player.Necklace.transform;
                    var neck = Player.Acting.Bone("neck_01");
                    var pendant = chain.TransformPoint(0,-.194f,.217f);
                    var fit = Player.transform.InverseTransformVector(pendant - neck.position);
                    Debug.Log($"[Field] Tyet relative to neck {fit:F3} facing {Player.transform.InverseTransformDirection(chain.forward):F3}");
                    ReviewFrame(i == 20 ? "tyet" : i == 44 ? "tyet-walk" : "tyet-side");
                }
                yield return null;
            }
            PlayerController.WalkUntil = 0;
            Player.TeleportTo(start);
            Hud.Hidden = false;
            Player.ToggleView();
            yield return new WaitForSeconds(.45f);
        }
        var console = GetComponent<DevConsole>();
        DevConsole.Unlocked = true;
        yield return TypeKey(Key.F2);
        Require(!CommandLineOpen && !Paused, "Launch or script access alone cannot unlock F2");
        MenuOpen = true;
        foreach (char c in "khuf") InputSystem.QueueTextEvent(keys, c);
        yield return null;
        MenuOpen = false;
        yield return TypeKey(Key.F2);
        Require(!CommandLineOpen, "An incomplete pause code cannot open the live line");
        MenuOpen = true;
        foreach (char c in "khufu") InputSystem.QueueTextEvent(keys, c);
        yield return null;
        MenuOpen = false;
        yield return TypeKey(Key.F2);
        Require(CommandLineOpen && !ConsoleOpen && !Paused && Time.timeScale > 0, "Live line does not pause");
        var before = Player.transform.position;
        var old = State.weapon;
        bool lampWas = State.lampOn;
        foreach (var key in new[] { Key.W, Key.E, Key.M, Key.I, Key.Digit2, Key.L, Key.R })
            yield return TypeKey(key);
        Require(!Paused && (before - Player.transform.position).sqrMagnitude < .1f &&
            old == State.weapon && State.lampOn == lampWas, "Command typing cannot move, interact, change gear or open menus");
        console.StageCheck("freeze");
        yield return See("live-console");
        console.SubmitCheck();
        Require(Mummy.Frozen && !Paused && !CommandLineOpen && State.cheated, "Live command uses assisted scoring");
        console.OpenTools();
        Require(Paused && ConsoleOpen, "Full developer tools still pause");
        yield return TypeKey(Key.F2);
        Require(!Paused && CommandLineOpen && !ConsoleOpen, "Full menu to live mode");
        yield return TypeKey(Key.Escape);
        Require(!Paused && !MenuOpen && !CommandLineOpen, "Close without opening pause menu");
        InputSystem.RemoveDevice(keys);
        Mummy.Frozen = DevConsole.Unlocked = false;

        var place = WorldBuilder.Center(LevelLoader.FindRoom(Level, "west"));
        var route = Layout.Routes.Find(r => !r.straight && r.a != null && r.b != null && r.line.Count > 3);
        var door = route.a;
        var threshold = door.face - door.outward * .48f;
        var safeSide = door.face - door.outward * 1.75f;
        var far = place + Vector3.forward * 4.3f + Vector3.up * .05f;
        var enemy = Mummy.Spawn(far, View.root, "west", 1, EnemyKind.Scarab);
        var other = Mummy.Spawn(far + Vector3.right, View.root, "west", 1, EnemyKind.Skeleton);
        float life = other.health;
        WatchFrom(place + Vector3.back * 2.9f, place + Vector3.forward * 3.2f);
        yield return null;
        ScarabSmoke.Explode(place + Vector3.back * 3f, 1);
        Require(enemy.IsDead && enemy.Cleansed && !other.IsDead && other.health == life, "Whole room cleared, distant skeleton unaffected");
        other.gameObject.SetActive(false);
        Require(View.natron.Count == 1 && View.natron.Repels(far) && !View.natron.Repels(threshold), "Room boundary");
        yield return new WaitForSeconds(3.2f);
        Require(!FindAnyObjectByType<ScarabSmoke>() && View.root.Find("Natron perimeter"), "Persistent vapour after burst");
        Require(!Mummy.Spawn(far,View.root,"west",1,EnemyKind.Scarab), "New scarabs excluded");
        Require(!Mummy.Spawn(far,View.root,"west",1,EnemyKind.Scarab, roaming: true), "Wandering scarabs excluded");
        yield return See("green-room");
        View.natron.Burst(this, place);
        Require(View.natron.Count == 1, "Repeated burst is idempotent");
        var neighbour = Mummy.Spawn(safeSide, View.root, route.exit.from, 1, EnemyKind.Scarab);
        Require(neighbour && !neighbour.IsDead, "Adjacent room occupied");
        Physics.SyncTransforms();
        var thrown = Projectile.Launch(Projectile.Kind.ScarabBomb, threshold + Vector3.up * 1.22f,
            Vector3.down * 7, Weapons.Get("scarabbomb").damage, true);
        yield return Await(() => !thrown && View.natron.Count == 2, "A projectile lands on the threshold", 2);
        Require(!neighbour.IsDead, "The blast stops at the doorway");
        neighbour.gameObject.SetActive(false);
        Require(View.natron.Repels(threshold) && !View.natron.Repels(safeSide), "Passage threshold belongs to passage only");
        foreach (var tile in route.floor)
            Require(View.natron.Repels(Layout.CellCentre(tile.Key,tile.Value)), "Each passage cell including bends");
        yield return new WaitForSeconds(3.25f);
        WatchFrom(safeSide - door.outward * 1.55f, door.face + door.outward * 3);
        yield return See("green-hall", 1.2f);
        Require(SaveNow() && ContinueGame(), "Save cleared areas");
        yield return new WaitForSeconds(.3f);
        Clear();
        Require(View.natron.Count == 2 && View.natron.Repels(place) && View.natron.Repels(threshold) &&
            State.durability == 99, "Restore room, passage and armour");
        LoadLevel(2);
        Require(View.natron.Count == 0, "An identically named room on a different floor is untreated");
        Require(StartExpedition(1) && View.natron.Count == 0 && !State.hasArmour && !State.cheated, "New expedition resets equipment and vapour");
        yield return new WaitForSeconds(.4f);
        Clear();
        State.lampOn = true;
        if (!State.Has("lamp")) TakeItem("lamp");
        var blade = Pickup("bronze khopesh");
        Require(blade && AimFromFloor(blade), "Normal opening weapon within reach");
        Interact(blade);
        Require(State.weapons.Contains("khopesh"), "Khopesh collected normally");

        for (int number = 1; number <= 6; number++)
        {
            if (number > 1) { LoadLevel(number); yield return new WaitForSeconds(.35f); Clear(); }
            int jars = 0, gold = 0, chests = 0;
            foreach (var jar in View.root.GetComponentsInChildren<Breakable>()) if (jar.jar) jars++;
            foreach (var item in View.root.GetComponentsInChildren<Interactable>())
            {
                if (item.itemName == "coin chest") chests++;
                if (item.itemName != null && item.itemName.StartsWith("gold coin")) gold++;
            }
            int budget = gold*Shop.GoldCoin + chests*Shop.ChestCoins + Mathf.RoundToInt(1.79f*jars) + 30;
            Debug.Log($"[Field] Level {number} coin estimate {budget}, gold {gold}, chests {chests}, jars {jars}");
            Require(budget <= Shop.NecklacePrice, "Necklace costs at least a floor's typical earnings");
            int count = 0, loaded = 0, empty = 0;
            var keysSeen = new HashSet<string>();
            foreach (var cache in View.caches)
            {
                Require(cache && cache.Target && cache.Target.isActiveAndEnabled && keysSeen.Add(cache.Key), "Fresh find " + cache?.Key);
                if (cache.Tomb) { if (cache.Stocked) loaded++; else empty++; } else count++;
                Require(AimFromFloor(cache.Target), "Reachable find " + cache.Key);
                bool show = pictures && ((number == 1 && (cache.Gear == "scarabbomb" || (cache.Tomb && loaded == 1 && cache.Stocked))) ||
                    (number == 2 && cache.Gear == "shotgun") || (number == 4 && cache.Gear == "shotgun"));
                if (show)
                {
                    var t = cache.transform;
                    State.weapon = "fists";
                    if (cache.Tomb)
                        WatchFrom(t.position + t.forward * 1.58f + t.right * 1.52f, t.position + Vector3.up * .64f);
                    else WatchFrom(t.position + t.forward * 2.36f + t.right * .36f, t.position + t.forward * .35f + Vector3.up * .51f);
                    // Give the previous pickup time to fade, as it would while walking here.
                    yield return See(cache.Tomb ? "tomb" : "explorer-" + cache.Gear,
                        Mathf.Max(.52f, View.supplies.ReceiptUntil - Time.time + .12f));
                }
                if (cache.Tomb || Weapons.IsGun(cache.Gear))
                {
                    if (cache.Tomb && cache.Stocked)
                    {
                        State.ammo.pistol = GunAmmo.Capacity("pistol");
                        State.ammo.shotgun = GunAmmo.Capacity("shotgun");
                        Interact(cache.Target);
                        Require(cache.Target.isActiveAndEnabled && !State.searched.Contains(cache.Key), "Full pouch leaves tomb unopened");
                        Require(View.supplies.Collected == null && View.supplies.ReceiptText.Contains("full"), "Full pouch supersedes old loot");
                    }
                    State.ammo.pistol = State.ammo.shotgun = 0;
                }
                int total = State.searched.Count;
                Interact(cache.Target);
                Require(State.searched.Count == total + 1 && !cache.Target.isActiveAndEnabled, "Collected once " + cache.Key);
                Require(View.supplies.ReceiptTitle == cache.Target.label.ToUpperInvariant() &&
                    (View.supplies.Collected != null) == cache.Stocked, "The last find owns the notice, including empty lids");
                if (!cache.Tomb)
                {
                    Require(State.weapons.Contains(cache.Gear), "Found " + cache.Gear);
                    if (Weapons.IsGun(cache.Gear))
                    {
                        int rounds = State.ammo.Count(cache.Gear);
                        Require(rounds > 0 && View.supplies.Collected.Contains("+" + rounds), "Gun with credited rounds");
                        if (show && cache.Gear == "shotgun") yield return See("explorer-shotgun-taken", .7f);
                    }
                    else if (cache.Gear is "flask" or "dynamite" or "scarabbomb")
                        Require(View.supplies.Collected.Contains("+") && !View.supplies.Collected.Contains("•"),
                            "Each bundle of throwables is listed once");
                }
                else Require((State.ammo.pistol > 0) == cache.Stocked, "Only filled tombs give ammo");
                var pouch = JsonUtility.ToJson(State.ammo);
                Interact(cache.Target);
                Require(pouch == JsonUtility.ToJson(State.ammo) && State.searched.Count == total + 1, "Cannot double claim");
                if (show && cache.Tomb) yield return See("tomb-open",1.19f);
            }
            Debug.Log($"[Field] Floor {number}, explorers {count}, stocked tombs {loaded}, empty tombs {empty}, weapons {State.weapons.Count}");
            Require(count == 3 && loaded > 0 && (loaded == 1 || empty > 0), "Three finds, stocked single or mixed tombs on floor " + number);
            if (number == 4)
            {
                foreach (var info in Weapons.All)
                    if (info.id != "ibisfeed") Require(State.weapons.Contains(info.id), "Field source for " + info.id);
                Require(Array.Exists(Shop.Goods, item => item.id == "ibisfeed" && item.price == 50),
                    "Ibis feed comes from the trader");
                Require(!State.cheated && SaveNow() && ContinueGame(), "Equipment acquired without developer grants");
                yield return new WaitForSeconds(.38f);
                Clear();
                foreach (var cache in View.caches) Require(!cache.Target.isActiveAndEnabled, "Search persists " + cache.Key);
            }
            if (number == 5)
            {
                var snake = View.serpent;
                var gate = Layout.Routes.Find(r => r.exit.requiresFlag == "north-open").a;
                Require(snake && Vector3.Cross(snake.transform.position - gate.face,gate.outward).magnitude < .02f &&
                    Vector3.Dot(snake.transform.position - gate.face,gate.outward) < -1, "Centred in front of passage");
                Require(AimFromFloor(snake.GetComponent<Interactable>()), "Mirror target reachable");
                State.weapon = "fists";
                var t = snake.transform;
                Vector3 observer = t.position + t.forward * 3.64f;
                Require(!Physics.Linecast(observer + Vector3.up * 1.61f, t.position + t.forward * .85f + Vector3.up * .82f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "Unobstructed view toward the cobra from the aisle");
                WatchFrom(observer, t.position + Vector3.up * .75f);
                if (movie)
                {
                    Time.captureFramerate = 30;
                    Hud.Hidden = true;
                    yield return Record(44);
                }
                else yield return See("serpent-guard");
                var mirror = Pickup("bronze mirror");
                Require(mirror, "Mirror available");
                Interact(mirror);
                var puzzle = Array.Find(Level.puzzles, p => p.hotspot == "serpent");
                Require(State.Has("bronze mirror") && puzzle != null, "Mirror recovered");
                Interact(snake.GetComponent<Interactable>());
                Require(ChoiceOpen, "Serpent accepts the mirror interaction");
                Choose(Array.IndexOf(puzzle.options, puzzle.answer[0]));
                Require(snake.Leaving && !snake.GetComponent<Collider>().enabled, "Passage released");
                if (movie) yield return Record(45);
                else yield return new WaitForSeconds(1.50f);
                Require(snake.Body.localPosition.sqrMagnitude > .65f, "Serpent follows escape path");
                if (movie)
                {
                    yield return Record(127);
                    Time.captureFramerate = 0;
                    Hud.Hidden = false;
                }
                else
                {
                    yield return See("serpent-away",.09f);
                    yield return new WaitForSeconds(.55f);
                    yield return See("serpent-burrow", .1f);
                    yield return new WaitForSeconds(3.25f);
                }
                Require(!snake.gameObject.activeSelf, "Tail clears doorway");
                Require(SaveNow() && ContinueGame() && !View.serpent.gameObject.activeSelf, "Guard stays gone after save");
            }
        }
        PlayerController.LookEnabled = true;
    }
}
#endif
