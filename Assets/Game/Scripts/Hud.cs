// Hud.cs
// Draws the on-screen display with Unity's immediate-mode GUI (OnGUI):
// health, relics, inventory, the message log, the crosshair prompt, the
// journal, the gate word prompt and the pause menu.
// Colours follow the original game's gold-on-black look.

using System.Collections.Generic;
using UnityEngine;

public partial class Hud : MonoBehaviour
{
    static readonly Color Gold = new Color(0.88f, 0.69f, 0.29f);
    static readonly Color Pale = new Color(1f, 0.96f, 0.88f);

    GameController game;
    GUIStyle text, title, small, center;
    float scale;
    string answer = "";
    int answerSession = -1;

    void Start()
    {
        game = GetComponent<GameController>();
        ExpeditionMarks.Prepare();
    }

    // Version 2.15: the styles are made once for each screen size and kept. OnGUI runs
    // several times a frame, and making fresh styles every time left garbage that the
    // memory cleaner had to collect in the middle of play (a small stutter).
    int styledHeight = -1, styledWidth = -1;
    GUISkin styledSkin;
    readonly Dictionary<(GUIStyle, TextAnchor, int, int), GUIStyle> variants = new Dictionary<(GUIStyle, TextAnchor, int, int), GUIStyle>();
    static readonly Dictionary<GUIStyle, GUIStyle> shadows = new Dictionary<GUIStyle, GUIStyle>();
    static readonly Dictionary<string, string> plainText = new Dictionary<string, string>();
    static readonly GUIContent measured = new GUIContent();

    void MakeStyles()
    {
        if (Screen.height == styledHeight && Screen.width == styledWidth && GUI.skin == styledSkin && text != null) return;
        styledHeight = Screen.height;
        styledWidth = Screen.width;
        styledSkin = GUI.skin;
        variants.Clear();
        shadows.Clear();
        scale = Mathf.Min(Screen.width / 1180f, Mathf.Max(0.75f, Screen.height / 1080f), Screen.height / 850f);
        text = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(20 * scale), wordWrap = true, richText = true };
        text.normal.textColor = Pale;
        small = new GUIStyle(text) { fontSize = Mathf.RoundToInt(16 * scale) };
        title = new GUIStyle(text) { fontSize = Mathf.RoundToInt(30 * scale), fontStyle = FontStyle.Bold };
        title.normal.textColor = Gold;
        center = Styled(text, TextAnchor.MiddleCenter);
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
        if (game == null || game.State == null || game.Level == null || (IntroFilm.Playing && !IntroFilm.PreparingPlayer)) return;
        if (game.ConsoleOpen || SettingsScreen.Open || ProfileScreen.Open || CoopScreen.Open) return;
        if (game.Ascending)
        {
            if (Event.current.type == EventType.Repaint) game.Passage.Draw(!Hidden);
            return;
        }
        if (Hidden && !game.Paused && !game.State.won) return;
        MakeStyles();
        GameState state = game.State;
        if (game.TitleOpen) { DrawTitle(); return; }
        if (state.won) { DrawVictory(state); return; }
        if (game.MenuOpen) { DrawMenu(); return; }
        // Large pages have their own UI and take priority over the field display.
        if (game.JournalOpen || game.InventoryOpen) { DrawBook(state); return; }
        if (game.ShopOpen) { DrawShop(state); return; }
        if (PartnerTrade.Open) { DrawTrade(state); return; }
        if (game.WordPromptOpen) { DrawWordPrompt(); return; }
        if (game.ChoiceOpen) { DrawChoice(); return; }
        if (game.MapOpen) { DrawMap(state); return; }
        if (Event.current.type != EventType.Repaint) return;

