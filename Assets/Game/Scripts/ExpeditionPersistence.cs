using System.Collections.Generic;
using UnityEngine;

public partial class GameController
{
    // UI entry points keep the title open until the player has a usable snapshot.
    public bool StartExpedition(int difficulty, bool peaceful = false)
    {
        if (Profiles.ReadOnly || !SaveGame.BeforeReplacement("previous-run")) return false;
        SaveGame.Dismiss();
        TitleOpen = false;
        MenuOpen = false;
        NewGame(difficulty, peaceful);
        return true;
    }

    bool restoreFailed;
    string currentExplorerId;
    public bool ContinueGame(bool backup = false, bool restartLevel = false)
    {
        if (Profiles.ReadOnly || !SaveGame.TryLoad(out GameState saved, out SaveGame.Place place, backup, restartLevel))
            return false;
        State = saved;
        if (State.ammo.hasMode) Settings.Current.limitedAmmo = State.ammo.limited;
        else State.ammo.Remember(Settings.Current.limitedAmmo);
        ResetForExpedition();
        if (Parental.Blocks(Parental.Lock.Fighting)) State.peaceful = true;
        pendingPlace = place;
        TitleOpen = false;
        MenuOpen = false;
        LoadLevel(State.level);
        if (restoreFailed) return false;
        Say(place != null ? "Expedition continued where you left it." : "Expedition continued.", true);
        return true;
    }

    public float LastSaveFailure { get; private set; } = -100f;
    public bool SaveFailed => LastSaveFailure > LastSaved;
    // ----- Version 2.16: autosave -----
    // The expedition saves at the start of each level, soon after anything important
    // (SaveSoon), every 20 seconds of play, when the pause menu opens and when the game
    // closes. The title, automated runs, completed games, guests and fallen
    // explorers cannot replace the current explorer's recovery point.
    const float AutosaveSeconds = 20f;
    float nextAutosave;
    bool saveSoon, menuWasOpen;
    public float LastSaved = -100f;            // When the HUD last said "Progress saved".
    SaveGame.Place pendingPlace;               // The place to restore when Continue loads the level.
    readonly List<GameObject> drops = new List<GameObject>();     // Loot dropped on this level...
    readonly List<string> dropItems = new List<string>();         // ...and what each one is.

    public void SaveSoon() { saveSoon = true; }

    bool CanSave => State != null && !TitleOpen && currentExplorerId == Profiles.CurrentId && !restoreFailed && !PartnerTrade.Pending && !Profiles.ReadOnly && (!IsAutomatedRun() || Profiles.SaveTest) && !State.joinedPartner && !State.won
        && Player != null && View != null && Level != null && DeathTimer <= 0f && advanceTimer <= 0f;

    // Things built with the level have numbers below a million; loot dropped while playing
    // is numbered from a million up and is saved separately (see NetIds.TagDrop).
    static bool BuiltId(int id) => id > 0 && id < 1000000;

    // Saves the expedition and the place in the level now. "announce" shows "Progress saved".
    public bool SaveNow(bool announce = false)
    {
        saveSoon = false;
        nextAutosave = Time.unscaledTime + AutosaveSeconds;
        if (!CanSave) return false;
        SaveGame.Place place = new SaveGame.Place
        {
            position = SafeSpot, facing = Player.transform.eulerAngles.y, checkpoint = Checkpoint,
            falls = FallsThisLevel, health = State.health, room = State.room, levelFinished = LevelFinished,
            treasury = View.mechanism?.Play.state,
            flags = new List<string>(State.flags), banked = new List<string>(State.banked), visited = new List<string>(State.visited),
            shared = NetIds.Taken.FindAll(BuiltId), personal = SaveGame.Personal.FindAll(BuiltId),
            broken = SaveGame.Broken.FindAll(BuiltId), walls = new List<int>(NetIds.OpenedWalls), defeated = new List<int>(SaveGame.Defeated),
            trail = new List<Vector3>(Trail),
        };
        // A live fight is transient. A continue should offer the same safe
        // approach as a retry rather than waking the player inside a closed hall.
        if (View.arena && View.arena.Shut && View.arena.Contains(Player.transform.position))
        {
            place.position = View.arena.Approach;
            place.room = View.arena.Gallery;
            place.facing = View.arena.transform.eulerAngles.y;
        }
        foreach (KeyValuePair<int, string> niche in State.niches) { place.nicheNumbers.Add(niche.Key); place.nicheGods.Add(niche.Value); }
        for (int i = 0; i < drops.Count; i++)
            if (drops[i] != null && drops[i].activeInHierarchy) { place.looseItems.Add(dropItems[i]); place.loosePlaces.Add(drops[i].transform.position); }
        CaptureGuestItems(place);
        if (!SaveGame.Save(State, place))
        {
            LastSaveFailure = Time.unscaledTime;
            nextAutosave = Time.unscaledTime + 5f;
            return false;
        }
        if (announce || SaveFailed) LastSaved = Time.unscaledTime;
        LastSaveFailure = -100f;
        return true;
    }

