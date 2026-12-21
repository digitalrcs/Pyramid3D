using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.TextAnchor;

// The Blender contact sheet and its name table travel together. Look up by
// identity so loot order and the order of the six levels can change safely.
internal static class SatchelArt
{
    static Texture2D sheet;
    static readonly Dictionary<string, Rect> slots = new();
    internal static bool Has(string id)
    {
        if (!sheet)
        {
            sheet = Resources.Load<Texture2D>("Menu/Satchel");
            var names = Resources.Load<TextAsset>("Menu/Satchel");
            if (!sheet || !names) return false;
            int i = 0;
            foreach (string name in names.text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                slots[name.Trim()] = new Rect(i%8*.125f, (7-i/8)*.125f, .125f,.125f);
                ++i;
            }
        }
        return !string.IsNullOrEmpty(id) && slots.ContainsKey(id);
    }

    internal static void Draw(string id, Rect rect, bool dim)
    {
        if (!Has(id))
        {
            ExpeditionMarks.Draw(ExpeditionMarks.Mark.GemOutline,rect.center.x,rect.center.y,rect.height*.57f,MenuView.Muted);
            return;
        }
        var was = GUI.color;
        var uv = slots[id];
        GUI.color = new Color(0,0,0,.56f);
        GUI.DrawTextureWithTexCoords(new Rect(rect.x+2,rect.y+3,rect.width,rect.height),sheet,uv);
        GUI.color = dim ? new Color(.73f,.71f,.67f,.55f) : Color.white;
        GUI.DrawTextureWithTexCoords(rect,sheet,uv);
        GUI.color = was;
    }
}

public partial class Hud
{
    readonly struct DisplayItem
    {
        internal readonly string icon, name, type, description, state;
        internal readonly bool dim;
        internal DisplayItem(string icon, string name, string type, string description, string state, bool dim)
        {
            this.icon = icon; this.name = name; this.type = type; this.description = description;
            this.state = state; this.dim = dim;
        }
    }

    readonly List<DisplayItem> possessions = new(16);
    int selectedItem;
    Vector2 pointerAt;
    bool observing;

#if PYRAMID_QA
    internal bool Examine(string key, string type, string state)
    {
        selectedItem = possessions.FindIndex(entry => entry.icon == key && entry.type == type &&
            entry.state == state && !string.IsNullOrEmpty(entry.description));
        observing = false;
        if (selectedItem>=0) return SatchelArt.Has(key);
        selectedItem=0;
        return false;
    }
    internal bool NoMissingIcons() => possessions.TrueForAll(entry =>
        string.IsNullOrEmpty(entry.icon) || SatchelArt.Has(entry.icon));
#endif

    void InspectKeys(Keyboard k, Gamepad pad)
    {
        int dx = (k?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true ? -1 : 0)
            + (k?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true ? 1 : 0);
        int dy = (k?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true ? -1 : 0)
            + (k?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true ? 1 : 0);
        if (dx == 0 && dy == 0 || possessions.Count == 0) return;
        int row = chapterIndex == 0 ? (selectedItem < 3 ? 0 : 1 + (selectedItem-3)/4) : selectedItem/4;
        int next = selectedItem + dx + 4*dy;
        if (chapterIndex == 0 && (row == 0 && dy > 0 || row == 1 && dy < 0))
            next = row == 0 ? selectedItem + 3 : Mathf.Min(2,selectedItem - 3);
        selectedItem = Mathf.Clamp(next,0,possessions.Count-1);
        observing = false;
    }