        DrawEnemyBars();
        DrawPopups();
        DrawStatus(state);
        DrawMessages();
        DrawRoomHint();
        DrawVoice();
        DrawCrosshair();
        DrawFeel(state);
        if (!game.LevelFinished) DrawBanner();
        float subtitleTop = DrawSubtitle();
        DrawCombatText(subtitleTop);
        // Version 2.16: a quiet note after the game saves something important.
        if (game.SaveFailed)
            Outlined(new Rect(16 * scale, Screen.height * 0.16f, Screen.width - 32 * scale, 32 * scale),
                "<color=#FFB588>Save failed. Open the pause menu to retry.</color>", Styled(small, TextAnchor.MiddleCenter, 22));
        else if (Time.unscaledTime - game.LastSaved < 2f)
            Outlined(new Rect(Screen.width - 330 * scale, Screen.height - 137 * scale, 300 * scale, 28 * scale), "<color=#E0B04A>Progress saved</color>", Styled(small, TextAnchor.MiddleRight));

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
        if (game.LevelFinished && game.DeathTimer <= 0f)
        {
            if (game.LastSummary != null && Time.unscaledTime < game.SummaryUntil) DrawSummary(game.LastSummary);
            else Label(new Rect(32 * scale, 125 * scale, 415 * scale, 39 * scale),
                "Gate open   •   Enter the portal", 22 * scale, MenuView.Jade, true);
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
        // A last pouch can land between a wheel input and this redraw.
        int choice = player.WheelChoice < count ? player.WheelChoice : -1;
        for (int i = 0; i < count; i++)
        {
            float angle = (90f - i * 360f / count) * Mathf.Deg2Rad;
            Vector2 at = centre + new Vector2(Mathf.Cos(angle) * radius * 1.3f, -Mathf.Sin(angle) * radius * 0.85f);   // An oval ring: the screen is wide.
            Rect box = new Rect(at.x - 85 * scale, at.y - 30 * scale, 170 * scale, 60 * scale);
            bool lit = i == choice;
            bool held = state.weapons[i] == state.weapon;
            Fill(box, lit ? new Color(0.86f, 0.6f, 0.2f, 0.95f) : new Color(0.05f, 0.035f, 0.02f, 0.85f));
            if (held && !lit) Fill(new Rect(box.x, box.yMax - 4, box.width, 4), Gold);
            WeaponInfo weapon = Weapons.Get(state.weapons[i]);
            string slot = PlayerController.SlotLabel(i);
            GUIStyle look = Tinted(text, TextAnchor.MiddleCenter, 0f, lit ? UiStyle.Ink : Pale);
            GUI.Label(box, (slot != "" ? "<size=" + Mathf.RoundToInt(14 * scale) + ">" + slot + "</size>  " : "") + weapon.display, look);
        }
        string middle = choice >= 0 ? Weapons.Get(state.weapons[choice]).display : PadInput.Active ? "Point the right stick" : "Move the mouse to point";
        if (choice >= 0 && state.weapons[choice] == "ibisfeed")
            middle += "   × " + state.ibisFeed;
        else if (choice >= 0 && Settings.Current.limitedAmmo)
        {
            int left = state.ammo.Count(state.weapons[choice]);
            if (left >= 0) middle += "   × " + left;
        }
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

    // The spoken line, at the bottom centre while it plays.
    float DrawSubtitle()
    {
        if (!HasSubtitle) return Screen.height;
        float s = scale;
        float available = Screen.width - 540*s;
        bool narrow = available < 400*s;
        float width = narrow ? Screen.width * .82f : Mathf.Min(895*s,available);
        GUIStyle style = Styled(text,TextAnchor.MiddleCenter,22);
        string line = "<color=#9FD8FF>" + Voice.Speaker + ":</color>  " + Voice.Subtitle;
        width = Mathf.Min(width,style.CalcSize(Content(line)).x + 48*s);
        float height = style.CalcHeight(Content(line), width-40*s) + 17*s;
        float bottom = Screen.height - (narrow ? 125 : 31)*s;
        var area = new Rect((Screen.width-width)*.5f,bottom-height,width,height);
        Fill(area, new Color(0, 0, 0, 0.65f));
        Outlined(new Rect(area.x + 20 * scale, area.y, area.width - 40 * scale, area.height), line, style);
        return area.yMin;
    }

    // A milestone already names the combo. Give the reward the same space as
    // the counter and leave room for the actual wrapped dialogue below it.
    void DrawCombatText(float subtitleTop)
    {
        float age = Time.unscaledTime - Feel.CalloutTime;
        bool reward = age < 1.6f && !string.IsNullOrEmpty(Feel.Callout);
        if (!reward && game.Combo < 3) return;
        float y = Mathf.Min(Screen.height * .62f, subtitleTop - 60f * scale);
        if (y < Screen.height * .53f) y = Screen.height * .39f;
        float size = reward ? 30f * (1f + .25f * Mathf.Clamp01(1f - age / .15f)) : 26f;
        string label = reward ? Feel.Callout : "Combo x" + game.Combo;
        Outlined(new Rect(0, y, Screen.width, 50f * scale), "<color=#F2C25A><b>" + label + "</b></color>",
            Styled(center, TextAnchor.MiddleCenter, size));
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

    // Version 2.14: who is talking in co-op voice chat, under the level name.
    void DrawVoice()
    {
        if (!Coop.Active) return;
        float y = 132 * scale;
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

    // Version 2.17 (Feel.cs): the hit marker, the low-health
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

    Codex.Summary viewed;
    string resultTitle, medal, timeGoal, goalSecrets, goalFalls, resultHistory, resultGold, resultCodex, resultEnemies;
    Color metal;

    // Leave the middle of the view free so the newly opened stairs stay visible.
    void DrawSummary(Codex.Summary result)
    {
        if (viewed != result)
        {
            viewed = result;
            resultTitle = "Level " + result.level + " complete";
            ColorUtility.TryParseHtmlString(Codex.MedalColour(result.stars), out metal);
            medal = Codex.Medal(result.stars) + (result.bonus > 0 ? "   +" + result.bonus : "");
            timeGoal = Codex.Clock(result.seconds) + " / " + Codex.Clock(result.parSeconds);
            goalSecrets = result.secretsFound + " / " + result.secretsTotal;
            goalFalls = result.mishaps.ToString();
            resultHistory = result.historyRead + " / " + result.historyTotal + (result.historyBonus > 0 ? "   +" + result.historyBonus : "");
            resultGold = result.treasure + " deben";
            resultCodex = result.percent + "%";
            resultEnemies = result.kills.ToString();
        }
        float s = MenuView.Scale;
        float remain = game.SummaryUntil - Time.unscaledTime;
        float alpha = Mathf.Clamp01((GameController.SummarySeconds - remain) / .35f) * Mathf.Clamp01(remain / .45f);
        Rect R(float x, float y, float w, float h) => new Rect((45 + x - 62 * (1 - alpha)) * s, (178 + y) * s, w*s, h*s);
        Color keep = GUI.color;
        GUI.color = new Color(1, 1, 1, alpha);
        MenuView.Panel(R(0,0,460,512));
        MenuView.Text(R(32,21,396,54), resultTitle, 32*s, MenuView.Gold, true);
        for (int i = 0; i < 3; ++i)
            ExpeditionMarks.Draw(i < result.stars ? ExpeditionMarks.Mark.Gem : ExpeditionMarks.Mark.GemOutline, R(52+36*i,98,1,1).x, R(0,98,1,1).y, 30*s, metal);
        MenuView.Text(R(164,77,262,44), medal, 23*s, metal, true);
        MenuView.Line(R(32,132,1,1).x, R(32,132,1,1).y, 396*s, MenuView.Rule);
        Stat(0, "Time / par", timeGoal, result.underPar);
        Stat(1, "Hidden chambers", goalSecrets, result.allSecrets);
        Stat(2, "Falls and blackouts", goalFalls, result.clean);
        Stat(3, "History stones", resultHistory, result.historyBonus > 0);
        Stat(4, "Foes defeated", resultEnemies);
        Stat(5, "Treasure", resultGold);
        Stat(6, "Codex", resultCodex);
        MenuView.Text(R(32,443,396,45), "Climb the stairs to the portal", 23*s, MenuView.Gold, true);
        GUI.color = keep;

        void Stat(int index, string name, string detail, bool met = false)
        {
            float y = 148 + index * 41;
            MenuView.Text(R(32,y,230,37), name, 21*s, MenuView.Paper);
            MenuView.Text(R(260,y,168,37), detail, 21*s, met ? MenuView.Jade : MenuView.Paper, true, TextAnchor.MiddleRight);
        }
    }

    static readonly string[] Letters = { "ABCDEFGHI", "JKLMNOPQR", "STUVWXYZ" };

    static Rect Inscription(float width, float height)
    {
        float s = MenuView.Scale;
        MenuView.Fill(MenuView.ScreenArea, new Color32(3, 6, 8, 157));
        var panel = new Rect((Screen.width - width * s) / 2, (Screen.height - height * s) / 2, width * s, height * s);
        MenuView.Panel(panel);
        return panel;
    }

    void DrawWordPrompt()
    {
        bool pad = PadInput.Active;
        float s = MenuView.Scale;
        float tall = pad ? 820 : 552;
        Rect p = Inscription(992, tall);
        Rect R(float x, float y, float w, float h) => new Rect(p.x + x*s, p.y + y*s, w*s, h*s);
        bool newAnswer = answerSession != game.WordSession;
        if (newAnswer) { answer = ""; answerSession = game.WordSession; }
        var e = Event.current;
        bool enter = !pad && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
        if (enter) e.Use();

        bool final = game.State.level == 6;
        MenuView.Text(R(44,36,904,39), final ? "THE THRONE" : "THE SEALED GATE", 22*s, MenuView.Gold, true, TextAnchor.MiddleCenter);
        MenuView.Text(R(44,80,904,64), "Speak the ancient word", 44*s, MenuView.Paper, true, TextAnchor.MiddleCenter);
        StoneMenu.Divider(R(204,151,584,30));
        bool revealed = game.State.crystalLevel == game.State.level;
        string riddle = revealed ? "The crystal revealed the word " + game.Level.word.ToUpperInvariant() + "." :
            game.HasRiddle ? game.Level.riddle : final ? "Read the final riddle in the archive, in the study." : "Read the scribe’s tablet in the study to reveal the riddle here.";
        MenuView.Text(R(77,197,838,82), riddle, 29*s, revealed ? MenuView.Jade : MenuView.Paper, false, TextAnchor.MiddleCenter, true);
        answer = MenuView.Input(R(170,295,652,65), "answer", answer, 30, 32*s, true);
        if (!pad && newAnswer) GUI.FocusControl("answer");
        string feedback = game.WordFeedback;
        MenuView.Text(R(45,371,902,42), !string.IsNullOrEmpty(feedback) ? feedback :
            pad ? "Select letters, then choose Speak." : "Type one word and press Enter.",
            22*s, string.IsNullOrEmpty(feedback) ? MenuView.Muted : MenuView.Warning, false, TextAnchor.MiddleCenter);

        if (pad)
        {
            for (int row = 0; row < Letters.Length; row++)
                for (int col = 0; col < Letters[row].Length; col++)
                    if (MenuView.Button(R(113 + col*86, 431 + row*80, 80, 71), Letters[row][col].ToString(), false, 28) && answer.Length < 30)
                        answer += Letters[row][col];
            if (MenuView.Button(R(801,591,80,71), "Del") && answer.Length > 0) answer = answer.Substring(0, answer.Length - 1);
        }
        if (MenuView.Button(R(170,tall-106,302,62), "Step back")) game.CloseWord();
        else if (MenuView.Button(R(494,tall-106,328,62), "Speak", true) || enter) game.SubmitWord(answer);
    }

    void DrawChoice()
    {
        float s = MenuView.Scale;
        int count = game.ChoiceOptions.Length;
        Rect p = Inscription(1170, 516);
        Rect R(float x, float y, float w, float h) => new Rect(p.x + x*s, p.y + y*s, w*s, h*s);
        bool sequence = game.ChoiceSteps > 1;
        string step = sequence ? "STEP " + (game.ChoiceEntries.Count + 1) + " OF " + game.ChoiceSteps : "CHOOSE ONE";
        MenuView.Text(R(60,40,1050,38), step, 22*s, MenuView.Gold, true, TextAnchor.MiddleCenter);
        MenuView.Text(R(60,84,1050,70), game.ChoiceTitle, 40*s, MenuView.Paper, true, TextAnchor.MiddleCenter);
        StoneMenu.Divider(R(266,165,638,30));
        string note = game.ChoiceEntries.Count > 0 ? string.Join("     •     ", game.ChoiceEntries) :
            !string.IsNullOrEmpty(game.ChoiceCue) ? game.ChoiceCue :
            sequence ? "Choose the correct order. A wrong choice resets the sequence." :
            PadInput.Active ? "Select an option and press A to confirm." : "Select an option or press its number key.";
        bool retry = !string.IsNullOrEmpty(game.ChoiceFeedback);
        MenuView.Text(R(52,204,1066,64), retry ? game.ChoiceFeedback : note, 25*s, retry ? MenuView.Warning :
            game.ChoiceEntries.Count > 0 ? MenuView.Jade : MenuView.Muted, false, TextAnchor.MiddleCenter, true);
        float slot = Mathf.Min(316, 1060f / Mathf.Max(1, count));
        for (int i = 0; i < count; i++)
            if (MenuView.Button(R(585 - count*slot/2 + i*slot + 4,286,slot - 8,77), (i+1) + "   " + game.ChoiceOptions[i], false, 25)) game.Choose(i);
        if (MenuView.Button(R(418,401,334,61), "Step back")) game.CloseChoice();
    }

    void DrawVictory(GameState state)
    {
        float s = MenuView.Scale;
        Rect p = Inscription(1000, 794);
        Rect R(float x, float y, float w, float h) => new Rect(p.x + x*s, p.y + y*s, w*s, h*s);
        StoneMenu.Divider(R(267,56,466,68));
        TitleText.Outlined(R(76,146,848,84), "THE PYRAMID IS WON", 57*s, MenuView.Gold, false);
        MenuView.Text(R(52,241,896,53), "The five names become one. Stone gives way to morning.",
            27*s, MenuView.Paper, false, TextAnchor.MiddleCenter);
        MenuView.Text(R(81,334,838,47), state.cheated ? "EXPEDITION SCORE   /   ASSISTED" : "EXPEDITION SCORE",
            22*s, MenuView.Muted, true, TextAnchor.MiddleCenter);
        MenuView.Text(R(70,381,860,90), state.score.ToString("N0"), 70*s, MenuView.Gold, true, TextAnchor.MiddleCenter);
        string treasure = state.coins + " of " + Secrets.TotalCoins + " coins      •      " + state.idols + " of " + Secrets.IdolLevels + " idols";
        MenuView.Text(R(68,502,864,48), treasure + "      •      " + state.mummiesDefeated + " enemies defeated",
            24*s, MenuView.Paper, false, TextAnchor.MiddleCenter);
        if (state.coins >= Secrets.TotalCoins && state.idols >= Secrets.IdolLevels)
            MenuView.Text(R(68,550,864,46), "Keeper of Hidden Gold    +2,000", 24*s, MenuView.Jade, true, TextAnchor.MiddleCenter);
        MenuView.Line(p.x + 85*s, p.y + 624*s, 830*s, MenuView.Rule);
        if (MenuView.Button(R(111,666,375,67), "Main menu", true, 25)) ReturnToTitle();
        if (MenuView.Button(R(510,666,375,67), "Quit game", false, 25)) game.QuitGame();
    }

}
