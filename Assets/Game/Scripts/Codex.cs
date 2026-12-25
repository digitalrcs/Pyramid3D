// Codex.cs
// Version 2.17: the relic codex. A record that fills in as the explorer plays:
//   Relics      - each relic, written up when it is first picked up.
//   Foes        - each kind of enemy, written up when the first one falls.
//   Hieroglyphs - one sacred sign per level, learned when that level's tablet is read.
// Each level also shows a completion percentage: its relics, its hieroglyph, the kinds
// of foe that live on it (not in peaceful expeditions) and its hidden chambers.
//
// It also holds the end-of-level summary (time, kills, hidden chambers, treasure) and
// its star rating:
//   Bronze - the level is complete.
//   Silver - two of: every hidden chamber found, finished under par time, no blackouts or falls.
//   Gold   - all three.
//
// Unlocked entries are kept in GameState.codex as ids ("relic:sun disk", "foe:Cobra", "glyph:1").

using System.Collections.Generic;
using UnityEngine;

public static class Codex
{
    public class Entry
    {
        public string id, title, text;
        public Entry(string id, string title, string text) { this.id = id; this.title = title; this.text = text; }
    }

    // Par time for a level, in minutes (tune after play testing).
    public static float ParMinutes(int level) => 15f + 3f * (level - 1);

    public const int SilverBonus = 50, GoldBonus = 150;

    // ----- Entries -----

    public static bool IsRelic(string name) => name != null && relicLore.ContainsKey(name);

    static readonly Dictionary<string, string> relicLore = new Dictionary<string, string>
    {
        { "golden scarab", "Khepri's beetle, who rolls the sun up out of the night. Laid on the heart of the dead so the heart would not speak against them." },
        { "ivory ibis", "The bird of Thoth, lord of writing and reckoning. Scribes kept a small ibis on the desk for a steady hand." },
        { "sun disk", "The disk of Ra, carried between a pair of horns. Its gold was beaten so thin that lamplight shines through it." },
        { "lapis tablet", "Deep blue stone from far beyond the desert, cut with a prayer for the Nile flood to come on time." },
        { "bronze heron", "The Bennu, the heron of rebirth, who stood on the first mound of land to rise from the waters." },
        { "crystal vessel", "Rock crystal hollowed by months of patient grinding. It held sacred oil for the opening of the mouth." },
        { "silver crescent", "The moon of Khonsu, the night traveller. Silver was rarer than gold along the Nile." },
        { "star sapphire", "A blue stone with a six-rayed star caught inside, said to be a piece of Nut's night body." },
        { "obsidian eye", "A black eye of volcanic glass from a statue's face. Priests called it the eye that sees in the dark." },
        { "amber mask", "A small funerary mask of resin and gold leaf, made for a child of the royal house." },
        { "golden reed", "A scribe's reed pen cast in gold, buried so that the dead could keep writing in the next world." },
        { "echo pearl", "A pearl from the Red Sea, set in a ring of bronze. Held to the ear, it seems to answer back." },
        { "jade heart", "A green heart scarab. In the Hall of Judgment the heart is weighed against the feather of Maat." },
        { "royal seal", "The cylinder seal of a vizier. Rolled across wet clay, it closed tombs, granaries and treaties." },
        { "serpent crown", "The uraeus, the rearing cobra worn on the royal brow, who spits fire at the king's enemies." },
        { "feather of maat", "The single ostrich feather of truth and order. A heart lighter than this feather passes on." },
        { "ankh of ages", "The sign of life, made in faience the colour of the Nile. Gods hold it to the lips of kings." },
        { "solar heart", "A sunstone set in gold, said to hold the first sunrise. The last relic of the pyramid." },
    };

