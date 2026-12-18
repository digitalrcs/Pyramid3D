using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.TextAnchor;

public partial class Hud
{
    // One reader for possessions and discoveries. Fixed navigation never
    // scrolls off-screen, even when all six levels of notes are available.
    static readonly string[] Chapters = { "Satchel", "Gear", "Treasures", "Journal", "Codex", "Recent events" };
    readonly List<(string title, string body, Color colour)> entries = new List<(string, string, Color)>();
    int chapterIndex = -1, bookFrame = -10, bookRevision = -1, pageEvents, pageDiscoveries, pageHunts;
    LevelData bookLevel;
    GameState bookState;
    Vector2 pageScroll;
    float pageHeight;
    string pageTitle, pageDetail;

    internal int ActiveChapter => chapterIndex;

    internal bool OpenPage(int page)
    {
        if ((uint)page >= Chapters.Length) return false;
        if (chapterIndex != page || !game.InventoryOpen && !game.JournalOpen) Sound.Page();
        game.InventoryOpen = page < 3;
        game.JournalOpen = !game.InventoryOpen;
        game.ShopOpen = false;
        chapterIndex = page;
        bookFrame = Time.frameCount;
        pageScroll = Vector2.zero;
        bookRevision = -1;
        UiStyle.ChangedScreen();
        return true;
    }

    internal void ClosePage()
    {
        game.JournalOpen = game.InventoryOpen = game.ShopOpen = false;
        game.MenuClosedFrame = Time.frameCount;
        chapterIndex = -1;
        UiStyle.ChangedScreen();
    }

