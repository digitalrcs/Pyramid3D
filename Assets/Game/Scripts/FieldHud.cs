using UnityEngine;
using static ExpeditionMarks;
using static UnityEngine.TextAnchor;

// The field display stays out of the middle of the picture. Large lists live
// on the inventory and journal pages, with a single contextual action here.
public partial class Hud
{
    static readonly Color amber = MenuView.Gold, ivory = MenuView.Paper, mint = MenuView.Jade;
    static readonly Color deep = new Color32(9, 17, 19, 226), track = new Color32(96, 95, 83, 180);
    string location, chapter, gearName, purseLabel, wheelLabel, help, packHint, beltText, armourText;
    (int n, int extra) coins;
    (string id, int ammo) gear;
    (int potions, int lives, int armor, bool shield, string key) belt;
    (int count, string key) pack;
    GameState shownState;
    LevelData shownLevel;
    static readonly string[] digits = Counts(201);
    static string[] Counts(int n)
    {
        var words = new string[n];
        for (int i = 0; i < n; i++) words[i] = i.ToString();
        return words;
    }
    static string Number(int n) => (uint)n < (uint)digits.Length ? digits[n] : n.ToString();
    static void Label(Rect r, string value, float pixels, Color colour, bool bold = false, TextAnchor at = MiddleLeft)
        => MenuView.Text(r, value, pixels, colour, bold, at);

    void DrawStatus(GameState state)
    {
        float s = scale, left = 32 * s, right = Screen.width - left, bottom = Screen.height - 26 * s;
        if (shownState != state || shownLevel != game.Level)
        {
            shownState = state;
            shownLevel = game.Level;
            chapter = "LEVEL " + state.level + "   /   " + game.Level.name.ToUpperInvariant();
            lastPurse = shownPurse = state.purse;
            gainedAt = -10f;
            promptTarget = null;
        }
        location = game.LocationName;
        Shade(560 * s, 197 * s, false, false);
        Draw(Mark.Scarab, left + 24 * s, 56 * s, 50 * s, amber);
        Label(new Rect(left + 63 * s, 23 * s, 362 * s, 25 * s), chapter, 17 * s, amber, true);
        Label(new Rect(left + 61 * s, 46 * s, 392 * s, 40 * s), location, 28 * s, ivory, true);
        float relicX = left + 70 * s;
        for (int i = 0; i < game.Level.relics.Length; i++)
        {
            string name = game.Level.relics[i];
            bool banked = state.banked.Contains(name), carried = !banked && state.Has(name);
            Draw(banked || carried ? Mark.Gem : Mark.GemOutline, relicX + 21 * i * s, 106 * s, 19 * s,
                banked ? mint : carried ? amber : new Color32(195, 186, 159, 236));
        }
        Label(new Rect(relicX + 60 * s, 92 * s, 200 * s, 28 * s), "On altar", 18 * s, MenuView.Muted);
        Label(new Rect(relicX + 134 * s, 92 * s, 26 * s, 28 * s), Number(state.banked.Count), 19 * s, mint, true);

        Shade(455 * s, 184 * s, true, false);
        float x = right - 268 * s;
        Draw(Mark.Ankh, x - 28 * s, 51 * s, 42 * s, state.health <= 25 ? MenuView.Warning : amber);
        Label(new Rect(x, 21 * s, 118 * s, 27 * s), "HEALTH", 16 * s, ivory, true);
        Label(new Rect(x + 188 * s, 18 * s, 80 * s, 32 * s), Number(Mathf.CeilToInt(state.health)), 22 * s, ivory, true, MiddleRight);
        Meter(new Rect(x, 54 * s, 268 * s, 9 * s), state.health / state.maxHealth, new Color32(239, 104, 79, 255));
        Meter(new Rect(x, 70 * s, 268 * s, 5 * s), state.stamina / state.maxStamina, state.stamina < 20f ? amber : mint);
        var status = (state.potions, game.LivesMode ? state.lives : -1, state.hasArmour ? state.durability : -1, state.hasShield, Controls.Name("Potion"));
        if (beltText == null || belt != status)
        {
            belt = status;
            armourText = state.ArmourStatus;
            beltText = "Potions  " + belt.potions + (belt.potions > 0 ? "   [" + belt.key + "]" : "")
                + (belt.lives >= 0 ? "      Lives  " + belt.lives : "")
                + (belt.shield ? "      Shield" : "");
        }
        Label(new Rect(x - 22 * s, 85 * s, 290 * s, 29 * s), beltText, 19 * s, ivory, false, MiddleRight);

        if (state.hasArmour)
        {
            var colour = state.durability <= 20 ? MenuView.Warning : mint;
            Label(new Rect(x - 30 * s, 114 * s, 298 * s, 25 * s), armourText, 17 * s, colour, true, MiddleRight);
            Meter(new Rect(x + 106 * s, 142 * s, 162 * s, 4 * s), state.durability * .01f, colour);
        }
        if (game.View?.haunting?.Slowed == true)
            Label(new Rect(x - 186 * s, 153 * s, 454 * s, 30 * s), "HAUNTED   /   Slowed · Use fists", 20 * s, new Color32(164,226,255,255), true, MiddleRight);
        else if (state.Warded)
            Label(new Rect(x - 20 * s, 152 * s, 288 * s, 26 * s), "Tyet necklace worn", 16 * s, amber, false, MiddleRight);

        Shade(415 * s, 142 * s, false, true);
        Draw(Mark.Coin, left + 14 * s, bottom - 48 * s, 27 * s, amber);
        Label(new Rect(left + 40 * s, bottom - 64 * s, 234 * s, 32 * s), Purse(state.purse), 21 * s, amber, true);
        Draw(Mark.Pack, left + 14 * s, bottom - 14 * s, 28 * s, ivory);
        var bag = (state.inventory.Count, Controls.Name("Inventory"));
        if (packHint == null || pack != bag)
        {
            pack = bag;
            packHint = "Satchel  " + pack.count + "/" + GameState.SatchelSize + "   [" + pack.key + "]";
        }
        Label(new Rect(left + 40 * s, bottom - 30 * s, 225 * s, 32 * s), packHint, 19 * s,
            pack.count >= GameState.SatchelSize ? MenuView.Warning : ivory);

        DrawEquipment(state, right, bottom);
        DrawWeaponWheel(state);
        DrawBoss();
        DrawChestReceipt(game.View?.supplies);
    }