    void BindPossessions(GameState s)
    {
        possessions.Clear();
        void Add(string icon, string name, string type, string description, string state, bool dim = false)
            => possessions.Add(new DisplayItem(icon, name, type, description, state, dim));
        if (chapterIndex == 0)
        {
            pageTitle = $"Satchel    {s.inventory.Count} / {GameState.SatchelSize}";
            pageDetail = $"{s.banked.Count} of {game.Level.relics.Length} relics offered";
            foreach (string relic in game.Level.relics)
            {
                bool banked = s.banked.Contains(relic), held = s.Has(relic);
                bool seen = banked || held || Codex.Has(s, "relic:" + relic);
                string name = seen ? WorldBuilder.Capitalise(relic) : "Unknown relic";
                string status = banked ? "Offered" : held ? "In satchel" : "Undiscovered";
                string use = banked ? "The matching figure now shines in Anubis’s chamber."
                    : held ? "Place this relic on the altar in " + game.Level.rooms[0].name + ". It lights a figure in Anubis’s chamber."
                    : "Find this relic and carry it back to the starting altar.";
                Add(seen ? relic : "",name,"Relic", use + (seen ? "\n\n" + Codex.Relic(relic).text : ""),status,!held && !banked);
            }
            foreach (string item in s.inventory)
            {
                if (System.Array.IndexOf(game.Level.relics,item) >= 0) continue;
                bool lamp = item == "lamp";
                string purpose = lamp ? "Use " + Controls.Name("Lamp") + " to switch the lamp. Hold the flame close to unlit sconces to light them."
                    : QuestItems.Purpose(game.Level, s, item);
                Add(item,WorldBuilder.Capitalise(item),lamp ? "Equipment" : "Puzzle item",purpose,
                    lamp ? s.lampOn ? "Lit" : "Unlit" : "In satchel");
            }
            if (selectedItem == 0 && possessions.Count > 3 && possessions[0].dim)
                selectedItem = possessions.FindIndex(item => !item.dim);
        }
        else if (chapterIndex == 1)
        {
            pageTitle = Weapons.Get(s.weapon).display + " equipped";
            pageDetail = Settings.Current.limitedAmmo ? "Limited gun ammunition" : "Unlimited gun ammunition";
            foreach (var weapon in Weapons.All)
            {
                string id = weapon.id;
                int slot = s.weapons.IndexOf(id);
                bool owned = slot >= 0;
                string icon = id switch { "shotgun" => "weapon_shotgun", "ibisfeed" => "grain", "fists" or "scarabbomb" => id, _ => weapon.model };
                string body = id switch {
                    "fists" => "The daughters of the pharaoh can only be banished by a punch.",
                    "pistol" => "Aim for the head. Look for more rounds in chests, tombs and abandoned gear.",
                    "shotgun" => "A wide spread at close range. Search the fallen explorers for more shells.",
                    "khopesh" => "The hooked bronze blade cuts in a broad arc. Raise it to parry an incoming strike.",
                    "axe" => "A slow, heavy blow. Give yourself room to finish the swing.",
                    "bow" => "Aim ahead of a moving target. Recover arrows or restock at the trader.",
                    "flask" => "Ignites a patch of floor. Keep your distance from the flames.",
                    "scarabbomb" => "Cleanses a room or passage of scarabs for the rest of this floor.",
                    "ibisfeed" => "Throw one pouch on dry ground after your ibis leaves. She returns to hunt six more scarabs.",
                    _ => "An explosive charge with a short fuse. Get away from the blast."
                };
                string stock = id switch {
                    "pistol" or "shotgun" => Settings.Current.limitedAmmo ? s.ammo.Count(id) + (id == "pistol" ? " rounds" : " shells") : "Unlimited",
                    "bow" => s.arrows + " arrows", "flask" => s.flasks + " flasks", "dynamite" => s.dynamite + " sticks",
                    "ibisfeed" => s.ibisFeed == 1 ? "1 pouch" : s.ibisFeed + " pouches",
                    "scarabbomb" => s.scarabBombs + " bombs", _ => id == s.weapon ? "In hand" : "Carried" };
                if (!owned)
                    body = id != "ibisfeed" ? ExpeditionCache.Hint(game,id) :
                        s.ibisFriend ? "Buy another pouch for 50 copper at the trader. Throw it after your ibis leaves." :
                        "Feed the ibis at the level 1 arch to unlock feed at the trader for 50 copper per pouch.";
                else
                {
                    body += "\n\n" + (PadInput.Active ? "" : PlayerController.SlotLabel(slot) + "   /   ") +
                        "Hold " + Controls.Name("Weapon wheel (hold)") + " for the weapon wheel.";
                    if (Weapons.IsGun(id) && !Settings.Current.limitedAmmo)
                        body += "  Reserve kept   " + s.ammo.Count(id);
                }
                Add(icon,weapon.display,id == s.weapon ? "Equipped" : id == "ibisfeed" ? "Throwable" : "Weapon",body,owned ? stock : id == "ibisfeed" ? "At trader" : "To find",!owned);
            }
            Add("pickup_potion","Healing potion","Medicine","Press " + Controls.Name("Potion") + " to restore " +
                GameController.PotionHealing + " health over " + GameController.PotionSeconds + " seconds.",
                s.potions + " / " + GameController.MaxPotions, s.potions == 0);
            Add("weapon_shield","Hide shield","Protection","Raise the shield to cover yourself against attacks.",
                s.hasShield ? "Carried" : "To find",!s.hasShield);
            Add("magic_armor","Armour","Protection","Absorbs hits until it breaks. Repair it at the trader’s stall.",
                s.hasArmour ? s.durability + "%" : "To find",!s.hasArmour);
            if (!s.peaceful) Add("tyet_necklace","Tyet necklace","Protection",s.Warded ? "You are protected from the daughters’ curse on every floor."
                : "Buy it from the trader for " + Shop.NecklacePrice + " copper to resist the curse.",s.Warded ? "Worn" : "At trader",!s.Warded);
            if (s.ibisFriend) Add("ivory ibis","Sacred ibis","Companion",s.IbisRemaining > 0 ? "Warns of danger and pecks nearby scarabs."
                : "She has returned to her shrine. Throw ibis feed to call her back for another six scarab kills.", s.IbisRemaining + " hunts left", s.IbisRemaining == 0);
        }
        else
        {
            pageTitle = Collectibles.TotalValue(s) + " treasure points";
            pageDetail = s.purse + " copper to spend";
            Add("coin_1","Gold coins","Treasure","Each gold coin adds " + Shop.GoldCoin + " copper to your purse. Spending copper keeps your discovery count.",
                s.coins + " / " + Secrets.TotalCoins, s.coins == 0);
            Add("golden_idol","Golden idols","Treasure","Explore the hidden chambers to recover the idols.",
                s.idols + " / 5", s.idols == 0);
            foreach(var info in Collectibles.All)
            {
                int n = 0;
                foreach(string known in s.treasures) if(known == info.name) ++n;
                if (n != 0) Add(info.model, WorldBuilder.Capitalise(info.name), "Treasure", info.about, $"{n}   /   {n*info.value} pts");
            }
        }
        selectedItem = Mathf.Clamp(selectedItem,0,possessions.Count-1);
    }

