// Hud.cs
// Draws the on-screen display with Unity's immediate-mode GUI (OnGUI):
// health, relics, inventory, the message log, the crosshair prompt, the
// journal, the gate word prompt and the pause menu.
// Colours follow the original game's gold-on-black look.

using System.Collections.Generic;
using UnityEngine;

public class Hud : MonoBehaviour
{
    static readonly Color Gold = new Color(0.88f, 0.69f, 0.29f);
    static readonly Color Pale = new Color(1f, 0.96f, 0.88f);
    static readonly Color Panel = new Color(0.02f, 0.015f, 0.01f, 0.85f);

    GameController game;
    GUIStyle text, title, small, button, field, center;
    float scale;
    string answer = "";
    bool focusField;

    void Start() => game = GetComponent<GameController>();

    // Version 2.15: the styles are made once for each screen size and kept. OnGUI runs
    // several times a frame, and making fresh styles every time left garbage that the
    // memory cleaner had to collect in the middle of play (a small stutter).
    int styledHeight = -1;
    GUISkin styledSkin;
    readonly Dictionary<(GUIStyle, TextAnchor, int, int), GUIStyle> variants = new Dictionary<(GUIStyle, TextAnchor, int, int), GUIStyle>();
    static readonly Dictionary<GUIStyle, GUIStyle> shadows = new Dictionary<GUIStyle, GUIStyle>();
    static readonly Dictionary<string, string> plainText = new Dictionary<string, string>();
    static readonly GUIContent measured = new GUIContent();