    // Separate from the scrolling message and subtitle areas so room dialogue
    // and automatic saves can't immediately displace the list of supplies.
    void DrawChestReceipt(SurveySupplies supplies)
    {
        if (supplies?.ReceiptText == null || game.Player == null || game.Player.WheelOpen) return;
        float remaining = supplies.ReceiptUntil - Time.time;
        if (remaining <= 0) return;
        float s = scale;
        float width = Mathf.Max(420 * s, Styled(text, MiddleCenter, 24).CalcSize(Content(supplies.ReceiptText)).x + 96 * s);
        width = Mathf.Min(width, Screen.width - 64 * s);
        var panel = new Rect((Screen.width - width) * .5f, 121 * s, width, 80 * s);
        Color fade = new Color(1, 1, 1, Mathf.Clamp01(remaining / .45f));
        Fill(panel, deep * fade);
        Fill(new Rect(panel.x, panel.y, width, 2 * s), amber * fade);
        float titleWidth = Styled(title, MiddleCenter, 19).CalcSize(Content(supplies.ReceiptTitle)).x;
        Draw(Mark.Pack, panel.center.x - .5f * titleWidth - 22 * s, panel.y + 23 * s, 23 * s, amber * fade);
        Label(new Rect(panel.x + 17 * s, panel.y + 8 * s, width, 30 * s),
            supplies.ReceiptTitle, 19 * s, amber * fade, true, MiddleCenter);
        Label(new Rect(panel.x + 14 * s, panel.y + 36 * s, width - 28 * s, 35 * s),
            supplies.ReceiptText, 24 * s, ivory * fade, true, MiddleCenter);
    }