    static readonly Dictionary<EnemyKind, string> foeLore = new Dictionary<EnemyKind, string>
    {
        { EnemyKind.Mikhail, "Two thousand years after his last feast, Mikhail still walks the halls with the royal vintage. His toast gives him away. Step aside as his shoulder draws back, block the bottle, or interrupt the throw with a heavy blow." },
        { EnemyKind.Mummy, "The wrapped dead of the pyramid, woken by the breaking of the seals. Slow, but they do not tire." },
        { EnemyKind.Guardian, "Tomb guardians sworn to the pharaoh in life and bound to the halls in death. Some carry the keys of the gate." },
        { EnemyKind.Scarab, "Swarms of flesh-eating beetles bred in the dark. Natron smoke from a scarab bomb drives them out." },
        { EnemyKind.Boss, "Anubis, the jackal-headed guardian of the stair. He weighs every explorer who comes to the gate." },
        { EnemyKind.Skeleton, "The bones of the workers who sealed themselves in with the king, still holding their copper blades." },
        { EnemyKind.Eel, "A pair patrol the flooded halls. Dodge the open jaws, then strike along the flanks. Their seal guards a vault beneath the ledge." },
        { EnemyKind.Cobra, "Desert cobras that nest in the warm stone. A spread hood is the only warning." },
        { EnemyKind.Bat, "Tomb bats that hang in the high shafts and dive at any light." },
        { EnemyKind.Scorpion, "Giant scorpions of Serqet, armoured and patient. Strike the joints, not the shell." },
        { EnemyKind.Wraith, "Sand wraiths, the restless souls whose hearts failed the weighing. They fade in and out of the air." },
        { EnemyKind.Priest, "Fire priests of the old temple, who still keep the braziers lit and throw their flames at intruders." },
    };

    static readonly string[] glyphTitles = { "Ankh", "Djed pillar", "Was sceptre", "Eye of Horus", "Kheper", "Feather of Maat" };
    static readonly string[] glyphLore =
    {
        "A looped cross: life itself. Gods carry it by the loop and offer it to the living and the dead.",
        "The backbone of Osiris: stability. Raising the djed was a festival of the kingdom standing firm.",
        "A forked staff with an animal head: power and rule, carried by gods and by kings.",
        "The wedjat, the healed eye of the falcon god: protection, health and things made whole again.",
        "The scarab sign: to come into being, to change. The morning sun rising from the horizon.",
        "The single feather: truth, balance and order, the law that holds the world together.",
    };

    public static Entry Relic(string relic) =>
        new Entry("relic:" + relic, Capital(relic), relicLore.TryGetValue(relic, out string lore) ? lore : "A relic of the pyramid.");

    public static Entry Foe(EnemyKind kind) =>
        new Entry("foe:" + kind, Mummy.NameOf(kind), foeLore.TryGetValue(kind, out string lore) ? lore : "");

    public static Entry Glyph(int level)
    {
        int i = Mathf.Clamp(level - 1, 0, glyphTitles.Length - 1);
        return new Entry("glyph:" + level, glyphTitles[i], glyphLore[i]);
    }

    // ----- Unlocking -----

    public static bool Has(GameState state, string id) => state.codex.Contains(id);

    // Adds an entry. Says so once, with a soft chime. Returns true when it was new.
    public static bool Unlock(GameState state, Entry entry)
    {
        if (state == null || entry == null || state.codex.Contains(entry.id)) return false;
        state.codex.Add(entry.id);
        GameController game = GameController.Instance;
        if (game != null) game.Say("<color=#E0B04A>Codex:</color> " + entry.title + " (" + Controls.Name("Journal") + ")");
        Sound.Play("puzzle", 0.35f, 0f);
        return true;
    }

    public static void FoeDefeated(GameState state, EnemyKind kind) => Unlock(state, Foe(kind));
    public static void RelicFound(GameState state, string relic) => Unlock(state, Relic(relic));
    public static void TabletRead(GameState state, int level) => Unlock(state, Glyph(level));

    // ----- Completion of a level -----