    void DrawPossessions(Rect frame, float s)
    {
        Rect R(float x, float y, float w, float h) => new Rect(frame.x + x*s,frame.y + y*s,w*s,h*s);
        bool packPage = chapterIndex == 0;
        Rect Cell(int i)
        {
            if (!packPage) return R(477 + i%4*194,203 + i/4*156,181,145);
            if (i < 3) return R(477 + i*258,248,245,178);
            return R(477 + (i-3)%4*194,497 + (i-3)/4*165,181,154);
        }
        if (possessions.Count == 0) return;
        var e = Event.current;
        if (e.mousePosition != pointerAt || e.type == EventType.MouseDown)
        {
            pointerAt = e.mousePosition;
            observing = true;
        }
        if (observing)
            for (int i=0; i<possessions.Count; i++)
                if (Cell(i).Contains(pointerAt)) { selectedItem = i; break; }
        if (e.type != EventType.Repaint) return;
        if (packPage)
        {
            Label(R(477,187,370,50),"RELICS",22*s,amber,true);
            Label(R(876,187,369,50),pageDetail,21*s,mint,true,MiddleRight);
            Label(R(477,438,755,49),"PUZZLE ITEMS & EQUIPMENT",21*s,amber,true);
            if (possessions.Count == 3)
                MenuView.Text(R(477,510,714,120),"Tools you pick up will appear here. Each one explains where to use it.",
                    22*s,MenuView.Muted,false,UpperLeft,true);
        }
        for (int i=0; i<possessions.Count; i++)
        {
            Rect tile = Cell(i);
            var item = possessions[i];
            bool active = i == selectedItem;
            float edge = active ? Mathf.Max(2,s*3) : Mathf.Max(1,s);
            Fill(tile, active ? amber : MenuView.Rule);
            Fill(new Rect(tile.x+edge,tile.y+edge,tile.width-edge*2,tile.height-edge*2),
                active ? new Color32(42,56,53,255) : new Color32(14,25,27,236));
            float side = tile.height-58*s;
            SatchelArt.Draw(item.icon,new Rect(tile.center.x-side*.5f,tile.y+3*s,side,side),item.dim);
            Label(new Rect(tile.x+8*s,tile.yMax-55*s,tile.width-16*s,27*s),item.name,21*s,
                item.dim ? MenuView.Muted : ivory,true,MiddleCenter);
            Label(new Rect(tile.x+5*s,tile.yMax-30*s,tile.width-10*s,26*s),item.state,18*s,
                item.dim ? MenuView.Muted : mint,false,MiddleCenter);
        }
        // Dock the inspection panel so the tooltip never hides adjacent items.
        var chosen = possessions[selectedItem];
        Label(R(47,190,370,49),pageTitle,27*s,amber,true);
        Label(R(47,242,370,36),packPage ? "Relics and tools share eight spaces" : pageDetail,19*s,MenuView.Muted);
        MenuView.Line(frame.x+47*s,frame.y+296*s,370*s,MenuView.Rule);
        SatchelArt.Draw(chosen.icon,R(137,306,182,182),chosen.dim);
        Label(R(45,490,375,36),chosen.type.ToUpperInvariant(),18*s,mint,true,MiddleCenter);
        Label(R(45,525,375,51),chosen.name,30*s,ivory,true,MiddleCenter);
        var text = R(49,593,368,221);
        float font = 21*s;
        while(font > 16*s && MenuView.Height(chosen.description,text.width,font) > text.height) font -= .5f;
        MenuView.Text(text,chosen.description,font,MenuView.Muted,false,UpperLeft,true);
        Fill(R(446,205,1,601),MenuView.Rule);
    }
}