    void MakeStyles()
    {
        if (Screen.height == styledHeight && GUI.skin == styledSkin && text != null) return;
        styledHeight = Screen.height;
        styledSkin = GUI.skin;
        variants.Clear();
        shadows.Clear();
        scale = Mathf.Max(0.75f, Screen.height / 1080f);
        text = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(20 * scale), wordWrap = true, richText = true };
        text.normal.textColor = Pale;
        small = new GUIStyle(text) { fontSize = Mathf.RoundToInt(16 * scale) };
        title = new GUIStyle(text) { fontSize = Mathf.RoundToInt(30 * scale), fontStyle = FontStyle.Bold };
        title.normal.textColor = Gold;
        center = Styled(text, TextAnchor.MiddleCenter);
        button = UiStyle.Button(scale);
        field = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(26 * scale), alignment = TextAnchor.MiddleCenter };
    }

    // A kept copy of a style with another alignment, size (in 1080p pixels, 0 to keep it)
    // or word wrapping. Never change the colour of what this returns: use Tinted.
    GUIStyle Styled(GUIStyle from, TextAnchor alignment, float size = 0f, bool wrap = true) => Variant(from, alignment, size, wrap ? 1 : 0);

    // Like Styled, with the text colour set (a separate copy, coloured on every call).
    GUIStyle Tinted(GUIStyle from, TextAnchor alignment, float size, Color colour)
    {
        GUIStyle style = Variant(from, alignment, size, from.wordWrap ? 3 : 2);
        style.normal.textColor = colour;
        return style;
    }

    GUIStyle Variant(GUIStyle from, TextAnchor alignment, float size, int kind)
    {
        int pixels = size > 0f ? Mathf.RoundToInt(size * scale) : from.fontSize;
        var key = (from, alignment, pixels, kind);
        if (!variants.TryGetValue(key, out GUIStyle style))
        {
            style = new GUIStyle(from) { alignment = alignment, fontSize = pixels, wordWrap = (kind & 1) == 1 };
            variants[key] = style;
        }
        return style;
    }

    // A reused GUIContent for measuring text.
    static GUIContent Content(string words) { measured.text = words; return measured; }

    static void Fill(Rect area, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    static void Frame(Rect area)
    {
        Fill(area, Panel);
        Fill(new Rect(area.x, area.y, area.width, 2), Gold);
        Fill(new Rect(area.x, area.yMax - 2, area.width, 2), Gold);
    }

    static readonly System.Text.RegularExpressions.Regex Tags = new System.Text.RegularExpressions.Regex("</?color[^>]*>");

    // Draws text with a dark outline so it stays readable over bright or busy scenes.
    static void Outlined(Rect area, string content, GUIStyle style)
    {
        if (!shadows.TryGetValue(style, out GUIStyle shadow)) { shadow = new GUIStyle(style); shadows[style] = shadow; }
        shadow.normal.textColor = new Color(0, 0, 0, style.normal.textColor.a * 0.9f);
        string plain = content;
        if (content.IndexOf('<') >= 0 && !plainText.TryGetValue(content, out plain))
        {
            if (plainText.Count > 512) plainText.Clear();       // Texts change (scores, timers): keep the cache small.
            plain = Tags.Replace(content, "");
            plainText[content] = plain;
        }
        // Version 2.15: four diagonal copies instead of eight. Unity's text drawing makes garbage
        // for every copy (about 40 KB a frame for the whole HUD), and the outline looks the same.
        for (int dx = -1; dx <= 1; dx += 2)
            for (int dy = -1; dy <= 1; dy += 2)
                GUI.Label(new Rect(area.x + dx * 1.5f, area.y + dy * 1.5f, area.width, area.height), plain, shadow);
        GUI.Label(area, content, style);
    }

    public static bool Hidden;      // Version 2.10: the HUD is hidden for screenshots (F10).
    float shownPurse = -1000f, lastPurse, gained, gainedAt = -10f;   // Version 2.17: the ticking coin count.

    void OnGUI()
    {
        if (game == null || game.State == null || game.Level == null || IntroFilm.Playing) return;
        if (Hidden && !game.Paused) return;      // F10 or the console's "photo": a clean picture for screenshots.
        MakeStyles();
        GameState state = game.State;

        DrawEnemyBars();
        DrawPopups();
        DrawStatus(state);
        DrawInventory(state);
        DrawMessages();
        DrawVoice();
        DrawCrosshair();
        DrawFeel(state);
        DrawBanner();
        DrawSubtitle();
        // Version 2.16: a quiet note after the game saves something important.
        if (Time.unscaledTime - game.LastSaved < 2f && !game.TitleOpen)
            Outlined(new Rect(Screen.width - 330 * scale, Screen.height - 150 * scale, 300 * scale, 28 * scale), "<color=#E0B04A>Progress saved</color>", Styled(small, TextAnchor.MiddleRight));
        if (game.Combo >= 3)
            Outlined(new Rect(Screen.width / 2f - 200 * scale, Screen.height * 0.62f, 400 * scale, 40 * scale), "<color=#E0B04A><b>Combo x" + game.Combo + "</b></color>",
                Styled(center, TextAnchor.MiddleCenter, 26f));

        // Under water: a blue-green tint and a breath bar.
        if (game.Player != null && game.Player.HeadUnderwater)
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.05f, 0.25f, 0.3f, 0.45f));
            Rect breath = new Rect(Screen.width / 2f - 150 * scale, Screen.height * 0.18f, 300 * scale, 14 * scale);
            Fill(new Rect(breath.x - 2, breath.y - 2, breath.width + 4, breath.height + 4), new Color(0, 0, 0, 0.7f));
            Fill(new Rect(breath.x, breath.y, breath.width * state.breath / 15f, breath.height), state.breath < 4f ? new Color(0.9f, 0.3f, 0.2f) : new Color(0.5f, 0.85f, 1f));
            Outlined(new Rect(breath.x, breath.y - 30 * scale, breath.width, 26 * scale), "Breath", Styled(small, TextAnchor.MiddleCenter));
        }
        if (game.ArmourFlash > 0f) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.3f, 0.7f, 1f, game.ArmourFlash * 0.6f));
        if (game.HurtFlash > 0f) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.6f, 0f, 0f, game.HurtFlash));
        if (game.DeathTimer > 0f)
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.85f));
            Outlined(new Rect(0, Screen.height / 2f - 40 * scale, Screen.width, 80 * scale), "<b>" + (string.IsNullOrEmpty(game.CollapseTitle) ? "YOU BLACK OUT" : game.CollapseTitle) + "</b>", Styled(center, TextAnchor.MiddleCenter, 40f));
        }
        if (game.TitleOpen) { DrawTitle(); return; }
        if (state.won) { DrawVictory(state); return; }
        if (game.LevelFinished && game.LastSummary != null && Time.unscaledTime < game.SummaryUntil && !game.JournalOpen && !game.MenuOpen) DrawSummary(game.LastSummary);
        else if (game.LevelFinished)
            Outlined(new Rect(0, Screen.height * 0.2f, Screen.width, 80 * scale), "<color=#E0B04A><b>LEVEL " + state.level + " COMPLETE</b></color>", Styled(center, TextAnchor.MiddleCenter, 44f));

        if (game.MapOpen) DrawMap(state);
        if (game.JournalOpen) DrawJournal(state);
        if (game.InventoryOpen) DrawInventoryScreen(state);
        if (game.ShopOpen) DrawShop(state);
        if (PartnerTrade.Open) DrawTrade(state);
        if (game.WordPromptOpen) DrawWordPrompt();
        if (game.ChoiceOpen) DrawChoice();
        if (game.MenuOpen) DrawMenu();
    }

    void DrawStatus(GameState state)
    {
        // Top left: level and room.
        RoomData room = game.CurrentRoom;
        Rect left = new Rect(20 * scale, 20 * scale, 520 * scale, 80 * scale);
        Frame(left);
        Outlined(new Rect(left.x + 12 * scale, left.y + 6 * scale, left.width, 40 * scale), "Level " + state.level + " · " + game.Level.name, title);
        Outlined(new Rect(left.x + 12 * scale, left.y + 46 * scale, left.width, 30 * scale), room != null ? room.name : "Passage", text);

        // Top right: health, relics, score, lamp.
        Rect right = new Rect(Screen.width - 360 * scale, 20 * scale, 340 * scale, 160 * scale);
        Frame(right);
        float bar = right.width - 24 * scale;
        Rect health = new Rect(right.x + 12 * scale, right.y + 14 * scale, bar, 22 * scale);
        Fill(health, new Color(0.25f, 0.05f, 0.05f));
        Fill(new Rect(health.x, health.y, bar * state.health / state.maxHealth, health.height), new Color(0.75f, 0.15f, 0.1f));
        Outlined(health, "Health " + Mathf.CeilToInt(state.health), Styled(small, TextAnchor.MiddleCenter));
        Rect stamina = new Rect(right.x + 12 * scale, right.y + 40 * scale, bar, 10 * scale);
        Fill(stamina, new Color(0.12f, 0.12f, 0.05f));
        Fill(new Rect(stamina.x, stamina.y, bar * state.stamina / state.maxStamina, stamina.height), state.stamina < 20f ? new Color(0.8f, 0.4f, 0.1f) : new Color(0.85f, 0.75f, 0.25f));
        right.y += 30 * scale;
        Outlined(new Rect(right.x + 12 * scale, right.y + 44 * scale, bar, 28 * scale), "Relics on altar: " + state.banked.Count + " / " + game.Level.relics.Length, text);
        // Version 2.17: the coin count ticks up to a new total, in bold gold while it climbs,
        // with the amount just found beside it.
        if (Mathf.Abs(state.purse - shownPurse) > 400f || state.purse < shownPurse) shownPurse = state.purse;   // A loaded game or spending: no ticking.
        if (state.purse > shownPurse && Mathf.Abs(state.purse - lastPurse) > 0.5f) { gained = state.purse - shownPurse; gainedAt = Time.unscaledTime; }
        lastPurse = state.purse;
        shownPurse = Mathf.MoveTowards(shownPurse, state.purse, Mathf.Max(12f, (state.purse - shownPurse) * 4f) * Time.unscaledDeltaTime);
        bool ticking = shownPurse < state.purse;
        string coinText = ticking ? "<b>Coins " + Mathf.FloorToInt(shownPurse) + "</b>" : "Coins " + state.purse;
        if (Time.unscaledTime - gainedAt < 1.5f) coinText += "  +" + Mathf.RoundToInt(gained);
        Outlined(new Rect(right.x + 12 * scale, right.y + 70 * scale, bar, 28 * scale), "Score " + state.score + "   Mummies " + state.mummiesDefeated + "   <color=#E0B04A>" + coinText + "</color>", text);
        string lamp = !state.Has("lamp") ? "No lamp" : state.lampOn ? "Lamp lit (L)" : "Lamp dark (L)";
        Outlined(new Rect(right.x + 12 * scale, right.y + 96 * scale, bar, 28 * scale), lamp, small);

        DrawWeapons(state);
        DrawWeaponWheel(state);
        DrawBoss();

        // Bottom right: controls reminder.
        Outlined(new Rect(Screen.width - 1240 * scale, Screen.height - 34 * scale, 1220 * scale, 30 * scale),
            PadInput.Active
            ? PadInput.Label("Attack") + " attack (hold: heavy) · " + PadInput.Label("Block") + " block · " + Controls.Name("Dodge / swim up") + " dodge · " + PadInput.Label("Previous weapon") + "/" + PadInput.Label("Next weapon") + " weapons · D-pad up (hold) wheel · " + Controls.Name("Potion") + " potion · " + Controls.Name("Use") + " use · "
              + Controls.Name("Lamp") + " lamp · " + Controls.Name("Map") + " map · " + PadInput.Label("Menu") + " menu"
            : "Click attack (hold: heavy) · Right click block · " + Controls.Name("Dodge / swim up") + " dodge · 1-0 weapons (" + Controls.Name("Weapon wheel (hold)") + " wheel) · " + Controls.Name("Potion") + " potion · " + Controls.Name("Use") + " use · "
              + Controls.Name("View") + " view · " + Controls.Name("Map") + " map · " + Controls.Name("Lamp") + " lamp · " + Controls.Name("Journal") + " journal · Esc menu",
            Styled(small, TextAnchor.MiddleRight));
    }

    // Weapon slots on the right side, with ammunition and potions.
    void DrawWeapons(GameState state)
    {
        float x = Screen.width - 230 * scale, y = 210 * scale;
        for (int i = 0; i < state.weapons.Count; i++)
        {
            WeaponInfo weapon = Weapons.Get(state.weapons[i]);
            bool current = state.weapons[i] == state.weapon;
            Rect slot = new Rect(x, y + i * 36 * scale, 210 * scale, 32 * scale);
            Fill(slot, current ? new Color(0.35f, 0.25f, 0.05f, 0.85f) : new Color(0, 0, 0, 0.6f));
            if (current) Fill(new Rect(slot.x, slot.y, 4, slot.height), Gold);
            string label = PlayerController.SlotLabel(i) + "  " + weapon.display;
            if (weapon.id == "bow") label += "  (" + state.arrows + ")";
            if (weapon.id == "flask") label += "  (" + state.flasks + ")";
            if (weapon.id == "dynamite") label += "  (" + state.dynamite + ")";
            if (weapon.id == "scarabbomb") label += "  (" + state.scarabBombs + ")";
            Outlined(new Rect(slot.x + 10 * scale, slot.y, slot.width, slot.height), label, Styled(small, TextAnchor.MiddleLeft));
        }
        float below = y + state.weapons.Count * 36 * scale + 6 * scale;
        string extras = (game.LivesMode ? "Lives " + state.lives + "   " : "") + "Potions " + state.potions + "/" + GameController.MaxPotions + " (" + Controls.Name("Potion") + ")" + (state.hasShield ? "   Shield" : "") + (state.armorCharges > 0 ? "\nMagic armour: " + state.armorCharges + " blow" + (state.armorCharges == 1 ? "" : "s") : "")
            + (state.coins + state.idols > 0 ? "\nHidden gold " + state.coins + "/" + Secrets.TotalCoins + (state.idols > 0 ? "  Idols " + state.idols : "") : "");
        Outlined(new Rect(x, below, 220 * scale, 80 * scale), extras, small);
        if (game.Player != null && game.Player.BowDraw > 0f)
        {
            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            Fill(new Rect(cx - 40 * scale, cy + 70 * scale, 80 * scale * game.Player.BowDraw, 6 * scale), Gold);
        }
    }

    // The weapon wheel (held G or middle mouse): every weapon in a ring around the aim,
    // the one pointed at lit in gold, with its name in the middle.
    void DrawWeaponWheel(GameState state)
    {
        PlayerController player = game.Player;
        if (player == null || !player.WheelOpen || state.weapons.Count == 0) return;
        Vector2 centre = new Vector2(Screen.width / 2f, Screen.height / 2f);
        float radius = Mathf.Max(230f, state.weapons.Count * 30f) * scale;     // Wider for many weapons.
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.35f));
        int count = state.weapons.Count;
        for (int i = 0; i < count; i++)
        {
            float angle = (90f - i * 360f / count) * Mathf.Deg2Rad;
            Vector2 at = centre + new Vector2(Mathf.Cos(angle) * radius * 1.3f, -Mathf.Sin(angle) * radius * 0.85f);   // An oval ring: the screen is wide.
            Rect box = new Rect(at.x - 85 * scale, at.y - 30 * scale, 170 * scale, 60 * scale);
            bool lit = i == player.WheelChoice;
            bool held = state.weapons[i] == state.weapon;
            Fill(box, lit ? new Color(0.86f, 0.6f, 0.2f, 0.95f) : new Color(0.05f, 0.035f, 0.02f, 0.85f));
            if (held && !lit) Fill(new Rect(box.x, box.yMax - 4, box.width, 4), Gold);
            WeaponInfo weapon = Weapons.Get(state.weapons[i]);
            string slot = PlayerController.SlotLabel(i);
            GUIStyle look = Tinted(text, TextAnchor.MiddleCenter, 0f, lit ? UiStyle.Ink : Pale);
            GUI.Label(box, (slot != "" ? "<size=" + Mathf.RoundToInt(14 * scale) + ">" + slot + "</size>  " : "") + weapon.display, look);
        }
        string middle = player.WheelChoice >= 0 ? Weapons.Get(state.weapons[player.WheelChoice]).display : PadInput.Active ? "Point the right stick" : "Move the mouse to point";
        Outlined(new Rect(centre.x - 200 * scale, centre.y - 20 * scale, 400 * scale, 40 * scale), middle, Styled(title, TextAnchor.MiddleCenter, 22f, false));
        Outlined(new Rect(centre.x - 200 * scale, centre.y + 20 * scale, 400 * scale, 30 * scale), "Let go to take it up", Styled(small, TextAnchor.MiddleCenter));
    }

    // A health bar across the top while the level's boss is fighting.
    void DrawBoss()
    {
        Mummy boss = game.HuntingBoss();
        if (boss == null) return;
        float width = Screen.width * 0.45f;
        Rect area = new Rect(Screen.width / 2f - width / 2f, 110 * scale, width, 18 * scale);
        Fill(new Rect(area.x - 3, area.y - 3, area.width + 6, area.height + 6), new Color(0, 0, 0, 0.8f));
        Fill(area, new Color(0.2f, 0.05f, 0.05f));
        Fill(new Rect(area.x, area.y, area.width * Mathf.Clamp01(boss.health / boss.maxHealth), area.height), new Color(0.7f, 0.12f, 0.08f));
        Outlined(new Rect(area.x, area.y - 30 * scale, area.width, 28 * scale), boss.DisplayName, Styled(title, TextAnchor.MiddleCenter, 22f));
    }

    void DrawInventory(GameState state)
    {
        float slot = 130 * scale, gap = 8 * scale;
        float total = GameState.SatchelSize * slot + (GameState.SatchelSize - 1) * gap;
        float x = (Screen.width - total) / 2f, y = Screen.height - 110 * scale;
        for (int i = 0; i < GameState.SatchelSize; i++)
        {
            Rect area = new Rect(x + i * (slot + gap), y, slot, 56 * scale);
            Frame(area);
            if (i < state.inventory.Count)
            {
                string item = state.inventory[i];
                bool relic = System.Array.IndexOf(game.Level.relics, item) >= 0;
                string label = relic ? "<color=#E0B04A>" + item + "</color>" : item;
                Outlined(area, label, Styled(small, TextAnchor.MiddleCenter));
            }
        }
    }

    bool choosingDifficulty;
    // Version 2.16: a new expedition first asks the explorer's name.
    bool namingExplorer, focusName;
    string explorerName = "";

    // Opens the title screen at "Who is exploring?", the first step of a new expedition.
    // The expedition being played is saved first, so Back and Continue return to it.
    void StartNaming()
    {
        game.SaveNow();
        game.MenuOpen = false;
        game.TitleOpen = true;
        choosingDifficulty = false;
        namingExplorer = true;
        focusName = false;
        explorerName = Profiles.Current == "Explorer" && !SaveGame.Exists ? "" : Profiles.Current;
    }

    // The spoken line, at the bottom centre while it plays.
    void DrawSubtitle()
    {
        if (!Settings.Current.subtitles || Time.unscaledTime > Voice.SubtitleUntil || string.IsNullOrEmpty(Voice.Subtitle)) return;
        float width = Mathf.Min(Screen.width * 0.7f, 1100 * scale);
        GUIStyle style = Styled(text, TextAnchor.MiddleCenter, 24f);
        string line = "<color=#9FD8FF>" + Voice.Speaker + ":</color>  " + Voice.Subtitle;
        float height = style.CalcHeight(Content(line), width - 40 * scale) + 20 * scale;
        Rect area = new Rect((Screen.width - width) / 2f, Screen.height * 0.66f - height / 2f, width, height);   // Above the message log.
        Fill(area, new Color(0, 0, 0, 0.65f));
        Outlined(new Rect(area.x + 20 * scale, area.y, area.width - 40 * scale, area.height), line, style);
    }

    // A large title in the middle of the screen for an important find.
    void DrawBanner()
    {
        float age = Time.unscaledTime - game.BannerTime;
        if (age > 3.2f || string.IsNullOrEmpty(game.BannerText)) return;
        float alpha = age < 0.3f ? age / 0.3f : age > 2.5f ? 1f - (age - 2.5f) / 0.7f : 1f;
        float grow = 1f + 0.08f * Mathf.Clamp01(1f - age * 2f);
        Color gold = new Color(0.88f, 0.69f, 0.29f, alpha);
        GUIStyle style = Tinted(center, TextAnchor.MiddleCenter, 46f * grow, gold);
        Rect band = new Rect(0, Screen.height * 0.24f, Screen.width, 90 * scale);
        Fill(new Rect(Screen.width * 0.25f, band.y + 8 * scale, Screen.width * 0.5f, band.height - 16 * scale), new Color(0, 0, 0, 0.45f * alpha));
        Fill(new Rect(Screen.width * 0.3f, band.y + 6 * scale, Screen.width * 0.4f, 2), gold);
        Fill(new Rect(Screen.width * 0.3f, band.yMax - 8 * scale, Screen.width * 0.4f, 2), gold);
        Outlined(band, "<b>" + game.BannerText.ToUpperInvariant() + "</b>", style);
        if (!string.IsNullOrEmpty(game.BannerSub))
        {
            Fill(new Rect(Screen.width * 0.3f, band.yMax, Screen.width * 0.4f, 40 * scale), new Color(0, 0, 0, 0.45f * alpha));
            GUIStyle under = Tinted(center, TextAnchor.MiddleCenter, 24f, new Color(1f, 0.95f, 0.85f, alpha));
            Outlined(new Rect(0, band.yMax, Screen.width, 40 * scale), game.BannerSub, under);
        }
    }

    // Health bars over wounded or hunting enemies nearby.
    void DrawEnemyBars()
    {
        Camera view = Camera.main;
        if (view == null || game.Player == null) return;
        foreach (Mummy enemy in Mummy.All)
        {
            if (enemy == null || enemy.IsDead || (!enemy.IsHunting && enemy.health >= enemy.maxHealth)) continue;
            Vector3 top = enemy.transform.position + Vector3.up * (enemy.Flying ? 2.2f : enemy.Height + 0.35f);
            if (Vector3.Distance(top, view.transform.position) > 22f) continue;
            Vector3 screen = view.WorldToScreenPoint(top);
            if (screen.z < 0.5f) continue;
            if (Physics.Linecast(view.transform.position, top, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Mummy>() != enemy) continue;
            float width = (enemy.IsBoss ? 160f : 70f) * scale, height = 7f * scale;
            Rect bar = new Rect(screen.x - width / 2f, Screen.height - screen.y - height, width, height);
            float share = Mathf.Clamp01(enemy.health / enemy.maxHealth);
            Fill(new Rect(bar.x - 1, bar.y - 1, bar.width + 2, bar.height + 2), new Color(0, 0, 0, 0.75f));
            Fill(new Rect(bar.x, bar.y, bar.width * share, bar.height), Color.Lerp(new Color(0.85f, 0.15f, 0.1f), new Color(0.9f, 0.75f, 0.2f), share));
        }
    }

    // Damage numbers rise and fade over the enemy that was hit.
    void DrawPopups()
    {
        Camera view = Camera.main;
        if (view == null) return;
        if (!Settings.Current.damageNumbers) { Popups.Active.Clear(); return; }
        for (int i = Popups.Active.Count - 1; i >= 0; i--)
        {
            Popups.Popup popup = Popups.Active[i];
            float age = Time.time - popup.time;
            if (age > 1.1f) { Popups.Active.RemoveAt(i); continue; }
            Vector3 screen = view.WorldToScreenPoint(popup.position + Vector3.up * age * 0.8f);
            if (screen.z < 0.3f) continue;
            GUIStyle style = Tinted(center, TextAnchor.MiddleCenter, 22f, new Color(popup.colour.r, popup.colour.g, popup.colour.b, 1f - age / 1.1f));
            Outlined(new Rect(screen.x - 120 * scale, Screen.height - screen.y - 16 * scale, 240 * scale, 32 * scale), "<b>" + popup.text + "</b>", style);
        }
    }

    void DrawMessages()
    {
        float y = Screen.height - 150 * scale;
        int shown = 0;
        for (int i = game.Messages.Count - 1; i >= 0 && shown < 4; i--, shown++)
        {
            GameController.Message message = game.Messages[i];
            float age = Time.time - message.time;
            float alpha = Mathf.Clamp01(1f - (age - 9f) / 3f);
            if (alpha <= 0f) break;
            Color color = message.important ? Gold : Pale;
            color.a = alpha;
            GUIStyle style = Tinted(small, small.alignment, 0f, color);
            float height = style.CalcHeight(Content(message.text), 620 * scale);
            y -= height + 4 * scale;
            Fill(new Rect(14 * scale, y - 2 * scale, 640 * scale, height + 4 * scale), new Color(0, 0, 0, 0.8f * alpha));
            Outlined(new Rect(24 * scale, y, 620 * scale, height), message.text, style);
        }
    }

    // Version 2.14: who is talking in co-op voice chat, under the level name.
    void DrawVoice()
    {
        if (!Coop.Active) return;
        float y = 108 * scale;
        void Chip(string label, Color dot)
        {
            GUIStyle style = small;
            float width = style.CalcSize(Content(label)).x + 44 * scale;
            Rect area = new Rect(20 * scale, y, width, 30 * scale);
            Fill(area, new Color(0, 0, 0, 0.75f));
            Fill(new Rect(area.x + 10 * scale, area.y + 9 * scale, 12 * scale, 12 * scale), dot);
            Outlined(new Rect(area.x + 32 * scale, area.y + 4 * scale, width, 24 * scale), label, style);
            y += 36 * scale;
        }
        if (VoiceChat.Transmitting) Chip("You are talking", new Color(0.35f, 0.9f, 0.4f));
        else if (VoiceChat.VoiceAllowed && Settings.Current.voiceMode == 0 && Controls.Held("Push to talk") && !VoiceChat.PartnerVoice)
            Chip(Coop.PartnerName + " has voice chat off", new Color(0.6f, 0.6f, 0.6f));
        if (VoiceChat.PartnerSpeaking) Chip(Coop.PartnerName + " is talking", new Color(0.4f, 0.75f, 1f));
        if (!string.IsNullOrEmpty(VoiceChat.MicProblem) && VoiceChat.VoiceAllowed) Chip(VoiceChat.MicProblem, new Color(0.95f, 0.6f, 0.2f));
    }

    public static readonly string[] CrosshairColourNames = { "White", "Gold", "Green", "Cyan", "Magenta" };
    static readonly Color[] CrosshairColours = { Color.white, new Color(1f, 0.8f, 0.3f), new Color(0.3f, 1f, 0.4f), new Color(0.3f, 0.95f, 1f), new Color(1f, 0.35f, 0.95f) };

    // Version 2.4.1: a larger aiming dot, in a bright colour with a black outline, so it
    // shows against any wall, dark or lit. Size and colour are in Settings > Gameplay.
    void DrawAimDot(float cx, float cy)
    {
        SettingsData s = Settings.Current;
        float dot = Mathf.Round(new[] { 6f, 9f, 13f }[Mathf.Clamp(s.crosshairSize, 0, 2)] * Mathf.Max(1f, scale));
        float edge = Mathf.Max(2f, Mathf.Round(dot / 3f));
        Color colour = CrosshairColours[Mathf.Clamp(s.crosshairColour, 0, CrosshairColours.Length - 1)];
        Fill(new Rect(cx - dot / 2f - edge, cy - dot / 2f - edge, dot + edge * 2f, dot + edge * 2f), new Color(0f, 0f, 0f, 0.85f));
        Fill(new Rect(cx - dot / 2f, cy - dot / 2f, dot, dot), colour);
        // Four short ticks around the dot, also outlined, help find it at a glance.
        float gap = dot * 1.4f, tick = dot * 1.1f, width = Mathf.Max(2f, Mathf.Round(dot / 3f));
        foreach (Vector2 d in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
        {
            Vector2 start = new Vector2(cx, cy) + d * gap;
            Rect r = d.x != 0 ? new Rect(d.x > 0 ? start.x : start.x - tick, start.y - width / 2f, tick, width)
                              : new Rect(start.x - width / 2f, d.y > 0 ? start.y : start.y - tick, width, tick);
            Fill(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0f, 0f, 0f, 0.85f));
            Fill(r, colour);
        }
    }

    // Version 2.17 (Feel.cs): the hit marker, multi-kill and combo callouts, the low-health
    // pulse and the potion glow.
    void DrawFeel(GameState state)
    {
        Vector2 middle = new Vector2(Screen.width / 2f, Screen.height / 2f);
        float age = Time.unscaledTime - Feel.HitTime;
        if (age < 0.25f && !game.Paused)
        {
            // Four short strokes in an X around the centre dot.
            Color colour = Feel.HitKilled ? new Color(1f, 0.25f, 0.2f, 1f - age / 0.25f) : new Color(1f, 1f, 1f, 1f - age / 0.25f);
            float gap = (Feel.HitKilled ? 11f : 9f) * scale, length = (Feel.HitKilled ? 11f : 8f) * scale, width = 2.5f * scale;
            for (int i = 0; i < 4; i++)
            {
                Matrix4x4 saved = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f + 90f * i, middle);
                Fill(new Rect(middle.x + gap, middle.y - width / 2f, length, width), colour);
                GUI.matrix = saved;
            }
        }
        float callout = Time.unscaledTime - Feel.CalloutTime;
        if (callout < 1.6f && !string.IsNullOrEmpty(Feel.Callout))
        {
            float grow = 1f + 0.25f * Mathf.Clamp01(1f - callout / 0.15f);
            Outlined(new Rect(0, Screen.height * 0.67f, Screen.width, 50 * scale), "<color=#F2C25A><b>" + Feel.Callout + "</b></color>", Styled(center, TextAnchor.MiddleCenter, 30f * grow));
        }
        float low = Feel.LowHealth(state);
        if (low > 0f) Edges(new Color(0.7f, 0f, 0f, 0.45f * low));
        float heal = Time.unscaledTime - Feel.HealTime;
        if (game.PotionWorking || heal < 0.4f) Edges(new Color(0.3f, 0.9f, 0.4f, 0.18f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f)));
    }

    // A soft band of colour around the edges of the screen.
    void Edges(Color colour)
    {
        float band = 60f * scale;
        for (int i = 0; i < 3; i++)
        {
            Color layer = new Color(colour.r, colour.g, colour.b, colour.a * (1f - i / 3f));
            float inset = i * band / 3f, thick = band / 3f;
            Fill(new Rect(inset, inset, Screen.width - inset * 2f, thick), layer);
            Fill(new Rect(inset, Screen.height - inset - thick, Screen.width - inset * 2f, thick), layer);
            Fill(new Rect(inset, inset + thick, thick, Screen.height - inset * 2f - thick * 2f), layer);
            Fill(new Rect(Screen.width - inset - thick, inset + thick, thick, Screen.height - inset * 2f - thick * 2f), layer);
        }
    }

    void DrawCrosshair()
    {
        if (game.Paused) return;
        float cx = Screen.width / 2f, cy = Screen.height / 2f;
        DrawAimDot(cx, cy);
        Interactable target = game.Player != null ? game.Player.Target : null;
        if (target == null) return;
        string prompt = "[" + Controls.Name("Use") + "]  " + game.PromptFor(target);
        Vector2 size = center.CalcSize(Content(prompt));
        Fill(new Rect(cx - size.x / 2f - 14 * scale, cy + 26 * scale, size.x + 28 * scale, 36 * scale), new Color(0, 0, 0, 0.8f));
        // A gold ring around the dot shows something is in reach.
        float ring = Mathf.Round(new[] { 26f, 34f, 46f }[Mathf.Clamp(Settings.Current.crosshairSize, 0, 2)] * Mathf.Max(1f, scale)) + 12f;
        Fill(new Rect(cx - ring / 2f, cy - ring / 2f, ring, 2), Gold); Fill(new Rect(cx - ring / 2f, cy + ring / 2f - 2, ring, 2), Gold);
        Fill(new Rect(cx - ring / 2f, cy - ring / 2f, 2, ring), Gold); Fill(new Rect(cx + ring / 2f - 2, cy - ring / 2f, 2, ring), Gold);
        Outlined(new Rect(cx - 400 * scale, cy + 24 * scale, 800 * scale, 40 * scale), "<color=#E0B04A>" + prompt + "</color>", center);
    }

    // The map (M): rooms you have entered, the path you have walked, and where you are now.
    void DrawMap(GameState state)
    {
        float size = Mathf.Min(Screen.width, Screen.height) * 0.78f;
        Rect area = new Rect(Screen.width / 2f - size / 2f, Screen.height / 2f - size / 2f, size, size);
        Frame(area);
        Fill(area, new Color(0.05f, 0.035f, 0.02f, 0.6f));
        Outlined(new Rect(area.x, area.y + 6 * scale, area.width, 34 * scale), "Map of " + game.Level.name + "   (M to close)", Styled(title, TextAnchor.MiddleCenter, 22f));

        // The level's extent in the world, padded a little.
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (RoomData room in game.Level.rooms)
        {
            Vector3 c = WorldBuilder.Center(room);
            minX = Mathf.Min(minX, c.x - room.width); maxX = Mathf.Max(maxX, c.x + room.width);
            minZ = Mathf.Min(minZ, c.z - room.depth); maxZ = Mathf.Max(maxZ, c.z + room.depth);
        }
        if (DevConsole.FullMap)
            foreach (Bounds place in Underworld.Areas)
            {
                minX = Mathf.Min(minX, place.min.x - 4f); maxX = Mathf.Max(maxX, place.max.x + 4f);
                minZ = Mathf.Min(minZ, place.min.z - 4f); maxZ = Mathf.Max(maxZ, place.max.z + 4f);
            }
        float span = Mathf.Max(maxX - minX, maxZ - minZ);
        Rect inner = new Rect(area.x + 30 * scale, area.y + 50 * scale, area.width - 60 * scale, area.height - 80 * scale);
        float unit = Mathf.Min(inner.width, inner.height) / span;
        float midX = (minX + maxX) / 2f, midZ = (minZ + maxZ) / 2f;
        Vector2 ToMap(Vector3 world) => new Vector2(inner.center.x + (world.x - midX) * unit, inner.center.y - (world.z - midZ) * unit);

        // The golden idol's vision shows every room of this level, once.
        bool vision = state.peekLevel == state.level && !state.peekUsed;
        if (vision && !DevConsole.FullMap) Outlined(new Rect(area.x, area.y + 34 * scale, area.width, 26 * scale), "The idol's vision reveals every chamber. It fades when you close the map.", Styled(small, TextAnchor.MiddleCenter));

        // Visited rooms.
        foreach (RoomData room in game.Level.rooms)
        {
            if (!state.visited.Contains(room.id) && !vision && !DevConsole.FullMap) continue;
            Vector2 c = ToMap(WorldBuilder.Center(room));
            Rect box = new Rect(c.x - room.width * unit / 2f, c.y - room.depth * unit / 2f, room.width * unit, room.depth * unit);
            Fill(box, room.id == state.room ? new Color(0.45f, 0.32f, 0.1f, 0.9f) : new Color(0.3f, 0.22f, 0.12f, 0.85f));
            Fill(new Rect(box.x, box.y, box.width, 2), Gold); Fill(new Rect(box.x, box.yMax - 2, box.width, 2), Gold);
            Fill(new Rect(box.x, box.y, 2, box.height), Gold); Fill(new Rect(box.xMax - 2, box.y, 2, box.height), Gold);
            Outlined(box, room.name, Styled(small, TextAnchor.MiddleCenter));
        }

        if (DevConsole.FullMap) DrawSecrets(ToMap, unit);

        // The path walked (corridors appear as you explore them).
        Color trail = new Color(0.9f, 0.75f, 0.4f, 0.8f);
        foreach (Vector3 point in game.Trail)
        {
            Vector2 p = ToMap(point);
            Fill(new Rect(p.x - 1.5f, p.y - 1.5f, 3, 3), trail);
        }

        // You are here: a bright marker with a pointer showing which way you face.
        if (game.Player != null)
        {
            Vector2 p = ToMap(game.Player.transform.position);
            float yaw = game.Player.transform.eulerAngles.y;
            Matrix4x4 saved = GUI.matrix;
            GUIUtility.RotateAroundPivot(yaw, p);
            Fill(new Rect(p.x - 2, p.y - 14 * scale, 4, 14 * scale), new Color(1f, 0.3f, 0.2f));
            GUI.matrix = saved;
            Fill(new Rect(p.x - 6, p.y - 6, 12, 12), new Color(1f, 0.3f, 0.2f));
            Outlined(new Rect(p.x + 10, p.y - 12, 120 * scale, 24), "You", small);
        }
        Outlined(new Rect(area.x, area.yMax - 30 * scale, area.width, 26 * scale), "N ↑", Styled(small, TextAnchor.MiddleCenter));
    }

    // Developer full map: secret chambers, dungeons and grottos, treasure, items and enemies.
    void DrawSecrets(System.Func<Vector3, Vector2> toMap, float unit)
    {
        Color secret = new Color(0.55f, 0.3f, 0.75f, 0.75f);
        List<Bounds> places = new List<Bounds>(Secrets.Chambers);
        places.AddRange(Underworld.Areas);
        foreach (Bounds place in places)
        {
            Vector2 c = toMap(place.center);
            Fill(new Rect(c.x - place.size.x * unit / 2f, c.y - place.size.z * unit / 2f, place.size.x * unit, place.size.z * unit), secret);
        }
        // Passages, as faint squares.
        Color passage = new Color(0.6f, 0.5f, 0.35f, 0.35f);
        foreach (Route route in Layout.Routes)
        {
            foreach (var cell in route.floor.Keys)
            {
                Vector2 p = toMap(new Vector3(cell.x + 0.5f, 0, cell.y + 0.5f));
                Fill(new Rect(p.x - unit / 2f, p.y - unit / 2f, unit + 0.5f, unit + 0.5f), passage);
            }
            if (route.straight)
            {
                Vector2 a = toMap(route.straightStart), b = toMap(route.straightEnd);
                Fill(new Rect(Mathf.Min(a.x, b.x) - unit * 1.5f, Mathf.Min(a.y, b.y) - unit * 1.5f, Mathf.Abs(a.x - b.x) + unit * 3f, Mathf.Abs(a.y - b.y) + unit * 3f), passage);
            }
        }
        foreach (Interactable thing in FindObjectsByType<Interactable>())
        {
            if (thing.kind != InteractKind.Item && thing.kind != InteractKind.Ankh) continue;
            string item = thing.itemName ?? "";
            bool treasure = item.StartsWith("gold coin") || item == "golden idol" || item == "magic armor" || item == "crystal of thoth";
            Vector2 p = toMap(thing.transform.position);
            Fill(new Rect(p.x - 4, p.y - 4, 8, 8), treasure ? new Color(1f, 0.82f, 0.2f) : new Color(0.4f, 0.8f, 1f));
        }
        foreach (Mummy enemy in FindObjectsByType<Mummy>())
        {
            if (enemy.health <= 0f) continue;
            Vector2 p = toMap(enemy.transform.position);
            Fill(new Rect(p.x - 4, p.y - 4, 8, 8), new Color(0.95f, 0.2f, 0.15f));
        }
    }

    // The inventory (I): the satchel, weapons and supplies, and the treasures collected.
    void DrawInventoryScreen(GameState state)
    {
        Rect area = new Rect(Screen.width * 0.12f, Screen.height * 0.1f, Screen.width * 0.76f, Screen.height * 0.76f);
        Frame(area);
        Fill(area, new Color(0, 0, 0, 0.85f));
        Outlined(new Rect(area.x, area.y + 12 * scale, area.width, 44 * scale), "INVENTORY", Styled(title, TextAnchor.MiddleCenter));
        float column = (area.width - 80 * scale) / 3f;
        float top = area.y + 70 * scale;

        // Satchel.
        GUILayout.BeginArea(new Rect(area.x + 20 * scale, top, column, area.height - 120 * scale));
        GUILayout.Label("<color=#E0B04A>Satchel</color>  (" + state.inventory.Count + " of " + GameState.SatchelSize + ")", text);
        if (state.inventory.Count == 0) GUILayout.Label("Empty.", small);
        foreach (string item in state.inventory) GUILayout.Label("•  " + WorldBuilder.Capitalise(item), small);
        GUILayout.Space(14 * scale);
        GUILayout.Label("<color=#E0B04A>Relics on the altar</color>", text);
        GUILayout.Label(state.banked.Count == 0 ? "None yet." : string.Join(", ", state.banked), small);
        GUILayout.EndArea();

        // Weapons and supplies.
        GUILayout.BeginArea(new Rect(area.x + 40 * scale + column, top, column, area.height - 120 * scale));
        GUILayout.Label("<color=#E0B04A>Weapons</color>", text);
        for (int i = 0; i < state.weapons.Count; i++) GUILayout.Label((i + 1) + "  " + Weapons.Get(state.weapons[i]).display + (state.weapons[i] == state.weapon ? "  (in hand)" : ""), small);
        GUILayout.Space(14 * scale);
        GUILayout.Label("<color=#E0B04A>Supplies</color>", text);
        GUILayout.Label("Healing potions: " + state.potions, small);
        if (state.weapons.Contains("bow")) GUILayout.Label("Arrows: " + state.arrows, small);
        if (state.flasks > 0) GUILayout.Label("Fire flasks: " + state.flasks, small);
        if (state.hasShield) GUILayout.Label("Shield", small);
        if (state.armorCharges > 0) GUILayout.Label("Magic armour: " + state.armorCharges + " blows", small);
        GUILayout.Label("Lamp: " + (state.Has("lamp") ? (state.lampOn ? "lit" : "unlit") : "not found yet"), small);
        GUILayout.Space(14 * scale);
        GUILayout.Label("<color=#E0B04A>Hidden gold</color>", text);
        GUILayout.Label("Gold coins: " + state.coins + " of " + Secrets.TotalCoins + "    Golden idols: " + state.idols, small);
        GUILayout.Space(14 * scale);
        GUILayout.Label("<color=#E0B04A>Purse</color>", text);
        GUILayout.Label(state.purse + " coins to spend at the trader's stall in the camp", small);
        GUILayout.EndArea();

        // Treasures from the jars, grouped, with what each one is.
        GUILayout.BeginArea(new Rect(area.x + 60 * scale + column * 2, top, column, area.height - 120 * scale));
        GUILayout.Label("<color=#E0B04A>Treasures</color>  (worth " + Collectibles.TotalValue(state) + ")", text);
        if (state.treasures.Count == 0) GUILayout.Label("Break clay jars: some hold deben, amulets and other treasures.", small);
        inventoryScroll = GUILayout.BeginScrollView(inventoryScroll);
        foreach (CollectibleInfo info in Collectibles.All)
        {
            int count = state.treasures.FindAll(t => t == info.name).Count;
            if (count == 0) continue;
            GUILayout.Label((count > 1 ? count + " x " : "") + WorldBuilder.Capitalise(info.name) + "  <color=#E0B04A>" + info.value * count + "</color>", text);
            GUILayout.Label(info.about, small);
            GUILayout.Space(6 * scale);
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();

        Outlined(new Rect(area.x, area.yMax - 40 * scale, area.width, 30 * scale), "Press " + Controls.Name("Inventory") + " or " + (PadInput.Active ? PadInput.Label("Back to game") : "Esc") + " to close.", Styled(small, TextAnchor.MiddleCenter));
    }

    Vector2 inventoryScroll;

    // Version 2.8: the trader's stall. One row for each item: its number key, name, what
    // one hit does, a line about it, its price and a Buy button (or why it cannot be bought).
    void DrawShop(GameState state)
    {
        Rect area = new Rect(Screen.width * 0.14f, Screen.height * 0.08f, Screen.width * 0.72f, Screen.height * 0.82f);
        Frame(area);
        Fill(area, new Color(0, 0, 0, 0.88f));
        Outlined(new Rect(area.x, area.y + 12 * scale, area.width, 44 * scale), "THE TRADER'S STALL", Styled(title, TextAnchor.MiddleCenter));
        Outlined(new Rect(area.x, area.y + 56 * scale, area.width, 30 * scale), "Your purse: <color=#E0B04A><b>" + state.purse + " coins</b></color>", Styled(text, TextAnchor.MiddleCenter));
        float rowHeight = (area.height - 150 * scale) / Shop.Goods.Length;
        for (int i = 0; i < Shop.Goods.Length; i++)
        {
            ShopItem item = Shop.Goods[i];
            Rect row = new Rect(area.x + 24 * scale, area.y + 96 * scale + i * rowHeight, area.width - 48 * scale, rowHeight - 4 * scale);
            if (i % 2 == 0) Fill(row, new Color(1f, 0.85f, 0.5f, 0.05f));
            string why = Shop.Unavailable(state, item);
            GUI.Label(new Rect(row.x + 8 * scale, row.y + 2 * scale, row.width * 0.6f, rowHeight * 0.5f),
                      (i + 1) + "   <b>" + item.display + "</b>   <color=#E0B04A>" + Shop.HitText(game, item.id) + "</color>", text);
            GUI.Label(new Rect(row.x + 40 * scale, row.y + rowHeight * 0.48f, row.width * 0.62f, rowHeight * 0.5f), item.about, small);
            GUI.Label(new Rect(row.xMax - 300 * scale, row.y, 130 * scale, row.height), "<color=#E0B04A><b>" + item.price + "</b></color> coins", Styled(text, TextAnchor.MiddleRight));
            Rect buy = new Rect(row.xMax - 150 * scale, row.y + (row.height - 40 * scale) / 2f, 150 * scale, 40 * scale);
            if (why == "") { if (UiStyle.Button(buy, "Buy", button)) Shop.Buy(game, item.id); }
            else GUI.Label(buy, "<color=#9A8F80>" + why + "</color>", Styled(small, TextAnchor.MiddleCenter));
        }
        Outlined(new Rect(area.x, area.yMax - 44 * scale, area.width, 30 * scale),
                 "Coins: copper deben 1, silver deben 3, gold coin 10, a chest in each hidden chamber 60.   " + (PadInput.Active ? "A to buy.   " + PadInput.Label("Back to game") + " to leave." : "Number keys or click to buy.   " + Controls.Name("Use") + " or Esc to leave."),
                 Styled(small, TextAnchor.MiddleCenter));
    }

    // Version 2.12: the co-op trade screen (PartnerTrade.cs). Requests at the top, then what
    // you can give on the left and what your partner carries on the right.
    void DrawTrade(GameState state)
    {
        Rect area = new Rect(Screen.width * 0.14f, Screen.height * 0.08f, Screen.width * 0.72f, Screen.height * 0.82f);
        Frame(area);
        Fill(area, new Color(0, 0, 0, 0.88f));
        string partner = Coop.PartnerName.Length > 0 ? Coop.PartnerName : "your partner";
        Outlined(new Rect(area.x, area.y + 12 * scale, area.width, 44 * scale), "TRADE WITH " + partner.ToUpperInvariant(), Styled(title, TextAnchor.MiddleCenter));
        Outlined(new Rect(area.x, area.y + 56 * scale, area.width, 30 * scale), PartnerTrade.Status, Styled(text, TextAnchor.MiddleCenter));
        float row = 38 * scale;
        float y = area.y + 96 * scale;
        // Requests from the partner: give it or keep it.
        foreach (PartnerTrade.Request request in new List<PartnerTrade.Request>(PartnerTrade.Asked))
        {
            Rect line = new Rect(area.x + 24 * scale, y, area.width - 48 * scale, row - 4 * scale);
            Fill(line, new Color(1f, 0.85f, 0.5f, 0.1f));
            int have = PartnerTrade.Have(state, request.key);
            string ask = partner + " asks for <color=#E0B04A><b>" + PartnerTrade.Amount(request.key, request.amount) + "</b></color>"
                       + (PartnerTrade.Counted(request.key) ? "  (you have " + have + ")" : "");
            GUI.Label(new Rect(line.x + 8 * scale, line.y, line.width - 330 * scale, line.height), ask, text);
            int give = Mathf.Min(request.amount, have);
            string giveLabel = PartnerTrade.Counted(request.key) && give < request.amount ? "Give " + give : "Give it";
            if (have > 0 && UiStyle.Button(new Rect(line.xMax - 320 * scale, line.y, 150 * scale, line.height), giveLabel, button)) PartnerTrade.Give(game, request.key, give);
            if (UiStyle.Button(new Rect(line.xMax - 160 * scale, line.y, 150 * scale, line.height), "Keep it", button)) PartnerTrade.Refuse(request);
            y += row;
        }
        if (PartnerTrade.Asked.Count > 0) y += 10 * scale;
        float half = (area.width - 72 * scale) / 2f;
        float left = area.x + 24 * scale, right = left + half + 24 * scale;
        Outlined(new Rect(left, y, half, 30 * scale), "<color=#E0B04A><b>Give</b></color>", text);
        Outlined(new Rect(right, y, half, 30 * scale), "<color=#E0B04A><b>Ask " + partner + " for</b></color>", text);
        y += 34 * scale;
        float bottom = area.yMax - 60 * scale - (PartnerTrade.PickKey != "" ? 56 * scale : 0f);
        int fits = Mathf.Max(1, Mathf.FloorToInt((bottom - y) / row));
        List<string> mine = PartnerTrade.Offer(state);
        if (mine.Count == 0) GUI.Label(new Rect(left, y, half, row), "You carry nothing to give.", small);
        int pick = TradeList(mine, left, y, half, row, fits, key => PartnerTrade.Have(state, key));
        if (pick >= 0) PartnerTrade.Choose(game, mine[pick], false);
        if (PartnerTrade.PartnerHas.Count == 0) GUI.Label(new Rect(right, y, half, row), PartnerTrade.Status.StartsWith("Asking") ? "" : partner + " carries nothing to give.", small);
        pick = TradeList(PartnerTrade.PartnerHas, right, y, half, row, fits, key => PartnerTrade.PartnerCount.TryGetValue(key, out int n) ? n : 1);
        if (pick >= 0) PartnerTrade.Choose(game, PartnerTrade.PartnerHas[pick], true);
        if (PartnerTrade.PickKey != "") DrawTradePicker(new Rect(area.x + 24 * scale, bottom + 6 * scale, area.width - 48 * scale, 46 * scale), partner);
        Outlined(new Rect(area.x, area.yMax - 44 * scale, area.width, 30 * scale),
                 "Giving hands it over at once. Asking sends a request: " + partner + " chooses to give or keep.   " + (PadInput.Active ? PadInput.Label("Back to game") + " to close." : Controls.Name("Use") + " or Esc to close."),
                 Styled(small, TextAnchor.MiddleCenter));
    }

    // One side of the trade screen: a column of buttons, or two narrower columns when the
    // list is long. Returns the number of the button pressed, or -1.
    // The "how many?" picker under the lists, for coins, arrows, potions, flasks and dynamite.
    // Buttons step the number; the arrow keys step it too, and Enter confirms.
    void DrawTradePicker(Rect band, string partner)
    {
        Fill(band, new Color(1f, 0.85f, 0.5f, 0.12f));
        string key = PartnerTrade.PickKey;
        string question = (PartnerTrade.PickAsking ? "Ask " + partner + " for how many " : "Give how many ") + PartnerTrade.Label(key).ToLowerInvariant() + "?";
        float w = 70 * scale, h = band.height - 8 * scale, by = band.y + 4 * scale;
        GUI.Label(new Rect(band.x + 8 * scale, band.y, band.width * 0.3f, band.height), question, text);
        float x = band.x + band.width * 0.3f;
        if (UiStyle.Button(new Rect(x, by, w, h), "-10", button)) PartnerTrade.Nudge(-10);
        if (UiStyle.Button(new Rect(x + w + 4 * scale, by, w, h), "-1", button)) PartnerTrade.Nudge(-1);
        Outlined(new Rect(x + 2 * (w + 4 * scale), band.y, 150 * scale, band.height), "<b>" + PartnerTrade.PickAmount + "</b> of " + PartnerTrade.PickMax, Styled(text, TextAnchor.MiddleCenter));
        x += 2 * (w + 4 * scale) + 154 * scale;
        if (UiStyle.Button(new Rect(x, by, w, h), "+1", button)) PartnerTrade.Nudge(1);
        if (UiStyle.Button(new Rect(x + w + 4 * scale, by, w, h), "+10", button)) PartnerTrade.Nudge(10);
        if (UiStyle.Button(new Rect(x + 2 * (w + 4 * scale), by, w, h), "All", button)) PartnerTrade.Nudge(PartnerTrade.PickMax);
        float right = band.xMax - 4 * scale;
        if (UiStyle.Button(new Rect(right - 110 * scale, by, 110 * scale, h), "Cancel", button)) PartnerTrade.PickKey = "";
        if (UiStyle.Button(new Rect(right - 240 * scale, by, 126 * scale, h), PartnerTrade.PickAsking ? "Ask" : "Give", button)) PartnerTrade.Confirm(game);
    }

    int TradeList(List<string> keys, float x, float y, float width, float row, int fits, System.Func<string, int> count)
    {
        int columns = keys.Count > fits ? 2 : 1;
        float cell = (width - (columns - 1) * 8 * scale) / columns;
        int pressed = -1;
        for (int i = 0; i < keys.Count && i < fits * columns; i++)
        {
            Rect place = new Rect(x + (i / fits) * (cell + 8 * scale), y + (i % fits) * row, cell, row - 4 * scale);
            if (UiStyle.Button(place, PartnerTrade.Label(keys[i], PartnerTrade.Counted(keys[i]) ? count(keys[i]) : -1), button)) pressed = i;
        }
        return pressed;
    }

    // Version 2.17: the end-of-level summary, shown for a few seconds when the gate opens (see Codex.cs).
    void DrawSummary(Codex.Summary s)
    {
        float age = GameController.SummarySeconds - (game.SummaryUntil - Time.unscaledTime);
        float alpha = Mathf.Clamp01(age / 0.4f) * Mathf.Clamp01((game.SummaryUntil - Time.unscaledTime) / 0.8f);
        Color keep = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        Rect area = new Rect(Screen.width / 2f - 300 * scale, Screen.height * 0.14f, 600 * scale, 362 * scale);
        Fill(area, new Color(0, 0, 0, 0.6f));
        Frame(area);
        Outlined(new Rect(area.x, area.y + 14 * scale, area.width, 50 * scale), "<color=#E0B04A><b>LEVEL " + s.level + " COMPLETE</b></color>", Styled(center, TextAnchor.MiddleCenter, 38f));

        // Three diamonds: lit for each star earned (bronze, silver or gold).
        Color lit;
        ColorUtility.TryParseHtmlString(Codex.MedalColour(s.stars), out lit);
        for (int i = 0; i < 3; i++)
        {
            float size = 26 * scale;
            Vector2 middle = new Vector2(area.center.x + (i - 1) * 46 * scale, area.y + 92 * scale);
            Matrix4x4 before = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, middle);
            Fill(new Rect(middle.x - size / 2f, middle.y - size / 2f, size, size), i < s.stars ? new Color(lit.r, lit.g, lit.b, alpha) : new Color(0.25f, 0.22f, 0.18f, alpha * 0.8f));
            GUI.matrix = before;
        }
        Outlined(new Rect(area.x, area.y + 116 * scale, area.width, 30 * scale), "<color=" + Codex.MedalColour(s.stars) + "><b>" + Codex.Medal(s.stars) + "</b></color>" + (s.bonus > 0 ? "   +" + s.bonus : ""), Styled(center, TextAnchor.MiddleCenter, 24f));

        string tick(bool met) => met ? "<color=#9FE07A>+</color>" : "<color=#8A7F70>-</color>";
        string lines =
              tick(s.underPar) + " Time  " + Codex.Clock(s.seconds) + "  (par " + Codex.Clock(s.parSeconds) + ")\n"
            + tick(s.allSecrets) + " Hidden chambers  " + s.secretsFound + " of " + s.secretsTotal + "\n"
            + tick(s.clean) + " Blackouts and falls  " + s.mishaps + "\n"
            + tick(s.historyRead >= s.historyTotal) + " History stones read  " + s.historyRead + " of " + s.historyTotal
                + (s.historyBonus > 0 ? "   <color=#E0B04A>+" + s.historyBonus + " bonus</color>" : "   (read all for +" + HistoryStones.Bonus + ")") + "\n"
            + "   Foes defeated  " + s.kills + "      Treasure  " + s.treasure + " deben\n"
            + "   Codex for this level  " + s.percent + "%";
        Outlined(new Rect(area.x + 60 * scale, area.y + 156 * scale, area.width - 120 * scale, 192 * scale), lines, Styled(text, TextAnchor.UpperLeft));
        GUI.color = keep;
    }

    Vector2 codexScroll;

    void DrawJournal(GameState state)
    {
        Rect area = new Rect(Screen.width * 0.08f, Screen.height * 0.1f, Screen.width * 0.84f, Screen.height * 0.76f);
        Frame(area);
        Fill(area, new Color(0, 0, 0, 0.3f));
        DrawCodex(state, new Rect(area.x + area.width * 0.52f, area.y + 16 * scale, area.width * 0.48f - 24 * scale, area.height - 32 * scale));
        GUILayout.BeginArea(new Rect(area.x + 24 * scale, area.y + 16 * scale, area.width * 0.5f - 36 * scale, area.height - 32 * scale));
        GUILayout.Label("JOURNAL", title);
        GUILayout.Label("<color=#E0B04A>Objective</color>  " + game.Level.objective, text);
        GUILayout.Label("<color=#E0B04A>Riddle</color>  " + game.Level.riddle, text);
        GUILayout.Space(10 * scale);
        GUILayout.Label("<color=#E0B04A>Tablets</color>", text);
        if (state.journal.Count == 0) GUILayout.Label("Nothing recorded yet. Read the tablets you find.", small);
        foreach (string entry in state.journal) GUILayout.Label(entry, text);
        GUILayout.Space(10 * scale);
        GUILayout.Label("<color=#E0B04A>Relics on the altar</color>  " + (state.banked.Count == 0 ? "none" : string.Join(", ", state.banked)), text);
        GUILayout.FlexibleSpace();
        GUILayout.Label("Press " + Controls.Name("Journal") + " or " + (PadInput.Active ? PadInput.Label("Back to game") : "Esc") + " to close.", small);
        GUILayout.EndArea();
    }

    // Version 2.17: the relic codex, the right-hand page of the journal (see Codex.cs).
    // The level's completion and best stars at the top, then every entry found so far.
    void DrawCodex(GameState state, Rect page)
    {
        Codex.Progress(state, game.Level, game.SecretsFound, game.SecretsTotal, out int found, out int total);
        GUILayout.BeginArea(page);
        GUILayout.Label("CODEX", title);
        int best = Codex.BestStars(state, state.level);
        GUILayout.Label("<color=#E0B04A>Level " + state.level + "</color>  " + Codex.Percent(found, total) + "% complete   (" + found + " of " + total + ")"
            + (best > 0 ? "   Best: <color=" + Codex.MedalColour(best) + ">" + Codex.Medal(best) + "</color>" : ""), text);
        GUILayout.Label("Hidden chambers found: " + game.SecretsFound + " of " + game.SecretsTotal + ".  A lit lamp shows the cracks.", small);
        if (state.levelStars.Count > 0)
        {
            List<string> medals = new List<string>();
            for (int level = 1; level <= 6; level++)
            {
                int stars = Codex.BestStars(state, level);
                if (stars > 0) medals.Add("L" + level + " <color=" + Codex.MedalColour(stars) + ">" + Codex.Medal(stars) + "</color>");
            }
            GUILayout.Label(string.Join("   ", medals), small);
        }
        GUILayout.Space(6 * scale);
        codexScroll = GUILayout.BeginScrollView(codexScroll);

        GUILayout.Label("<color=#E0B04A>Relics of this level</color>", text);
        foreach (string relic in game.Level.relics)
        {
            Codex.Entry entry = Codex.Relic(relic);
            if (Codex.Has(state, entry.id)) GUILayout.Label("<b>" + entry.title + "</b>  " + entry.text, small);
            else GUILayout.Label("<color=#8A7F70>? Not yet found</color>", small);
        }

        GUILayout.Space(6 * scale);
        GUILayout.Label("<color=#E0B04A>Hieroglyph of this level</color>", text);
        Codex.Entry glyph = Codex.Glyph(state.level);
        if (Codex.Has(state, glyph.id)) GUILayout.Label("<b>" + glyph.title + "</b>  " + glyph.text, small);
        else GUILayout.Label("<color=#8A7F70>? Read this level's tablet to learn it</color>", small);

        if (!state.peaceful)
        {
            GUILayout.Space(6 * scale);
            GUILayout.Label("<color=#E0B04A>Foes of this level</color>", text);
            foreach (EnemyKind kind in Codex.FoesOn(game.Level))
            {
                Codex.Entry entry = Codex.Foe(kind);
                if (Codex.Has(state, entry.id)) GUILayout.Label("<b>" + entry.title + "</b>  " + entry.text, small);
                else GUILayout.Label("<color=#8A7F70>? Defeat one to learn of it</color>", small);
            }
        }

        // Version 2.17: the history stones of this level, then those read on earlier levels.
        GUILayout.Space(6 * scale);
        int historyTotal = HistoryStones.Count(state.level);
        GUILayout.Label("<color=#E0B04A>History stones of this level</color>  " + HistoryStones.Read(state, state.level) + " of " + historyTotal
            + (HistoryStones.BonusPaid(state, state.level) ? "   <color=#9FE07A>+" + HistoryStones.Bonus + " earned</color>" : "   (all for +" + HistoryStones.Bonus + ")"), text);
        for (int i = 0; i < historyTotal; i++)
        {
            Codex.Entry entry = HistoryStones.Entry(state.level, i);
            if (Codex.Has(state, entry.id)) GUILayout.Label("<b>" + entry.title + "</b>  " + entry.text, small);
            else GUILayout.Label("<color=#8A7F70>? An unread stone stands somewhere on this level</color>", small);
        }
        bool historyHeader = false;
        for (int level = 1; level < state.level; level++)
            for (int i = 0; i < HistoryStones.Count(level); i++)
            {
                Codex.Entry entry = HistoryStones.Entry(level, i);
                if (!Codex.Has(state, entry.id)) continue;
                if (!historyHeader) { GUILayout.Space(6 * scale); GUILayout.Label("<color=#E0B04A>History read before</color>", text); historyHeader = true; }
                GUILayout.Label("<b>" + entry.title + "</b>  " + entry.text, small);
            }

        // Entries from earlier levels.
        bool header = false;
        for (int level = 1; level < state.level; level++)
        {
            Codex.Entry old = Codex.Glyph(level);
            if (!Codex.Has(state, old.id)) continue;
            if (!header) { GUILayout.Space(6 * scale); GUILayout.Label("<color=#E0B04A>Signs learned before</color>", text); header = true; }
            GUILayout.Label("<b>" + old.title + "</b>  " + old.text, small);
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    // The controls in the pause menu while a controller is in use.
    static string PadControls()
    {
        string L(string a) => PadInput.Label(a);
        string n = ((char)10).ToString();     // A new line.
        return "Left stick: walk (click to run)   Right stick: look" + n
             + L("Use") + ": take or use   " + L("Attack") + ": strike (hold: heavy)   " + L("Block") + ": block" + n
             + L("Dodge / swim up") + ": dodge   " + L("Potion") + ": potion   " + L("Lamp") + ": lamp   " + L("View") + ": view" + n
             + L("Previous weapon") + " / " + L("Next weapon") + ": weapons   D-pad up (hold): weapon wheel   " + L("Map") + ": map" + n
             + "D-pad left: journal   D-pad right: inventory   D-pad down: hint";
    }

    // The letters for typing an answer with a controller.
    static readonly string[] Letters = { "ABCDEFGHI", "JKLMNOPQR", "STUVWXYZ" };

    void DrawWordPrompt()
    {
        bool pad = PadInput.Active;
        float tall = pad ? 420 : 220;
        Rect area = new Rect(Screen.width / 2f - 320 * scale, Screen.height / 2f - 110 * scale, 640 * scale, tall * scale);
        Frame(area);
        if (pad)
        {
            // A letter board under the answer: pick letters with the D-pad and A.
            float key = 56 * scale;
            for (int row = 0; row < Letters.Length; row++)
                for (int col = 0; col < Letters[row].Length; col++)
                {
                    Rect cell = new Rect(area.x + 64 * scale + col * key, area.y + 210 * scale + row * key, key - 6 * scale, key - 6 * scale);
                    if (UiStyle.Button(cell, Letters[row][col].ToString(), button) && answer.Length < 30) answer += Letters[row][col];
                }
            if (UiStyle.Button(new Rect(area.x + 64 * scale + 8 * key, area.y + 210 * scale + 2 * key, key - 6 * scale, key - 6 * scale), "<", button) && answer.Length > 0)
                answer = answer.Substring(0, answer.Length - 1);
        }
        Outlined(new Rect(area.x, area.y + 14 * scale, area.width, 40 * scale), "Speak your answer", Styled(title, TextAnchor.MiddleCenter));
        GUI.SetNextControlName("answer");
        answer = GUI.TextField(new Rect(area.x + 60 * scale, area.y + 70 * scale, area.width - 120 * scale, 50 * scale), answer, 30, field);
        if (!focusField) { GUI.FocusControl("answer"); focusField = true; }

        bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
        if (UiStyle.Button(new Rect(area.x + area.width / 2f - 100 * scale, area.y + 140 * scale, 200 * scale, 50 * scale), "Speak", button) || enter)
        {
            game.SubmitWord(answer);
            answer = "";
            focusField = false;
        }
    }

    // A row of buttons for a choice puzzle (also keys 1 to 5).
    void DrawChoice()
    {
        int count = game.ChoiceOptions.Length;
        float width = Mathf.Max(560f, count * 170f + 60f) * scale;
        Rect area = new Rect(Screen.width / 2f - width / 2f, Screen.height / 2f - 120 * scale, width, 240 * scale);
        Frame(area);
        Outlined(new Rect(area.x, area.y + 12 * scale, area.width, 40 * scale), game.ChoiceTitle, Styled(title, TextAnchor.MiddleCenter));
        string sequence = game.ChoiceEntries.Count > 0 ? "So far: " + string.Join(", ", game.ChoiceEntries) : "Choose with the mouse or the number keys.";
        Outlined(new Rect(area.x, area.y + 56 * scale, area.width, 30 * scale), sequence, Styled(small, TextAnchor.MiddleCenter));
        float x = area.x + 30 * scale;
        for (int i = 0; i < count; i++)
        {
            if (UiStyle.Button(new Rect(x + i * 170 * scale, area.y + 100 * scale, 160 * scale, 56 * scale), (i + 1) + "  " + game.ChoiceOptions[i], button))
                game.Choose(i);
        }
        if (UiStyle.Button(new Rect(area.x + area.width / 2f - 80 * scale, area.y + 175 * scale, 160 * scale, 44 * scale), "Step back", button))
            game.CloseChoice();
    }

    void DrawVictory(GameState state)
    {
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.55f));
        Rect area = new Rect(Screen.width / 2f - 380 * scale, Screen.height / 2f - 220 * scale, 760 * scale, 440 * scale);
        Frame(area);
        TitleText.Outlined(new Rect(area.x, area.y + 30 * scale, area.width, 60 * scale), "THE PYRAMID IS WON", 46 * scale, UiStyle.Gold, false);      // Version 2.15: title font.
        Outlined(new Rect(area.x + 40 * scale, area.y + 110 * scale, area.width - 80 * scale, 140 * scale),
            "The five names become one. Stone gives way to morning.\n\nScore " + state.score + "    Mummies defeated " + state.mummiesDefeated
            + "\nHidden gold: " + state.coins + " of " + Secrets.TotalCoins + " coins, " + state.idols + " of " + Secrets.IdolLevels + " idols"
            + (state.coins >= Secrets.TotalCoins && state.idols >= Secrets.IdolLevels ? "   KEEPER OF HIDDEN GOLD +2000" : ""),
            Styled(text, TextAnchor.UpperCenter));
        if (UiStyle.Button(new Rect(area.x + area.width / 2f - 150 * scale, area.y + 300 * scale, 300 * scale, 54 * scale), "New expedition", button)) StartNaming();
        if (UiStyle.Button(new Rect(area.x + area.width / 2f - 150 * scale, area.y + 362 * scale, 300 * scale, 54 * scale), "Quit", button)) game.QuitGame();
    }

    Texture2D logo;

    // The DigitalRCS logo, very small, in the lower right corner of the screen.
    void DrawCornerLogo()
    {
        if (logo == null) logo = Resources.Load<Texture2D>("Branding/DigitalRCS-logo");
        if (logo == null) return;
        float w = 84 * scale, h = w * 530f / 870f;      // The logo art is 870 x 530.
        GUI.DrawTexture(new Rect(Screen.width - w - 14 * scale, Screen.height - h - 10 * scale, w, h), logo, ScaleMode.StretchToFill);
    }

    // Title screen (version 2.9): an old carved ivory tablet with the game name, and
    // Begin / Continue / Settings / Quit carved into it. The logo sits small in a corner.
    void DrawTitle()
    {
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.01f, 0.01f, 0.015f, 0.94f));
        float th = Screen.height * 0.9f;
        float tw = Mathf.Min(th * 4f / 3f, Screen.width - 20 * scale);
        Rect tablet = new Rect((Screen.width - tw) / 2f, Screen.height * 0.025f, tw, th);
        bool carved = UiStyle.Tablet(tablet, true);
        // Draws on the tablet in dark lettering, or outlined pale text if the art is missing.
        void Say(Rect area, string content, GUIStyle style, Color ink)
        {
            if (carved) UiStyle.Carved(area, content, UiStyle.Inked(style, ink));
            else Outlined(area, content, style);
        }
        string highlight = carved ? UiStyle.Ochre : "#E0B04A";

        // The middle of the tablet, between the carved figures on either side.
        Rect middle = new Rect(tablet.x + tablet.width * 0.27f, tablet.y, tablet.width * 0.46f, tablet.height);
        float y = tablet.y + tablet.height * 0.15f;
        Say(new Rect(middle.x, y, middle.width, 34 * scale), "Explorer: <color=" + highlight + ">" + Profiles.Current + "</color>", Styled(text, TextAnchor.MiddleCenter), UiStyle.InkSoft);
        y += 36 * scale;
        // Version 2.15: the title in the Egyptian title font, with an ankh on each side (TitleText.cs).
        Rect name = new Rect(middle.x, y, middle.width, 80 * scale);
        if (carved) TitleText.Carved(name, "PYRAMID", 72 * scale, UiStyle.Ink); else TitleText.Outlined(name, "PYRAMID", 72 * scale, UiStyle.Gold);
        y += 82 * scale;
        Say(new Rect(middle.x, y, middle.width, 56 * scale), "Six chambers beneath the sands. Recover the relics. Beware the Mummies.", Styled(text, TextAnchor.UpperCenter), UiStyle.InkSoft);
        y += 72 * scale;

        float bw = 320 * scale, bh = 52 * scale, gap = 62 * scale;
        float bx = middle.center.x - bw / 2f;
        float by = y;
        if (namingExplorer)
        {
            // Version 2.16: who is exploring? Each explorer has their own saved expedition (Profiles.cs).
            float wide = Mathf.Min(520 * scale, middle.width);
            float wx = middle.center.x - wide / 2f;
            Say(new Rect(middle.x, by, middle.width, 34 * scale), "<b>Who is exploring?</b>", Styled(text, TextAnchor.MiddleCenter), UiStyle.Ink);
            by += 42 * scale;
            GUI.SetNextControlName("explorer");
            explorerName = GUI.TextField(new Rect(wx, by, wide, 50 * scale), explorerName, 24, field);
            if (!focusName) { GUI.FocusControl("explorer"); focusName = true; }
            by += 62 * scale;
            string chosen = explorerName.Trim();
            // Explorers who have played on this PC, to pick without typing (handy with a controller).
            List<string> others = Profiles.Names.FindAll(n => n != chosen);
            if (others.Count > 4) others.RemoveRange(4, others.Count - 4);
            float pick = others.Count > 0 ? (wide - 10 * scale * (others.Count - 1)) / others.Count : 0f;
            for (int i = 0; i < others.Count; i++)
                if (UiStyle.Button(new Rect(wx + i * (pick + 10 * scale), by, pick, 42 * scale), others[i], button)) explorerName = others[i];
            if (others.Count > 0) by += 52 * scale;
            int saved = chosen.Length > 0 && Profiles.Names.Contains(chosen) ? SaveGame.SavedLevel(chosen) : 0;
            string note = chosen.Length == 0 ? "Type your name, or pick an explorer."
                : saved > 0 ? "A new expedition replaces " + chosen + "'s saved one (level " + saved + "). Go back and choose Continue to resume it."
                : "Your progress saves as you play. Continue picks it up where you left off.";
            Say(new Rect(middle.x, by, middle.width, 56 * scale), note, Styled(small, TextAnchor.UpperCenter), UiStyle.InkSoft);
            by += 62 * scale;
            bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            if ((UiStyle.Button(new Rect(bx, by, bw, bh), "Next", button) || enter) && Profiles.Create(chosen))
            {
                namingExplorer = false;
                focusName = false;
                choosingDifficulty = true;
            }
            by += gap;
            if (UiStyle.Button(new Rect(bx, by, bw, bh), "Back", button)) { namingExplorer = false; focusName = false; }
        }
        else if (choosingDifficulty)
        {
            // Pick how hard the expedition is, then the opening film plays.
            // Version 2.14: Peaceful (no enemies) is the fourth choice; parental controls can make it the only one.
            float wide = Mathf.Min(560 * scale, middle.width);
            int[] choices = Parental.Blocks(Parental.Lock.Fighting) ? new[] { 3 } : new[] { 0, 1, 2, 3 };
            foreach (int i in choices)
            {
                Rect row = new Rect(middle.center.x - wide / 2f, by, wide, 70 * scale);
                if (UiStyle.Button(row, "", button))
                {
                    choosingDifficulty = false;
                    game.TitleOpen = false;
                    game.NewGame(i == 3 ? 0 : i, i == 3);
                    IntroFilm.Play(game.gameObject, null);    // The opening film; any key skips it.
                }
                Say(new Rect(row.x + 20 * scale, row.y + 6 * scale, row.width - 40 * scale, 30 * scale), "<b>" + (i == 3 ? Difficulty.PeacefulName : Difficulty.Names[i]) + "</b>", text, UiStyle.Ink);
                Say(new Rect(row.x + 20 * scale, row.y + 36 * scale, row.width - 40 * scale, 30 * scale), i == 3 ? Difficulty.PeacefulDescription : Difficulty.Descriptions[i], small, UiStyle.InkSoft);
                by += 80 * scale;
            }
            if (choices.Length == 1)
            {
                Say(new Rect(middle.x, by, middle.width, 30 * scale), "Fighting is turned off by parental controls.", Styled(small, TextAnchor.MiddleCenter), UiStyle.InkSoft);
                by += 34 * scale;
            }
            if (UiStyle.Button(new Rect(bx, by + 10 * scale, bw, bh), "Back", button)) choosingDifficulty = false;
        }
        else
        {
            if (SaveGame.Exists)
            {
                int level = SaveGame.SavedLevel(Profiles.Current);
                if (UiStyle.Button(new Rect(bx, by, bw, bh), level > 0 ? "Continue (level " + level + ")" : "Continue the expedition", button)) { game.TitleOpen = false; game.ContinueGame(); }
                by += gap;
            }
            if (UiStyle.Button(new Rect(bx, by, bw, bh), SaveGame.Exists ? "New expedition" : "Begin the expedition", button))
                StartNaming();
            by += gap;
            if (DrawUpdateButton(new Rect(bx, by, bw, bh))) by += gap;
            if (UiStyle.Button(new Rect(bx, by, bw, bh), "Settings", button)) SettingsScreen.Show();
            by += gap;
            if (UiStyle.Button(new Rect(bx, by, bw, bh), "Explorers and high scores", button)) ProfileScreen.Show();
            by += gap;
            if (UiStyle.Button(new Rect(bx, by, bw, bh), "Play together (co-op)", button)) CoopScreen.Show();
            by += gap;
            if (UiStyle.Button(new Rect(bx, by, bw, bh), "Quit", button)) game.QuitGame();
        }
        if (!string.IsNullOrEmpty(Updater.Status))
            Say(new Rect(middle.x, tablet.yMax - tablet.height * 0.14f, middle.width, 30 * scale), Updater.Status, Styled(small, TextAnchor.MiddleCenter), UiStyle.Ink);
        Outlined(new Rect(16 * scale, Screen.height - 34 * scale, Screen.width * 0.5f, 28 * scale),
            "Version " + Application.version + "  ·  © DigitalRCS  ·  digitalrcs.com", Styled(small, TextAnchor.MiddleLeft));
        DrawCornerLogo();
    }

    // Offers a newer version when one is available. Returns true when the button was shown.
    bool DrawUpdateButton(Rect area)
    {
        if (Updater.AvailableVersion == null) return false;
        string label = Updater.Busy ? "Updating..." : "Update to version " + Updater.AvailableVersion;
        if (UiStyle.Button(area, label, button)) Updater.Begin(game);
        return true;
    }

    // The pause menu: a tall carved ivory tablet with the controls and buttons cut into it.
    void DrawMenu()
    {
        bool update = Updater.AvailableVersion != null;
        float height = ((update ? 842 : 782) + (Coop.Active ? 62 : 0)) * scale;
        Rect area = new Rect(Screen.width / 2f - 290 * scale, Screen.height / 2f - height / 2f, 580 * scale, height);
        bool carved = UiStyle.Tablet(area, false);
        if (!carved) { Frame(area); Fill(area, new Color(0.02f, 0.015f, 0.01f, 0.88f)); }
        void Say(Rect where, string content, GUIStyle style, Color ink)
        {
            if (carved) UiStyle.Carved(where, content, UiStyle.Inked(style, ink));
            else Outlined(where, content, style);
        }
        float y = area.y + 34 * scale;
        Rect name = new Rect(area.x, y, area.width, 50 * scale);      // Version 2.15: Egyptian title font.
        if (carved) TitleText.Carved(name, "PYRAMID", 44 * scale, UiStyle.Ink); else TitleText.Outlined(name, "PYRAMID", 44 * scale, UiStyle.Gold);
        y += 60 * scale;
        Say(new Rect(area.x + 50 * scale, y, area.width - 100 * scale, 150 * scale), PadInput.Active ? PadControls() :
            Controls.Name("Forward") + " " + Controls.Name("Left") + " " + Controls.Name("Back") + " " + Controls.Name("Right") + ": walk (" + Controls.Name("Run") + " to run)   Mouse: look\n" + Controls.Name("Use") + ": take or use   Click: strike (hold: heavy)\nRight click: block   " + Controls.Name("Dodge / swim up") + ": dodge   " + Controls.Name("Potion") + ": potion\n" + Controls.Name("View") + ": first / third person   " + Controls.Name("Map") + ": map\n" + Controls.Name("Lamp") + ": lamp   " + Controls.Name("Journal") + ": journal   " + Controls.Name("Inventory") + ": inventory   " + Controls.Name("Hint") + ": hint",
            Styled(small, TextAnchor.UpperCenter), UiStyle.InkSoft);
        y += 160 * scale;

        float bw = 300 * scale, bh = 50 * scale, gap = 62 * scale;
        float bx = area.x + (area.width - bw) / 2f;
        if (UiStyle.Button(new Rect(bx, y, bw, bh), "Resume", button)) game.MenuOpen = false;
        y += gap;
        if (UiStyle.Button(new Rect(bx, y, bw, bh), "Settings", button)) SettingsScreen.Show();
        y += gap;
        if (UiStyle.Button(new Rect(bx, y, bw, bh), Coop.Active ? "Co-op: with " + Coop.PartnerName : Coop.Mode == CoopMode.Host ? "Co-op: waiting for a friend" : "Play together (co-op)", button)) CoopScreen.Show();
        y += gap;
        if (Coop.Active)
        {
            // Version 2.14: quick chat controls for the partner.
            SettingsData s = Settings.Current;
            float half = (area.width - 120 * scale) / 2f;
            if (UiStyle.Button(new Rect(area.x + 50 * scale, y, half, bh), s.mutePartner ? "Unmute " + Coop.PartnerName : "Mute " + Coop.PartnerName + "'s voice", button)) { s.mutePartner = !s.mutePartner; Settings.Save(); }
            if (UiStyle.Button(new Rect(area.x + 70 * scale + half, y, half, bh), s.hidePartnerText ? "Show their messages" : "Hide their messages", button)) { s.hidePartnerText = !s.hidePartnerText; Settings.Save(); }
            y += gap;
        }
        if (UiStyle.Button(new Rect(bx, y, bw, bh), "New expedition", button)) StartNaming();       // Version 2.16: asks the name first.
        y += gap;
        if (update)
        {
            DrawUpdateButton(new Rect(bx, y, bw, bh));
            y += gap;
        }
        if (UiStyle.Button(new Rect(bx, y, bw, bh), "Quit", button)) game.QuitGame();
        y += gap + 10 * scale;

        Say(new Rect(area.x + 60 * scale, y, 120 * scale, 30 * scale), "Music", text, UiStyle.Ink);
        float volume = UiStyle.Slider(new Rect(area.x + 170 * scale, y + 10 * scale, area.width - 230 * scale, 20 * scale), Music.Volume, 0f, 1f);
        if (!Mathf.Approximately(volume, Music.Volume)) { Music.SetVolume(volume); Settings.Current.music = volume; }
        y += 40 * scale;
        if (!string.IsNullOrEmpty(Updater.Status))
            Say(new Rect(area.x + 40 * scale, y, area.width - 80 * scale, 30 * scale), Updater.Status, Styled(small, TextAnchor.MiddleCenter), UiStyle.Ink);
        Say(new Rect(area.x, area.yMax - 62 * scale, area.width, 30 * scale), "Pyramid 3D " + Application.version + "  ·  digitalrcs.com", Styled(small, TextAnchor.MiddleCenter), UiStyle.InkSoft);
        DrawCornerLogo();
    }
}