    static void Meter(Rect band, float fraction, Color tint)
    {
        Fill(band, track);
        band.width *= Mathf.Clamp01(fraction);
        if (band.width > 0) Fill(band, tint);
    }

    string Purse(int value)
    {
        if (Mathf.Abs(value - shownPurse) > 400f || value < shownPurse)
        {
            shownPurse = value;
            gainedAt = -10f;
        }
        if (value > shownPurse && value != lastPurse) { gained = value - lastPurse; gainedAt = Time.unscaledTime; }
        lastPurse = value;
        shownPurse = Mathf.MoveTowards(shownPurse, value, Mathf.Max(12f, (value - shownPurse) * 4f) * Time.unscaledDeltaTime);
        var amount = (Mathf.FloorToInt(shownPurse), Time.unscaledTime - gainedAt < 1.5f ? Mathf.RoundToInt(gained) : 0);
        if (purseLabel == null || coins != amount)
        {
            coins = amount;
            purseLabel = coins.n + " copper" + (coins.extra > 0 ? "    +" + coins.extra : "");
        }
        return purseLabel;
    }

    void DrawEquipment(GameState state, float right, float bottom)
    {
        float s = scale;
        int ammo = state.weapon switch
        {
            "bow" => state.arrows, "flask" => state.flasks, "dynamite" => state.dynamite,
            "scarabbomb" => state.scarabBombs, "ibisfeed" => state.ibisFeed,
            _ => Settings.Current.limitedAmmo ? state.ammo.Count(state.weapon) : -1
        };
        if (gearName == null || gear != (state.weapon, ammo))
        {
            gear = (state.weapon, ammo);
            gearName = Weapons.Get(state.weapon).display + (ammo < 0 ? "" : "   × " + ammo);
        }
        Shade(432 * s, 142 * s, true, true);
        Label(new Rect(right - 370 * s, bottom - 70 * s, 370 * s, 38 * s), gearName, 24 * s,
            ammo == 0 ? new Color(1f, .48f, .29f) : ivory, true, MiddleRight);
        string wheel = Controls.Name("Weapon wheel (hold)");
        if (wheel != wheelLabel)
        {
            wheelLabel = wheel;
            help = PadInput.Active ? wheel + "   Weapons" : "Hold " + wheel + "   Weapon wheel";
        }
        bool empty = ammo == 0 && Weapons.IsGun(state.weapon);
        Label(new Rect(right - 355 * s, bottom - 34 * s, 355 * s, 32 * s),
            empty ? "Empty   ·   Find an expedition chest" : help, 18 * s, amber, false, MiddleRight);
        if (game.Player != null && game.Player.BowDraw > 0f)
            Meter(new Rect(Screen.width * 0.5f - 40 * s, Screen.height * 0.5f + 38 * s, 80 * s, 5 * s), game.Player.BowDraw, amber);
    }

    Interactable promptTarget;
    string prompt, promptKey, promptLabel, lastHelpKey, guidance;
    int lastGoal;
    float promptTime;
    bool HasSubtitle => Settings.Current.subtitles && Time.unscaledTime < Voice.SubtitleUntil && !string.IsNullOrEmpty(Voice.Subtitle);