    // Puts the level back the way the save left it: called by LoadLevel just after the
    // level is built. Returns false when there is nothing to restore.
    bool RestorePlace(int number)
    {
        SaveGame.Place place = pendingPlace;
        pendingPlace = null;
        if (place == null || number != State.level) return false;
        if (!WorldKeys.Restore(place, Level, State))
        {
            restoreFailed = true;
            TitleOpen = true;
            SaveGame.IncompatiblePlace();
            return false;
        }
        FallsThisLevel = place.falls;
        foreach (string flag in place.flags) State.flags.Add(flag);
        if (View.mechanism)
        {
            View.mechanism.ClearOldLevers(place);
            View.mechanism.Restore(place.treasury, State.flags.Contains(TreasuryState.Flag));
        }
        State.banked.AddRange(place.banked);
        foreach (string room in place.visited) State.visited.Add(room);
        for (int i = 0; i < place.nicheNumbers.Count && i < place.nicheGods.Count; i++) State.niches[place.nicheNumbers[i]] = place.nicheGods[i];
        foreach (int id in place.shared) NetIds.RemoveTaken(id);
        foreach (int id in place.personal) { Remove(NetIds.Find(id)); SaveGame.NotePersonal(id); }
        foreach (int id in place.broken) { Remove(NetIds.Find(id)); SaveGame.NoteBroken(id); }
        foreach (int id in place.walls)
        {
            GameObject wall = NetIds.Find(id);
            if (wall != null) wall.SetActive(false);           // As an opened wall ends up.
            if (!NetIds.OpenedWalls.Contains(id)) NetIds.OpenedWalls.Add(id);
        }
        foreach (int id in place.defeated)
        {
            Mummy enemy = Mummy.FindNet(id);
            if (enemy != null) enemy.RestoreDefeat();
            SaveGame.NoteDefeated(id);
        }
        for (int i = 0; i < place.looseItems.Count && i < place.loosePlaces.Count; i++) Drop(place.looseItems[i], place.loosePlaces[i]);
        Trail.AddRange(place.trail);
        State.health = Mathf.Clamp(place.health, 1f, State.maxHealth);
        if (!string.IsNullOrEmpty(place.room)) State.room = place.room;
        Checkpoint = place.checkpoint;
        SafeSpot = place.position;
        ExtraEncounters.ClearReturnSpot(View.root, place.position);
        Player.TeleportTo(place.position);
        Player.transform.rotation = Quaternion.Euler(0f, place.facing, 0f);
        RepairMissingKey();
        if (place.levelFinished)
        {
            LevelFinished = true;
            gateOpenTimer = 0f;
            if (Portal.Current != null) Portal.Current.Open();
            else advanceTimer = LevelLoader.Load(number + 1) != null ? 5f : -1f;
        }
        Debug.Log("[Save] continued level " + number + " at " + place.position.ToString("F1") + " in " + State.room + ": " + place.shared.Count + " shared and "
            + place.personal.Count + " personal items gone, " + place.broken.Count + " broken, " + place.walls.Count + " walls open, "
            + place.defeated.Count + " enemies defeated, " + place.looseItems.Count + " loose items, " + place.flags.Count + " flags, " + place.banked.Count + " relics banked");
        return true;
    }

    // Takes something out of the rebuilt level at once (so this frame's checks no longer see it).
    static void Remove(GameObject thing)
    {
        if (thing == null) return;
        thing.SetActive(false);
        Destroy(thing);
    }

    // A new expedition already has an initial save. Time in the opening
    // film is not play time. Never postpone a requested save or a retry.
    internal void ResumeAfterOpening()
    {
        if (!saveSoon && !SaveFailed && CanSave)
            nextAutosave = Time.unscaledTime + AutosaveSeconds;
    }

    void Autosave()
    {
        if (MenuOpen && !menuWasOpen) SaveNow(true);           // The pause menu opened.
        menuWasOpen = MenuOpen;
        if (saveSoon && (!SaveFailed || Time.unscaledTime > nextAutosave)) SaveNow(true);
        else if (!Paused && Time.unscaledTime > nextAutosave) SaveNow();
    }

    void OnApplicationQuit()
    {
        if (Coop.Instance != null && Coop.Mode != CoopMode.Off) Coop.Instance.Stop();
        if (CanSave) SaveNow();
    }
}