    internal void ReadPageKeys(Keyboard keys, Gamepad pad)
    {
        if (Controls.Pressed("Journal"))
        {
            if (game.JournalOpen) ClosePage(); else OpenPage(3);
            return;
        }
        if (Controls.Pressed("Inventory") || keys != null && keys.tabKey.wasPressedThisFrame)
        {
            if (game.InventoryOpen) ClosePage(); else OpenPage(0);
            return;
        }
        if (pad != null)
        {
            if (pad.leftShoulder.wasPressedThisFrame) OpenPage((chapterIndex + Chapters.Length - 1) % Chapters.Length);
            if (pad.rightShoulder.wasPressedThisFrame) OpenPage((chapterIndex + 1) % Chapters.Length);
            pageScroll.y -= pad.rightStick.ReadValue().y * 830 * MenuView.Scale * Time.unscaledDeltaTime;
        }
        if (keys == null) return;
        for (int i = 0; i < Chapters.Length; i++)
            if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) OpenPage(i);
        if (keys.pageDownKey.wasPressedThisFrame) pageScroll.y += 450 * MenuView.Scale;
        if (keys.pageUpKey.wasPressedThisFrame) pageScroll.y -= 450 * MenuView.Scale;
        if (keys.homeKey.wasPressedThisFrame) pageScroll.y = 0;
        if (keys.endKey.wasPressedThisFrame) pageScroll.y = pageHeight;
    }

    void Section(string name) => entries.Add((name, null, amber));
    void Entry(string title, string body = "", bool active = false) => entries.Add((title, body, active ? mint : ivory));

    void BindPage(GameState state)
    {
        entries.Clear();
        bookState = state;
        bookLevel = game.Level;
        bookRevision = chapterIndex;
        pageEvents = game.MessageRevision;
        pageDiscoveries = state.codex.Count;
        pageHunts = state.ibisKills;
        switch (chapterIndex)
        {
            case 0:
                pageTitle = state.inventory.Count + " of " + GameState.SatchelSize + " spaces used";
                pageDetail = "Bring relics to the altar in " + game.Level.rooms[0].name + " to free up space.";
                if (state.Warded) Entry("Tyet necklace   /   Worn", "You are protected from the daughters’ curse on every floor.", true);
                Section("In your satchel");
                if (state.inventory.Count == 0) Entry("Your satchel is empty", "Approach an object and press " + Controls.Name("Use") + " to pick it up.");
                foreach (string item in state.inventory)
                {
                    bool relic = System.Array.IndexOf(game.Level.relics, item) >= 0;
                    Entry(WorldBuilder.Capitalise(item), relic ? Codex.Relic(item).text :
                        item == "lamp" ? (state.lampOn ? "Lit" : "Unlit") + "   /   Press " + Controls.Name("Lamp") + " to switch the lamp." : "", relic);
                }
                Section("On the altar");
                foreach (string relic in game.Level.relics)
                {
                    bool placed = state.banked.Contains(relic);
                    Entry(placed || state.Has(relic) || Codex.Has(state, "relic:" + relic) ? WorldBuilder.Capitalise(relic) : "Undiscovered relic",
                        placed ? "On the altar" : state.Has(relic) ? "In your satchel" : "Still to collect", placed);
                }
                break;
            case 1:
                pageTitle = Weapons.Get(state.weapon).display + " equipped";
                pageDetail = "Hold " + Controls.Name("Weapon wheel (hold)") + " for the weapon wheel. Amber packs on the map mark fallen explorers.";
                Section("Supplies");
                Entry("Healing potions     " + state.potions + " / " + GameController.MaxPotions,
                    "Press " + Controls.Name("Potion") + " to restore " + GameController.PotionHealing + " health over " + GameController.PotionSeconds + " seconds.");
                Entry("Ammunition", "Arrows   " + state.arrows + "      Fire flasks   " + state.flasks + "      Scarab bombs   " + state.scarabBombs + "      Dynamite   " + state.dynamite);
                Entry("Gun ammo", Settings.Current.limitedAmmo
                    ? "Pistol   " + state.ammo.pistol + "      Shotgun   " + state.ammo.shotgun + "      Rifle   " + state.ammo.rifle
                    : "Unlimited");
                Entry("Protection", (state.hasShield ? "Hide shield" : "No shield") + "      " + state.ArmourStatus);
                if (!state.peaceful)
                    Entry("Tyet necklace", state.Warded ? "Worn around your neck. The daughters cannot slow you." :
                        "Buy at the trader’s stall for " + Shop.NecklacePrice + " coins. Protects you on every floor.", state.Warded);
                if (state.ibisFriend)
                    Entry("Sacred ibis", state.IbisRemaining > 0
                        ? $"Scarab kills left   {state.IbisRemaining} / {GameState.IbisLimit}     She also warns you of danger."
                        : "She has slain six scarabs and returned to her shrine.", state.IbisRemaining > 0);
                Section("Equipment");
                for (int i = 0; i < state.weapons.Count; i++)
                {
                    var info = Weapons.Get(state.weapons[i]);
                    bool held = info.id == state.weapon;
                    Entry((PadInput.Active ? "" : PlayerController.SlotLabel(i) + "     ") + info.display + (held ? "     /     In hand" : ""), "", held);
                }
                bool missing = false;
                foreach (var weapon in Weapons.All)
                {
                    if (state.weapons.Contains(weapon.id)) continue;
                    if (!missing) Section("Weapons to find");
                    missing = true;
                    Entry(weapon.display, ExpeditionCache.Hint(game, weapon.id));
                }
                break;
            case 2:
                pageTitle = Collectibles.TotalValue(state) + " treasure points";
                pageDetail = "Search clay jars for small treasures and check hidden chambers for gold.";
                Section("Hidden gold");
                Entry("Gold coins     " + state.coins + " / " + Secrets.TotalCoins + "       Idols     " + state.idols + " / 5");
                Section("Collected treasures");
                if (state.treasures.Count == 0) Entry("No treasures yet");
                foreach (var info in Collectibles.All)
                {
                    int count = 0;
                    foreach (string known in state.treasures) if (known == info.name) count++;
                    if (count > 0) Entry(WorldBuilder.Capitalise(info.name) + "    × " + count + "      /      " + info.value * count + " pts", info.about);
                }
                break;
            case 3:
                pageTitle = "Expedition journal";
                pageDetail = "Press " + Controls.Name("Hint") + " in a chamber for a clue. The map opens with " + Controls.Name("Map") + ".";
                Section("Your objective");
                Entry(game.Level.name, game.Level.objective);
                Section("Gate riddle");
                if (game.HasRiddle) Entry(game.Level.riddle);
                else Entry("Riddle undiscovered", state.level == 6 ? "Visit the archive in the study." : "Read the scribe’s tablet in the study.");
                Section("Tablets and notes");
                if (state.journal.Count == 0) Entry("No notes yet", "Read a tablet or inspect an inscription to record it here.");
                foreach (string entry in state.journal) Entry(entry);
                break;
            case 4:
                Codex.Progress(state, game.Level, game.SecretsFound, game.SecretsTotal, out int found, out int total);
                pageTitle = Codex.Percent(found, total) + "% discovered";
                pageDetail = found + " of " + total + " discoveries on this level. A lit lamp reveals cracks in hidden walls.";
                CodexEntries(state);
                break;
            default:
                pageTitle = "Recent events";
                pageDetail = "The latest events and clues from this expedition appear first.";
                Section("Most recent");
                if (game.Messages.Count == 0) Entry("No events yet");
                for (int i = game.Messages.Count - 1; i >= 0; i--)
                {
                    var message = game.Messages[i];
                    Entry(Tags.Replace(message.text, ""), "", message.important);
                }
                break;
        }
    }

    void CodexEntries(GameState state)
    {
        void Known(Codex.Entry item, string hint)
        {
            if (Codex.Has(state, item.id)) Entry(item.title, item.text);
            else Entry("Undiscovered", hint);
        }

        Section("Relics");
        foreach (var name in game.Level.relics) Known(Codex.Relic(name), "Find this relic to reveal its story.");
        Section("Hieroglyph");
        Known(Codex.Glyph(state.level), "Read this level’s tablet to learn the sign.");
        if (!state.peaceful)
        {
            Section("Foes");
            foreach (var kind in Codex.FoesOn(game.Level)) Known(Codex.Foe(kind), "Defeat this foe to learn its story.");
        }
        int stones = HistoryStones.Count(state.level);
        Section("History stones     " + HistoryStones.Read(state, state.level) + " / " + stones);
        if (stones > 0) Entry(HistoryStones.BonusPaid(state, state.level) ? "Bonus earned     +" + HistoryStones.Bonus :
            "Read every stone on this level for " + HistoryStones.Bonus + " points.");
        for (int i = 0; i < stones; i++) Known(HistoryStones.Entry(state.level, i), "Find this stone in the pyramid.");
        for (int number = 1; number < state.level; number++)
        {
            var glyph = Codex.Glyph(number);
            var previous = LevelLoader.Load(number);
            bool header = false;
            void Earlier(Codex.Entry item)
            {
                if (!Codex.Has(state, item.id)) return;
                if (!header) { Section("Level " + number + "    /    " + previous.name); header = true; }
                Entry(item.title, item.text);
            }
            Earlier(glyph);
            foreach (var relic in previous.relics) Earlier(Codex.Relic(relic));
            for (int i = 0; i < HistoryStones.Count(number); i++) Earlier(HistoryStones.Entry(number, i));
        }
        if (state.levelStars.Count > 0)
        {
            Section("Best ratings");
            for (int number = 1; number <= 6; number++)
            {
                int stars = Codex.BestStars(state, number);
                if (stars > 0) Entry("Level " + number + "      " + Codex.Medal(stars));
            }
        }
    }

    Rect ReadingTable(out float s)
    {
        s = MenuView.Scale;
        var area = new Rect((Screen.width - 1290 * s) / 2, (Screen.height - 942 * s) / 2, 1290 * s, 942 * s);
        if (Event.current.type == EventType.Repaint)
        {
            Fill(MenuView.ScreenArea, new Color32(4, 10, 12, 174));
            MenuView.Panel(area);
        }
        return area;
    }

    void DrawBook(GameState state)
    {
        if (chapterIndex < 0 || game.InventoryOpen != (chapterIndex < 3) || Time.frameCount > bookFrame + 1)
            OpenPage(game.InventoryOpen ? 0 : 3);
        bookFrame = Time.frameCount;
        var frame = ReadingTable(out float s);
        Rect R(float x, float y, float w, float h) => new Rect(frame.x + x * s, frame.y + y * s, w * s, h * s);
        if (Event.current.type == EventType.Repaint)
        {
            ExpeditionMarks.Draw(ExpeditionMarks.Mark.Scarab, frame.x + 63 * s, frame.y + 59 * s, 51 * s, amber);
            Label(R(111, 17, 760, 73), game.Level.name, 36 * s, ivory, true);
            Label(R(838, 21, 400, 65), "LEVEL " + state.level + "     /     " + Profiles.CurrentSafe, 21 * s, mint, true, MiddleRight);
        }
        for (int i = 0; i < Chapters.Length; i++)
        {
            string name = PadInput.Active ? Chapters[i] : Number(i + 1) + "   " + Chapters[i];
            if (MenuView.Button(R(39 + i * 203, 109, 199, 59), name, chapterIndex == i, 22)) OpenPage(i);
        }
        if (bookRevision != chapterIndex || bookState != state || bookLevel != game.Level ||
            pageEvents != game.MessageRevision || pageDiscoveries != state.codex.Count ||
            pageHunts != state.ibisKills) BindPage(state);
        Label(R(48, 205, 385, 55), pageTitle, 29 * s, amber, true);
        MenuView.Text(R(48, 277, 350, 155), pageDetail, 22 * s, MenuView.Muted, false, UpperLeft, true);
        MenuView.Line(frame.x + 48 * s, frame.y + 442 * s, 350 * s, MenuView.Rule);
        int row = 0;
        void Stat(string title, string value)
        {
            float y = 461 + 49 * row++;
            Label(R(48, y, 226, 46), title, 21 * s, MenuView.Muted);
            Label(R(279, y, 118, 46), value, 24 * s, ivory, true, MiddleRight);
        }
        Stat("Relics on altar", state.banked.Count + " / " + game.Level.relics.Length);
        Stat("Chambers visited", state.visited.Count + " / " + game.Level.rooms.Length);
        Stat("Secret rooms", game.SecretsFound + " / " + game.SecretsTotal);
        Stat("Coins to spend", Number(state.purse));
        if (!state.peaceful) Stat("Mummies defeated", Number(state.mummiesDefeated));
        Stat("Score", Number(state.score));
        if (state.cheated) Label(R(48, 777, 350, 43), "ASSISTED EXPEDITION", 18 * s, MenuView.Warning, true);
        Fill(R(442, 205, 1, 601), MenuView.Rule);
        ReadEntries(R(480, 202, 767, 613), s);
        MenuView.Line(frame.x + 40 * s, frame.y + 846 * s, 1210 * s, MenuView.Rule);
        string hint = PadInput.Active ? "Shoulder buttons change pages. Use the right stick to scroll."
            : "Use 1–6 to change pages. Scroll with the mouse wheel or Page Up and Page Down.";
        Label(R(43, 859, 900, 60), hint, 20 * s, MenuView.Muted);
        if (MenuView.Button(R(998, 859, 248, 59), "Back to game")) ClosePage();
    }

    void ReadEntries(Rect view, float s)
    {
        float width = view.width - 39 * s, y = 0;
        float DrawRows(bool paint)
        {
            y = 0;
            foreach (var row in entries)
            {
                bool heading = row.body == null;
                float titleSize = heading ? 25 : 23;
                if (heading && y > 0) y += 13 * s;
                float h = MenuView.Height(row.title, width, titleSize * s, heading || !string.IsNullOrEmpty(row.body));
                if (paint) MenuView.Text(new Rect(0, y, width, h), row.title, titleSize * s, row.colour,
                    heading || !string.IsNullOrEmpty(row.body), UpperLeft, true);
                y += h + 6 * s;
                if (!string.IsNullOrEmpty(row.body))
                {
                    h = MenuView.Height(row.body, width, 21 * s);
                    if (paint) MenuView.Text(new Rect(0, y, width, h), row.body, 21 * s, MenuView.Muted, false, UpperLeft, true);
                    y += h + 8 * s;
                }
                if (paint && !heading) MenuView.Line(0, y + 3 * s, width, MenuView.Rule);
                y += 15 * s;
            }
            return y;
        }

        pageHeight = DrawRows(false);
        pageScroll.y = Mathf.Clamp(pageScroll.y, 0, Mathf.Max(0, pageHeight - view.height));
        pageScroll = GUI.BeginScrollView(view, pageScroll, new Rect(0, 0, width, pageHeight), false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
        if (Event.current.type == EventType.Repaint) DrawRows(true);
        GUI.EndScrollView();
    }

    int selection;
    void DrawShop(GameState state)
    {
        var frame = ReadingTable(out float s);
        Rect R(float x, float y, float w, float h) => new Rect(frame.x + x * s, frame.y + y * s, w * s, h * s);
        Label(R(47, 20, 563, 64), game.ShoppingForWeapons ? "Trader’s armoury" : "Trader’s stall", 38 * s, amber, true);
        string shelf = game.ShoppingForWeapons ? "Supplies" : "Weapons";
        if (MenuView.Button(R(635, 24, 300, 60), shelf + (PadInput.Active ? "" : "    [Tab]"))) game.ChangeShelf();
        var stock = game.Stock;
        selection = Mathf.Clamp(selection, 0, stock.Length - 1);
        Label(R(47, 85, 940, 40), game.ShoppingForWeapons ? "Missed a weapon? You can buy it here or search fallen explorers." : "Buy supplies and equipment with coins from your purse.", 23 * s, MenuView.Muted);
        if (Event.current.type == EventType.Repaint)
            ExpeditionMarks.Draw(ExpeditionMarks.Mark.Coin, frame.x + 1019 * s, frame.y + 63 * s, 43 * s, amber);
        string Price(int n) => n + (n == 1 ? " coin" : " coins");
        Label(R(1056, 33, 192, 56), Price(state.purse), 29 * s, amber, true, MiddleRight);
        float step = 690f / stock.Length;
        for (int i = 0; i < stock.Length; i++)
        {
            var item = stock[i];
            var row = R(40, 143 + step * i, 769, step - 5);
            bool click = UiStyle.Hit(row, out bool hot);
            if (hot) selection = i;
            if (click) Shop.Buy(game, item.id);
            if (Event.current.type != EventType.Repaint) continue;
            string reason = Shop.Unavailable(state, item);
            Fill(row, hot ? new Color32(41, 63, 61, 250) : new Color32(21, 35, 38, 220));
            if (selection == i) Fill(new Rect(row.x, row.y, 4 * s, row.height), amber);
            float y = 143 + step * i;
            Label(R(53, y, 42, step - 5), item.id == "repair" ? "R" : Number((i + 1) % 10), 21 * s, MenuView.Muted, false, MiddleCenter);
            Label(R(109, y, 293, step - 5), item.display, 23 * s, ivory, true);
            Label(R(401, y, 153, step - 5), Price(Shop.Price(state, item)), 22 * s, amber, false, MiddleRight);
            Label(R(585, y, 202, step - 5), reason == "" ? item.id == "repair" ? "Repair" : "Buy" : WorldBuilder.Capitalise(reason), 20 * s,
                reason == "" ? mint : MenuView.Muted, true, MiddleRight);
        }
        var chosen = stock[selection];
        Label(R(861, 151, 385, 43), "ITEM DETAILS", 18 * s, mint, true);
        Label(R(861, 199, 385, 55), chosen.display, 27 * s, amber, true);
        MenuView.Text(R(861, 269, 365, 139), chosen.about, 22 * s, ivory, false, UpperLeft, true);
        MenuView.Text(R(861, 414, 365, 114), Shop.HitText(game, chosen.id), 22 * s, mint, true, UpperLeft, true);
        MenuView.Line(frame.x + 861 * s, frame.y + 537 * s, 365 * s, MenuView.Rule);
        Label(R(861, 560, 368, 45), "Your supplies", 24 * s, ivory, true);
        Label(R(861, 616, 364, 39), "Potions    " + state.potions + " / " + GameController.MaxPotions + "        Arrows    " + state.arrows, 22 * s, MenuView.Muted);
        Label(R(861, 661, 364, 39), state.ArmourStatus, 22 * s, MenuView.Muted);
        string notice = Shop.LastSale;
        MenuView.Text(R(861, 724, 374, 105), notice.Length > 0 ? notice : "Look for coins in jars and hidden chambers.", 21 * s, notice.Length > 0 ? mint : MenuView.Muted, false, UpperLeft, true);
        MenuView.Line(frame.x + 40 * s, frame.y + 846 * s, 1210 * s, MenuView.Rule);
        string hint = PadInput.Active ? "Choose an item and press " + PadInput.Label("Use") + " to buy."
            : game.ShoppingForWeapons ? "Click an item or press its key to buy. Tab returns to supplies."
            : "Click an item or press its key to buy. Press R to repair armour.";
        Label(R(46, 861, 916, 59), hint, 20 * s, MenuView.Muted);
        if (MenuView.Button(R(998, 859, 248, 59), "Leave stall")) ClosePage();
    }
}
