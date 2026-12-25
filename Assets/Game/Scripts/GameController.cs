// GameController.cs
// The rules of the game. It loads a level, builds it, and answers every
// player action: picking things up, solving puzzles, laying relics on the
// altar, reading the tablet, speaking the gate word, fighting and healing.
// The rules follow the original text game (Pyramid.Web/Game/Engine.cs).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class GameController : MonoBehaviour
{
    public static GameController Instance { get; private set; }

    public GameState State { get; private set; }
    public LevelData Level { get; private set; }
    public LevelView View { get; private set; }
    public PlayerController Player { get; private set; }

    // On-screen state read by the Hud.
    public readonly List<Message> Messages = new List<Message>();
    public int MessageRevision { get; private set; }
    public bool MenuOpen, JournalOpen, WordPromptOpen, LevelFinished;
    public bool TitleOpen = true;   // The title screen shown when the game starts.
    public bool ConsoleOpen;         // The full developer menu pauses solo play.
    public bool CommandLineOpen;     // A narrow live line captures the keyboard only.
    public bool InventoryOpen;      // The inventory screen (I).        // The developer console (DevConsole.cs) is open.
    internal bool ShoppingForWeapons;
    internal ShopItem[] Stock => ShoppingForWeapons ? Shop.Armoury : Shop.Goods;
    internal void ChangeShelf()
    {
        ShoppingForWeapons = !ShoppingForWeapons;
        Shop.LastSale = "";
        UiStyle.ChangedScreen();
        Sound.Page();
    }

    public bool ShopOpen;           // The trader's stall (version 2.8, see Shop.cs).
    int shopOpened;                 // The frame it opened on (so the same key press does not close it).
    public int MenuClosedFrame = -1;  // The frame B closed a screen (so the explorer does not also dodge).
    public bool MapOpen;            // The map pauses solo play. A co-op partner can keep moving.
    // Version 2.17: the end-of-level summary (see Codex.cs), shown for a few seconds when the gate opens,
    // and the hidden chambers of this level (a false wall each; opened ones are in NetIds.OpenedWalls).
    [System.NonSerialized] public Codex.Summary LastSummary;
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
    public string ChoiceFeedback { get; private set; }
    public int ChoiceSteps => choicePuzzle?.answer?.Length ?? 1;
    public string ChoiceCue => choicePuzzle?.cue;
    public string WordFeedback { get; private set; }
    public int WordSession { get; private set; }
    public bool HasRiddle => State.flags.Contains("word") ||
        (State.level == 6 ? State.flags.Contains("archive-read") : State.journal.Contains(TabletText(State.level)));
    PuzzleData choicePuzzle;
    int choiceNiche;      // 1 to 5 when choosing a god for a niche, otherwise 0.

    public static readonly string[] GodNames = { "RA", "ISIS", "THOTH", "ANUBIS", "OSIRIS" };
    public float HurtFlash;           // Red screen tint after taking a blow (seconds left).
    public float ArmourFlash;         // Blue shimmer when the magic armour absorbs a blow.
    public float DeathTimer;          // Counts down while the player is fallen.
    public bool Paused => Ascending || (State != null && State.won) || MapOpen || IntroFilm.Playing || TitleOpen || ConsoleOpen || SettingsScreen.Open || ProfileScreen.Open || CoopScreen.Open || InventoryOpen || ShopOpen || PartnerTrade.Open || MenuOpen || JournalOpen || WordPromptOpen || ChoiceOpen || Chat.Typing || DeathTimer > 0f;

    public struct Message { public string text; public float time; public bool important, logOnly; }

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
    internal readonly Ascension Passage = new Ascension();
    internal bool Ascending => Passage.Active;
    bool warnedAboutFists;

    void Awake()
    {
        Instance = this;
        TraceLoad("Startup");
        Settings.Load();
        Passage.WarmUp();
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
        if (RunOptions.Playtest || RunOptions.Benchmark || RunOptions.Has("-capture")) TitleOpen = false;
        if (RunOptions.Automated) Application.runInBackground = true;
        if (RunOptions.ShowTest) TestPresentation.Present();
        CaptureTour.StartIfRequested(gameObject);
        PlayTest.StartIfRequested(gameObject);
    }

    AudioListener titleEar;

    void Start()
    {
        // The illustrated title, profiles, options and join dialog are 2D.
        // Building and drawing an unused HDRP dungeon stalls the first menu
        // on a cold driver cache. Keep initial game data, defer the scene.
        bool menuOnly = !RunOptions.Automated || RunOptions.Has("-fronttest") && RunOptions.Has("-run") ||
                        RunOptions.Regression;
        if (menuOnly)
        {
            State = new GameState();
            Level = LevelLoader.Load(1);
            titleEar = gameObject.AddComponent<AudioListener>();
            Settings.Apply();
            TraceLoad("Menu ready");
        }
        else NewGame();
        if (RunOptions.Has("-regression"))
        {
#if PYRAMID_QA
            if (RunOptions.Regression) { StartCoroutine(RunChecks()); return; }
#endif
            Debug.LogError("[QA] A test build and a fresh, isolated test profile are required.");
            Application.Quit(2);
            return;
        }
        // A screening takes the same path as an expedition. Test profiles are
        // isolated, and playback has no screenshot readbacks or disk writes.
        if (RunOptions.IntroOnly || RunOptions.Has("-captureintro") || RunOptions.Has("-recordintro"))
        {
            TitleOpen = false;
            IntroFilm.Play(gameObject, RunOptions.IntroOnly && !RunOptions.Benchmark ? () => Application.Quit(0) : null);
        }
    }

    public void NewGame(int difficulty = 1, bool peaceful = false)
    {
        State = new GameState();
        ResetForExpedition();
        State.difficulty = difficulty;
        State.ammo = GunAmmo.Start(difficulty);
        Settings.Current.limitedAmmo = State.ammo.limited;
        // Version 2.14: Peaceful has no enemies; parental controls can make every expedition Peaceful.
        State.peaceful = peaceful || Parental.Blocks(Parental.Lock.Fighting);
        Voice.NewExpedition();
        State.layoutSeed = RunOptions.Automated && RunOptions.Seed > 0 ? RunOptions.Seed : Random.Range(1, 1000000);
        if (RunOptions.Automated) Random.InitState(State.layoutSeed);
        if (RunOptions.Playtest || RunOptions.Benchmark) Debug.Log("[Run] Layout seed " + State.layoutSeed);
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

    void ResetForExpedition()
    {
        highestLevelThisRun = State.level;
        currentExplorerId = Profiles.CurrentId;
        MenuOpen = false;
        saveSoon = menuWasOpen = false;
        restoreFailed = false;
        pendingPlace = null;
        DeathTimer = 0;
        gameOver = false;
        Messages.Clear();
        ResetRoomHint();
        ChoiceOpen = JournalOpen = WordPromptOpen = InventoryOpen = ShopOpen = MapOpen = false;
        Combo = 0;
        HurtFlash = ArmourFlash = 0;
        LastSaved = LastSaveFailure = -100f;
        met.Clear();
        DevConsole.ResetAssists();
    }

    void LoadLevel(int number, bool throughPortal = false)
    {
        if (!throughPortal) Passage.Cancel();
        if (View != null) Remove(View.root.gameObject);
        guestItems.Clear();
        guestClaims.Clear();
        PartnerTrade.Reset(!Coop.Active);
        if (WordPromptOpen) CloseWord();
        if (ChoiceOpen) CloseChoice();
        if (number != State.level)
        {
            State.expandedRooms = true;
            State.deepStore = true;
        }
        Level = LevelLoader.Load(number, State.expandedRooms, State.deepStore);
        State.level = number;
        GetComponent<Hud>().ResetMapPreview();
        // Only the first threshold has a lamp pickup. An explorer can leave it behind.
        if (number > 1 && !State.Has("lamp")) State.inventory.Add("lamp");
        lastMechanism = null;
        State.hintsGiven.Clear();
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
        Voice.EndAnubis();
        anubisToldToWait = false;
        anubisCheck = 0;

        SetAtmosphere();
        Art.TextureSet = number % 2 == 0 ? 1 : 0;      // Even levels are built from a different stone.
        TraceLoad("Building level " + number);
        View = WorldBuilder.Build(Level, State.layoutSeed);
        View.supplies.Show(Settings.Current.limitedAmmo, State);
        TraceLoad("Rooms ready");
        if (titleEar)
        {
            titleEar.enabled = false;
            Destroy(titleEar);
            titleEar = null;
        }
        if (Player == null) Player = PlayerController.Spawn(View.playerStart);
        else
        {
            Player.view.enabled = true;
            Player.TeleportTo(View.playerStart);
        }

        TraceLoad("Character ready");
        SafeSpot = View.playerStart;
        Checkpoint = View.playerStart;
        FallsThisLevel = 0;
        potionHealingLeft = 0f;
        bool resumed = RestorePlace(number);        // Version 2.16: Continue puts the explorer back where they were.
        if (restoreFailed) return;
        SecretsTotal = View.root.GetComponentsInChildren<HiddenWall>(true).Length;
        LastSummary = null;
        lastPurse = State.purse;
        if (!resumed) { State.levelSeconds = 0f; State.levelKills = 0; State.levelTreasure = 0; State.levelMishaps = 0; }
        if (State.lives <= 0) State.lives = StartLives;
        if (number > 1 && !resumed && number > highestLevelThisRun) GainLife("Level " + number + " reached");
        highestLevelThisRun = Mathf.Max(highestLevelThisRun, number);
        foreach (var torch in View.torches)
            if (State.flags.Contains(torch.Flag)) torch.Restore();
        View.natron.Restore(this);
        RefreshWorld(resumed);
        Sound.StartAmbience(Player.transform);
        Settings.Apply();
        Say("LEVEL " + number + ": " + Level.name.ToUpperInvariant(), true, true);
        Say(Level.objective, logOnly: true);
        if (CanPreviewNextMap) Say(PreviewHint(), true);
        EnterRoom(resumed ? State.room : Level.rooms[0].id);
        TraceLoad("Simulation ready");
        if (CanSave && !resumed)
        {
            bool saved = SaveNow(number > 1);
            Profiles.Record(State);
            if (saved && number > 1 && !throughPortal) Sound.Play("save_chime", 0.5f, 0f);
        }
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
        if (HasRiddle) Codex.TabletRead(State, State.level);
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

    bool firstUpdate = true, initialFrameComplete;
    static void TraceLoad(string step)
    {
        if (RunOptions.Automated) Debug.Log("[Loading] " + step + " at " + Time.realtimeSinceStartup.ToString("F3") + " s");
    }

    void Update()
    {
        if (firstUpdate) { firstUpdate = false; TraceLoad("First update"); }
        else if (!initialFrameComplete) { initialFrameComplete = true; TraceLoad("Second update"); }
        PadInput.Tick(Paused);
        if (Ascending)
        {
            // Use real time so the beam and its music keep moving while solo play is frozen.
            // Keep the multiplayer network pump running, even with an open partner menu.
            if (TitleOpen || State.won || Player == null) Passage.Cancel();
            else
            {
                Time.timeScale = Coop.Active ? 1f : 0f;
                Passage.Tick(this);
                if (!Ascending)
                {
                    MenuClosedFrame = Time.frameCount;
                    Time.timeScale = 1f;
                }
                return;
            }
        }
        PhotoKeys();
        UpdateMenus();
        View?.supplies?.Show(Settings.Current.limitedAmmo, State);
        UpdateCursor();
        if (!Coop.Active && IntroFilm.Playing)
        {
            Time.timeScale = 1f;
            return;
        }
        if (TitleOpen && !IntroFilm.Playing)
        {
            Time.timeScale = 1f;
            return;
        }
        // Freeze the whole solo simulation while reading, shopping or adjusting
        // settings. Recovery timers, films and networked partners must still run.
        bool stopped = !Coop.Active && !TitleOpen && !State.won && !IntroFilm.Playing && DeathTimer <= 0f && Paused;
        Time.timeScale = stopped ? 0f : Time.unscaledTime < hitStopUntil ? 0.05f : Time.unscaledTime < slowUntil ? 0.3f : 1f;
        if (State.won) return;
        if (stopped) { Autosave(); return; }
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
        if (advanceTimer > 0f && !PartnerTrade.Pending)
        {
            advanceTimer -= Time.deltaTime;
            if (advanceTimer <= 0f) EnterPortal();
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
        if (Level == null || Player == null || LevelFinished || Time.time < anubisCheck || View.arena && View.arena.Retry) return;
        anubisCheck = Time.time + 0.25f;
        Mummy boss = SealedBoss();
        if (boss == null) return;
        RoomData hall = LevelLoader.FindRoom(Level, boss.roomId);
        bool meInside = DeathTimer <= 0 && State.health > 0 && InsideRoom(hall, Player.transform.position);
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
        bool explorerInside = meInside || (Coop.Active && Coop.Partner && Coop.Partner.gameObject.activeInHierarchy &&
            !Coop.Partner.Fallen && InsideRoom(hall, Coop.Partner.transform.position));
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
            else if (!State.journal.Contains(TabletText(State.level))) todo.Add("read the tablet in the study");
            return "Still to do: " + string.Join(", ", todo);
        }
        List<string> needed = new List<string>();
        int missing = 0;
        foreach (string relic in Level.relics) if (!State.banked.Contains(relic)) missing++;
        if (missing > 0) needed.Add(missing + " more relic" + (missing == 1 ? " rests" : "s rest") + " on the altar in the first room");
        if (FindHotspotKind("throne") != "") { if (!State.flags.Contains("word")) needed.Add("the final word is spoken at the throne"); }
        else if (!State.journal.Contains(TabletText(State.level))) needed.Add("the scribe's tablet in the study is read (it goes into your journal)");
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
        return State.journal.Contains(TabletText(State.level));
    }

    internal static bool InsideRoom(RoomData room, Vector3 position)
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
        else if (!State.journal.Contains(TabletText(State.level))) RecordTablet(TabletText(State.level), true);
        RefreshWorld();
    }

    // Explicit solo scenario. Ordinary gear grants cannot change a puzzle flag.
    internal void DevIbisFeed()
    {
        if (!State.ibisFriend)
        {
            State.ibisFriend = true;
            State.ibisKills = GameState.IbisLimit;
            if (State.level == 1) State.flags.Add("east-open");
            RefreshWorld(true);
        }
        if (State.ibisFeed < int.MaxValue) State.ibisFeed++;
        GiveWeapon("ibisfeed");
        SaveSoon();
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
        Banner("Anubis yields", "The guardian grants you passage");
        Say("ANUBIS bows his head. Red and black mist carries him back to the afterlife. The way is open.", true);
        SaveSoon();
    }

    // Called by Mummy.Emerge on both PCs: the ground shakes and the hall announces him.
    public void OnAnubisEmerges(Mummy boss)
    {
        Shake(0.8f);
        if (View.arena && View.arena.Guardian == boss) View.arena.Close(this);
        bool sealedHall = View.arena && View.arena.Shut;
        bool outside = sealedHall && !View.arena.Contains(Player.transform.position);
        if (!sealedHall) Sound.Play("door_grind", .41f, 0f);
        Banner("Anubis awakens", !sealedHall ? "The guardian of the gate takes form" :
            outside ? "Use the gallery door to join your partner" : "The door seals behind you. Take cover in the hall.");
        Say(State.peaceful ? "Black smoke coils above the dais. ANUBIS takes shape in the red mist. He looks upon you..."
            : "Black smoke coils above the dais. ANUBIS takes shape in the red mist. Use the columns and fallen stones for cover: while he cannot see you, he slows to search.", true);
    }

    // Version 2.10, for Steam screenshots: F10 hides the HUD (press again to show it), and
    // F12 saves a picture of the screen to Pictures\Pyramid 3D. The developer console's
    // "photo" command also stops the enemies and lets the camera fly.
    void PhotoKeys()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null || ConsoleOpen || CommandLineOpen || IntroFilm.Playing) return;
        if (keys.f10Key.wasPressedThisFrame) Hud.Hidden = !Hud.Hidden;
        if (keys.f12Key.wasPressedThisFrame) StartCoroutine(SavePhoto());
    }

    public System.Collections.IEnumerator SavePhoto(string requested = null, System.Action<string> report = null)
    {
        yield return new WaitForEndOfFrame();
        Texture2D picture = null;
        string message;
        try
        {
            string folder = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures), "Pyramid 3D");
            string file = string.IsNullOrWhiteSpace(requested)
                ? System.IO.Path.Combine(folder, "Pyramid3D-" + System.DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png")
                : System.IO.Path.GetFullPath(requested);
            if (!file.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)) file += ".png";
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            picture = ScreenCapture.CaptureScreenshotAsTexture();
            if (picture == null) throw new System.IO.IOException("No frame was available.");
            byte[] png = picture.EncodeToPNG();
            if (png == null || png.Length == 0) throw new System.IO.IOException("The captured frame was empty.");
            using (var output = new System.IO.FileStream(file, System.IO.FileMode.CreateNew))
                output.Write(png, 0, png.Length);
            Debug.Log("[Photo] saved " + file);
            message = report == null ? "Picture saved in Pictures / Pyramid 3D." : "Saved " + file;
        }
        catch (System.Exception problem)
        {
            message = "Screenshot failed. " + problem.Message;
            Debug.LogWarning("[Photo] " + message);
        }
        finally { if (picture != null) Destroy(picture); }
        if (report != null) report(message);
        else if (!Hud.Hidden) Say(message);
    }

    void UpdateMenus()
    {
        if (MenuClosedFrame == Time.frameCount) return;
        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool escape = (keys != null && keys.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);
        if (ConsoleOpen || CommandLineOpen || SettingsScreen.Open || ProfileScreen.Open || CoopScreen.Open || IntroFilm.Playing) return;
        if (TitleOpen || MenuOpen || State.won)
        {
            if ((escape || PadInput.Back()) && GetComponent<Hud>().GoBack())
            {
                MenuClosedFrame = Time.frameCount;
                return;
            }
            if (TitleOpen || State.won) return;
        }
        if (Chat.Typing) return;            // The chat line has the keyboard (Esc closes it there).
        // B (Circle) closes whatever is open; in play it is the dodge button, so it is only
        // taken here while a screen is open, and the explorer ignores it that frame.
        bool overlay = InventoryOpen || ShopOpen || PartnerTrade.Open || WordPromptOpen || ChoiceOpen || JournalOpen || MenuOpen;
        if (escape || (overlay || MapOpen) && PadInput.Back())
        {
            if (InventoryOpen || ShopOpen || JournalOpen) GetComponent<Hud>().ClosePage();
            else if (PartnerTrade.Open && PartnerTrade.PickKey != "") PartnerTrade.CancelPicker();
            else if (PartnerTrade.Open) PartnerTrade.Close();
            else if (WordPromptOpen) CloseWord();
            else if (ChoiceOpen) CloseChoice();
            else if (MapOpen && !MenuOpen) CloseMap();
            else MenuOpen = !MenuOpen;
            UiStyle.ChangedScreen();
            MenuClosedFrame = Time.frameCount;
            return;
        }
        if (MapOpen)
        {
            if (Controls.Pressed("Map") || pad != null && pad.selectButton.wasPressedThisFrame) CloseMap();
            else GetComponent<Hud>().ReadMapKeys(keys, pad);
            return;
        }
        if (InventoryOpen || JournalOpen)
        {
            GetComponent<Hud>().ReadPageKeys(keys, pad);
            return;
        }
        if (ChoiceOpen)
        {
            if (keys == null) return;
            // Number keys pick a choice.
            for (int i = 0; i < ChoiceOptions.Length && i < 9; i++)
                if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) { Choose(i); break; }
            return;
        }
        if (ShopOpen)
        {
            if (keys == null) return;
            if (keys.tabKey.wasPressedThisFrame) { ChangeShelf(); return; }
            // Number keys buy; E or the inventory key closes the stall.
            for (int i = 0; i < Stock.Length && i < 10; i++)
                if (keys[i == 9 ? Key.Digit0 : (Key)((int)Key.Digit1 + i)].wasPressedThisFrame)
                    Shop.Buy(this, Stock[i].id);
            if (!ShoppingForWeapons && keys.rKey.wasPressedThisFrame) Shop.Buy(this, "repair");
            if (!ShoppingForWeapons && keys.fKey.wasPressedThisFrame) Shop.Buy(this, "ibisfeed");
            if ((Controls.Pressed("Use") || Controls.Pressed("Inventory")) && Time.frameCount > shopOpened) GetComponent<Hud>().ClosePage();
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
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)
                {
                    PartnerTrade.Confirm(this);
                    MenuClosedFrame = Time.frameCount;
                    return;
                }
            }
            if (!Coop.Active || (Controls.Pressed("Use") || Controls.Pressed("Inventory")) && Time.frameCount > PartnerTrade.OpenedFrame)
            {
                PartnerTrade.Close();
                MenuClosedFrame = Time.frameCount;
                UiStyle.ChangedScreen();
            }
            return;
        }
        if (WordPromptOpen || MenuOpen) return;
        bool padJournal = pad != null && pad.dpad.left.wasPressedThisFrame;
        bool padInventory = pad != null && pad.dpad.right.wasPressedThisFrame;
        bool padMap = pad != null && pad.selectButton.wasPressedThisFrame;
        // Version 2.14: a tap of D-pad down asks for a hint; holding it is push to talk in co-op voice chat.
        bool padHint = pad != null && pad.dpad.down.wasReleasedThisFrame && !VoiceChat.PadTalkedRecently;
        if (Controls.Pressed("Journal") || padJournal) { GetComponent<Hud>().OpenPage(3); return; }
        if (Controls.Pressed("Inventory") || (keys != null && keys.tabKey.wasPressedThisFrame) || padInventory)
        { GetComponent<Hud>().OpenPage(0); return; }
        if (Controls.Pressed("Map") || padMap)
        {
            MapOpen = true;
            Sound.Page();
            UiStyle.ChangedScreen();
            return;
        }
        if (Controls.Pressed("Hint") || padHint) GiveHint();
    }

    public bool CanPreviewNextMap => State != null && Secrets.HasGrotto(State.level)
        && State.crystalLevel == State.level;

    string PreviewHint() => "Open the map (" + Controls.Name("Map") + ") and select Next level to preview level " +
        (State.level + 1) + " before you leave.";

    internal void CloseMap()
    {
        GetComponent<Hud>().ResetMapPreview();
        MapOpen = false;
        MenuClosedFrame = Time.frameCount;
        UiStyle.ChangedScreen();
    }

    void UpdateCursor()
    {
        bool free = RunOptions.ShowTest || MapOpen || TitleOpen || ConsoleOpen || SettingsScreen.Open || ProfileScreen.Open || CoopScreen.Open || InventoryOpen || ShopOpen || PartnerTrade.Open || MenuOpen || JournalOpen || WordPromptOpen || ChoiceOpen || (State != null && State.won);
        CursorLockMode wanted = free ? CursorLockMode.None : CursorLockMode.Locked;
        if (Cursor.lockState != wanted) Cursor.lockState = wanted;
        if (Cursor.visible != free) Cursor.visible = free;
    }

    // ----- Messages -----

    public void Say(string text, bool important = false, bool logOnly = false)
    {
        if (text != null && text.StartsWith("Hint: ", System.StringComparison.Ordinal))
        {
            ShowRoomHint(text.Substring(6), true);
            logOnly = true;
        }
        MessageRevision++;
        Messages.Add(new Message { text = text, time = Time.time, important = important, logOnly = logOnly });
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
        ResetRoomHint();
        lastMechanism = null;
        if (State.visited.Add(roomId))
        {
            Say(room.name.ToUpperInvariant(), true, true);
            Say(room.description, logOnly: room == Level.rooms[0]);
            State.score += 2;
        }
        else Say(room.name, logOnly: true);
        if (!WallTorch.Prelit(Level,room) && !State.lampOn && !WallTorch.LightsRoom(State, roomId) &&
            !(roomId == "gallery" && View.sun && View.sun.Shining))
            Say(State.Has("lamp") ? "Press " + Controls.Name("Lamp") + " to light your lamp." : "It is pitch dark. The lamp waits at the threshold.");
    }

    public RoomData CurrentRoom => LevelLoader.FindRoom(Level, State.room);

    // Puzzles and saves keep the last main room. Describe the actual
    // viewpoint to the explorer when standing in an optional area.
    internal string LocationName
    {
        get
        {
            if (Player && View != null)
            {
                Vector3 at = Player.transform.position;
                if (View.summit && View.summit.Contains(at))
                    return View.summit.Room.InverseTransformPoint(at).z >= -GoldenSummit.Radius
                        ? "Golden Summit" : "Stair of the Morning Sun";
                if (View.shallows && View.shallows.OnDescent(at)) return "Sunken Store stairs";
                if (Underworld.Below(at))
                {
                    if (View.treasury == null) return "Dungeon";
                    return View.treasury.Vault.Contains(at) ? FloodTreasury.Title : "Flooded Grotto";
                }
            }
            return CurrentRoom?.name ?? "Passage";
        }
    }

    // ----- Using things -----

    // The text shown beside the crosshair, such as "E  Fill bottle (Cistern)".
    public string PromptFor(Interactable target)
    {
        switch (target.kind)
        {
            case InteractKind.Item:
                if (target.itemName.StartsWith("gold coin ")) return "Take gold coin  •  +" + Shop.GoldCoin + " copper";
                if (target.itemName=="coin chest") return "Collect chest  •  +" + Shop.ChestCoins + " copper";
                if (IsRelic(target.itemName)) return "Take relic  •  " + WorldBuilder.Capitalise(target.itemName);
                if (QuestItems.Required(Level,target.itemName)) return "Take puzzle item  •  " + WorldBuilder.Capitalise(target.itemName);
                return target.itemName == "magic armor" ? "Take royal armour" : "Take " + target.label.ToLowerInvariant();
            case InteractKind.Ankh: return "Take healing ankh";
            case InteractKind.FloodSeal: return View.treasury.Guarded ? "Sealed by the two eels" : "Push the submerged seal";
            case InteractKind.Torch:
                if (!State.Has("lamp")) return target.label + " • Lamp needed";
                if (!State.lampOn) return target.label + " • Light your lamp with " + Controls.Name("Lamp");
                return target.GetComponent<WallTorch>().Hanging ? "Light brazier with your lamp" : "Light wall torch with your lamp";
            case InteractKind.Cache: return target.GetComponent<ExpeditionCache>().Prompt(State);
            case InteractKind.SupplyChest: return "Open " + target.label;
            case InteractKind.Mechanism: return View.mechanism.Prompt(target.control);
            case InteractKind.TrickStone: return "Press the loose stone";
            case InteractKind.AnubisGate: return View.arena.MayEnter(this) ? "Join the battle" : "Examine the seal";
            case InteractKind.Sealed: return "Examine " + target.label.ToLowerInvariant();
            case InteractKind.Shrine: return target.GetComponent<Shrine>() != null && target.GetComponent<Shrine>().lit ? "Rest at the shrine of Ra" : "Light the shrine of Ra";
            case InteractKind.Shop: return "Trade at the stall (" + State.purse + " copper)";
            case InteractKind.Partner: return "Trade with " + target.label + (PartnerTrade.Asked.Count > 0 ? " (they ask for something)" : "");
            case InteractKind.History: return (Codex.Has(State, target.hotspotId) ? "Read again: " : "Read the history stone: ") + target.label;   // Version 2.17.
        }
        if (target.lever >= 0 && View.levers) return View.levers.Prompt(target.lever);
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
        if (target == null || !target.isActiveAndEnabled) return;
        switch (target.kind)
        {
            case InteractKind.Item: PickUp(target); break;
            case InteractKind.Ankh: UseAnkh(target); break;
            case InteractKind.FloodSeal: target.GetComponent<HiddenWall>().Open(); break;
            case InteractKind.Torch: target.GetComponent<WallTorch>().LightFromLamp(this); break;
            case InteractKind.Cache: target.GetComponent<ExpeditionCache>().Search(this); break;
            case InteractKind.SupplyChest: View.supplies.Open(this, target); break;
            case InteractKind.Mechanism: View.mechanism.Press(target.control); break;
            case InteractKind.TrickStone:
                if (View.trick?.Press(this) == true) Coop.Send("FLAG", TrickStone.Flag);
                break;
            case InteractKind.AnubisGate: View.arena.Join(this); break;
            case InteractKind.Sealed: Say(target.message); break;
            case InteractKind.Shrine: target.GetComponent<Shrine>().Light(); break;
            case InteractKind.Hotspot:
                if (target.lever >= 0) PullLever(State.level,target.lever);
                else UseHotspot(target.hotspotId);
                break;
            case InteractKind.Shop: ShoppingForWeapons = false; Shop.LastSale = ""; UiStyle.ChangedScreen(); ShopOpen = true; shopOpened = Time.frameCount; Sound.Play("weapon_pickup", 0.5f, 0.1f); break;
            case InteractKind.Partner: PartnerTrade.Show(); break;
            case InteractKind.History: HistoryStones.ReadStone(this, target); break;
        }
    }

    void PickUp(Interactable target)
    {
        if (!target.gameObject.activeInHierarchy) return;
        if (Coop.IsClient && Coop.Active && QuestItems.Required(Level, target.itemName))
        {
            if (PartnerTrade.PackSpace(State) == 0) { Say("Your satchel is full. Visit the altar first."); return; }
            int claim = NetIds.IdOf(target.gameObject);
            if (claim > 0) Coop.Send("CLAIM", claim);
            return;
        }
        if (TakeItem(target.itemName))
        {
            int id = NetIds.IdOf(target.gameObject);
            if (id != 0 && !Weapons.IsPersonal(target.itemName)) { NetIds.Taken.Add(id); Coop.Send("TAKE", id); }      // Gone for the other explorer too (basic gear stays for them).
            else SaveGame.NotePersonal(id);                 // Version 2.16: still gone when the expedition continues.
            FoundEffect.Play(target.gameObject, target.itemName, Level);
            Remove(target.gameObject);
            SaveSoon();
        }
    }

    // Takes an item (from the world, or given by the developer console). False if the satchel is full.
    public bool TakeItem(string item)
    {
        if (Weapons.Retired(item)) return false;
        if (item == "lamp" && State.Has("lamp")) { Say("You already have a lamp."); return false; }
        if (item == "magic armor" && State.hasArmour && State.durability == 100)
        {
            Say("Your armour is at 100%. Leave this suit here until you need it.");
            return false;
        }
        if (item == "healing potion" && PartnerTrade.BeltSpace(State) == 0)
        {
            Say("Your belt holds only " + MaxPotions + " potions. Drink one (" + Controls.Name("Potion") + ") to make room.");
            return false;
        }
        if (Weapons.IsSupply(item)) { TakeSupply(item); return true; }
        if (PartnerTrade.PackSpace(State) == 0)
        {
            Say("Your satchel holds eight objects. Lay your relics on the altar first.");
            return false;
        }
        State.inventory.Add(item);
        bool relicItem = IsRelic(item);
        bool tool = !relicItem && QuestItems.Required(Level, item);
        if (!relicItem) Say(tool ? "Puzzle item    •    " + WorldBuilder.Capitalise(item)
            + "    /    " + Controls.Name("Inventory") + " to inspect" : "Taken " + item + ".", logOnly: item == "lamp");
        Sound.Play(relicItem ? "relic" : "pickup", relicItem ? .51f : .35f, 0f);
        if (item == "lamp") Say("Press " + Controls.Name("Lamp") + " to light your lamp.", logOnly: State.visited.Count <= 1);
        if (item == "bronze khopesh") { Say("A curved bronze sword. Click to strike."); Sound.Play("sword_draw", 0.8f, 0f); }
        foreach (ReadableData readable in Level.readables)
            if (readable.item == item)
            {
                Say(readable.text, true);
                RecordNote(readable.text, true);
            }
        if (IsRelic(item))
        {
            Codex.RelicFound(State, item);
            int carried = 0;
            foreach (string relic in Level.relics) if (State.Has(relic) || State.banked.Contains(relic)) carried++;
            string altar = Level.rooms[0].name;
            Say("Relic    •    " + WorldBuilder.Capitalise(item) + "    (" + carried + "/" + Level.relics.Length +
                ")    Place it on the altar in " + altar + ".", true, logOnly: true);
            Banner("Relic    •    " + WorldBuilder.Capitalise(item), "Offer it at the altar in " + altar);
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
            if (PartnerTrade.BeltSpace(State) == 0) { Say("You are at full strength and your belt is full (" + MaxPotions + " potions). The ankh will wait."); return; }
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
        lastMechanism = id;
        if (puzzle == null) { Say("The " + hotspot.label.ToLowerInvariant() + " is already settled."); return; }

        List<string> missing = new List<string>();
        foreach (string item in puzzle.needs) if (!State.Has(item)) missing.Add(item);
        if (missing.Count > 0) { Voice.ForHotspot(hotspot.kind, "need"); Say("You need to carry: " + string.Join(", ", missing) + ". Press " + Controls.Name("Hint") + " for a hint."); return; }
        if (!State.FlagsSet(puzzle.requires)) { Say("Something must be prepared first. Press " + Controls.Name("Hint") + " for a hint."); return; }
        if (hotspot.kind == "mechanism") { Say(PuzzleHint(puzzle, 0)); return; }
        if (puzzle.hotspot == "levers")
        {
            Say(View.mechanism ? "Point at a control on the panel and press Use." : "Aim at one of the bronze handles to pull it.");
            return;
        }
        if (puzzle.IsChoice) { OpenChoice(puzzle); return; }
        SolvePuzzle(puzzle);
    }

    void SolvePuzzle(PuzzleData puzzle)
    {
        if (!State.flags.Add(puzzle.flag)) return;
        Coop.Send("FLAG", puzzle.flag);
        State.score += 25;
        foreach (string item in puzzle.needs)
            if (QuestItems.Consumed(Level, item, State.flags)) State.inventory.Remove(item);
        HotspotData solvedAt = FindHotspot(puzzle.hotspot);
        if (solvedAt != null) Voice.ForHotspot(solvedAt.kind, "thanks");
        Say(puzzle.response, true);
        Sound.Play("puzzle", 0.7f, 0f);
        if (IsOpeningFlag(puzzle.flag)) Sound.Play("door_grind", 0.7f, 0f);
        RefreshWorld();
        PuzzleDemonstration.Play(View.root.Find("Hotspot " + puzzle.hotspot), puzzle);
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
            Say("Offered " + string.Join(", ", laid) + ". " + State.banked.Count + " of " + Level.relics.Length +
                " figures are lit in Anubis’s chamber.", true);
            RefreshWorld();
        }
        else Say("You carry no relics. The altar holds " + State.banked.Count + " of " + Level.relics.Length + ".");
    }

    void ReadTablet()
    {
        string clue = TabletText(State.level);
        Say("The scribe's riddle: '" + Level.riddle + "'", true);
        if (RecordTablet(clue, true)) Say(clue + " Copied into your journal (press " + Controls.Name("Journal") + ").");
        else Say(clue);
    }

    static string CrystalNote(LevelData level) =>
        "Crystal of Thoth: the answer at the gate of " + level.name + " is " + level.word.ToUpperInvariant() + ".";

    void RecordNote(string text, bool share)
    {
        if (State.journal.Contains(text)) return;
        State.journal.Add(text);
        if (share) Coop.Send("JOURNAL", text);
        else Say("A new note from your partner is in the journal.", logOnly: true);
        SaveSoon();
    }

    internal void ReceiveJournal(string clue)
    {
        if (string.IsNullOrEmpty(clue) || State.journal.Contains(clue) || RecordTablet(clue, false)) return;
        // Late joins also receive readable items and the crystal's inscription.
        for (int number = State.level; number > 0; --number)
        {
            LevelData level = number == State.level ? Level : LevelLoader.Load(number);
            if (level == null) continue;
            if (Secrets.HasGrotto(number) && clue == CrystalNote(level))
            {
                State.crystalLevel = Mathf.Max(State.crystalLevel, number);
                RecordNote(clue, false);
                return;
            }
            foreach (var note in level.readables)
                if (clue == note.text) { RecordNote(clue, false); return; }
        }
    }

    bool RecordTablet(string clue, bool share)
    {
        if (string.IsNullOrEmpty(clue) || State.journal.Contains(clue)) return false;
        // A partner can send tablets from previous levels during a late join.
        for (int number = 1; number <= Mathf.Min(State.level, 5); ++number)
        {
            if (clue != TabletText(number)) continue;
            State.journal.Add(clue);
            Codex.TabletRead(State, number);
            if (share) Coop.Send("JOURNAL", clue);
            else Say("Your partner copied a tablet into the journal.");
            SaveSoon();
            return true;
        }
        return false;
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
        if (!State.flags.Contains("word")) { OpenWord(); return; }
        TryAscend();
    }

    void OpenWord()
    {
        WordFeedback = "";
        WordSession++;
        WordPromptOpen = true;
        UiStyle.ChangedScreen();
        Voice.Speak("gate_ask");
    }

    public void CloseWord()
    {
        WordPromptOpen = false;
        WordFeedback = "";
        MenuClosedFrame = Time.frameCount;
        UiStyle.ChangedScreen();
    }

    public void SubmitWord(string answer)
    {
        if (!WordPromptOpen) return;
        if (State.flags.Contains("word")) { CloseWord(); return; }
        if (string.IsNullOrWhiteSpace(answer))
        {
            WordFeedback = "Enter one word before you speak.";
            return;
        }
        if (!string.Equals(answer.Trim(), Level.word, System.StringComparison.OrdinalIgnoreCase))
        {
            WordFeedback = HasRiddle ? "The stone stays silent. Try another word." : "The stone stays silent. The study holds a clue.";
            WordSession++;
            Voice.Speak("gate_wrong");
            return;
        }
        CloseWord();
        if (!State.flags.Add("word")) return;
        Coop.Send("FLAG", "word");
        State.score += 25;
        SaveSoon();
        Say("The ancient word is accepted.", true);
        if (FindHotspotKind("throne") != "")
        {
            Voice.Speak("gods_throne");
            Say("Now set the five gods in their niches and invoke them at the throne.");
        }
        else TryAscend();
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
                + (SealedBoss() != null ? (State.peaceful ? " Then Anubis appears and lets you pass." : " Then Anubis appears, and he must fall before the gate opens.") : ""));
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
            Say("Climb the stairs beyond the gate and walk into the swirling blue mist to reach the next level.", true);
            Banner("The way is open", "Climb the stair to the portal");
        }
        else
        {
            advanceTimer = LevelLoader.Load(State.level + 1) != null ? 5f : -1f;
            if (advanceTimer < 0f) Say("You have completed every level built so far. More chambers lie above.", true);
        }
    }

    // ----- Co-op: the other explorer changed the shared world (see Coop.cs) -----

    // Guest inventories are session-only. Rejoining this expedition keeps personal supplies
    // without writing anything to the explorer's solo save.
    readonly Dictionary<(string explorer, int seed), GameState> guestEquipment = new();

    // The joining explorer starts the host's expedition: same level, layout, gods and difficulty.
    public void StartCoopExpedition(int level, int seed, int difficulty, string[] gods, bool peaceful = false, bool expanded = true, bool friend = false, int ibisKills = 0, bool deepStore = true)
    {
        State = new GameState { difficulty = difficulty, layoutSeed = seed, peaceful = peaceful, joinedPartner = true };
        State.level = level;
        State.ammo = GunAmmo.Start(difficulty);
        State.expandedRooms = expanded;
        State.deepStore = deepStore;
        var key = (Profiles.CurrentId, seed);
        State.ibisFriend = friend;
        State.ibisKills = ibisKills;
        if (guestEquipment.TryGetValue(key, out var kit))
        {
            State.ammo = kit.ammo;
            State.purse = kit.purse;
            State.necklace = kit.necklace;
            State.hasArmour = kit.hasArmour;
            State.durability = kit.durability;
            State.armorFound = kit.armorFound;
            State.searched = kit.searched;
            State.weapons = kit.weapons;
            State.weapon = kit.weapon;
            State.arrows = kit.arrows;
            State.scarabBombs = kit.scarabBombs;
            State.ibisFeed = kit.ibisFeed;
            IbisFeed.SyncSlot(State);
            State.dynamite = kit.dynamite;
            State.flasks = kit.flasks;
            State.hasShield = kit.hasShield;
        }
        Settings.Current.limitedAmmo = State.ammo.limited;
        guestEquipment[key] = State;
        ResetForExpedition();
        highestLevelThisRun = level;
        if (gods.Length == 5) State.gods = gods;
        if (level > 1) { State.inventory.Add("lamp"); GiveWeapon("khopesh"); State.lampOn = true; }
        TitleOpen = false;
        CoopScreen.Open = false;
        LoadLevel(level);
        Say("You join the expedition. Find your partner and work together.", true);
    }

    internal void WearNecklace()
    {
        State.necklace = true;
        Voice.EndHaunt();
    }

    public void ApplyRemoteFlag(string flag)
    {
        if (Coop.IsHost && View.mechanism && flag == TreasuryState.Flag) return;
        if (View.natron.Receive(this, flag)) return;
        foreach (var torch in View.torches)
            if (torch.Flag == flag) { torch.Ignite(this, false); return; }
        if (flag == TrickStone.Flag) { View.trick?.Press(this); return; }
        bool tablet = flag == "archive-read" && State.level == 6;
        bool word = flag == "word";
        if (!tablet && !word && !System.Array.Exists(Level.puzzles, p => p.flag == flag)) return;
        if (word && WordPromptOpen) CloseWord();
        if (ChoiceOpen && choicePuzzle?.flag == flag) CloseChoice();
        if (!State.flags.Add(flag)) return;
        if (tablet)
        {
            Codex.TabletRead(State, 6);
            Say("Your partner copied the last riddle into the journal.");
            SaveSoon();
            return;
        }
        guestItems.RemoveWhere(item => QuestItems.Consumed(Level, item, State.flags));
        foreach (PuzzleData puzzle in Level.puzzles) if (puzzle.flag == flag) Say("<color=#9FD8FF>" + Coop.PartnerName + "</color>: " + puzzle.response, true);
        Sound.Play("puzzle", 0.6f, 0f);
        RefreshWorld();
        foreach (var puzzle in Level.puzzles)
            if (puzzle.flag == flag) PuzzleDemonstration.Play(View.root.Find("Hotspot " + puzzle.hotspot), puzzle);
    }

    public void ApplyRemoteBank(string relic)
    {
        if (!IsRelic(relic) || State.banked.Contains(relic)) return;
        guestItems.Remove(relic);
        State.inventory.Remove(relic);
        State.banked.Add(relic);
        Codex.RelicFound(State, relic);
        Say(Coop.PartnerName + " offered the " + relic + ". " + State.banked.Count + " of " + Level.relics.Length +
            " figures are lit in Anubis’s chamber.", true);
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
        if (State.level != level || !LevelFinished || Ascending || State.won || level >= 6) return;
        Say(Coop.PartnerName + " stepped through the portal. You rise with them.", true);
        Passage.Begin(this);
    }

    public void ApplyRemoteWin() => CompleteExpedition(false);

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
    public bool EnterPortal()
    {
        if (!LevelFinished || Ascending || State.won || State.level >= 6) return false;
        if (PartnerTrade.Pending) { Say("Finish your trade before entering the portal."); return false; }
        if (!Passage.Begin(this)) return false;
        Coop.Send("PORTAL", State.level);       // Both explorers rise together.
        return true;
    }

    void OnDestroy() => Passage.Dispose();

    // Tools stay behind; the lamp and the khopesh travel with the explorer.
    internal void AdvanceLevel()
    {
        State.inventory.RemoveAll(item => item != "lamp");
        LoadLevel(State.level + 1, Ascending);
    }

    // Shows banked relics on the altar, lights the gate hollows, and updates doors.
    void RefreshWorld(bool restored = false)
    {
        View.sun?.Check(State, restored);
        if (View.levers && State.flags.Contains(View.levers.Puzzle.flag)) View.levers.Show(3);
        if (View.mechanism && State.flags.Contains(TreasuryState.Flag)) View.mechanism.Unseal();
        View.serpent?.Check(State, restored);
        if (State.level == 1) State.ibisFriend = State.flags.Contains("east-open");
        if (State.IbisRemaining > 0 && !View.ibis)
            View.ibis = IbisCompanion.Build(Shapes.Root("Sacred ibis", View.root, Player.transform.position), false);
        if (State.ibisFriend && View.ibis) View.ibis.Join(this, restored);
        if (State.flags.Contains(TrickStone.Flag)) View.trick?.Release(this);
        SaveSoon();         // A puzzle solved or a relic laid on the altar: worth saving (version 2.16).
        foreach (FlagReactor reactor in FindObjectsByType<FlagReactor>())
            reactor.Check(State);

        if (View.altarSlots != null)
        {
            foreach (Transform child in View.altarSlots) Destroy(child.gameObject);
            for (int i = 0; i < State.banked.Count; i++)
            {
                GameObject model = Shapes.ItemModel(State.banked[i], View.altarSlots);
                int slot = System.Array.IndexOf(Level.relics, State.banked[i]);
                model.transform.localPosition = new Vector3((slot-1)*.85f, 0, 0);
                Shapes.Part(PrimitiveType.Cylinder,"Altar inlay",View.altarSlots,
                    model.transform.localPosition + Vector3.down*.011f,new Vector3(.44f,.012f,.44f),
                    Art.Glow(new Color(1,.64f,.19f),.93f));
            }
        }
        foreach (var seal in View.offerings) seal.Set(State.banked.Contains(seal.Item));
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
        BeginChoice();
    }

    void OpenNicheChoice(int niche)
    {
        choicePuzzle = null;
        choiceNiche = niche;
        ChoiceTitle = "Which god stands in niche " + niche + "?";
        ChoiceOptions = GodNames;
        ChoiceEntries.Clear();
        BeginChoice();
    }

    void BeginChoice()
    {
        ChoiceFeedback = "";
        ChoiceOpen = true;
        UiStyle.ChangedScreen();
    }

    public void CloseChoice()
    {
        ChoiceOpen = false;
        choicePuzzle = null;
        choiceNiche = 0;
        ChoiceFeedback = "";
        MenuClosedFrame = Time.frameCount;
        UiStyle.ChangedScreen();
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
            Coop.Send("NICHE", choiceNiche, picked);
            Say(picked + " now stands in niche " + choiceNiche + ".");
            Sound.Play("pickup", 0.6f, 0f);
            CloseChoice();
            RefreshWorld();
            return;
        }

        PuzzleData puzzle = choicePuzzle;
        if (puzzle == null || State.flags.Contains(puzzle.flag)) { CloseChoice(); return; }
        ChoiceFeedback = "";
        ChoiceEntries.Add(picked);
        Sound.Play(puzzle.hotspot == "bell" ? "bell_strike" : "dial_click", 0.8f, 0.02f);
        int step = ChoiceEntries.Count - 1;
        if (step >= puzzle.answer.Length || ChoiceEntries[step] != puzzle.answer[step])
        {
            ChoiceFeedback = picked + (ChoiceSteps > 1 ? " resets the sequence. Start again." : " has no effect. Try another choice.");
            ChoiceEntries.Clear();
            return;
        }
        if (ChoiceEntries.Count == puzzle.answer.Length)
        {
            CloseChoice();
            SolvePuzzle(puzzle);
        }
        else if (puzzle.hotspot == "bell") Say(picked + ". The note hangs in the air...");
    }

    static int NicheNumber(string id) => int.Parse(id.Substring(5));

    // ----- The final chamber -----

    void ReadArchive()
    {
        if (State.flags.Add("archive-read"))
        {
            Coop.Send("FLAG", "archive-read");
            Codex.TabletRead(State, 6);
            SaveSoon();
        }
        Say("Five gods belong in five niches, numbered 1 to 5 from left to right. The five tablets describe a single possible order.", true);
        Say("The final riddle: '" + Level.riddle + "' Speak its answer at the throne, set the five gods, then invoke them.");
        int tablets = 0;
        foreach (string entry in State.journal) if (entry.StartsWith("TABLET")) tablets++;
        Say("Your journal holds " + tablets + " of 5 tablets. Press " + Controls.Name("Journal") + " to read them.");
    }

    void UseThrone()
    {
        if (State.won) return;
        if (!State.flags.Contains("word")) { OpenWord(); return; }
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
        CompleteExpedition(true);
    }

    void CompleteExpedition(bool local)
    {
        if (State.won) return;
        State.won = true;
        LevelFinished = true;
        ShowSummary();
        if (local) Coop.Send("WIN");
        if (ExpeditionScore.AwardVictory(State))
            Say("Every hidden coin and idol is yours: the Keeper of Hidden Gold bonus, 2000 points!", true);
        Profiles.Record(State);
        if (!State.joinedPartner && !IsAutomatedRun()) SaveGame.Clear();
        Sound.Play("gate_open", 1f, 0f);
        Say("THE FIVE NAMES BECOME ONE. Stone gives way to morning. You have returned every offering, restored the divine order, and won the pyramid.", true);
        StartCoroutine(EndingSoon());
    }

    // Version 2.13: a few seconds after the win, the ending film plays (any key skips it);
    // the victory screen follows. The automatic playtest goes straight on.
    System.Collections.IEnumerator EndingSoon()
    {
        if (RunOptions.Playtest || RunOptions.Regression) yield break;
        var winner = State;
        yield return new WaitForSecondsRealtime(4f);
        if (winner == State && State.won && !TitleOpen && !IntroFilm.Playing)
            IntroFilm.PlayEnding(gameObject, null);
    }

    // ----- Hints -----

    string lastMechanism;

    // A room can have two mechanisms, and one mechanism can have successive stages.
    PuzzleData HintPuzzle()
    {
        Interactable target = Player.Target;
        string aimed = target && target.kind == InteractKind.Hotspot ? target.hotspotId : null;
        PuzzleData first = null, recent = null;
        foreach (PuzzleData puzzle in Level.puzzles)
        {
            if (State.flags.Contains(puzzle.flag) || FindHotspot(puzzle.hotspot)?.room != State.room) continue;
            if (puzzle.hotspot == aimed) return puzzle;
            if (puzzle.hotspot == lastMechanism) recent ??= puzzle;
            first ??= puzzle;
        }
        return recent ?? first;
    }

    string MechanismRoom(HotspotData spot) => LevelLoader.FindRoom(Level, spot.room).name;

    string FindOffering(string item)
    {
        Interactable pickup = QuestItems.Pickup(item);
        if (!pickup)
        {
            if (guestItems.Contains(item)) return "Your partner carries the " + item + ".";
            if (item == "bronze key")
                foreach (Mummy guard in Mummy.All)
                    if (guard && guard.carriesKey && !guard.IsDead)
                        return "The guardian in " + QuestItems.Location(Level, guard.transform.position) + " carries the bronze key.";
            return Coop.Active ? "Check your partner’s pack for the " + item + "." : "The " + item + " is not on the floor. Check your pack and the altar.";
        }
        Vector3 at = pickup.transform.position;
        RoomData room = QuestItems.RoomAt(Level, at);
        if (room == null) return "Search the passage for the " + item + " (" + QuestItems.Location(Level, at) + ").";
        string where = "Find the " + item + " in " + room.name + ".";
        foreach (ExitData exit in Level.exits)
        {
            if (exit.to != room.id || string.IsNullOrEmpty(exit.requiresFlag) || State.flags.Contains(exit.requiresFlag)) continue;
            foreach (PuzzleData step in Level.puzzles)
            {
                if (step.flag != exit.requiresFlag) continue;
                HotspotData lockAt = FindHotspot(step.hotspot);
                return where + " First use the " + lockAt.label.ToLowerInvariant() + " in " + MechanismRoom(lockAt) + ".";
            }
        }
        Vector3 delta = at - WorldBuilder.Center(room);
        string side = (delta.z > 1 ? "north" : delta.z < -1 ? "south" : "")
            + (delta.x > 1 ? "east" : delta.x < -1 ? "west" : "");
        return side.Length > 0 ? where + " Check the " + side + " side." : where;
    }

    internal string PuzzleHint(PuzzleData puzzle, int index)
    {
        if (puzzle.hotspot == "levers" && State.level == 4 && State.difficulty >= 2 && index >= 2)
            return "Right ring up-up-down, left ring down-down-up, centre ring down-up-up. Press the eye after each set.";
        if (puzzle.needs.Length > 0)
        {
            foreach (string item in puzzle.needs)
                if (!State.Has(item) && (index > 0 || lastMechanism == puzzle.hotspot || item == "bronze key"))
                    return FindOffering(item);
            if (State.HasAll(puzzle.needs))
            {
                foreach (string required in puzzle.requires)
                    if (!State.flags.Contains(required))
                        foreach (PuzzleData step in Level.puzzles)
                            if (step.flag == required) return step.action + " in " + MechanismRoom(FindHotspot(step.hotspot)) + " first.";
                if (index == 1 || !puzzle.IsChoice)
                    return puzzle.action + " here. You have the " + string.Join(" and ", puzzle.needs) + ".";
            }
        }
        return puzzle.hints.Length == 0 ? puzzle.action : puzzle.hints[Mathf.Min(index, puzzle.hints.Length - 1)];
    }

    string activeHint;
    float hintUntil, hintNext;
    bool requestedHint;

    void ResetRoomHint()
    {
        activeHint = null;
        requestedHint = false;
        hintUntil = 0;
        hintNext = Time.time + (State?.level == 1 && !State.Has("lamp") ? 9 : 25);
    }

    void ShowRoomHint(string clue, bool requested)
    {
        activeHint = clue;
        requestedHint = requested;
        hintUntil = Time.time + Mathf.Clamp(clue.Length*.058f,3.5f,requested ? 11 : 6.4f);
        hintNext = hintUntil + 53;
    }

    // Passive hints never advance the increasingly explicit clues requested
    // with H. Let players work undisturbed after entering a room or solving it.
    internal string RoomHint(bool available,out float opacity,System.Func<GameState,string> guidance)
    {
        opacity = 0;
        if (!requestedHint && (!Settings.Current.autoHints || !available)) return null;
        if (Time.time >= hintUntil)
        {
            requestedHint = false;
            if (!Settings.Current.autoHints || !available || Time.time < hintNext) return null;
            var puzzle = HintPuzzle();
            string clue = puzzle != null ? PuzzleHint(puzzle,0) : guidance(State);
            if (string.IsNullOrWhiteSpace(clue)) { hintNext = Time.time + 22; return null; }
            ShowRoomHint(clue,false);
        }
        opacity = Mathf.Clamp01((hintUntil-Time.time)/.37f);
        return activeHint;
    }

    internal void GiveHint()
    {
        PuzzleData puzzle = HintPuzzle();
        if (puzzle != null)
        {
            State.hintsGiven.TryGetValue(puzzle.flag, out int index);
            State.hintsGiven[puzzle.flag] = index + 1;
            Say("Hint: " + PuzzleHint(puzzle, index));
            return;
        }
        if (State.room == Level.rooms[0].id)
        {
            foreach (string relic in Level.relics)
                if (State.Has(relic)) { Say("Hint: Lay the " + relic + " on the altar here."); return; }
            foreach (string relic in Level.relics)
                if (!State.banked.Contains(relic)) { Say("Hint: " + FindOffering(relic)); return; }
            HotspotData tablet = FindHotspot("tablet");
            Say("Hint: Read the " + tablet.label.ToLowerInvariant() + " in " + MechanismRoom(tablet)
                + ". Then speak the answer at the " + (FindHotspotKind("throne") != "" ? "throne." : "gate."));
        }
        else if (FindHotspotKind("gate") == State.room) Say(SealedBoss() != null
                ? "Hint: Anubis rises when " + AnubisWaitsFor() + (State.peaceful ? ". He will let you pass" : ". Defeat him") + ", then speak the answer to the tablet's riddle here."
                : "Hint: Bring all relics to the altar, read the tablet in the study, then speak the answer to its riddle here.");
        else if (FindHotspotKind("throne") == State.room) Say("Hint: Read every tablet in your journal (" + Controls.Name("Journal") + "). Tablet I names the god who belongs in niche 3. Speak the final answer, set all five niches, then invoke.");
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
        HurtFlash = amount < 1f ? .1f : .4f;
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
        if (View.arena) View.arena.Fall(this);
        State.health = 0f;
        Player.PlayDeath(true);
        Sound.Play("death", 0.7f, 0f);
        State.levelMishaps++;
        gameOver = false;
        if (LivesMode)
        {
            State.lives = Mathf.Max(0, State.lives - 1);
            gameOver = State.lives == 0;
            bool renewed = gameOver && Coop.Active;
            bool atHall = renewed && View.arena && View.arena.Retry;
            if (renewed)
            {
                // Keep the shared world. A partner rejoining Anubis still
                // needs the gallery approach and their regular checkpoint.
                State.lives = StartLives;
                gameOver = false;
                if (!atHall) Checkpoint = View.playerStart;
                Say(atHall ? "Three new lives. You return to the hall entrance."
                    : "Out of lives. You return to camp with three lives. Shared progress is safe.", true);
            }
            CollapseTitle = atHall ? "RETURN TO THE HALL" : renewed ? "RETURN TO CAMP" : gameOver ? "EXPEDITION LOST" : "A LIFE IS LOST";
            DeathTimer = 3f;
            if (!renewed)
                Say(message + (gameOver ? " No lives left. The level begins again." : " Lives left " + State.lives + "."), true);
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
        Combo = 0;
        potionHealingLeft = 0f;
        if (View.arena && View.arena.Retry)
        {
            View.arena.ReturnExplorer(this);
            Say(View.arena.Shut ? "Your partner is fighting. Use the stone door to rejoin the battle."
                : "You wake outside the hall. Enter when you are ready to face Anubis again.", true);
            return;
        }
        Player.TeleportTo(Checkpoint);
        SafeSpot = Checkpoint;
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
        bool arenaFall = View.arena && View.arena.Fall(this);
        if (arenaFall) View.arena.ReturnExplorer(this, State.health - damage <= 0f);
        else
        {
            Player.TeleportTo(Checkpoint);
            SafeSpot = Checkpoint;
            State.room = "";
            EnterRoom(RoomIdAt(Checkpoint));
        }
        string where = arenaFall ? "outside the hall of Anubis" :
            Checkpoint != View.playerStart ? "beside the shrine of Ra" : "at the threshold";
        string coins = lost > 0 ? " " + lost + " copper lost." : "";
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
        { EnemyKind.Cobra, new[] { "The cobra coils low and spits venom before you can strike.", "Tip: give the cobra space and fire your pistol as its hood opens." } },
        { EnemyKind.Bat, new[] { "The tomb bat shrieks and dives through the torchlight.", "Tip: a bow or the pistol brings it down while it flies." } },
        { EnemyKind.Scorpion, new[] { "The giant scorpion raises its stinging tail behind hard armour.", "Tip: a war axe splits its armoured hide." } },
        { EnemyKind.Wraith, new[] { "A sand wraith! It fades away, and bullets pass straight through it.", "Tip: fire burns it as it reappears. Throw a fire flask." } },
        { EnemyKind.Mikhail, new[] { "Mikhail raises his wine. Watch his throwing arm.", "Step aside when he winds up, or break his throw with a heavy strike." } },
        { EnemyKind.Priest, new[] { "A fire priest hurls burning orbs from the dark.", "Tip: close in and strike with your khopesh." } },
    };
    readonly System.Collections.Generic.HashSet<EnemyKind> met = new System.Collections.Generic.HashSet<EnemyKind>();

    public void OnMummyWakes(Mummy mummy)
    {
        // The guardian has just delivered his own warning and the hall
        // banner. Keep the instruction to take cover visible.
        if (mummy.IsBoss) return;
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
        if (item == "bronze key")
        {
            // Peaceful guards disappear again on Continue. Never mint a second key.
            if (State.Has(item) || guestItems.Contains(item) || QuestItems.Consumed(Level, item, State.flags)
                || QuestItems.Pickup(item)) return;
            position = KeyDropPosition(position);
        }
        GameObject thing = item == "ankh" ? WorldBuilder.PlaceAnkhAt(position, View.root) : WorldBuilder.PlaceItemAt(item, position, View.root, item == "bronze key");
        int id = NetIds.TagDrop(thing);
        Spill(thing, item);
        drops.Add(thing); dropItems.Add(item);      // Version 2.16: saved while it lies on the floor.
        if (Coop.Active) Coop.Send("DROP", item, position.x, position.y, position.z, id);
    }

    // Also repair older drops saved inside a wall. The host sends the resolved position.
    Vector3 KeyDropPosition(Vector3 at)
    {
        // The defeat effect spawns debris at the guard's feet before this
        // check. Ignore transient pieces just as the targeting ray does.
        foreach (var hit in Physics.OverlapBox(at + Vector3.up * .64f, new Vector3(.34f, .54f, .34f),
            Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.attachedRigidbody && !hit.attachedRigidbody.isKinematic) continue;
            if (hit.GetComponentInParent<Mummy>() || hit.GetComponentInParent<PlayerController>() ||
                hit.GetComponentInParent<Interactable>()?.kind == InteractKind.Item) continue;
            Say("The bronze key is waiting at the level entrance.", true);
            return ReturnSpot(0);
        }
        return at;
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
        if (mummy.IsBoss && View.arena && View.arena.Guardian == mummy)
        {
            View.arena.Open();
            SaveSoon();
        }
        State.mummiesDefeated++;
        State.levelKills++;
        Codex.FoeDefeated(State, mummy.kind);
        if (mummy.kind == EnemyKind.Mikhail)
        {
            State.score += 30;
            State.purse += 30;
            Say("Mikhail's last toast    +30 copper",true);
            SaveSoon();
            return;
        }
        if (mummy.Eel != null)
        {
            State.score += 12;
            Say(mummy.Eel.Mate && !mummy.Eel.Mate.IsDead ? "One eel remains." :
                "The pool is still. A seal glimmers beneath the entry ledge.", true);
            SaveSoon();
            return;
        }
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
            Drop("bronze key", mummy.transform.position);
        }
        switch (mummy.kind)
        {
            case EnemyKind.Boss:
                State.score += 200;
                Say(State.level == 6 ? "ANUBIS yields and returns to the dais. The throne awaits you." :
                    "ANUBIS yields and returns to the dais. The way to the stair is open.", true);
                Drop("healing potion", mummy.transform.position + Vector3.left);
                Drop("arrows", mummy.transform.position + Vector3.right);
                break;
            case EnemyKind.Guardian:
                State.score += 40;
                Say(mummy.IsJudge ? "The Stone Judge bows. “You have proved worthy.”" : "The guardian crashes to the floor.", true);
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
        if (Weapons.Get(id).id != id) return;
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
            string slot = PadInput.Active ? Controls.Name("Weapon wheel (hold)") : PlayerController.SlotLabel(State.weapons.IndexOf(weapon));
            Say(isNew ? Weapons.Get(weapon).display + " added. Select with " + slot + "." : "Another " + item + ".", true);
            if (weapon == "khopesh") Sound.Play("sword_draw", 0.8f, 0f);
            if (weapon == "shotgun" && isNew)
            {
                Banner("HIDDEN ARMOURY", "A double-barrelled shotgun from an earlier expedition");
                Say("Its wide blast does twice the pistol's damage." +
                    (Settings.Current.limitedAmmo ? " Find more shells in expedition chests." : ""), true);
            }
            return;
        }
        if (item == "coin chest")
        {
            // Version 2.8: a chest of coins in every hidden chamber, to spend at the trader's stall.
            State.purse += Shop.ChestCoins;
            State.score += Shop.ChestCoins;
            Sound.Play("relic", 0.8f, 0f);
            Say("Coin chest  •  +" + Shop.ChestCoins + " copper  •  Purse " + State.purse, true);
            Banner("HIDDEN TREASURE", "+" + Shop.ChestCoins + " copper for the trader’s stall");
            return;
        }
        if (item.StartsWith("gold coin"))
        {
            State.coins++;
            State.purse += Shop.GoldCoin;
            State.score += 25;
            State.health = Mathf.Min(State.maxHealth, State.health + 12f);
            Sound.Play("relic", 0.7f, 0.05f);
            Say("Gold coin  •  +" + Shop.GoldCoin + " copper  •  Hidden gold " + State.coins + " of " + Secrets.TotalCoins + ". You feel stronger.", true);
            return;
        }
        if (item == "magic armor")
        {
            State.armorFound++;
            State.FitArmour();
            Sound.Play("parry", .65f, .04f);
            Say("Royal armour fitted at 100%. The trader can repair worn or broken scales.", true);
            return;
        }
        if (item == "crystal of thoth")
        {
            State.crystalLevel = State.level;
            RecordNote(CrystalNote(Level), true);
            Sound.Play("relic", 0.8f, 0f);
            Say("The Crystal of Thoth reveals " + Level.word.ToUpperInvariant() + " in your journal. " +
                (CanPreviewNextMap ? PreviewHint() : ""), true);
            return;
        }
        if (item == "golden idol")
        {
            State.idols++;
            State.score += 150;
            State.health = Mathf.Min(State.maxHealth, State.health + 40f);
            Sound.Play("gate_open", 0.6f, 0f);
            Banner("GOLDEN IDOL OF HORUS", "+150 points  •  Restores up to 40 health");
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
                Say("Scarab bombs: " + State.scarabBombs + ". Select it and click to throw: green mist keeps scarabs out of the room or passage where it lands.", true); break;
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
        foreach (Mummy enemy in Mummy.All)
            if (enemy.IsBoss && !enemy.IsDead) return true;
        return false;
    }

    public Mummy HuntingBoss()
    {
        foreach (Mummy enemy in Mummy.All)
            if (enemy.IsBoss && enemy.IsHunting && Player != null && Vector3.Distance(enemy.transform.position, Player.transform.position) < 30f) return enemy;
        return null;
    }

    public static bool IsAutomatedRun() => RunOptions.Automated;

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
        if (CanSave) Profiles.Record(State); // OnApplicationQuit writes once, after pending transfers are settled.
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
