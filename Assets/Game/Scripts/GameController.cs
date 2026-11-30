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
    public float HurtFlash;           // Red screen tint after taking a blow (seconds left).
    public float DeathTimer;          // Counts down while the player is fallen.
    public bool Paused => MenuOpen || JournalOpen || WordPromptOpen || DeathTimer > 0f;

    public struct Message { public string text; public float time; public bool important; }

    const float AnkhHealing = 40f;
    float gateOpenTimer = -1f;
    float advanceTimer = -1f;
    bool warnedAboutFists;

    void Awake()
    {
        Instance = this;
        gameObject.AddComponent<Hud>();
        CaptureTour.StartIfRequested(gameObject);
        PlayTest.StartIfRequested(gameObject);
    }

    void Start() => NewGame();

    public void NewGame()
    {
        State = new GameState();
        // Shuffle the five gods, as each new expedition in the text game does.
        for (int i = State.gods.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (State.gods[i], State.gods[j]) = (State.gods[j], State.gods[i]);
        }
        LoadLevel(1);
    }

    void LoadLevel(int number)
    {
        if (View != null) Destroy(View.root.gameObject);
        Level = LevelLoader.Load(number);
        State.level = number;
        State.flags.Clear();
        State.banked.Clear();
        State.visited.Clear();
        LevelFinished = false;
        gateOpenTimer = -1f;

        SetAtmosphere();
        View = WorldBuilder.Build(Level);
        if (Player == null) Player = PlayerController.Spawn(View.playerStart);
        else Player.TeleportTo(View.playerStart);

        RefreshWorld();
        Sound.StartAmbience(Player.transform);
        Say("LEVEL " + number + ": " + Level.name.ToUpperInvariant(), true);
        Say(Level.objective);
        EnterRoom(Level.rooms[0].id);
    }

    // Darkness, a touch of dust in the air, and no sky.
    static void SetAtmosphere()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.05f, 0.043f, 0.036f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.03f;
        RenderSettings.fogColor = new Color(0.02f, 0.015f, 0.01f);
        RenderSettings.skybox = null;
    }

    void Update()
    {
        UpdateMenus();
        UpdateCursor();
        HurtFlash = Mathf.Max(0f, HurtFlash - Time.deltaTime);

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
    }

    void UpdateMenus()
    {
        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool escape = (keys != null && keys.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);
        if (escape)
        {
            if (WordPromptOpen) WordPromptOpen = false;
            else if (JournalOpen) JournalOpen = false;
            else MenuOpen = !MenuOpen;
        }
        if (WordPromptOpen || MenuOpen || keys == null) return;
        if (keys.jKey.wasPressedThisFrame || keys.tabKey.wasPressedThisFrame) JournalOpen = !JournalOpen;
        if (keys.hKey.wasPressedThisFrame && !JournalOpen) GiveHint();
    }

    void UpdateCursor()
    {
        bool free = MenuOpen || JournalOpen || WordPromptOpen;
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
        }
        HotspotData hotspot = FindHotspot(target.hotspotId);
        if (hotspot == null) return target.label;
        switch (hotspot.kind)
        {
            case "altar": return "Lay relics on the altar";
            case "tablet": return "Read the scribe's tablet";
            case "gate": return State.flags.Contains("word") ? "Ascend through the gate" : "Speak to the gate";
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
            case InteractKind.Hotspot: UseHotspot(target.hotspotId); break;
        }
    }

    void PickUp(Interactable target)
    {
        string item = target.itemName;
        if (State.inventory.Count >= GameState.SatchelSize)
        {
            Say("Your satchel holds eight objects. Lay your relics on the altar first.");
            return;
        }
        State.inventory.Add(item);
        Destroy(target.gameObject);
        Say("Taken: " + item + ".");
        Sound.Play(IsRelic(item) ? "relic" : "pickup", 0.8f, 0f);
        if (item == "lamp") Say("A steady brass lamp. Press L to light it.");
        if (item == "bronze khopesh") Say("A curved bronze sword. Click to strike.");
        if (IsRelic(item)) { Say("A relic of this level. Lay it on the threshold altar.", true); State.score += 10; }
    }

    void UseAnkh(Interactable target)
    {
        if (State.health >= State.maxHealth)
        {
            Say("You are already at full strength. The ankh will wait.");
            return;
        }
        State.health = Mathf.Min(State.maxHealth, State.health + AnkhHealing);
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

        PuzzleData puzzle = NextPuzzle(id);
        if (puzzle == null) { Say("The " + hotspot.label.ToLowerInvariant() + " is already settled."); return; }

        List<string> missing = new List<string>();
        foreach (string item in puzzle.needs) if (!State.Has(item)) missing.Add(item);
        if (missing.Count > 0) { Say("You need to carry: " + string.Join(", ", missing) + ". Press H for a hint."); return; }
        if (!State.FlagsSet(puzzle.requires)) { Say("Something must be prepared first. Press H for a hint."); return; }

        State.flags.Add(puzzle.flag);
        State.score += 25;
        Say(puzzle.response, true);
        Sound.Play("puzzle", 0.7f, 0f);
        if (IsOpeningFlag(puzzle.flag)) Sound.Play("door_grind", 0.7f, 0f);
        RefreshWorld();
    }

    void DepositRelics()
    {
        List<string> laid = new List<string>();
        foreach (string item in State.inventory.ToArray())
            if (IsRelic(item)) { State.inventory.Remove(item); State.banked.Add(item); laid.Add(item); }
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
        if (!State.journal.Contains(clue))
        {
            State.journal.Add(clue);
            Say(clue + " Copied into your journal (press J).");
        }
        else Say(clue);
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
        if (!State.flags.Contains("word")) { WordPromptOpen = true; return; }
        TryAscend();
    }

    // Called by the Hud when the player types an answer at the gate.
    public void SubmitWord(string answer)
    {
        WordPromptOpen = false;
        if (answer.Trim().ToLowerInvariant() == Level.word)
        {
            State.flags.Add("word");
            State.score += 25;
            Say("The ancient word is accepted.", true);
            TryAscend();
        }
        else Say("The gate stays silent. The scribe's riddle holds the answer.");
    }

    void TryAscend()
    {
        List<string> needed = new List<string>();
        int missingRelics = 0;
        foreach (string relic in Level.relics) if (!State.banked.Contains(relic)) missingRelics++;
        if (missingRelics > 0) needed.Add(missingRelics + " more relic" + (missingRelics == 1 ? "" : "s") + " on the threshold altar");
        if (!State.journal.Contains(TabletText(State.level))) needed.Add("the scribe's tablet in your journal");
        if (needed.Count > 0) { Say("The gate requires " + string.Join(" and ", needed) + "."); return; }

        LevelFinished = true;
        State.score += 100;
        gateOpenTimer = 0f;
        Sound.Play("gate_open", 1f, 0f);
        Say("LEVEL " + State.level + " COMPLETE. The gate grinds open onto light.", true);
        advanceTimer = LevelLoader.Load(State.level + 1) != null ? 5f : -1f;
        if (advanceTimer < 0f) Say("You have completed every level built so far. More chambers lie above.", true);
    }

    // Tools stay behind; the lamp and the khopesh travel with the explorer.
    void AdvanceLevel()
    {
        State.inventory.RemoveAll(item => item != "lamp" && item != "bronze khopesh");
        LoadLevel(State.level + 1);
    }

    // Shows banked relics on the altar, lights the gate hollows, and updates doors.
    void RefreshWorld()
    {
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
    }

    // True when a flag opens a passage (so the door-grinding sound fits).
    bool IsOpeningFlag(string flag)
    {
        foreach (ExitData exit in Level.exits) if (exit.requiresFlag == flag) return true;
        return false;
    }

    bool IsRelic(string item) => System.Array.IndexOf(Level.relics, item) >= 0;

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
        else if (FindHotspotKind("gate") == State.room) Say("Hint: Bring all relics to the altar, read the scribe's tablet, then speak the hour when night yields to first light.");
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
        if (DeathTimer > 0f || LevelFinished) return;
        State.health -= amount;
        HurtFlash = 0.4f;
        Sound.Play("player_hurt", 0.7f, 0.1f);
        if (State.health <= 0f)
        {
            State.health = 0f;
            DeathTimer = 3f;
            Sound.Play("death", 0.9f, 0f);
            Say("The Mummy's grip closes. Darkness takes you...", true);
        }
    }

    void Revive()
    {
        State.health = State.maxHealth;
        State.room = "";
        Player.TeleportTo(View.playerStart);
        Say("You wake at the threshold, sand in your mouth. Your satchel is still with you.", true);
        EnterRoom(Level.rooms[0].id);
    }

    public void PlayerFell()
    {
        State.health = Mathf.Max(1f, State.health - 20f);
        State.room = "";
        Player.TeleportTo(View.playerStart);
        Say("You fall into the shaft... and crawl back to the threshold, bruised.", true);
    }

    float lastWakeMessage = -100f;

    public void OnMummyWakes(Mummy mummy)
    {
        if (Time.time - lastWakeMessage < 8f) return; // Avoid repeating the warning.
        lastWakeMessage = Time.time;
        Say("A Mummy lurches toward you!", true);
    }

    public void OnMummyDefeated(Mummy mummy)
    {
        State.mummiesDefeated++;
        State.score += 15;
        Say("The Mummy collapses into dust and linen.", true);
        if (Random.value < 0.35f) WorldBuilder.PlaceAnkhAt(mummy.transform.position, View.root);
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
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