    // The kinds of foe that live on this level (from its spawn list).
    public static List<EnemyKind> FoesOn(LevelData level)
    {
        List<EnemyKind> kinds = new List<EnemyKind>();
        void add(EnemyKind kind) { if (!kinds.Contains(kind)) kinds.Add(kind); }
        foreach (SpawnData spawn in level.spawns)
            switch (spawn.kind)
            {
                case "mummy": add(EnemyKind.Mummy); break;
                case "guardian": case "keyguard": add(EnemyKind.Guardian); break;
                case "boss": add(EnemyKind.Boss); break;
                case "skeletons": add(EnemyKind.Skeleton); break;
                case "scarabs": add(EnemyKind.Scarab); break;
                case "cobras": add(EnemyKind.Cobra); break;
                case "bats": add(EnemyKind.Bat); break;
                case "scorpion": add(EnemyKind.Scorpion); break;
                case "wraith": add(EnemyKind.Wraith); break;
                case "priest": add(EnemyKind.Priest); break;
            }
        add(EnemyKind.Mikhail);
        if (Secrets.HasGrotto(level.number)) add(EnemyKind.Eel);
        return kinds;
    }

    // Found and total for the level being played. Hidden chambers count only on the current level.
    public static void Progress(GameState state, LevelData level, int secretsFound, int secretsTotal, out int found, out int total)
    {
        found = 0; total = 0;
        foreach (string relic in level.relics) { total++; if (Has(state, "relic:" + relic)) found++; }
        total++; if (Has(state, "glyph:" + level.number)) found++;
        if (!state.peaceful)
            foreach (EnemyKind kind in FoesOn(level)) { total++; if (Has(state, "foe:" + kind)) found++; }
        total += secretsTotal;
        found += Mathf.Min(secretsFound, secretsTotal);
        // Version 2.17: the level's history stones.
        total += HistoryStones.Count(level.number);
        found += HistoryStones.Read(state, level.number);
    }

    public static int Percent(int found, int total) => total <= 0 ? 100 : Mathf.RoundToInt(100f * found / total);

    // ----- End of level summary -----

    public class Summary
    {
        public int level, stars, kills, secretsFound, secretsTotal, treasure, mishaps, percent, bonus;
        public int historyRead, historyTotal, historyBonus;     // Version 2.17: history stones and their bonus (already added to the score when the last stone was read).
        public float seconds, parSeconds;
        public bool allSecrets => secretsFound >= secretsTotal;
        public bool underPar => seconds <= parSeconds;
        public bool clean => mishaps == 0;
    }

    public static Summary Build(GameState state, LevelData level, int secretsFound, int secretsTotal)
    {
        Summary s = new Summary
        {
            level = level.number, seconds = state.levelSeconds, parSeconds = ParMinutes(level.number) * 60f,
            kills = state.levelKills, secretsFound = secretsFound, secretsTotal = secretsTotal,
            treasure = state.levelTreasure, mishaps = state.levelMishaps,
            historyRead = HistoryStones.Read(state, level.number), historyTotal = HistoryStones.Count(level.number),
            historyBonus = HistoryStones.BonusPaid(state, level.number) ? HistoryStones.Bonus : 0,
        };
        int met = (s.allSecrets ? 1 : 0) + (s.underPar ? 1 : 0) + (s.clean ? 1 : 0);
        s.stars = met >= 3 ? 3 : met == 2 ? 2 : 1;
        s.bonus = s.stars == 3 ? GoldBonus : s.stars == 2 ? SilverBonus : 0;
        Progress(state, level, secretsFound, secretsTotal, out int found, out int total);
        s.percent = Percent(found, total);
        return s;
    }

    // Keeps the best rating for each level ("level:stars").
    public static void RecordStars(GameState state, int level, int stars)
    {
        int best = BestStars(state, level);
        if (stars <= best) return;
        state.levelStars.RemoveAll(entry => entry.StartsWith(level + ":"));
        state.levelStars.Add(level + ":" + stars);
    }

    public static int BestStars(GameState state, int level)
    {
        foreach (string entry in state.levelStars)
        {
            string[] parts = entry.Split(':');
            if (parts.Length == 2 && parts[0] == level.ToString() && int.TryParse(parts[1], out int stars)) return stars;
        }
        return 0;
    }

    public static string Medal(int stars) => stars >= 3 ? "GOLD" : stars == 2 ? "SILVER" : "BRONZE";
    public static string MedalColour(int stars) => stars >= 3 ? "#FFD34D" : stars == 2 ? "#D8DEE6" : "#C98A4B";

    public static string Clock(float seconds)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return (s / 60) + ":" + (s % 60).ToString("00");
    }

    static string Capital(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
}