    void DrawCrosshair()
    {
        PlayerController player = game.Player;
        if (game.Paused || player == null || player.WheelOpen || game.MapOpen) return;
        float cx = Screen.width * 0.5f, cy = Screen.height * (0.5f - player.ReticleLift);
        Interactable target = player.Target;
        bool ready = !player.Aiming && target != null && target.isActiveAndEnabled;
        int choice = Settings.Current.crosshairSize;
        float pixel = Mathf.Max(0.83f, scale);
        float dot = (choice == 0 ? 4 : choice == 1 ? 7 : 11) * pixel;
        if (player.Aiming && !player.ThirdPerson) dot = Mathf.Min(dot,3f*pixel);
        Color colour = CrosshairColours[Settings.Current.crosshairColour];
        Draw(Mark.Dot, cx, cy, dot + 3 * pixel, Color.black);
        Draw(Mark.Dot, cx, cy, dot, colour);
        if (!ready && Weapons.IsGun(game.State.weapon) && choice > 0 && (!player.Aiming || player.ThirdPerson))
        {
            float gap = dot * .6f + (3 + 130 * player.ReticleLift) * pixel;
            float length = (choice == 1 ? 6 : 9) * pixel;
            void Tick(float x, float y, float w, float h)
            {
                Fill(new Rect(x-pixel, y-pixel, w+2*pixel, h+2*pixel), deep);
                Fill(new Rect(x, y, w, h), colour);
            }
            Tick(cx-gap-length, cy-pixel, length, 2*pixel);
            Tick(cx+gap, cy-pixel, length, 2*pixel);
            Tick(cx-pixel, cy-gap-length, 2*pixel, length);
            Tick(cx-pixel, cy+gap, 2*pixel, length);
        }
        else if (ready || choice > 0)
        {
            float r = dot * 2 + (ready ? 22 : 12) * pixel;
            Color ring = ready ? amber : colour;
            ring.a = ready ? 1f : 0.78f;
            Draw(Mark.Ring, cx, cy, r + 2 * pixel, new Color(0, 0, 0, 0.68f));
            Draw(Mark.Ring, cx, cy, r, ring);
        }
        if (!ready) { promptTarget = null; return; }
        string key = Controls.Name("Use");
        if (promptTarget != target || promptKey != key || promptLabel != target.label ||
            Time.unscaledTime >= promptTime)
        {
            promptTarget = target;
            promptKey = key;
            promptLabel = target.label;
            promptTime = Time.unscaledTime + 0.25f;
            prompt = game.PromptFor(target);
        }
        float s = scale;
        GUIStyle type = Styled(center,MiddleCenter,17);
        float k = Mathf.Max(27*s,type.CalcSize(Content(key)).x + 13*s);
        // Keep the action above the mechanism. A label below the reticle
        // otherwise covers the next tooth, socket or recorded gesture.
        bool panel = player.OnPanel || (target.kind == InteractKind.Mechanism && target.control != TreasuryState.Prize);
        float limit = Screen.width * .61f;
        if (panel) limit = Mathf.Min(limit, Mathf.Max(180*s, Screen.width - 970*s));
        float w = Mathf.Min(limit - k,type.CalcSize(Content(prompt)).x + 24*s);
        float h = Mathf.Max(32*s,type.CalcHeight(Content(prompt),w - 18*s)+9*s);
        float x = cx - (k+w)*.5f, y = panel ? 23*s : cy + 31*s;
        Fill(new Rect(x,y,k+w,h),deep);
        Fill(new Rect(x+3*s,y+3*s,k,h-6*s),amber);
        Label(new Rect(x+3*s,y,k,h),key,16*s,MenuView.Ink,true,MiddleCenter);
        Label(new Rect(x+k+9*s,y,w-15*s,h),prompt,17*s,ivory,true,MiddleCenter);
    }

