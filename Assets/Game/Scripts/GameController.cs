// GameController.cs
// The rules of the game. It loads a level, builds it, and answers every
// player action: picking things up, solving puzzles, laying relics on the
// altar, reading the tablet, speaking the gate word, fighting and healing.
// The rules follow the original text game (Pyramid.Web/Game/Engine.cs).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class GameController : MonoBehaviour
{
    public static GameController Instance { get; private set; }

    public GameState State { get; private set; }
    public LevelData Level { get; private set; }
    public LevelView View { get; private set; }
    public PlayerController Player { get; private set; }

    // On-screen state read by the Hud.
    public readonly List<Message> Messages = new List<Message>();
    public bool MenuOpen, JournalOpen, WordPromptOpen, LevelFinished;
    public bool TitleOpen = true;   // The title screen shown when the game starts.
    public bool ConsoleOpen;
    public bool InventoryOpen;      // The inventory screen (I).        // The developer console (DevConsole.cs) is open.
    public bool ShopOpen;           // The trader's stall (version 2.8, see Shop.cs).
    int shopOpened;                 // The frame it opened on (so the same key press does not close it).
    public int MenuClosedFrame = -1;  // The frame B closed a screen (so the explorer does not also dodge).
    public bool MapOpen;            // The map (M) is drawn over the game; play continues.
    // Version 2.17: the end-of-level summary (see Codex.cs), shown for a few seconds when the gate opens,
    // and the hidden chambers of this level (a false wall each; opened ones are in NetIds.OpenedWalls).
    public Codex.Summary LastSummary;
    public float SummaryUntil;
    public const float SummarySeconds = 14f;
    public int SecretsTotal;
    public int SecretsFound => Mathf.Min(NetIds.OpenedWalls.Count, SecretsTotal);
    int lastPurse;
    public readonly List<Vector3> Trail = new List<Vector3>();   // Where the player has walked on this level.

    // A choice puzzle in progress (a dial, the bell marks, a name, or a niche's god).
    public bool ChoiceOpen;
    public string ChoiceTitle = "";
    public string[] ChoiceOptions = new string[0];
    public readonly List<string> ChoiceEntries = new List<string>();
    PuzzleData choicePuzzle;
    int choiceNiche;      // 1 to 5 when choosing a god for a niche, otherwise 0.

    public static readonly string[] GodNames = { "RA", "ISIS", "THOTH", "ANUBIS", "OSIRIS" };
    public float HurtFlash;           // Red screen tint after taking a blow (seconds left).
    public float ArmourFlash;         // Blue shimmer when the magic armour absorbs a blow.
    public float DeathTimer;          // Counts down while the player is fallen.
    public bool Paused => IntroFilm.Playing || TitleOpen || ConsoleOpen || SettingsScreen.Open || ProfileScreen.Open || CoopScreen.Open || InventoryOpen || ShopOpen || PartnerTrade.Open || MenuOpen || JournalOpen || WordPromptOpen || ChoiceOpen || Chat.Typing || DeathTimer > 0f;

    public struct Message { public string text; public float time; public bool important; }

    const float AnkhHealing = 40f;
    // Version 2.17: a potion heals 50 over two seconds (not at once). Version 2.17: the belt
    // holds six (three before), and fewer potions are found, set where they are needed.
    public const float PotionHealing = 50f, PotionSeconds = 2f;
    public const int MaxPotions = 6;
    float potionHealingLeft;          // Health still to come from the potion being drunk.
    // Version 2.17: falls on this level. Each fall hurts more than the last (see PlayerFell).
    public int FallsThisLevel;
    int highestLevelThisRun;          // Lives mode: a new level gives a life once, not again after a restart.
    const float FallDamage = 20f;
    public Vector3 SafeSpot;          // Last safe place the player stood (for falls).
    public Vector3 Checkpoint;        // Where the player wakes after falling in battle (a lit shrine, or the level start).
    public string BannerText;         // Large title for an important find (shown for a few seconds).
    public float BannerTime = -100f;
    float slowUntil;                  // Slow motion after a finishing blow.
    public int Combo;                 // Blows landed in a row without being hurt.
    float lastComboHit;
    float hitStopUntil;
    float gateOpenTimer = -1f;
    float advanceTimer = -1f;
    bool warnedAboutFists;

    void Awake()
    {
        Instance = this;
        Settings.Load();
        gameObject.AddComponent<Hud>();
        gameObject.AddComponent<SettingsScreen>();
        gameObject.AddComponent<ProfileScreen>();
        gameObject.AddComponent<CoopScreen>();
        Coop.Ensure(gameObject);
        Chat.Ensure(gameObject);            // Version 2.14: co-op text chat.
        VoiceChat.Ensure(gameObject);       // Version 2.14: co-op voice chat.
        gameObject.AddComponent<Music>();
        gameObject.AddComponent<Updater>();
        gameObject.AddComponent<DevConsole>();
        Debug.Log("[Graphics] " + SystemInfo.graphicsDeviceName + ", ray tracing supported: " + SystemInfo.supportsRayTracing);
        // Automated runs skip the title screen.
        foreach (string arg in System.Environment.GetCommandLineArgs())
            if (arg == "-playtest" || arg == "-capture") TitleOpen = false;
        CaptureTour.StartIfRequested(gameObject);
        PlayTest.StartIfRequested(gameObject);
    }

    void Start()
    {
        NewGame();
        // Testing aid: "-captureintro <folder>" (a few stills) or "-recordintro <folder>" (every
        // frame, for the Steam trailer) plays the opening film straight away.
        string[] startArgs = System.Environment.GetCommandLineArgs();
        if (System.Array.IndexOf(startArgs, "-captureintro") >= 0 || System.Array.IndexOf(startArgs, "-recordintro") >= 0)
        {
            TitleOpen = false;
            IntroFilm.Play(gameObject, null);
        }
    }

    public void NewGame(int difficulty = 1, bool peaceful = false)
    {
        State = new GameState();
        State.difficulty = difficulty;
        // Version 2.14: Peaceful has no enemies; parental controls can make every expedition Peaceful.
        State.peaceful = peaceful || Parental.Blocks(Parental.Lock.Fighting);
        Voice.NewExpedition();
        State.layoutSeed = Random.Range(1, 1000000);
        // Shuffle the five gods, as each new expedition in the text game does.
        for (int i = State.gods.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (State.gods[i], State.gods[j]) = (State.gods[j], State.gods[i]);
        }
        // Testing aid: "-level 4" on the command line starts at that level with lamp and sword.
        int start = 1;
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-level" && int.TryParse(args[i + 1], out int chosen) && LevelLoader.Load(chosen) != null) start = chosen;
        if (start > 1) { State.inventory.Add("lamp"); GiveWeapon("khopesh"); State.lampOn = true; }
        LoadLevel(start);
    }

    // Continues a saved expedition where the explorer left it (version 2.16; saves from
    // before 2.16 continue from the start of the level they reached).
    public void ContinueGame()
    {
        GameState saved = SaveGame.Load();
        if (saved == null) { NewGame(); return; }
        State = saved;
        if (Parental.Blocks(Parental.Lock.Fighting)) State.peaceful = true;
        pendingPlace = SaveGame.LoadPlace();
        bool midLevel = pendingPlace != null;
        LoadLevel(State.level);
        Say(midLevel ? "Expedition continued where you left it." : "Expedition continued.", true);
    }

    // ----- Version 2.16: autosave -----
    // The expedition saves at the start of each level, soon after anything important
    // (SaveSoon), every 20 seconds of play, when the pause menu opens and when the game
    // closes. Nothing is saved behind the title screen (the game builds level 1 there as
    // a backdrop), in automated test runs, after the pyramid is won, while fallen, or
    // when this explorer joined someone else's co-op expedition.
    const float AutosaveSeconds = 20f;
    float nextAutosave;
    bool saveSoon, menuWasOpen;
    public float LastSaved = -100f;            // When the HUD last said "Progress saved".
    SaveGame.Place pendingPlace;               // The place to restore when Continue loads the level.
    readonly List<GameObject> drops = new List<GameObject>();     // Loot dropped on this level...
    readonly List<string> dropItems = new List<string>();         // ...and what each one is.

    public void SaveSoon() { saveSoon = true; }

    bool CanSave => (!IsAutomatedRun() || Profiles.SaveTest) && !TitleOpen && State != null && !State.joinedPartner && !State.won
        && Player != null && View != null && Level != null && DeathTimer <= 0f && advanceTimer <= 0f;

    // Things built with the level have numbers below a million; loot dropped while playing
    // is numbered from a million up and is saved separately (see NetIds.TagDrop).
    static bool BuiltId(int id) => id > 0 && id < 1000000;

    // Saves the expedition and the place in the level now. "announce" shows "Progress saved".
    public void SaveNow(bool announce = false)
    {
        saveSoon = false;
        nextAutosave = Time.unscaledTime + AutosaveSeconds;
        if (!CanSave) return;
        SaveGame.Place place = new SaveGame.Place
        {
            position = SafeSpot, facing = Player.transform.eulerAngles.y, checkpoint = Checkpoint,
            health = State.health, room = State.room, levelFinished = LevelFinished,
            flags = new List<string>(State.flags), banked = new List<string>(State.banked), visited = new List<string>(State.visited),
            shared = NetIds.Taken.FindAll(BuiltId), personal = SaveGame.Personal.FindAll(BuiltId),
            broken = SaveGame.Broken.FindAll(BuiltId), walls = new List<int>(NetIds.OpenedWalls), defeated = new List<int>(SaveGame.Defeated),
            trail = new List<Vector3>(Trail),
        };
        foreach (KeyValuePair<int, string> niche in State.niches) { place.nicheNumbers.Add(niche.Key); place.nicheGods.Add(niche.Value); }
        for (int i = 0; i < drops.Count; i++)
            if (drops[i] != null) { place.looseItems.Add(dropItems[i]); place.loosePlaces.Add(drops[i].transform.position); }
        SaveGame.Save(State, place);
        if (announce) LastSaved = Time.unscaledTime;
    }

    // Puts the level back the way the save left it: called by LoadLevel just after the
    // level is built. Returns false when there is nothing to restore.
    bool RestorePlace(int number)
    {
        SaveGame.Place place = pendingPlace;
        pendingPlace = null;
        if (place == null || number != State.level) return false;
        foreach (string flag in place.flags) State.flags.Add(flag);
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
            if (enemy != null) Remove(enemy.gameObject);
            SaveGame.NoteDefeated(id);
        }
        for (int i = 0; i < place.looseItems.Count && i < place.loosePlaces.Count; i++) Drop(place.looseItems[i], place.loosePlaces[i]);
        Trail.AddRange(place.trail);
        State.health = Mathf.Clamp(place.health, 1f, State.maxHealth);
        if (!string.IsNullOrEmpty(place.room)) State.room = place.room;
        Checkpoint = place.checkpoint;
        SafeSpot = place.position;
        Player.TeleportTo(place.position);
        Player.transform.rotation = Quaternion.Euler(0f, place.facing, 0f);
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

    void Autosave()
    {
        if (MenuOpen && !menuWasOpen) SaveNow(true);           // The pause menu opened.
        menuWasOpen = MenuOpen;
        if (saveSoon) SaveNow(true);
        else if (!Paused && Time.unscaledTime > nextAutosave) SaveNow();
    }

    void OnApplicationQuit() => SaveNow();

    void LoadLevel(int number)
    {
        if (View != null) Destroy(View.root.gameObject);
        Level = LevelLoader.Load(number);
        State.level = number;
        State.flags.Clear();
        State.banked.Clear();
        State.visited.Clear();
        State.stamina = State.maxStamina;
        State.niches.Clear();
        Trail.Clear();
        SaveGame.NewLevel();
        drops.Clear();
        dropItems.Clear();
        LevelFinished = false;
        gateOpenTimer = -1f;
        advanceTimer = -1f;
        anubisToldToWait = false;

        SetAtmosphere();
        Art.TextureSet = number % 2 == 0 ? 1 : 0;      // Even levels are built from a different stone.
        View = WorldBuilder.Build(Level, State.layoutSeed);
        if (Player == null) Player = PlayerController.Spawn(View.playerStart);
        else Player.TeleportTo(View.playerStart);

        SafeSpot = View.playerStart;
        Checkpoint = View.playerStart;
        FallsThisLevel = 0;
        potionHealingLeft = 0f;
        bool resumed = RestorePlace(number);        // Version 2.16: Continue puts the explorer back where they were.
        SecretsTotal = View.root.GetComponentsInChildren<HiddenWall>(true).Length;
        LastSummary = null;
        lastPurse = State.purse;
        if (!resumed) { State.levelSeconds = 0f; State.levelKills = 0; State.levelTreasure = 0; State.levelMishaps = 0; }
        if (State.lives <= 0) State.lives = StartLives;
        if (number > 1 && !resumed && number > highestLevelThisRun) GainLife("Level " + number + " reached");
        highestLevelThisRun = Mathf.Max(highestLevelThisRun, number);
        RefreshWorld();
        Sound.StartAmbience(Player.transform);
        if (CanSave) { SaveNow(number > 1); Profiles.Record(State); if (number > 1 && !resumed) Sound.Play("save_chime", 0.5f, 0f); }
        Settings.Apply();
        Say("LEVEL " + number + ": " + Level.name.ToUpperInvariant(), true);
        Say(Level.objective);
        // Version 2.6.1: remind the player of the idol's vision when it is waiting.
        if (State.peekLevel == number && !State.peekUsed)
            Say("The idol's vision is with you: open the map (" + Controls.Name("Map") + ") to see every chamber of this level, once.", true);
        EnterRoom(resumed ? State.room : Level.rooms[0].id);
    }

    // Developer console: jump straight to a level, with the lamp and a sword.
    public void JumpToLevel(int number)
    {
        DeathTimer = 0f;
        advanceTimer = -1f;
        State.won = false;
        State.inventory.RemoveAll(item => item != "lamp");
        if (!State.Has("lamp")) State.inventory.Add("lamp");
        State.lampOn = true;
        if (!State.weapons.Contains("khopesh")) GiveWeapon("khopesh");
        LoadLevel(number);
    }

    // Version 2.17: this level's play time (not while paused or after the gate opens) and the
    // coins it has brought in (spending at the stall does not count against it).
    void TrackLevel()
    {
        if (State == null || Level == null) return;
        if (!Paused && !LevelFinished) State.levelSeconds += Time.deltaTime;
        if (State.purse > lastPurse) State.levelTreasure += State.purse - lastPurse;
        lastPurse = State.purse;
    }

    // Version 2.17: the gate is open. Rates the level, records its best stars and shows the summary.
    void ShowSummary()
    {
        if (Level == null || LastSummary != null) return;
        if (State.journal.Contains(TabletText(State.level)) || State.flags.Contains("word")) Codex.TabletRead(State, State.level);
        LastSummary = Codex.Build(State, Level, SecretsFound, SecretsTotal);
        SummaryUntil = Time.unscaledTime + SummarySeconds;
        if (LastSummary.stars > Codex.BestStars(State, State.level)) State.score += LastSummary.bonus;
        else LastSummary.bonus = 0;            // The bonus is paid once per rating.
        Codex.RecordStars(State, State.level, LastSummary.stars);
        Sound.Play(LastSummary.stars >= 3 ? "combo_up" : "find_important", 0.7f, 0f);
    }

    // Darkness, a touch of dust in the air, and no sky.
    static void SetAtmosphere()
    {
        // Fog, exposure and colour grading come from the scene's HDRP volume
        // (made by Editor/PyramidSetup.cs); nothing to set here.
    }

    void Update()
    {
        PadInput.Tick(Paused);
        PhotoKeys();
        UpdateMenus();
        UpdateCursor();
        Time.timeScale = Time.unscaledTime < hitStopUntil ? 0.05f : Time.unscaledTime < slowUntil ? 0.3f : 1f;
        if (Combo > 0 && Time.time - lastComboHit > 3f) Combo = 0;
        HurtFlash = Mathf.Max(0f, HurtFlash - Time.deltaTime);
        ArmourFlash = Mathf.Max(0f, ArmourFlash - Time.deltaTime);
        RecoverSlowly();
        CheckScoreLife();
        Feel.Tick(this);
        TrackLevel();
        RecordTrail();
        Autosave();

        if (DeathTimer > 0f)
        {
            DeathTimer -= Time.deltaTime;
            if (DeathTimer <= 0f) Revive();
        }

        // Slide the gate leaves apart after the level is complete.
        if (gateOpenTimer >= 0f && View.gateLeft != null)
        {
            gateOpenTimer += Time.deltaTime;
            float step = Time.deltaTime * 0.7f;
            View.gateLeft.localPosition += Vector3.left * step;
            View.gateRight.localPosition += Vector3.right * step;
            if (gateOpenTimer > 2.8f) gateOpenTimer = -1f;
        }
        if (advanceTimer > 0f)
        {
            advanceTimer -= Time.deltaTime;
            if (advanceTimer <= 0f) AdvanceLevel();
        }
        CheckAnubis();
    }

    // ----- Version 2.13: Anubis rises when the explorers are ready -----
    // He waits sealed in his hall (Mummy.Seal) until every relic rests on the altar and the
    // riddle is in the journal (on level 6: the final word has been spoken at the throne).
    // Then, as soon as an explorer stands in the hall, he rises out of the dais. In co-op the
    // host decides; the joining PC follows the host's enemy state.
    float anubisCheck;
    bool anubisToldToWait;

    void CheckAnubis()
    {
        if (Level == null || Player == null || LevelFinished || Time.time < anubisCheck) return;
        anubisCheck = Time.time + 0.25f;
        Mummy boss = SealedBoss();
        if (boss == null) return;
        RoomData hall = LevelLoader.FindRoom(Level, boss.roomId);
        bool meInside = InsideRoom(hall, Player.transform.position);
        bool ready = ReadyForAnubis();

        // Version 2.13.1: every time you walk into the hall before he can rise, it says exactly
        // what is still missing (both explorers see it in co-op).
        if (meInside && !anubisToldToWait && !ready)
        {
            Say("The hall of Anubis is silent: its guardian sleeps beneath the dais. He rises only when " + AnubisWaitsFor() + ".", true);
            Banner("Anubis sleeps", AnubisWaitsFor(true));
        }
        anubisToldToWait = meInside;
        if (Coop.IsClient && Coop.Active) return;        // The host wakes him; the joining PC follows.
        bool explorerInside = meInside || (Coop.Active && Coop.Partner != null && InsideRoom(hall, Coop.Partner.transform.position));
        if (explorerInside && ready) boss.Emerge();
    }

    // What the explorers must still do before Anubis rises, in words: "the scribe's tablet in
    // the study is read" and so on.
    public string AnubisWaitsFor(bool brief = false)
    {
        if (brief)
        {
            List<string> todo = new List<string>();
            int left = 0;
            foreach (string relic in Level.relics) if (!State.banked.Contains(relic)) left++;
            if (left > 0) todo.Add(left + (left == 1 ? " relic" : " relics") + " to the altar");
            if (FindHotspotKind("throne") != "") { if (!State.flags.Contains("word")) todo.Add("speak the final word at the throne"); }
            else if (!State.journal.Contains(TabletText(State.level)) && !State.flags.Contains("word")) todo.Add("read the tablet in the study");
            return "Still to do: " + string.Join(", ", todo);
        }
        List<string> needed = new List<string>();
        int missing = 0;
        foreach (string relic in Level.relics) if (!State.banked.Contains(relic)) missing++;
        if (missing > 0) needed.Add(missing + " more relic" + (missing == 1 ? " rests" : "s rest") + " on the altar in the first room");
        if (FindHotspotKind("throne") != "") { if (!State.flags.Contains("word")) needed.Add("the final word is spoken at the throne"); }
        else if (!State.journal.Contains(TabletText(State.level)) && !State.flags.Contains("word")) needed.Add("the scribe's tablet in the study is read (it goes into your journal)");
        return needed.Count == 0 ? "an explorer enters his hall" : string.Join(" and ", needed);
    }

    public Mummy SealedBoss()
    {
        foreach (Mummy enemy in Mummy.All)
            if (enemy.IsBoss && enemy.Sealed && !enemy.IsDead) return enemy;
        return null;
    }

    public bool ReadyForAnubis()
    {
        foreach (string relic in Level.relics) if (!State.banked.Contains(relic)) return false;
        if (FindHotspotKind("throne") != "") return State.flags.Contains("word");
        return State.journal.Contains(TabletText(State.level)) || State.flags.Contains("word");   // The riddle read, or its answer already spoken.
    }

    static bool InsideRoom(RoomData room, Vector3 position)
    {
        if (room == null) return false;
        Vector3 offset = position - WorldBuilder.Center(room);
        return Mathf.Abs(offset.x) < room.width / 2f && Mathf.Abs(offset.z) < room.depth / 2f && offset.y > -1f && offset.y < room.height;
    }

    // Developer console (version 2.13): makes this level ready for Anubis, as if every relic
    // were on the altar and the riddle read (level 6: the final word spoken).
    public void DevReadyForAnubis()
    {
        foreach (string relic in Level.relics)
            if (!State.banked.Contains(relic)) { State.inventory.Remove(relic); State.banked.Add(relic); Coop.Send("BANK", relic); }
        if (FindHotspotKind("throne") != "") { if (!State.flags.Contains("word")) { State.flags.Add("word"); Coop.Send("FLAG", "word"); } }
        else if (!State.journal.Contains(TabletText(State.level))) State.journal.Add(TabletText(State.level));
        RefreshWorld();
    }

    // Developer console: stands at the foot of the great hall, looking up it toward the gate.
    public RoomData DevGoToHall()
    {
        string id = FindHotspotKind("throne") != "" ? FindHotspotKind("throne") : FindHotspotKind("gate");
        RoomData hall = LevelLoader.FindRoom(Level, id);
        if (hall == null) return null;
        Player.TeleportTo(WorldBuilder.Center(hall) + new Vector3(0, 0.2f, -hall.depth / 2f + 3f));
        Player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
        Player.Pitch = -8f;
        EnterRoom(hall.id);
        return hall;
    }

    // Developer console: wins the game at once and plays the ending film.
    public void DevWin()
    {
        if (State.won) { IntroFilm.PlayEnding(gameObject, null); return; }
        State.won = true;
        LevelFinished = true;
        StartCoroutine(EndingSoon());
    }

    // Version 2.14, Peaceful expeditions: risen Anubis sees the relics and the answer, bows, and sinks away.
    public void OnAnubisYields(Mummy boss)
    {
        State.score += 100;
        Banner("Anubis bows", "The guardian lets the explorers pass");
        Say("ANUBIS sees the relics on the altar and the answer in your heart. He bows his head and sinks back into the dais. The way is open.", true);
    }

    // Called by Mummy.Emerge on both PCs: the ground shakes and the hall announces him.
    public void OnAnubisEmerges(Mummy boss)
    {
        Shake(0.8f);
        Sound.Play("door_grind", 1f, 0f);
        Banner("Anubis rises", "The guardian of the gate stands before you");
        Say(State.peaceful ? "The dais cracks open and ANUBIS RISES in a blaze of gold. He looks upon you..."
            : "The dais cracks open and ANUBIS RISES in a blaze of gold. Use the columns and fallen stones for cover: while he cannot see you, he slows to search.", true);
    }

    // Version 2.10, for Steam screenshots: F10 hides the HUD (press again to show it), and
    // F12 saves a picture of the screen to Pictures\Pyramid 3D. The developer console's
    // "photo" command also stops the enemies and lets the camera fly.
    void PhotoKeys()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null || ConsoleOpen || IntroFilm.Playing) return;
        if (keys.f10Key.wasPressedThisFrame) Hud.Hidden = !Hud.Hidden;
        if (keys.f12Key.wasPressedThisFrame) StartCoroutine(SavePhoto());
    }

    System.Collections.IEnumerator SavePhoto()
    {
        yield return new WaitForEndOfFrame();                 // The frame is fully drawn.
        string folder = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures), "Pyramid 3D");
        System.IO.Directory.CreateDirectory(folder);
        string file = System.IO.Path.Combine(folder, "Pyramid3D-" + System.DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png");
        Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
        System.IO.File.WriteAllBytes(file, picture.EncodeToPNG());
        Destroy(picture);
        Debug.Log("[Photo] saved " + file);
        if (!Hud.Hidden) Say("Picture saved to your Pictures folder, in Pyramid 3D.");
    }

    void UpdateMenus()
    {
        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool escape = (keys != null && keys.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);
        if (TitleOpen || ConsoleOpen || SettingsScreen.Open || ProfileScreen.Open || CoopScreen.Open) return;
        if (Chat.Typing) return;            // The chat line has the keyboard (Esc closes it there).
        // B (Circle) closes whatever is open; in play it is the dodge button, so it is only
        // taken here while a screen is open, and the explorer ignores it that frame.
        bool overlay = InventoryOpen || ShopOpen || PartnerTrade.Open || WordPromptOpen || ChoiceOpen || JournalOpen || MenuOpen;
        if (overlay && PadInput.Back()) { escape = true; MenuClosedFrame = Time.frameCount; }
        if (escape)
        {
            if (InventoryOpen) InventoryOpen = false;
            else if (ShopOpen) ShopOpen = false;
            else if (PartnerTrade.Open) PartnerTrade.Close();
            else if (WordPromptOpen) WordPromptOpen = false;
            else if (ChoiceOpen) CloseChoice();
            else if (JournalOpen) JournalOpen = false;
            else MenuOpen = !MenuOpen;
        }
        if (ChoiceOpen)
        {
            if (keys == null) return;
            // Number keys pick a choice.
            for (int i = 0; i < ChoiceOptions.Length && i < 9; i++)
                if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) Choose(i);
            return;
        }
        if (ShopOpen)
        {
            if (keys == null) return;
            // Number keys buy; E or the inventory key closes the stall.
            for (int i = 0; i < Shop.Goods.Length && i < 9; i++)
                if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) Shop.Buy(this, Shop.Goods[i].id);
            if ((Controls.Pressed("Use") || Controls.Pressed("Inventory")) && Time.frameCount > shopOpened) ShopOpen = false;
            return;
        }
        if (PartnerTrade.Open)
        {
            // E or the inventory key closes the trade screen; giving and asking are buttons.
            // While the "how many?" picker is open, the arrow keys change the number and Enter confirms.
            if (keys != null && PartnerTrade.PickKey != "")
            {
                if (keys.rightArrowKey.wasPressedThisFrame) PartnerTrade.Nudge(1);
                if (keys.leftArrowKey.wasPressedThisFrame) PartnerTrade.Nudge(-1);
                if (keys.upArrowKey.wasPressedThisFrame) PartnerTrade.Nudge(10);
                if (keys.downArrowKey.wasPressedThisFrame) PartnerTrade.Nudge(-10);
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) PartnerTrade.Confirm(this);
            }
            if ((Controls.Pressed("Use") || Controls.Pressed("Inventory")) && Time.frameCount > PartnerTrade.OpenedFrame) PartnerTrade.Close();
            if (!Coop.Active) PartnerTrade.Close();
            return;
        }
        if (WordPromptOpen || MenuOpen) return;
        bool padJournal = pad != null && pad.dpad.left.wasPressedThisFrame;
        bool padInventory = pad != null && pad.dpad.right.wasPressedThisFrame;
        bool padMap = pad != null && pad.selectButton.wasPressedThisFrame;
        // Version 2.14: a tap of D-pad down asks for a hint; holding it is push to talk in co-op voice chat.
        bool padHint = pad != null && pad.dpad.down.wasReleasedThisFrame && !VoiceChat.PadTalkedRecently;
        if (Controls.Pressed("Journal") || padJournal) { JournalOpen = !JournalOpen; InventoryOpen = false; }
        if (Controls.Pressed("Inventory") || (keys != null && keys.tabKey.wasPressedThisFrame) || padInventory) { InventoryOpen = !InventoryOpen; JournalOpen = false; }
        if (Controls.Pressed("Map") || padMap)
        {
            if (MapOpen && State.peekLevel == State.level) State.peekUsed = true;   // The idol's vision fades.
            MapOpen = !MapOpen;
        }
        if ((Controls.Pressed("Hint") || padHint) && !JournalOpen) GiveHint();
    }

    void UpdateCursor()
    {
        bool free = TitleOpen || ConsoleOpen || SettingsScreen.Open || ProfileScreen.Open || CoopScreen.Open || InventoryOpen || ShopOpen || PartnerTrade.Open || MenuOpen || JournalOpen || WordPromptOpen || ChoiceOpen || (State != null && State.won);
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;
    }

    // ----- Messages -----

    public void Say(string text, bool important = false)
    {
        Messages.Add(new Message { text = text, time = Time.time, important = important });
        Debug.Log("[Game] " + text);
        if (Messages.Count > 40) Messages.RemoveAt(0);
    }

    // ----- Rooms -----

    public void EnterRoom(string roomId)
    {
        RoomData room = LevelLoader.FindRoom(Level, roomId);
        if (room == null) return;
        if (State.room == roomId && State.visited.Contains(roomId)) return; // Already here.
        State.room = roomId;
        if (State.visited.Add(roomId))
        {
            Say(room.name.ToUpperInvariant(), true);
            Say(room.description);
            State.score += 2;
        }
        else Say(room.name);
        if (!room.lit && !State.lampOn)
            Say(State.Has("lamp") ? "It is pitch dark. Press L to light your lamp." : "It is pitch dark. The lamp waits at the threshold.");
    }

    public RoomData CurrentRoom => LevelLoader.FindRoom(Level, State.room);

    // ----- Using things -----

    // The text shown beside the crosshair, such as "E  Fill bottle (Cistern)".
    public string PromptFor(Interactable target)
    {
        switch (target.kind)
        {
            case InteractKind.Item: return "Take " + target.label.ToLowerInvariant();
            case InteractKind.Ankh: return "Take healing ankh";
            case InteractKind.Sealed: return "Examine " + target.label.ToLowerInvariant();
            case InteractKind.Shrine: return target.GetComponent<Shrine>() != null && target.GetComponent<Shrine>().lit ? "Rest at the shrine of Ra" : "Light the shrine of Ra";
            case InteractKind.Shop: return "Trade at the stall (" + State.purse + " coins)";
            case InteractKind.Partner: return "Trade with " + target.label + (PartnerTrade.Asked.Count > 0 ? " (they ask for something)" : "");
            case InteractKind.History: return (Codex.Has(State, target.hotspotId) ? "Read again: " : "Read the history stone: ") + target.label;   // Version 2.17.
        }
        HotspotData hotspot = FindHotspot(target.hotspotId);
        if (hotspot == null) return target.label;
        switch (hotspot.kind)
        {
            case "altar": return "Lay relics on the altar";
            case "tablet": return "Read the scribe's tablet";
            case "gate": return State.flags.Contains("word") ? "Ascend through the gate" : "Speak to the gate";
            case "archive": return "Read the divine archive";
            case "throne": return State.flags.Contains("word") ? "Invoke the gods" : "Speak the final answer";
            case "niche":
                int number = NicheNumber(hotspot.id);
                State.niches.TryGetValue(number, out string god);
                return "Choose the god for niche " + number + (string.IsNullOrEmpty(god) ? "" : " (now " + god + ")");
        }
        PuzzleData next = NextPuzzle(hotspot.id);
        return next != null ? next.action + " (" + hotspot.label + ")" : "Examine " + hotspot.label.ToLowerInvariant();
    }

    public void Interact(Interactable target)
    {
        switch (target.kind)
        {
            case InteractKind.Item: PickUp(target); break;
            case InteractKind.Ankh: UseAnkh(target); break;
            case InteractKind.Sealed: Say(target.message); break;
            case InteractKind.Shrine: target.GetComponent<Shrine>().Light(); break;
            case InteractKind.Hotspot: UseHotspot(target.hotspotId); break;
            case InteractKind.Shop: ShopOpen = true; shopOpened = Time.frameCount; Sound.Play("weapon_pickup", 0.5f, 0.1f); break;
            case InteractKind.Partner: PartnerTrade.Show(); break;
            case InteractKind.History: HistoryStones.ReadStone(this, target); break;
        }
    }

    void PickUp(Interactable target)
    {
        if (TakeItem(target.itemName))
        {
            int id = NetIds.IdOf(target.gameObject);
            if (id != 0 && !Weapons.IsPersonal(target.itemName)) { NetIds.Taken.Add(id); Coop.Send("TAKE", id); }      // Gone for the other explorer too (basic gear stays for them).
            else SaveGame.NotePersonal(id);                 // Version 2.16: still gone when the expedition continues.
            FoundEffect.Play(target.gameObject, target.itemName, Level);
            Destroy(target.gameObject);
            SaveSoon();
        }
    }

    // Takes an item (from the world, or given by the developer console). False if the satchel is full.
    public bool TakeItem(string item)
    {
        if (item == "healing potion" && State.potions >= MaxPotions)
        {
            Say("Your belt holds only " + MaxPotions + " potions. Drink one (" + Controls.Name("Potion") + ") to make room.");
            return false;
        }
        if (Weapons.IsSupply(item)) { TakeSupply(item); return true; }
        if (State.inventory.Count >= GameState.SatchelSize)
        {
            Say("Your satchel holds eight objects. Lay your relics on the altar first.");
            return false;
        }
        State.inventory.Add(item);
        Say("Taken: " + item + ".");
        Sound.Play(IsRelic(item) ? "relic" : "pickup", 0.8f, 0f);
        if (item == "lamp") Say("A steady brass lamp. Press L to light it.");
        if (item == "bronze khopesh") { Say("A curved bronze sword. Click to strike."); Sound.Play("sword_draw", 0.8f, 0f); }
        foreach (ReadableData readable in Level.readables)
            if (readable.item == item)
            {
                Say(readable.text, true);
                if (!State.journal.Contains(readable.text)) State.journal.Add(readable.text);
            }
        if (IsRelic(item))
        {
            Codex.RelicFound(State, item);
            int carried = 0;
            foreach (string relic in Level.relics) if (State.Has(relic) || State.banked.Contains(relic)) carried++;
            Say("A relic! Take the " + item + " back to the relic altar in the " + Level.rooms[0].name.ToLowerInvariant() + ", where you started, and lay it there. Relics found: " + carried + " of " + Level.relics.Length + ".", true);
            Banner(item, "Return it to the altar in the " + Level.rooms[0].name.ToLowerInvariant());
            State.score += 10;
        }
        return true;
    }

    void UseAnkh(Interactable target)
    {
        if (State.health >= State.maxHealth)
        {
            // Version 2.17: at full strength the ankh is taken all the same, and its healing kept
            // for later as a potion on the belt (if the belt has room).
            if (State.potions >= MaxPotions) { Say("You are at full strength and your belt is full (" + MaxPotions + " potions). The ankh will wait."); return; }
            State.potions++;
            SaveGame.NotePersonal(NetIds.IdOf(target.gameObject));
            Destroy(target.gameObject);
            Sound.Play("ankh_heal", 0.6f, 0f);
            Say("You are at full strength, so you keep the ankh's healing for later: a potion on your belt (" + State.potions + " of " + MaxPotions + ").");
            return;
        }
        State.health = Mathf.Min(State.maxHealth, State.health + AnkhHealing);
        // In co-op each explorer has their own ankhs, so the other one's stays where it is.
        SaveGame.NotePersonal(NetIds.IdOf(target.gameObject));
        Destroy(target.gameObject);
        Sound.Play("ankh_heal", 0.8f, 0f);
        Say("The ankh warms in your hand. Life returns to you.");
    }

    public void ToggleLamp()
    {
        if (!State.Has("lamp")) { Say("You have no lamp."); return; }
        State.lampOn = !State.lampOn;
        Sound.Play("lamp", 0.6f);
        Say(State.lampOn ? "The lamp is lit." : "The lamp is extinguished.");
    }

    HotspotData FindHotspot(string id)
    {
        foreach (HotspotData hotspot in Level.hotspots) if (hotspot.id == id) return hotspot;
        return null;
    }

    PuzzleData NextPuzzle(string hotspotId)
    {
        foreach (PuzzleData puzzle in Level.puzzles)
            if (puzzle.hotspot == hotspotId && !State.flags.Contains(puzzle.flag)) return puzzle;
        return null;
    }

    void UseHotspot(string id)
    {
        HotspotData hotspot = FindHotspot(id);
        if (hotspot == null) return;
        if (hotspot.kind == "altar") { DepositRelics(); return; }
        if (hotspot.kind == "tablet") { ReadTablet(); return; }
        if (hotspot.kind == "gate") { UseGate(); return; }
        if (hotspot.kind == "archive") { ReadArchive(); return; }
        if (hotspot.kind == "throne") { UseThrone(); return; }
        if (hotspot.kind == "niche") { OpenNicheChoice(NicheNumber(hotspot.id)); return; }

        PuzzleData puzzle = NextPuzzle(id);
        if (puzzle == null) { Say("The " + hotspot.label.ToLowerInvariant() + " is already settled."); return; }

        List<string> missing = new List<string>();
        foreach (string item in puzzle.needs) if (!State.Has(item)) missing.Add(item);
        if (missing.Count > 0) { Voice.ForHotspot(hotspot.kind, "need"); Say("You need to carry: " + string.Join(", ", missing) + ". Press H for a hint."); return; }
        if (!State.FlagsSet(puzzle.requires)) { Say("Something must be prepared first. Press H for a hint."); return; }
        if (puzzle.IsChoice) { OpenChoice(puzzle); return; }
        SolvePuzzle(puzzle);
    }

    void SolvePuzzle(PuzzleData puzzle)
    {
        State.flags.Add(puzzle.flag);
        Coop.Send("FLAG", puzzle.flag);
        State.score += 25;
        // The key stays in its lock and the weight on its plate, freeing a place in the satchel.
        foreach (string left in new[] { "bronze key", "stone weight" })
            if (System.Array.IndexOf(puzzle.needs, left) >= 0) State.inventory.Remove(left);
        HotspotData solvedAt = FindHotspot(puzzle.hotspot);
        if (solvedAt != null) Voice.ForHotspot(solvedAt.kind, "thanks");
        Say(puzzle.response, true);
        Sound.Play("puzzle", 0.7f, 0f);
        if (IsOpeningFlag(puzzle.flag)) Sound.Play("door_grind", 0.7f, 0f);
        RefreshWorld();
    }

    void DepositRelics()
    {
        List<string> laid = new List<string>();
        foreach (string item in State.inventory.ToArray())
            if (IsRelic(item)) { State.inventory.Remove(item); State.banked.Add(item); laid.Add(item); Coop.Send("BANK", item); }
        if (laid.Count > 0)
        {
            State.score += 20 * laid.Count;
            Sound.Play("relic", 0.8f, 0f);
            Say("Secured: " + string.Join(", ", laid) + ". The altar holds " + State.banked.Count + " of " + Level.relics.Length + " relics.", true);
            RefreshWorld();
        }
        else Say("You carry no relics. The altar holds " + State.banked.Count + " of " + Level.relics.Length + ".");
    }

    void ReadTablet()
    {
        string clue = TabletText(State.level);
        Say("The scribe's riddle: '" + Level.riddle + "'", true);
        if (!State.journal.Contains(TabletText(State.level))) Coop.Send("JOURNAL", TabletText(State.level));
        if (!State.journal.Contains(clue))
        {
            State.journal.Add(clue);
            Say(clue + " Copied into your journal (press J).");
        }
        else Say(clue);
        Codex.TabletRead(State, State.level);
    }

    // The five tablets describe the order of the gods for the final chamber.
    string TabletText(int number)
    {
        string[] g = State.gods;
        switch (number)
        {
            case 1: return "TABLET I: " + g[2] + " stands at neither edge of the five niches.";
            case 2: return "TABLET II: " + g[3] + " stands immediately to the right of " + g[2] + ".";
            case 3: return "TABLET III: " + g[4] + " stands exactly two places to the right of " + g[2] + ".";
            case 4: return "TABLET IV: " + g[0] + " stands somewhere to the left of " + g[4] + ".";
            default: return "TABLET V: " + g[1] + " stands somewhere between " + g[0] + " and " + g[2] + ".";
        }
    }

    void UseGate()
    {
        if (LevelFinished) return;
        if (!State.flags.Contains("word")) { WordPromptOpen = true; Voice.Speak("gate_ask"); return; }
        TryAscend();
    }

    // Called by the Hud when the player types an answer at the gate.
    public void SubmitWord(string answer)
    {
        WordPromptOpen = false;
        if (answer.Trim().ToLowerInvariant() == Level.word)
        {
            State.flags.Add("word");
            Coop.Send("FLAG", "word");
            State.score += 25;
            Say("The ancient word is accepted.", true);
            if (FindHotspotKind("throne") != "") { Voice.Speak("gods_throne"); Say("Now set the five gods in their niches and invoke them at the throne."); }
            else TryAscend();
        }
        else { Voice.Speak("gate_wrong"); Say("Silence answers you. The riddle in the study holds the answer."); }
    }

    void TryAscend()
    {
        List<string> needed = new List<string>();
        int missingRelics = 0;
        foreach (string relic in Level.relics) if (!State.banked.Contains(relic)) missingRelics++;
        if (missingRelics > 0) needed.Add(missingRelics + " more relic" + (missingRelics == 1 ? "" : "s") + " on the threshold altar");
        if (BossAlive() && SealedBoss() == null) needed.Add("the defeat of its guardian, Anubis");
        if (!State.journal.Contains(TabletText(State.level))) needed.Add("the scribe's tablet in your journal");
        Mummy sleeping = SealedBoss();
        if (sleeping != null && needed.Count == 0)
        {
            // Everything else is done: Anubis rises now and must fall first (the host wakes him).
            if (!(Coop.IsClient && Coop.Active)) sleeping.Emerge();
            return;
        }
        if (needed.Count > 0)
        {
            Voice.Speak("gate_need");
            Say("The gate requires " + string.Join(" and ", needed) + "."
                + (SealedBoss() != null ? (State.peaceful ? " Then Anubis rises from the dais and lets you pass." : " Then Anubis rises from the dais, and he must fall before the gate opens.") : ""));
            return;
        }

        LevelFinished = true;
        Coop.Send("GATE");
        State.score += 100;
        ShowSummary();
        gateOpenTimer = 0f;
        Sound.Play("gate_open", 1f, 0f);
        Say("LEVEL " + State.level + " COMPLETE. The gate grinds open.", true);
        if (Portal.Current != null)
        {
            Voice.Speak("gate_open");
            Portal.Current.Open();
            Say("Beyond the gate a stair climbs to a glowing portal. Walk through it to rise to the next level.", true);
            Banner("The way is open", "Climb the stair to the portal");
        }
        else
        {
            advanceTimer = LevelLoader.Load(State.level + 1) != null ? 5f : -1f;
            if (advanceTimer < 0f) Say("You have completed every level built so far. More chambers lie above.", true);
        }
    }

    // ----- Co-op: the other explorer changed the shared world (see Coop.cs) -----

    // The joining explorer starts the host's expedition: same level, layout, gods and difficulty.
    public void StartCoopExpedition(int level, int seed, int difficulty, string[] gods, bool peaceful = false)
    {
        State = new GameState { difficulty = difficulty, layoutSeed = seed, peaceful = peaceful, joinedPartner = true };
        if (gods.Length == 5) State.gods = gods;
        if (level > 1) { State.inventory.Add("lamp"); GiveWeapon("khopesh"); State.lampOn = true; }
        TitleOpen = false;
        CoopScreen.Open = false;
        LoadLevel(level);
        Say("You join the expedition. Find your partner and work together.", true);
    }

    public void ApplyRemoteFlag(string flag)
    {
        if (!State.flags.Add(flag)) return;
        foreach (PuzzleData puzzle in Level.puzzles) if (puzzle.flag == flag) Say("<color=#9FD8FF>" + Coop.PartnerName + "</color>: " + puzzle.response, true);
        Sound.Play("puzzle", 0.6f, 0f);
        RefreshWorld();
    }

    public void ApplyRemoteBank(string relic)
    {
        if (State.banked.Contains(relic)) return;
        State.inventory.Remove(relic);
        State.banked.Add(relic);
        Codex.RelicFound(State, relic);
        Say(Coop.PartnerName + " laid the " + relic + " on the altar. The altar holds " + State.banked.Count + " of " + Level.relics.Length + ".", true);
        RefreshWorld();
    }

    public void ApplyRemoteGate()
    {
        if (LevelFinished) return;
        LevelFinished = true;
        gateOpenTimer = 0f;
        Sound.Play("gate_open", 1f, 0f);
        Say("LEVEL " + State.level + " COMPLETE. The gate grinds open.", true);
        ShowSummary();
        if (Portal.Current != null) { Portal.Current.Open(); Banner("The way is open", "Climb the stair to the portal"); }
    }

    public void ApplyRemotePortal(int level)
    {
        if (State.level != level || !LevelFinished) { if (State.level == level) { LevelFinished = true; } else return; }
        Say(Coop.PartnerName + " stepped through the portal. You rise with them.", true);
        AdvanceLevel();
    }

    public void ApplyRemoteWin()
    {
        if (State.won) return;
        State.won = true;
        LevelFinished = true;
        State.score += 250;
        Profiles.Record(State);
        if (!State.joinedPartner && !IsAutomatedRun()) SaveGame.Clear();     // Version 2.16: the pyramid is won; Continue has nothing left to resume.
        StartCoroutine(EndingSoon());
    }

    // Developer console: opens the gate without solving the level.
    public void ForceOpenGate()
    {
        LevelFinished = true;
        ShowSummary();
        gateOpenTimer = 0f;
        Sound.Play("gate_open", 1f, 0f);
        if (Portal.Current != null) Portal.Current.Open();
    }

    // Walking through the portal behind the gate.
    public void EnterPortal()
    {
        if (!LevelFinished) return;
        Coop.Send("PORTAL", State.level);       // Both explorers rise together.
        Sound.Play("find_important", 0.9f, 0f);
        HurtFlash = 0f;
        AdvanceLevel();
    }

    // Tools stay behind; the lamp and the khopesh travel with the explorer.
    void AdvanceLevel()
    {
        State.inventory.RemoveAll(item => item != "lamp");
        LoadLevel(State.level + 1);
    }

    // Shows banked relics on the altar, lights the gate hollows, and updates doors.
    void RefreshWorld()
    {
        SaveSoon();         // A puzzle solved or a relic laid on the altar: worth saving (version 2.16).
        foreach (FlagReactor reactor in FindObjectsByType<FlagReactor>())
            reactor.Check(State);

        if (View.altarSlots != null)
        {
            foreach (Transform child in View.altarSlots) Destroy(child.gameObject);
            for (int i = 0; i < State.banked.Count; i++)
            {
                GameObject model = Shapes.ItemModel(State.banked[i], View.altarSlots);
                model.transform.localPosition = new Vector3(-0.85f + i * 0.85f, 0, 0);
            }
        }
        for (int i = 0; i < View.gateLights.Count; i++)
            View.gateLights[i].SetActive(i < State.banked.Count);
        foreach (NicheView niche in FindObjectsByType<NicheView>())
        {
            State.niches.TryGetValue(niche.number, out string god);
            niche.Show(god);
        }
    }

    // True when a flag opens a passage (so the door-grinding sound fits).
    bool IsOpeningFlag(string flag)
    {
        foreach (ExitData exit in Level.exits) if (exit.requiresFlag == flag) return true;
        return false;
    }

    bool IsRelic(string item) => System.Array.IndexOf(Level.relics, item) >= 0;

    // ----- Choice puzzles -----

    void OpenChoice(PuzzleData puzzle)
    {
        choicePuzzle = puzzle;
        choiceNiche = 0;
        ChoiceTitle = puzzle.action;
        ChoiceOptions = puzzle.options;
        ChoiceEntries.Clear();
        ChoiceOpen = true;
    }

    void OpenNicheChoice(int niche)
    {
        choicePuzzle = null;
        choiceNiche = niche;
        ChoiceTitle = "Which god stands in niche " + niche + "?";
        ChoiceOptions = GodNames;
        ChoiceEntries.Clear();
        ChoiceOpen = true;
    }

    public void CloseChoice()
    {
        ChoiceOpen = false;
        choicePuzzle = null;
        choiceNiche = 0;
    }

    // Called when the player picks option number "index" (from the Hud or a number key).
    public void Choose(int index)
    {
        if (!ChoiceOpen || index < 0 || index >= ChoiceOptions.Length) return;
        string picked = ChoiceOptions[index];

        if (choiceNiche > 0)
        {
            // Each god may stand in only one niche.
            foreach (int other in new List<int>(State.niches.Keys))
                if (State.niches[other] == picked) State.niches.Remove(other);
            State.niches[choiceNiche] = picked;
            Say(picked + " now stands in niche " + choiceNiche + ".");
            Sound.Play("pickup", 0.6f, 0f);
            CloseChoice();
            RefreshWorld();
            return;
        }

        PuzzleData puzzle = choicePuzzle;
        ChoiceEntries.Add(picked);
        bool levers = puzzle.hotspot == "levers";
        Sound.Play(levers ? "dial_click" : puzzle.options.Length == 3 ? "bell_strike" : "dial_click", 0.8f, 0.02f);
        int step = ChoiceEntries.Count - 1;
        if (step >= puzzle.answer.Length || ChoiceEntries[step] != puzzle.answer[step])
        {
            Say(picked + "... nothing happens. The mechanism settles back.");
            ChoiceEntries.Clear();
            return;
        }
        if (ChoiceEntries.Count == puzzle.answer.Length)
        {
            CloseChoice();
            SolvePuzzle(puzzle);
        }
        else Say(levers ? picked + " thuds down. Somewhere in the wall, a weight shifts..." : picked + ". The note hangs in the air...");
    }

    static int NicheNumber(string id) => int.Parse(id.Substring(5));

    // ----- The final chamber -----

    void ReadArchive()
    {
        Say("Five gods belong in five niches, numbered 1 to 5 from left to right. The five tablets describe a single possible order.", true);
        Say("The final riddle: '" + Level.riddle + "' Speak its answer at the throne, set the five gods, then invoke them.");
        int tablets = 0;
        foreach (string entry in State.journal) if (entry.StartsWith("TABLET")) tablets++;
        Say("Your journal holds " + tablets + " of 5 tablets. Press J to read them.");
    }

    void UseThrone()
    {
        if (State.won) return;
        if (!State.flags.Contains("word")) { WordPromptOpen = true; return; }
        int missingRelics = 0;
        foreach (string relic in Level.relics) if (!State.banked.Contains(relic)) missingRelics++;
        if (missingRelics > 0) { Say("The gods will not hear you until " + missingRelics + " more offering" + (missingRelics == 1 ? " rests" : "s rest") + " at the threshold."); return; }
        if (BossAlive()) { Say(State.peaceful ? "Anubis still stands before the throne. Wait for him to step aside." : "Anubis still guards the throne. Defeat him first."); return; }
        for (int niche = 1; niche <= 5; niche++)
            if (!State.niches.ContainsKey(niche)) { Say("Niche " + niche + " is empty. Every niche needs its god."); return; }
        for (int niche = 1; niche <= 5; niche++)
            if (State.niches[niche] != State.gods[niche - 1])
            {
                Say("The gods remain silent. At least one tablet contradicts this order. You may rearrange the niches.");
                Sound.Play("door_grind", 0.5f, 0f);
                return;
            }
        State.won = true;
        LevelFinished = true;
        ShowSummary();
        Coop.Send("WIN");
        State.score += 250;
        Profiles.Record(State);
        if (!State.joinedPartner && !IsAutomatedRun()) SaveGame.Clear();     // Version 2.16: the pyramid is won; Continue has nothing left to resume.
        if (State.coins >= Secrets.TotalCoins && State.idols >= Secrets.IdolLevels)
        {
            State.score += 2000;
            Say("Every hidden coin and idol is yours: the Keeper of Hidden Gold bonus, 2000 points!", true);
        }
        Sound.Play("gate_open", 1f, 0f);
        Say("THE FIVE NAMES BECOME ONE. Stone gives way to morning. You have returned every offering, restored the divine order, and won the pyramid.", true);
        StartCoroutine(EndingSoon());
    }

    // Version 2.13: a few seconds after the win, the ending film plays (any key skips it);
    // the victory screen follows. The automatic playtest goes straight on.
    System.Collections.IEnumerator EndingSoon()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-playtest") >= 0) yield break;
        yield return new WaitForSeconds(4f);
        IntroFilm.PlayEnding(gameObject, null);
    }

    // ----- Hints -----

    void GiveHint()
    {
        string key = State.level + ":" + State.room;
        State.hintsGiven.TryGetValue(key, out int index);
        State.hintsGiven[key] = index + 1;

        foreach (PuzzleData puzzle in Level.puzzles)
        {
            HotspotData hotspot = FindHotspot(puzzle.hotspot);
            if (hotspot == null || hotspot.room != State.room || State.flags.Contains(puzzle.flag)) continue;
            Say("Hint: " + puzzle.hints[Mathf.Min(index, puzzle.hints.Length - 1)]);
            return;
        }
        if (State.room == Level.rooms[0].id) Say("Hint: Lay every relic on this altar. Then read the tablet in the study and speak its answer at the gate.");
        else if (FindHotspotKind("gate") == State.room) Say(SealedBoss() != null
                ? "Hint: Anubis rises when " + AnubisWaitsFor() + (State.peaceful ? ". He will let you pass" : ". Defeat him") + ", then speak the answer to the tablet's riddle here."
                : "Hint: Bring all relics to the altar, read the tablet in the study, then speak the answer to its riddle here.");
        else if (FindHotspotKind("throne") == State.room) Say("Hint: Read every tablet in your journal (J). Tablet I names the god who belongs in niche 3. Speak the final answer, set all five niches, then invoke.");
        else Say("Hint: Explore every branch. Carry tools between rooms; each mechanism needs something found elsewhere.");
    }

    string FindHotspotKind(string kind)
    {
        foreach (HotspotData hotspot in Level.hotspots) if (hotspot.kind == kind) return hotspot.room;
        return "";
    }

    // ----- Combat -----

    public void DamagePlayer(float amount)
    {
        if (DeathTimer > 0f || LevelFinished || DevConsole.God) return;
        State.health -= amount;
        lastHurt = Time.time;
        Combo = 0;
        HurtFlash = 0.4f;
        Sound.Play("mummy_strike", 0.9f, 0.1f);
        Sound.Play("player_hurt", 0.6f, 0.1f);
        if (State.health <= 0f) Collapse("The blow drives you to your knees. Darkness takes you...");
    }

    // Version 2.17: the explorer never dies. At no health (or after a bad fall) he blacks
    // out and wakes at the last checkpoint: the last lit shrine of Ra, or the level start.
    // With "Lives" on in the gameplay settings, each black-out costs one of three lives
    // (more are earned on new levels and every 1500 points); losing the last one restarts
    // the level from its start, with three lives again.
    public bool LivesMode => Settings.Current != null && Settings.Current.lives;
    public string CollapseTitle = "";        // Shown across the screen while blacked out.
    bool gameOver;
    public const int StartLives = 3, MaxLives = 9, LifeEveryPoints = 1500;

    void Collapse(string message)
    {
        State.health = 0f;
        Player.PlayDeath(true);
        Sound.Play("death", 0.7f, 0f);
        State.levelMishaps++;
        gameOver = false;
        if (LivesMode)
        {
            State.lives = Mathf.Max(0, State.lives - 1);
            gameOver = State.lives == 0;
            CollapseTitle = gameOver ? "EXPEDITION LOST" : "A LIFE IS LOST";
            DeathTimer = 3f;
            Say(message + (gameOver ? " No lives left: the level begins again." : " Lives left: " + State.lives + "."), true);
        }
        else
        {
            CollapseTitle = "YOU BLACK OUT";
            DeathTimer = 1.8f;
            Say(message, true);
        }
    }

    // Lives mode: an extra life (new level, or every 1500 points).
    void GainLife(string why)
    {
        if (!LivesMode || State.lives >= MaxLives) return;
        State.lives++;
        Sound.Play("combo_up", 0.8f, 0f);
        Banner("EXTRA LIFE", why + ". Lives: " + State.lives);
    }

    void CheckScoreLife()
    {
        if (!LivesMode || State == null) return;
        if (State.nextLifeScore <= 0) State.nextLifeScore = (State.score / LifeEveryPoints + 1) * LifeEveryPoints;
        if (State.score >= State.nextLifeScore) { State.nextLifeScore += LifeEveryPoints; GainLife(State.score + " points"); }
    }

    // Version 2.17: waking after a death no longer restores full health; you wake at the
    // "second wind" level (see RecoverSlowly), so dying is never a free heal.
    void Revive()
    {
        if (gameOver)
        {
            // Lives mode, last life lost: the level starts again, satchel emptied but for the
            // lamp (the level's tools are found again), with three lives.
            gameOver = false;
            State.lives = StartLives;
            State.health = State.maxHealth;
            State.stamina = State.maxStamina;
            Player.PlayDeath(false);
            State.inventory.RemoveAll(item => item != "lamp");
            LoadLevel(State.level);
            return;
        }
        State.health = Mathf.Max(SecondWind, State.maxHealth * 0.5f);
        State.stamina = State.maxStamina;
        State.room = "";
        Player.PlayDeath(false);
        Player.TeleportTo(Checkpoint);
        SafeSpot = Checkpoint;
        Combo = 0;
        potionHealingLeft = 0f;
        Say(Checkpoint != View.playerStart ? "You wake beside the shrine of Ra." : "You wake at the threshold, sand in your mouth. Your satchel is still with you.", true);
        EnterRoom(RoomIdAt(Checkpoint));
    }

    // Version 2.17: a fall always returns the explorer to the checkpoint the game announced
    // (the last lit shrine of Ra, or the level's threshold), never to a nearby ledge.
    // Falling is not free: each fall on a level hurts more than the one before (20, then
    // 40, then 60 ...) and spills a tenth of the purse into the dark. A fall never kills:
    // when it would take the last of your health you black out (and with Lives on, lose a
    // life). The count starts again on each new level.
    public void PlayerFell()
    {
        if (DeathTimer > 0f || LevelFinished) return;
        FallsThisLevel++;
        State.levelMishaps++;
        float damage = DevConsole.God ? 0f : FallDamage * FallsThisLevel * Difficulty.EnemyDamage / 0.8f;
        int lost = Mathf.CeilToInt(State.purse * 0.1f);
        State.purse -= lost;
        Player.TeleportTo(Checkpoint);
        SafeSpot = Checkpoint;
        State.room = "";
        EnterRoom(RoomIdAt(Checkpoint));
        string where = Checkpoint != View.playerStart ? "beside the shrine of Ra" : "at the threshold";
        string coins = lost > 0 ? " " + lost + (lost == 1 ? " coin" : " coins") + " spill into the dark." : "";
        if (State.health - damage <= 0f)
        {
            // Too many falls: you black out, and wake at the same checkpoint.
            Collapse("You fall too far, too often, and black out." + coins);
            return;
        }
        State.health -= damage;
        lastHurt = Time.time;
        Combo = 0;
        HurtFlash = 0.5f;
        Player.Shake(0.35f);
        Sound.Play("player_hurt", 0.8f, 0.05f);
        Sound.Play("heavy_hit", 0.7f, 0.1f);
        string warning = FallsThisLevel >= 2 ? " The next fall will cost " + Mathf.RoundToInt(damage + FallDamage) + " health." : "";
        Say("You fall... and wake " + where + ", bruised (-" + Mathf.RoundToInt(damage) + " health)." + coins + warning, true);
    }

    // The room that holds a point, for waking at a checkpoint (the camp if none does).
    string RoomIdAt(Vector3 point)
    {
        foreach (RoomData room in Level.rooms)
        {
            Vector3 c = WorldBuilder.Center(room);
            if (Mathf.Abs(point.x - c.x) <= room.width / 2f + 0.3f && Mathf.Abs(point.z - c.z) <= room.depth / 2f + 0.3f && Mathf.Abs(point.y - c.y) <= 4f) return room.id;
        }
        return Level.rooms[0].id;
    }

    float lastWakeMessage = -100f;

    // The first time each new kind of enemy appears: a warning and a hint.
    static readonly System.Collections.Generic.Dictionary<EnemyKind, string[]> FirstMeeting = new System.Collections.Generic.Dictionary<EnemyKind, string[]>
    {
        { EnemyKind.Cobra, new[] { "The cobra coils low and spits venom before you can strike.", "Tip: a spear pierces it from beyond the reach of its fangs." } },
        { EnemyKind.Bat, new[] { "The tomb bat shrieks and dives through the torchlight.", "Tip: a bow or the pistol brings it down while it flies." } },
        { EnemyKind.Scorpion, new[] { "The giant scorpion raises its stinging tail behind hard armour.", "Tip: a war axe splits its armoured hide." } },
        { EnemyKind.Wraith, new[] { "A sand wraith! It fades away, and bullets pass straight through it.", "Tip: fire burns it as it reappears. Throw a fire flask." } },
        { EnemyKind.Priest, new[] { "A fire priest hurls burning orbs from the dark.", "Tip: close in and strike with your khopesh." } },
    };
    readonly System.Collections.Generic.HashSet<EnemyKind> met = new System.Collections.Generic.HashSet<EnemyKind>();

    public void OnMummyWakes(Mummy mummy)
    {
        if (FirstMeeting.TryGetValue(mummy.kind, out string[] lines) && met.Add(mummy.kind))
        {
            Banner(Mummy.NameOf(mummy.kind));
            Say(lines[0], true);
            Say(lines[1]);
            return;
        }
        if (Time.time - lastWakeMessage < 8f) return; // Avoid repeating the warning.
        lastWakeMessage = Time.time;
        Say(mummy.kind == EnemyKind.Skeleton ? "A skeleton rattles toward you!" : mummy.kind == EnemyKind.Scarab ? "Scarabs skitter toward you!"
            : mummy.kind == EnemyKind.Mummy ? "A Mummy lurches toward you!" : "The " + mummy.DisplayName.ToLowerInvariant() + " comes for you!", true);
    }

    // Drops loot where an enemy fell. In co-op only the host decides what drops; it
    // tells the other explorer, so both see the same thing in the same place.
    public void Drop(string item, Vector3 position)
    {
        if (Coop.Active && Coop.IsClient) return;
        GameObject thing = item == "ankh" ? WorldBuilder.PlaceAnkhAt(position, View.root) : WorldBuilder.PlaceItemAt(item, position, View.root, item == "bronze key");
        int id = NetIds.TagDrop(thing);
        Spill(thing, item);
        drops.Add(thing); dropItems.Add(item);      // Version 2.16: saved while it lies on the floor.
        if (Coop.Active) Coop.Send("DROP", item, position.x, position.y, position.z, id);
    }

    public void ApplyRemoteDrop(string item, Vector3 position, int id)
    {
        if (View == null) return;
        GameObject thing = item == "ankh" ? WorldBuilder.PlaceAnkhAt(position, View.root) : WorldBuilder.PlaceItemAt(item, position, View.root, item == "bronze key");
        NetIds.TagDrop(thing, id);
        Spill(thing, item);
        drops.Add(thing); dropItems.Add(item);
    }

    // Version 2.17: dropped coins hop out and are gathered by walking over them, like a jar's.
    static void Spill(GameObject thing, string item)
    {
        if (thing == null || !item.EndsWith(" deben")) return;
        thing.AddComponent<SpillHop>();
        thing.AddComponent<AutoCollect>();
    }

    public void OnMummyDefeated(Mummy mummy)
    {
        State.mummiesDefeated++;
        State.levelKills++;
        Codex.FoeDefeated(State, mummy.kind);
        // Version 2.17: modest loot. Elites (Anubis, guardians, scorpions) always drop a few
        // coins; other enemies now and then drop one or two; scarabs never. A level's enemies
        // give about 30 coins in all, next to about 200 in its jars.
        bool elite = mummy.IsBoss || mummy.kind == EnemyKind.Guardian || mummy.kind == EnemyKind.Scorpion;
        int coins = mummy.kind == EnemyKind.Scarab ? 0 : elite ? Random.Range(2, 5) : Random.value < 0.3f ? Random.Range(1, 3) : 0;
        for (int i = 0; i < coins; i++)
            Drop(Random.value < 0.25f ? "silver deben" : "copper deben", mummy.transform.position + Quaternion.Euler(0, i * 360f / coins + 20f, 0) * Vector3.forward * 0.6f);
        if (mummy.carriesKey)
        {
            Say("The guardian drops a heavy bronze key.", true);
            Drop("bronze key", mummy.transform.position + Vector3.forward * 0.8f);
        }
        switch (mummy.kind)
        {
            case EnemyKind.Boss:
                State.score += 200;
                Say("ANUBIS FALLS. The way to the stair is open.", true);
                Drop("healing potion", mummy.transform.position + Vector3.left);
                Drop("arrows", mummy.transform.position + Vector3.right);
                break;
            case EnemyKind.Guardian:
                State.score += 40;
                Say("The guardian crashes to the floor.", true);
                Drop(Random.value < 0.5f ? "arrows" : "fire flasks", mummy.transform.position);
                break;
            case EnemyKind.Scarab:
                State.score += 3;
                break;
            case EnemyKind.Bat:
                State.score += 8;
                break;
            case EnemyKind.Cobra:
            case EnemyKind.Scorpion:
            case EnemyKind.Wraith:
            case EnemyKind.Priest:
                State.score += mummy.kind == EnemyKind.Scorpion ? 35 : 20;
                Say("The " + mummy.DisplayName.ToLowerInvariant() + " is defeated.", true);
                // Version 2.17: only the scorpion, a hard fight, may leave a potion (others leave arrows).
                if (Random.value < 0.3f) Drop(mummy.kind == EnemyKind.Scorpion && Random.value < 0.5f ? "healing potion" : "arrows", mummy.transform.position);
                break;
            case EnemyKind.Skeleton:
                State.score += 12;
                Say("The skeleton clatters apart.", true);
                if (Random.value < 0.25f) Drop("arrows", mummy.transform.position);
                break;
            default:
                State.score += 15;
                Say("The Mummy collapses into dust and linen.", true);
                if (Random.value < 0.15f) Drop("ankh", mummy.transform.position);     // Version 2.17: half as often. 2.17: no potions.
                break;
        }
    }

    // Drops a breadcrumb every metre or so, for the map.
    void RecordTrail()
    {
        if (Player == null || Paused) return;
        Vector3 here = Player.transform.position;
        if (Secrets.InsideAChamber(here)) return;
        if (Trail.Count == 0 || (Trail[Trail.Count - 1] - here).sqrMagnitude > 1.2f)
        {
            Trail.Add(here);
            if (Trail.Count > 4000) Trail.RemoveAt(0);
        }
    }

    // Health creeps back on its own while you explore. Version 2.14.2: half as fast as
    // before, and later. It starts 8 seconds after the last blow at a quarter of a point
    // a second and grows the longer you stay unhurt, to 1 point a second 25 seconds
    // later. Potions, ankhs, herbs and shrines still heal at once. Difficulty scales the rate.
    // Version 2.17: resting only brings you back to a "second wind" (40 of 100 on
    // Adventurer, 60 on Explorer, 25 on Legend). Above that, health has to be found:
    // ankhs hidden in jars, herbs, potions and shrines.
    float lastHurt;
    const float NaturalHealing = 0.25f, NaturalHealingMax = 1f, HealingDelay = 8f;
    public float SecondWind => State.maxHealth * new[] { 0.6f, 0.4f, 0.25f }[Mathf.Clamp(State.difficulty, 0, 2)];

    void RecoverSlowly()
    {
        if (Paused || DeathTimer > 0f || State == null) return;
        if (potionHealingLeft > 0f)
        {
            float sip = Mathf.Min(potionHealingLeft, PotionHealing / PotionSeconds * Time.deltaTime);
            potionHealingLeft -= sip;
            State.health = Mathf.Min(State.maxHealth, State.health + sip);
        }
        if (State.health >= SecondWind) return;
        float quiet = Time.time - lastHurt;
        if (quiet < HealingDelay) return;
        float rate = Mathf.Lerp(NaturalHealing, NaturalHealingMax, Mathf.Clamp01((quiet - HealingDelay) / 25f));
        State.health = Mathf.Min(SecondWind, State.health + rate * Difficulty.Healing * Time.deltaTime);
    }

    // True while a potion is still working (the HUD shows the bar filling).
    public bool PotionWorking => potionHealingLeft > 0f;

    // ----- Weapons, supplies and combat feedback -----

    public void GiveWeapon(string id)
    {
        if (!State.weapons.Contains(id)) State.weapons.Add(id);
        State.weapon = id;
    }

    void TakeSupply(string item)
    {
        if (Collectibles.Is(item)) { Collectibles.Collect(this, item); return; }
        Sound.Play("weapon_pickup", 0.8f, 0.05f);
        string weapon = Weapons.FromItem(item);
        if (weapon != null)
        {
            bool isNew = !State.weapons.Contains(weapon);
            GiveWeapon(weapon);
            if (weapon == "bow") State.arrows += 10;
            Say(isNew ? "You take up the " + Weapons.Get(weapon).display.ToLowerInvariant() + ". Press " + (State.weapons.IndexOf(weapon) + 1) + " to wield it." : "Another " + item + ".", true);
            if (weapon == "khopesh") Sound.Play("sword_draw", 0.8f, 0f);
            if (weapon == "shotgun" && isNew)
            {
                Banner("HIDDEN ARMOURY", "A double-barrelled shotgun: twice the pistol's punch, and it never runs dry");
                Say("A shotgun left behind by an earlier expedition. It does twice the pistol's damage with a wide blast, and its cartridges never run out.", true);
            }
            return;
        }
        if (item == "coin chest")
        {
            // Version 2.8: a chest of coins in every hidden chamber, to spend at the trader's stall.
            State.purse += Shop.ChestCoins;
            State.score += Shop.ChestCoins;
            Sound.Play("relic", 0.8f, 0f);
            Say("A chest of old coins! +" + Shop.ChestCoins + " coins to spend at the trader's stall in the camp. Purse: " + State.purse + ".", true);
            Banner("HIDDEN TREASURE", "+" + Shop.ChestCoins + " coins for the trader's stall");
            return;
        }
        if (item.StartsWith("gold coin"))
        {
            State.coins++;
            State.purse += Shop.GoldCoin;
            State.score += 25;
            State.health = Mathf.Min(State.maxHealth, State.health + 12f);
            Sound.Play("relic", 0.7f, 0.05f);
            Say("A gold coin struck with a hieroglyph. Hidden gold: " + State.coins + " of " + Secrets.TotalCoins + ". You feel stronger.", true);
            return;
        }
        if (item == "magic armor")
        {
            // The first set absorbs three blows, the second two, the third one.
            State.armorFound++;
            int blows = Mathf.Max(1, 4 - State.armorFound);
            State.armorCharges += blows;
            Sound.Play("gate_open", 0.5f, 0.1f);
            Say("Magic armour of the old kings! It will turn aside the next " + State.armorCharges + " blow" + (State.armorCharges == 1 ? "" : "s") + " from any enemy.", true);
            return;
        }
        if (item == "crystal of thoth")
        {
            State.crystalLevel = State.level;
            string answer = "Crystal of Thoth: the answer at the gate of " + Level.name + " is " + Level.word.ToUpperInvariant() + ".";
            if (!State.journal.Contains(answer)) State.journal.Add(answer);
            Sound.Play("relic", 0.8f, 0f);
            Say("The Crystal of Thoth glows in your hand, and a word forms in your mind: " + Level.word.ToUpperInvariant() + ". (Saved in your journal.)", true);
            return;
        }
        if (item == "golden idol")
        {
            State.idols++;
            State.score += 150;
            State.health = Mathf.Min(State.maxHealth, State.health + 40f);
            State.peekLevel = State.level + 1;
            State.peekUsed = false;
            Sound.Play("gate_open", 0.6f, 0f);
            Say("The golden idol of Horus! Its eyes show you the way: on the next level, open the map (M) to see every chamber, once.", true);
            Banner("GOLDEN IDOL OF HORUS", "A vision of the next level: open the map (" + Controls.Name("Map") + ") there to see every chamber, once");
            return;
        }
        switch (item)
        {
            case "arrows": State.arrows += 8; Say("Arrows: " + State.arrows + "."); break;
            case "fire flasks":
                State.flasks += 3;
                if (!State.weapons.Contains("flask")) State.weapons.Add("flask");
                Say("Fire flasks: " + State.flasks + ". Throw one with the flask selected."); break;
            case "healing potion": State.potions++; Say("A healing potion. Press " + Controls.Name("Potion") + " to drink, even mid-fight. Potions: " + State.potions + " of " + MaxPotions + "."); break;
            case "scarab bombs":
                State.scarabBombs += 2;
                if (!State.weapons.Contains("scarabbomb")) State.weapons.Add("scarabbomb");
                Say("Scarab bombs: " + State.scarabBombs + ". Select it and click to throw: the natron smoke kills every scarab near the burst.", true); break;
            case "shield": State.hasShield = true; Say("A hide shield. Blocking (right mouse) now stops almost every blow.", true); break;
        }
    }

    // R (or X on a gamepad) drinks a potion, in the middle of a fight too. Version 2.17: it
    // heals over two seconds, so drink before you are nearly dead, not after.
    public void DrinkPotion()
    {
        if (State.potions <= 0) { Say("You have no healing potions. Break jars and look for ankhs; the trader sells them too."); Sound.Play("stamina_empty", 0.5f); return; }
        if (potionHealingLeft > 0f) return;                      // Still drinking the last one.
        if (State.health >= State.maxHealth) { Say("You are already at full strength."); return; }
        State.potions--;
        potionHealingLeft = PotionHealing;
        Sound.Play("potion_drink", 0.8f, 0f);
        Feel.Heal();
        Say("Warmth spreads through you. Potions left: " + State.potions + ".");
    }

    // Version 2.17: the finishing-move camera. Felling Anubis, an elite (tomb guardian, giant
    // scorpion or any enemy of 150 health or more) or the last awake enemy in a room cuts to
    // a side view for about a second of slow motion. At most once every 6 seconds, never for
    // scarabs, and off with Settings > Gameplay > Finishing-move camera.
    public void FinishingBlow(Mummy enemy)
    {
        if (Player == null || enemy.kind == EnemyKind.Scarab) return;
        bool elite = enemy.IsBoss || enemy.kind == EnemyKind.Guardian || enemy.kind == EnemyKind.Scorpion || enemy.maxHealth >= 150f;
        bool lastInRoom = true;
        foreach (Mummy other in Mummy.All)
            if (other != enemy && other != null && !other.IsDead && other.IsHunting && other.roomId == enemy.roomId) { lastInRoom = false; break; }
        bool otherFought = false;
        foreach (Mummy other in Mummy.All) if (other != enemy && other != null && other.IsDead && other.roomId == enemy.roomId) { otherFought = true; break; }
        if (!elite && !(lastInRoom && otherFought)) return;       // A lone weak enemy is not worth a cut.
        if (Player.FinisherCamera(enemy.transform.position)) SlowMotion(1.0f);
    }

    // A tiny pause on a solid hit makes blows feel weighty.
    public void SlowMotion(float seconds) => slowUntil = Mathf.Max(slowUntil, Time.unscaledTime + seconds);

    public string BannerSub;          // A smaller line under the banner title.

    public void Banner(string text, string sub = "")
    {
        BannerText = text;
        BannerSub = sub;
        BannerTime = Time.unscaledTime;
    }

    // A blow landed: count the combo, which adds to the score from the third hit on.
    public void ComboHit()
    {
        Combo = Time.time - lastComboHit < 3f ? Combo + 1 : 1;
        lastComboHit = Time.time;
        if (Combo >= 3) State.score += Combo;
        Feel.Combo(Combo);
    }

    public void HitStop(float seconds) => hitStopUntil = Mathf.Max(hitStopUntil, Time.unscaledTime + seconds);

    public void Shake(float amount) { if (Player != null) Player.Shake(amount); }

    public bool BossAlive()
    {
        foreach (Mummy enemy in FindObjectsByType<Mummy>())
            if (enemy.IsBoss && !enemy.IsDead) return true;
        return false;
    }

    public Mummy HuntingBoss()
    {
        foreach (Mummy enemy in FindObjectsByType<Mummy>())
            if (enemy.IsBoss && enemy.IsHunting && Player != null && Vector3.Distance(enemy.transform.position, Player.transform.position) < 30f) return enemy;
        return null;
    }

    public static bool IsAutomatedRun()
    {
        foreach (string arg in System.Environment.GetCommandLineArgs())
            if (arg == "-playtest" || arg == "-capture" || arg == "-captureintro" || arg == "-recordintro" || arg == "-run") return true;
        return false;
    }

    public void OnPlayerAttack(bool hitSomething, bool armed)
    {
        if (hitSomething && !armed && !warnedAboutFists)
        {
            warnedAboutFists = true;
            Say("Your fists barely slow it. A weapon waits at the threshold.");
        }
    }

    public void QuitGame()
    {
        if (CanSave) { SaveNow(); Profiles.Record(State); }      // Version 2.16: the place is kept for Continue.
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
