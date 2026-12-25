#if PYRAMID_QA
// Compiled only for an explicit -qaChecks build. The test launcher creates a new GUID
// test slot. Never run destructive fixtures on a real explorer, even in a QA build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class GameController
{
    const string Scarab = "golden scarab";
    string SnapshotPath => Path.Combine(Profiles.Folder, "save.json");
    int assertions;

    void Require(bool pass, string description)
    {
        if (!pass) throw new InvalidOperationException(description + " " + SaveGame.Problem);
        assertions++;
    }

    IEnumerator RunChecks()
    {
        string task = RunOptions.Value("-regression");
        // A visible Windows test can be raised without keyboard focus.
        // Keep the test's virtual devices in the input loop across focus
        // changes. Never alter focus handling in an interactive game.
        if (task is "polish" or "input")
            UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior =
                UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
        // Run nested iterators through one error boundary so CI never reports a false pass.
        var steps = new Stack<IEnumerator>();
        steps.Push(CheckScenario(task));
        float started = Time.realtimeSinceStartup;
        while (steps.Count != 0)
        {
            object wait;
            try
            {
                if (Time.realtimeSinceStartup - started > 360f) throw new TimeoutException(task);
                var step = steps.Peek();
                if (!step.MoveNext()) { steps.Pop(); continue; }
                wait = step.Current;
                if (wait is IEnumerator next) { steps.Push(next); continue; }
            }
            catch (Exception e)
            {
                Debug.LogError("[QA] FAIL " + task + " after " + assertions + " checks. " + e);
                TitleOpen = true;
                Application.Quit(1);
                yield break;
            }
            yield return wait;
        }
        Debug.Log("[QA] PASS " + task + " " + assertions + " checks");
        TitleOpen = true;
        Application.Quit(0);
    }

    IEnumerator CheckScenario(string task)
    {
        Require(RunOptions.Regression && Profiles.SaveTest && Path.GetFileName(RunOptions.DataRoot) == "slot-" + RunOptions.Value("-testslot"), "Isolation");
        using (File.Open(Path.Combine(RunOptions.DataRoot, "started.qa"), FileMode.CreateNew)) { }
        yield return null;
        switch (task)
        {
            case "updates": yield return CheckUpdates(); break;
            case "audio": yield return CheckAudio(); break;
            case "ascent": yield return CheckAscent(); break;
            case "mist": yield return CheckMist(); break;
            case "haunt": yield return CheckHaunting(); break;
            case "fieldgear": yield return CheckFieldGear(); break;
            case "tribute": yield return CheckTribute(); break;
            case "input": yield return CheckInput(); break;
            case "saves": yield return CheckSaves(); break;
            case "reset": yield return CheckSaveReset(); break;
            case "legacy215": yield return CheckLegacy215(); break;
            case "upgrade": yield return CheckLevels(); break;
            case "progression": yield return CheckProgression(false); break;
            case "ammo": yield return CheckAmmo(); break;
            case "temple": yield return CheckTemple(); break;
            case "polish": yield return CheckPolish(); break;
            case "chambers": yield return CheckChambers(); break;
            case "halls": yield return CheckHalls(); break;
            case "arena": yield return CheckArena(); break;
            case "ibis": yield return CheckIbis(); break;
            case "ibisfeed": yield return CheckIbisFeed(); break;
            case "companions": yield return CheckCompanions(); break;
            case "cats": yield return CheckTempleCats(); break;
            case "roomcats": yield return CheckRoomCats(); break;
            case "tools": yield return CheckTools(); break;
            case "surprises": yield return CheckSurprises(); break;
            case "watch": yield return CheckWatch(); break;
            case "festival": yield return CheckMikhail(); break;
            case "encounters": yield return CheckEncounters(); break;
            case "resume-route": yield return CheckProgression(true); break;
            case "profiles": CheckProfiles(); break;
            case "future": Require(Profiles.ReadOnly && !Profiles.Create("New"), "Unsupported index remains read only"); break;
            case "host": case "guest": yield return CheckLink(task == "host"); break;
            default: throw new ArgumentException("Unknown QA scenario.");
        }
    }

    void CheckProfiles()
    {
        string[] aliases = { "Alex", "ALEX", "Sky?Blue", "Sky_Blue" };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string explorer in aliases)
        {
            Require(Profiles.Switch(explorer), "Selecting legacy alias " + explorer);
            Require(seen.Add(Profiles.Folder), "Alias has its own folder");
            string expected = explorer.StartsWith("Sky") ? "second" : "first";
            Require(File.ReadAllText(SnapshotPath) == expected, "Copied legacy data");
        }
        string path = SnapshotPath;
        Profiles.Delete("Sky?Blue");
        Require(Profiles.Names.Count == 3 && File.ReadAllText(path) == "second", "Removing one alias preserves the other");
        Require(Profiles.Restore(0), "Restore archived alias");
        Require(Profiles.Switch("Sky?Blue") && File.ReadAllText(SnapshotPath) == "second", "Alias snapshot recovered");
        Require(File.ReadAllText(Path.Combine(RunOptions.DataRoot, "profiles", "Alex", "save.json")) == "first", "Original legacy file intact");
    }

    void CheckPacing()
    {
        var control = new Smoothness.ScaleControl();
        float budget = 1000f / 60;
        float scale = 100;
        for (int n = 0; n < 720; n++) scale = control.Step(scale, 50, 100, budget, 0, 0, budget, 1f / 60);
        Require(scale == 100, "Capped frames without GPU timing");
        scale = control.Step(scale, 50, 100, 80, 0, 0, budget, 0.08f);
        Require(scale == 100, "Single spike");
        for (int n = 0; n < 300; n++) scale = control.Step(scale, 50, 100, 31, 30, 10, budget, 0.031f);
        Require(scale == 100, "CPU-bound frames");
        for (int n = 0; n < 300; n++) scale = control.Step(scale, 50, 100, 31, 13, 29, budget, 0.031f);
        Require(scale >= 50 && scale < 90, "Sustained GPU load");
        for (int n = 0; n < 1800; n++) scale = control.Step(scale, 50, 100, budget, 8, 7, budget, 1f / 60);
        Require(scale == 100, "Scale recovered");
        for (int n = 0; n < 60; n++) scale = control.Step(scale, 50, 100, 24, 0, 0, budget, 0.024f);
        Require(scale < 100, "Untimed sustained misses");
        for (int n = 0; n < 900; n++) scale = control.Step(scale, 50, 100, budget, 0, 0, budget, 1f / 60);
        Require(scale == 100, "Untimed recovery");
    }

    Interactable Pickup(string item)
    {
        foreach (var obj in FindObjectsByType<Interactable>())
            if (obj.kind == InteractKind.Item && obj.itemName == item && obj.gameObject.activeInHierarchy) return obj;
        return null;
    }

    void Take(string name)
    {
        var target = Pickup(name);
        Require(target != null, "Missing pickup " + name);
        Interact(target);
    }

    void Reload()
    {
        TitleOpen = true;
        Require(ContinueGame(), "Continue level " + State.level);
    }

    IEnumerator CheckSaveReset()
    {
        Require(TitleOpen && Profiles.Create("Maya"), "Create archived explorer");
        string archive = SnapshotPath;
        Require(SaveGame.Save(new GameState { level = 2 }), "Archived expedition");
        Require(Profiles.Create("Noor"), "Create second explorer");
        Profiles.Delete("Maya");
        string other = SnapshotPath;
        Require(SaveGame.Save(new GameState { level = 3 }), "Second expedition");
        File.Move(other, other + ".bak"); // A backup alone must also be cleared.
        Require(Profiles.Create("Sam"), "Select current explorer");
        Settings.Current.limitedAmmo = true;
        Settings.Save();
        var run = new GameState { level = 4, score = 340 };
        Profiles.Record(run);
        Require(SaveGame.Save(run) && SaveGame.Save(run) && SaveGame.BackupExists, "Create primary and backup");
        string original = File.ReadAllText(SnapshotPath);
        ProfileScreen.Show();
        var screen = GetComponent<ProfileScreen>();
        yield return new WaitForSecondsRealtime(.6f);
        ReviewFrame("explorers");
        yield return null;
        screen.ChooseReset();
        yield return new WaitForSecondsRealtime(.6f);
        ReviewFrame("reset-choices");
        yield return null;
        screen.ReviewReset(true);
        yield return new WaitForSecondsRealtime(.6f);
        ReviewFrame("reset-confirm");
        yield return null;
        screen.CancelReset();
        Require(File.ReadAllText(SnapshotPath) == original && SaveGame.BackupExists, "Cancel is harmless");
        screen.ChooseReset();
        screen.ReviewReset(false);
        screen.ApplyReset(false);
        Require(!SaveGame.Exists && File.Exists(archive) && File.Exists(other + ".bak"), "Clear current only");
        screen.ApplyReset(true);
        Require(SaveGame.BackupExists && File.ReadAllText(SnapshotPath) == original, "Undo restores both snapshots");
        screen.ChooseReset();
        screen.ReviewReset(true);
        screen.ApplyReset(false);
        Require(!SaveGame.Exists && SaveGame.SavedLevel("Sam") == 0 && !File.Exists(archive) && !File.Exists(other + ".bak"), "Clear active and archived expeditions");
        yield return new WaitForSecondsRealtime(.6f);
        ReviewFrame("reset-complete");
        yield return new WaitForSecondsRealtime(.7f);
        screen.ApplyReset(true);
        Require(SaveGame.BackupExists && File.Exists(archive) && File.Exists(other + ".bak"), "Undo all");
        screen.ChooseReset();
        screen.ReviewReset(true);
        screen.ApplyReset(false);
        screen.CancelReset();
        ProfileScreen.Open = false;
        Settings.Load();
        Require(Settings.Current.limitedAmmo && Profiles.BestFor("Sam").score == 340 && Profiles.Archived.Count == 1 && Profiles.Archived[0] == "Maya", "Keep names, settings and scores");
        Require(!SaveGame.Exists && StartExpedition(1) && State.level == 1 && State.score < 340 && State.ammo.pistol == 20, "Fresh game from level one");
        Require(SaveReset.Prepare(true, out _) == null, "Reset is title-only");
    }

    IEnumerator CheckSaves()
    {
        CheckPacing();
        Require(!Profiles.ValidName("Sky?Blue") && !Profiles.ValidName("..") && !Profiles.ValidName("CON.txt")
            && !Profiles.ValidName("LPT1") && !Profiles.ValidName("a.") && !Profiles.ValidName("A/B"), "Reserved explorer names");
        Require(Profiles.ValidName(new string('S', 24)) && !Profiles.ValidName(new string('S', 25)), "Explorer name length");
        Require(Profiles.Create("Alex"), "Create explorer");
        string id = Profiles.CurrentId;
        Require(Profiles.Create(" aLeX ") && Profiles.CurrentId == id && Profiles.Current == "Alex", "Case-insensitive selection");
        int count = Profiles.Names.Count;
        Require(!Profiles.Create("Bad?Name") && Profiles.Names.Count == count && id == Profiles.CurrentId, "Invalid name preserves selection");
        Settings.Current.lives = true;
        Settings.Current.music = 0.25f;
        Settings.Save();
        Require(StartExpedition(1), "Start expedition");
        yield return null;
        string file = SnapshotPath;
        Take("lamp");
        Require(!TakeItem("lamp") && State.inventory.Count == 1, "Only one lamp");
        State.lampOn = true;
        State.health = 62;
        State.score = 531;
        State.potions = 5;
        Require(TakeItem("healing potion") && !TakeItem("healing potion") && State.potions == 6, "Potion limit");
        Require(SaveNow(true) && File.Exists(file) && SaveGame.BackupExists, "Primary save plus backup");
        string valid = File.ReadAllText(file);
        Require(valid.Contains("personalKeys") && valid.Contains("Item lamp"), "Stable lamp key");
        float last = LastSaved;
        yield return null;
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Require(!SaveNow(true) && SaveFailed && last == LastSaved, "Failed save cannot report success");
            Require(File.ReadAllText(file) == valid, "Failed replace kept original");
        }
        Require(SaveNow(true) && !SaveFailed, "Save retry succeeded");
        Reload();
        Require(State.Has("lamp") && Pickup("lamp") == null && State.lampOn && State.potions == 6 && State.score == 531 && Mathf.Abs(State.health - 62) < 1,
            "Inventory, health, score and lamp restored");
        yield return null;
        TitleOpen = true;
        string before = File.ReadAllText(file);
        foreach (string bad in new[] { "{", "{}", before.Replace("\"schema\":1", "\"schema\":999"), before.Replace("\"level\":1", "\"level\":99") })
        {
            Require(bad != before, "Malformed fixture differs");
            GameFiles.Write(file, bad, false);
            var state = State;
            Require(!ContinueGame() && TitleOpen && State == state && SaveGame.Problem.Length > 0, "Invalid snapshot refused");
            Require(File.ReadAllText(file) == bad, "Rejected snapshot not overwritten");
        }
        Require(ContinueGame(true) && State.score == 531 && State.Has("lamp"), "Restore previous save");
        yield return null;
        TitleOpen = true;
        var data = JsonUtility.FromJson<SaveGame.SaveData>(before);
        data.contentRevision = 99999;
        GameFiles.Write(file, JsonUtility.ToJson(data), false);
        Require(!ContinueGame() && SaveGame.CanRestartLevel && TitleOpen, "Changed content offers restart");
        Require(ContinueGame(false, true) && State.score == 533 && State.Has("lamp") && Pickup("lamp") == null, "Restart only this level");
        yield return null;
        State.lives = 1;
        Collapse("QA");
        Require(gameOver && !CanSave, "Last life");
        DeathTimer = 0f;
        Revive();
        yield return null;
        Require(State.lives == 3 && State.Has("lamp") && Pickup("lamp") == null && State.inventory.Count == 1, "Lamp preserved after last life");
        JumpToLevel(2);
        Require(State.lives == 4, "Life at level two");
        yield return null;
        Require(StartExpedition(1), "Run two");
        yield return null;
        JumpToLevel(2);
        Require(State.lives == 4, "Life at level two on second run");
        yield return null;
        Require(SaveNow() && State.room == Level.rooms[0].id, "Room belongs to new level");
        TitleOpen = true;
        Require(Profiles.Create("Other") && !SaveGame.Exists && !Settings.Current.lives, "Isolated explorer settings and saves");
        Profiles.Delete("Alex");
        Require(Profiles.Archived.Count == 1 && File.Exists(file), "Archiving preserves progress");
        Require(Profiles.Restore(0) && Profiles.Switch("Alex") && Profiles.CurrentId == id && Settings.Current.lives, "Restore the same explorer");
        Reload();
        Require(State.level == 2 && State.lives == 4, "No duplicate life on continue");
        var partial = new GameState { coins = 59, idols = 5 };
        Require(!ExpeditionScore.AwardVictory(partial) && partial.score == 250, "No collection bonus at 59");
        State.coins = 60;
        State.idols = 5;
        State.score = 500;
        ApplyRemoteWin();
        ApplyRemoteWin();
        Require(LastSummary != null && State.score == 2750 + LastSummary.bonus && Profiles.BestFor("Alex").score == State.score,
            "Victory, collection and actual rating bonus recorded once");
    }

    // The 2.15.1 checkpoint (0556315) has no Place, schema or codex.
    // Read the original display-name folder through the full migration path.
    IEnumerator CheckLegacy215()
    {
        Require(Profiles.Current == "Trial" && Profiles.CurrentId.Length == 32, "Legacy explorer migrated");
        string old = Path.Combine(RunOptions.DataRoot, "profiles", "Trial", "save.json");
        string source = File.ReadAllText(old);
        Require(old != SnapshotPath && source == File.ReadAllText(SnapshotPath), "Copied 2.15.1 checkpoint");
        Require(Settings.Current.preset == 0 && !Settings.Current.filmEffects && Mathf.Abs(Settings.Current.master - .51f) < .001f, "Legacy settings read");
        Require(ContinueGame(), "Load a checkpoint without a saved position");
        yield return null;
        Require(State.level == 4 && State.room == Level.rooms[0].id && State.layoutSeed == 34710, "Resume at camp 4");
        // 0556315 saved before EnterRoom. The first visit grants two points,
        // and saving the new checkpoint must prevent a second award on reload.
        Require(State.score == 1282 && State.lampOn && State.Has("lamp") && State.weapon == "khopesh" &&
            State.purse == 50 && State.potions == 2 && State.hasShield, "2.15.1 checkpoint equipment and score");
        Require(State.gods[2] == "OSIRIS" && State.journal.Contains("The river rises") && State.lives == 3,
            "Keep answers and journal, supply starting lives");
        Require(State.codex != null && State.levelStars != null && !State.cheated, "Defaults for new systems");
        Require(File.ReadAllText(old) == source && File.ReadAllText(Directory.GetFiles(
            Path.Combine(Profiles.Folder, "history"), "migration-*-save.json")[0]) == source, "Original checkpoint preserved");
        var checkpoint = JsonUtility.FromJson<SaveGame.SaveData>(File.ReadAllText(SnapshotPath));
        Require(checkpoint.schema == 1 && checkpoint.hasPlace && checkpoint.place != null, "New checkpoint with position");
        Reload();
        yield return null;
        Require(State.score == 1282 && State.level == 4 && State.purse == 50 && State.lives == 3, "Continue migrated checkpoint");
    }

    // Match the original serialized fields, including the absence of later-version fields.
    static string WithoutFields(string json, string first, string next)
    {
        int a = json.IndexOf("\"" + first + "\":", StringComparison.Ordinal);
        int b = json.IndexOf("\"" + next + "\":", a, StringComparison.Ordinal);
        return json.Remove(a, b - a);
    }

    static string OldSnapshot(SaveGame.SaveData fixture, bool v216)
    {
        string json = WithoutFields(JsonUtility.ToJson(fixture), "schema", "level");
        json = WithoutFields(json, "sharedKeys", "position");
        return v216 ? WithoutFields(json, "scarabBombs", "hasPurse") : json;
    }

    IEnumerator CheckLevels()
    {
        Require(Profiles.Create("Legacy") && StartExpedition(1), "Start migration check");
        var solver = gameObject.AddComponent<PlayTest>();
        for (int number = 1; number <= 6; number++)
        {
            if (number > 1) JumpToLevel(number);
            yield return null;
            var relic = Level.relics[0];
            string taken = number == 1 ? "rope" : relic;
            int takenId = NetIds.IdOf(Pickup(taken).gameObject);
            Take(taken);
            Require(State.Has(taken), "Collected " + taken);
            if (number == 1) Take("lamp");
            Require(SaveNow(), "Write fixture " + number);
            string current = File.ReadAllText(SnapshotPath);
            var fixture = JsonUtility.FromJson<SaveGame.SaveData>(current);
            Require(fixture.place.sharedKeys.Count > 0, "Semantic key exists");
            fixture.schema = fixture.contentRevision = 0;
            fixture.place.shared = new List<int>(NetIds.Taken);
            fixture.place.personal = new List<int>(SaveGame.Personal);
            if (number == 1) fixture.inventory.Add("lamp");
            string legacy217 = OldSnapshot(fixture, false);
            GameFiles.Write(SnapshotPath, legacy217);
            Reload();
            Require(State.Has(taken), "2.17 inventory restored " + taken);
            Require(Pickup(taken) == null, "2.17 pickup removed " + taken);
            Require(State.inventory.FindAll(i => i == "lamp").Count <= 1, "Old duplicate lamps normalized");
            yield return null;
            // Recorded pickup offsets in 96cd0ff and 022f86a. Test the actual old
            // numbers plus a consumable that isn't repaired by the quest-item pass.
            int index = number - 1;
            int first = takenId - new int[] { 6, 2, 1, 3, 3, 4 }[index];
            int oldItem = first + new int[] { 5, 2, 2, 4, 4, 5 }[index];
            int oldPotion = first + new int[] { 7, 5, 0, 1, 1, 2 }[index];
            int newPotion = first + new int[] { 4, 4, 3, 6, 5, 2 }[index];
            fixture.place.shared = new List<int> { oldItem, oldPotion };
            fixture.place.personal.Clear();
            string legacy216 = OldSnapshot(fixture, true);
            Require(!legacy216.Contains("\"scarabBombs\"") && !legacy216.Contains("\"sharedKeys\""), "Version 2.16 fixture");
            GameFiles.Write(SnapshotPath, legacy216);
            Reload();
            Require(State.Has(taken) && Pickup(taken) == null, "2.16 required item restored");
            Require(NetIds.Taken.Contains(newPotion), "Legacy potion occurrence restored at " + newPotion);
            foreach (string r in Level.relics)
                Require(State.Has(r) || Pickup(r) != null || State.banked.Contains(r), "Missing relic " + r);
            if (number == 1)
            {
                Require(Pickup(Scarab) != null, "The old rope number must never erase the scarab");
                string failed = null;
                yield return solver.PlayLevel(reason => failed = reason, true);
                Require(failed == null && LevelFinished && State.banked.Count == 3, "Complete migrated gate " + failed);
            }
            else if (number == 6) { SyncNiche(1, State.gods[0]); SyncNiche(4, State.gods[3]); }
            yield return null;
            Require(SaveNow(), "Write stable snapshot");
            string snapshot = File.ReadAllText(SnapshotPath);
            Require(snapshot.Contains("\"schema\":1") && !snapshot.Contains("\"shared\":[" + fixture.place.shared[0] + "]"), "Stable schema");
            Reload();
            if (number == 1)
                Require(LevelFinished && State.banked.Count == 3 && Portal.Current != null && Pickup(Scarab) == null, "Gate and bank restored");
            else Require(State.Has(taken) && Pickup(taken) == null, "Current snapshot item identity");
            if (number == 6) Require(State.niches.Count == 2 && State.niches[4] == State.gods[3], "Throne niches restored");
            Debug.Log("[QA] migration level " + number);
            yield return null;
        }
    }

    static void Signal(string name) => Coop.Send("QA", name);
    IEnumerator Await(Func<bool> test, string name, float seconds = 55f)
    {
        float deadline = Time.realtimeSinceStartup + seconds;
        while (!test())
        {
            if (Time.realtimeSinceStartup > deadline)
                throw new TimeoutException(name + " / " + Coop.Status + " / " + PartnerTrade.Status);
            yield return null;
        }
    }
    IEnumerator SignalFromPeer(string key) => Await(() => Coop.Signals.Remove(key), key);

    IEnumerator TradeCheck(bool host, int round, int a, int b, int offer, int expectedA, int expectedB)
    {
        State.potions = host ? a : b;
        string key = "trade" + round;
        Signal(key);
        yield return SignalFromPeer(key);
        if (host)
        {
            PartnerTrade.Give(this, "potion", offer);
            Require(PartnerTrade.Pending, "Trade sent");
            Require(PartnerTrade.BeltSpace(State) == MaxPotions - a && !SaveNow(), "Pending supplies have reserved space and cannot be saved");
            if (a == MaxPotions)
            {
                Require(!TakeItem("healing potion"), "Pending refund protected against pickup");
                Require(PartnerTrade.Acceptable(State, "potion", 2) == 0, "Pending refund protected against incoming trade");
            }
            yield return Await(() => !PartnerTrade.Pending, "Receipt");
            Require(State.potions == expectedA, "Sender inventory round " + round);
            // Replay the response and the offer to exercise both idempotency paths.
            PartnerTrade.Handle(this, new[] { "RECEIPT", "potion", (expectedB - b).ToString(), round.ToString() });
            Require(State.potions == expectedA, "Duplicate acknowledgement");
            Coop.Send("GIVE", "potion", offer, round, State.level);
            Signal("settled" + round);
            yield return SignalFromPeer("ok" + round);
        }
        else
        {
            yield return SignalFromPeer("settled" + round);
            Require(State.potions == expectedB && State.potions <= MaxPotions, "Recipient inventory round " + round);
            Signal("ok" + round);
        }
        Require(a + b == expectedA + expectedB, "Transfer conserved total");
        Debug.Log("[QA] trade " + round + " potions " + State.potions);
    }

    IEnumerator CheckAmmoTrade(bool host)
    {
        State.ammo.shotgun = host ? 39 : 24;
        Settings.Current.limitedAmmo = !host;
        Signal("ammo");
        yield return SignalFromPeer("ammo");
        PartnerTrade.Show();
        yield return Await(() => PartnerTrade.PartnerCount.ContainsKey("ammo:pistol"), "Ammo offer");
        Require(PartnerTrade.PartnerCount["ammo:pistol"] == 34, "Show the actual reserve");
        if (host)
        {
            PartnerTrade.Choose(this, "ammo:shotgun", true);
            PartnerTrade.Nudge(5);
            Require(PartnerTrade.PickAmount == 6, "Ask for six shells");
            yield return new WaitForSecondsRealtime(.4f);
            ScreenCapture.CaptureScreenshot(Path.Combine(RunOptions.DataRoot, "ammo-picker.png"));
            yield return new WaitForSecondsRealtime(.6f);
            PartnerTrade.Confirm(this);
            yield return SignalFromPeer("shells");
            Require(State.ammo.shotgun == 40, "Partial fill");
            PartnerTrade.Give(this, "ammo:pistol", 7);
            yield return Await(() => !PartnerTrade.Pending, "Pistol rounds accepted");
            Require(State.ammo.pistol == 27, "Unlimited consumes only donated stock");
            Signal("pistol");
        }
        else
        {
            yield return Await(() => PartnerTrade.Asked.Exists(r => r.key == "ammo:shotgun" && r.amount == 6), "Ammo request");
            Require(State.ammo.shotgun == 24, "Request alone makes no transfer");
            yield return new WaitForSecondsRealtime(.4f);
            ScreenCapture.CaptureScreenshot(Path.Combine(RunOptions.DataRoot, "ammo-trade.png"));
            yield return new WaitForSecondsRealtime(.6f);
            PartnerTrade.Give(this, "ammo:shotgun", 6);
            Require(PartnerTrade.AmmoPending && PartnerTrade.Acceptable(State, "ammo:shotgun", 40) == 16, "Refund space reserved");
            yield return Await(() => !PartnerTrade.Pending, "Shell receipt");
            Require(State.ammo.shotgun == 23, "Five shells returned");
            // A second offer hits the now-full host pouch. Keep the full-refund and save interlock check.
            PartnerTrade.Give(this, "ammo:shotgun", 3);
            Require(PartnerTrade.AmmoPending && !SaveNow(), "Ammo in transit");
            yield return Await(() => !PartnerTrade.Pending, "Full reserve rejected offer");
            Require(State.ammo.shotgun == 23, "Full refund");
            Signal("shells");
            yield return SignalFromPeer("pistol");
            Require(State.ammo.pistol == 41 && State.ammo.shotgun == 23, "Only accepted rounds credited");
        }
        Settings.Current.limitedAmmo = true;
        PartnerTrade.Close();
        Debug.Log("[QA] Ammo trade " + State.ammo.pistol + "/" + State.ammo.shotgun);
    }

    IEnumerator CheckTradeScreen(bool host)
    {
        var weapons = new List<string>(State.weapons);
        var original = (State.purse, State.arrows, State.flasks, State.dynamite, State.hasShield);
        int gold=State.coins;
        State.purse = host ? 50 : 93;
        if (host) Require(TakeItem("gold coin 1"),"Gold credited to the host");
        State.arrows = 18;
        State.flasks = 3;
        State.dynamite = 2;
        State.hasShield = true;
        foreach (var weapon in Weapons.All)
            if (!State.weapons.Contains(weapon.id)) State.weapons.Add(weapon.id);
        Signal("packed");
        yield return SignalFromPeer("packed");
        Require(State.purse==(host ? 60 : 93) && State.coins==gold+(host ? 1 : 0),
            "Gold credits the collector alone");
        PartnerTrade.Show();
        yield return Await(() => PartnerTrade.PartnerHas.Count >= 12, "Second trade page populated");
        if (host)
        {
            yield return Await(() => PartnerTrade.Asked.Count > 0, "Guest requests coins");
            Require(PartnerTrade.Asked[0].amount == 11, "Requested precise amount");
            yield return new WaitForSecondsRealtime(.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(RunOptions.DataRoot, "trade.png"));
            yield return new WaitForSecondsRealtime(1.0f);
            PartnerTrade.Give(this, "coins", 11);
            yield return Await(() => !PartnerTrade.Pending, "Coin receipt");
            Require(State.purse == 49 && PartnerTrade.Asked.Count == 0, "Sender debited once");
        }
        else
        {
            PartnerTrade.Choose(this, "coins", true);
            PartnerTrade.Nudge(int.MaxValue);
            Require(PartnerTrade.PickAmount == 60, "All clamps without wrapping");
            PartnerTrade.Nudge(-49);
            yield return new WaitForSecondsRealtime(.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(RunOptions.DataRoot, "quantity.png"));
            yield return new WaitForSecondsRealtime(1.0f);
            PartnerTrade.Confirm(this);
            yield return Await(() => State.purse == 104, "Guest credited once");
            Require(PartnerTrade.PickKey == "", "Confirmation closes the amount picker");
        }
        PartnerTrade.Close();
        State.weapons = weapons;
        Require(State.coins==gold+(host ? 1 : 0),"Copper transfer leaves hidden gold with the collector");
        State.coins=gold;
        (State.purse, State.arrows, State.flasks, State.dynamite, State.hasShield) = original;
        Signal("unpacked");
        yield return SignalFromPeer("unpacked");
    }

    IEnumerator CheckLink(bool host)
    {
        int port = int.Parse(RunOptions.Value("-qaPort"));
        Require(Coop.LocalTest && port >= 1024 && port <= 65535, "Local-only connection");
        Require(Profiles.Create(host ? "Host" : "Guest"), "Network profile");
        if (host)
        {
            Require(StartExpedition(1), "Initialize host");
            Coop.Instance.Host(port);
            Require(Coop.IsHost && !Coop.Internet, "Loopback host ready");
            Debug.Log("[QA] Ready");
        }
        else Coop.Instance.Join("127.0.0.1", port);
        yield return Await(() => Coop.Active, "Handshake", 100);
        Require(Coop.PartnerName == (host ? "Guest" : "Host"), "Partner identity");
        Take("lamp");
        State.weapon = "shotgun";
        yield return Await(() => Coop.Partner && Coop.Partner.LampAtBelt, "Partner wears belt lamp");
        Signal("belt");
        yield return SignalFromPeer("belt");
        State.weapon = "fists";
        Settings.Current.limitedAmmo = true;
        yield return null;
        var box = View.supplies.Chests[0].target;
        Interact(box);
        Require(!box.isActiveAndEnabled && State.ammo.pistol == 34, "Independent expedition chest");
        Require(View.supplies.Collected?.Contains("Pistol +14") == true, "Personal chest receipt");
        if (host)
        {
            Mummy.Frozen = true;
            var bug = Mummy.Spawn(WorldBuilder.Center(LevelLoader.FindRoom(Level, "hub")),
                View.root, "hub", 1, EnemyKind.Scarab, roaming: true);
            yield return SignalFromPeer("bug");
            bug.Burrow();
            Mummy.Frozen = false;
        }
        else
        {
            yield return Await(() => Mummy.All.Exists(m => m.Roaming), "Synchronized scarab");
            yield return new WaitForSecondsRealtime(.4f);
            var bug = Mummy.All.Find(m => m.Roaming);
            Require(bug && bug.GetComponent<CharacterController>().enabled, "Guest can target wandering scarabs");
            Signal("bug");
            yield return Await(() => !bug || bug.Burrowing, "Synchronized retreat");
        }
        var toy = View.trick.guest;
        string key = "toy-" + toy.roomId + "-" + toy.netId + "-" + toy.kind;
        Signal(key);
        yield return SignalFromPeer(key);
        if (!host) Interact(View.trick.button);
        yield return Await(() => toy.gameObject.activeInHierarchy, "Guest releases shared toy");
        Require(!View.trick.button.gameObject.activeInHierarchy && State.flags.Contains(TrickStone.Flag), "Stone shared");
        if (!host) toy.TakeHit(500, Player.transform.position, false);
        yield return Await(() => !toy || toy.IsDead, "Shared toy defeat");
        var axe = Array.Find(View.caches, c => c.Gear == "axe");
        Require(axe && axe.Target.isActiveAndEnabled, "Each explorer can find the axe");
        if (!host)
        {
            Interact(axe.Target);
            State.weapon = "fists";
            View.natron.Burst(this, WorldBuilder.Center(LevelLoader.FindRoom(Level, "study")));
        }
        else View.natron.Burst(this, WorldBuilder.Center(LevelLoader.FindRoom(Level, "west")));
        yield return Await(() => View.natron.Count == 2, "Both explorers can clear a room");
        Require(axe.Target.isActiveAndEnabled == host, "Partner’s find remains available");
        yield return CheckSharedTreasury(host, false);
        Settings.Current.lives = true;
        if (!host)
        {
            Take(Scarab);
            yield return Await(() => State.Has(Scarab), "Guest received scarab");
            Require(!CanSave && !SaveGame.Exists, "Guest never overwrites solo progress");
            Signal("picked");
            yield return SignalFromPeer("saved");
            Coop.Instance.Stop();
            Require(TitleOpen, "Guest returns to main menu");
            yield return new WaitForSecondsRealtime(2f);
            Coop.Instance.Join("127.0.0.1", port);
        }
        else
        {
            yield return SignalFromPeer("picked");
            Require(guestItems.Contains(Scarab) && Pickup(Scarab) == null, "Guest custody");
            Require(SaveNow() && SaveGame.TryLoad(out _, out var place) && place.looseItems.Contains(Scarab), "Crash-safe host save");
            Signal("saved");
            yield return Await(() => !Coop.Active && Pickup(Scarab) != null, "Scarab returned to camp");
            Require(SaveNow(), "Host save after leave");
            Reload();
            yield return null;
            Require(Pickup(Scarab) != null && !State.Has(Scarab), "Return pickup survives Continue");
        }
        yield return Await(() => Coop.Active && Pickup(Scarab) != null, "Rejoin with loose scarab");
        Require(State.ammo.pistol == 34 && !View.supplies.Chests[0].target.isActiveAndEnabled, "No second claim after reconnect");
        axe = Array.Find(View.caches, c => c && c.Gear == "axe");
        Require(axe && axe.Target.isActiveAndEnabled == host && State.weapons.Contains("axe") != host,
            "Independent equipment survives rejoin");
        Require(View.natron.Count == 2 && View.natron.Repels(WorldBuilder.Center(LevelLoader.FindRoom(Level, "study"))) &&
            View.natron.Repels(WorldBuilder.Center(LevelLoader.FindRoom(Level, "west"))), "Rooms still safe on rejoin");
        Signal("readyAgain");
        yield return SignalFromPeer("readyAgain");
        yield return CheckSharedTreasury(host, true);
        Require(!View.trick.button.gameObject.activeInHierarchy && (!View.trick.guest || !View.trick.guest.gameObject.activeInHierarchy),
            "Defeated toy stays gone on rejoin");
        if (!host)
        {
            Take(Scarab);
            yield return Await(() => State.Has(Scarab), "Reclaimed loose scarab");
            var altar = Array.Find(FindObjectsByType<Interactable>(), target => target.hotspotId == "altar");
            Require(altar != null, "Locate altar");
            Interact(altar);
        }
        yield return Await(() => State.banked.Contains(Scarab), "Relic banked for both");
        State.lives = 1;
        var view = View;
        Collapse("QA");
        yield return Await(() => Coop.Partner && Coop.Partner.Fallen, "Partner falls");
        Require(Coop.Partner.Fallen, "Partner down across both views");
        yield return Await(() => DeathTimer <= 0 && !Coop.Partner.Fallen, "Both explorers revived");
        Require(View == view && State.lives == 3 && State.banked.Count == 1, "Last life preserves shared progress");
        yield return CheckPartnerHands(host);
        yield return CheckPartnerHaunting(host);
        yield return TradeCheck(host, 1, 4, 5, 3, 3, 6);
        yield return TradeCheck(host, 2, 5, 4, 2, 3, 6);
        yield return TradeCheck(host, 3, 4, 6, 2, 4, 6);
        yield return TradeCheck(host, 4, 6, 6, 3, 6, 6);
        yield return CheckAmmoTrade(host);
        yield return CheckTradeScreen(host);

        if (host)
        {
            string error = null;
            yield return gameObject.AddComponent<PlayTest>().PlayLevel(why => error = why, true);
            Require(error == null && LevelFinished && State.banked.Count == 3, "Host completed gate " + error);
            yield return SignalFromPeer("gate");
            State.purse += 1;
            PartnerTrade.Give(this, "coins", 1);
            Require(PartnerTrade.Pending && !EnterPortal() && !Ascending, "Do not strand an in-flight trade");
            yield return Await(() => !PartnerTrade.Pending, "Trade clears for portal retry");
            Require(EnterPortal(), "Portal retries after a trade");
            Require(Ascending && State.level == 1 && !EnterPortal(), "One portal departure");
            yield return Await(() => !Ascending, "Host arrival");
            Require(State.level == 2 && !LevelFinished && State.banked.Count == 0, "Host portal reset");
            Require(State.Warded && State.ibisFriend && View.ibis.Joined, "Host brings the bird and necklace");
            yield return SignalFromPeer("arrived");
            yield return CheckPartnerGate(true);
            yield return CheckSharedHunts(true, port);
            Require(Coop.Active && SaveNow(), "Host saved level two");
            Signal("done");
            yield return Await(() => !Coop.Active, "Guest departure");
        }
        else
        {
            yield return Await(() => LevelFinished && State.banked.Count == 3, "Gate synchronized", 110);
            MapOpen = true;
            Signal("gate");
            yield return Await(() => Ascending, "Guest sees passage");
            yield return Await(() => State.level == 2 && !Ascending, "Both explorers advanced");
            CloseMap();
            Require(!LevelFinished && State.banked.Count == 0 && State.potions == 6, "Guest portal reset and supply carryover");
            Require(!State.Warded && State.ibisFriend && View.ibis.Joined, "Our friend follows both explorers");
            Signal("arrived");
            yield return CheckPartnerGate(false);
            yield return CheckSharedHunts(false, port);
            yield return SignalFromPeer("done");
        }
        Coop.Instance.Stop();
        Require(State.ammo.pistol == (host ? 27 : 41), "Reserves travel with each partner");
    }
}
#endif