    string NextAction(GameState state)
    {
        bool lamp = state.Has("lamp");
        int step = 0;
        string key = null;
        if (!lamp && state.level == 1)
        {
            step = state.room == game.Level.rooms[0].id ? 1 : 2;
            key = Controls.Name("Use");
        }
        else if (lamp && !state.lampOn && (state.visited.Count <= 1 || game.CurrentRoom is RoomData here && !WallTorch.Prelit(game.Level,here) && !WallTorch.LightsRoom(state,here.id)))
        {
            step = 3;
            key = Controls.Name("Lamp");
        }
        else if (state.banked.Count == game.Level.relics.Length)
        {
            step = state.level == 6 ? 7 : 6;
            key = Controls.Name("Journal");
        }
        else
        {
            foreach (var item in game.Level.relics)
                if (state.Has(item)) { step = 5; break; }
            if (step == 0 && state.level == 1 && state.visited.Count < 3)
            {
                step = 4;
                key = Controls.Name("Hint");
            }
        }
        if (step != lastGoal || key != lastHelpKey)
        {
            lastGoal = step;
            lastHelpKey = key;
            guidance = step switch
            {
                1 => "Approach the lamp on the pedestal. Press " + key + " to take it.",
                2 => "Find the lamp back in the starting room.",
                3 => "Press " + key + " to light your lamp.",
                4 => "Explore the passages. Press " + key + " for a clue.",
                5 => "Return each relic to the altar in the starting room.",
                6 => "Read the tablet and solve the gate riddle.   [" + key + "]  Journal",
                7 => "Use the five tablets to arrange the gods.   [" + key + "]  Journal",
                _ => null
            };
        }
        return guidance;
    }

    System.Func<GameState,string> fallbackHint;

    void DrawRoomHint()
    {
        if (game.Paused || game.LevelFinished || !game.Player || game.Player.WheelOpen || game.Player.Aiming) return;
        string clue = game.RoomHint(!HasSubtitle && game.Combo == 0 && !game.Player.Blocking && !game.Player.Target,
            out float alpha, fallbackHint ??= NextAction);
        if (string.IsNullOrEmpty(clue)) return;
        float s = scale;
        float width = Mathf.Min(Screen.width*.43f, 476*s);
        GUIStyle style = Tinted(text,TextAnchor.MiddleLeft,18,new Color(.98f,.92f,.77f,alpha));
        float height = style.CalcHeight(Content(clue),width-29*s)+18*s;
        var box = new Rect(33*s,132*s,width,height);
        Fill(box,new Color(.023f,.033f,.032f,.83f*alpha));
        Fill(new Rect(box.x,box.y,3*s,height),new Color(.96f,.72f,.28f,alpha));
        style.Draw(new Rect(box.x+15*s,box.y,box.width-29*s,height),Content(clue), false,false,false,false);
    }

    void DrawMessages()
    {
        if (game.Paused || game.MapOpen || game.LevelFinished || HasSubtitle ||
            game.Player != null && game.Player.WheelOpen) return;
        float s = scale;
        float w = Mathf.Min(790 * s, Screen.width - 542 * s);
        if (w < 280 * s) w = Screen.width * 0.64f;
        string line = null;
        float opacity = 1f;
        bool important = false;
        for (int i = game.Messages.Count - 1; i >= 0; i--)
        {
            GameController.Message entry = game.Messages[i];
            if (entry.logOnly) continue;
            float age = Time.time - entry.time;
            float duration = Mathf.Clamp(entry.text.Length * .046f, 1.95f, entry.important ? 7.5f : 5.6f);
            if (age >= duration + 0.45f) break;
            important = entry.important;
            line = entry.text;
            opacity = Mathf.Clamp01((duration + 0.45f - age) / 0.45f);
            break;
        }
        if (string.IsNullOrEmpty(line)) return;
        GUIStyle style = Tinted(text, MiddleCenter, 19, important ? amber : ivory);
        float width = Mathf.Min(w, style.CalcSize(Content(line)).x + 49 * s);
        float height = style.CalcHeight(Content(line), width - 38 * s) + 21 * s;
        float bottom = Screen.height - (Screen.width < 900 * s ? 110 : 33) * s;
        var band = new Rect((Screen.width - width) * 0.5f, bottom - height, width, height);
        Color bg = deep;
        bg.a *= opacity;
        Fill(band, bg);
        Color old = GUI.color;
        GUI.color = new Color(1, 1, 1, opacity);
        style.Draw(new Rect(band.x + 19 * s, band.y, width - 38 * s, height), Content(line), false, false, false, false);
        GUI.color = old;
    }
}
