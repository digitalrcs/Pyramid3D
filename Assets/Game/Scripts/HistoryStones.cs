// HistoryStones.cs
// Version 2.17: history stones. Carved steles stand in the chambers of every level
// (at least four per level, never in the starting camp). Each one tells a true piece
// of pyramid history. Reading a stone (E) copies it into the journal's codex; reading
// every stone on a level earns a bonus, shown in the end-of-level summary.
//
// Facts were checked against museum and encyclopedia sources (December 2026):
// Wikipedia (Great Pyramid, Bent Pyramid, Khufu ship, Diary of Merer, Nubian pyramids,
// ScanPyramids, Pyramid Texts, Mask of Tutankhamun), World History Encyclopedia
// (Step Pyramid, Great Sphinx), PBS NOVA "Who Built the Pyramids?", Archaeology
// magazine (wet sand study, 2014).
//
// Unlocked stones are kept in GameState.codex as "history:<level>:<index>". The bonus,
// once paid, is kept as "historybonus:<level>", so no new save fields are needed.

using System.Collections.Generic;
using UnityEngine;

public static class HistoryStones
{
    public const int Bonus = 100;      // Score for reading every stone on a level.

    public class Stone
    {
        public string title, text;
        public Stone(string title, string text) { this.title = title; this.text = text; }
    }

    // One list per level (1 to 6). Each list holds at least four stones.
    static readonly Stone[][] stones =
    {
        new[]   // Level 1: the first pyramids
        {
            new Stone("The Step Pyramid", "Around 2670 BC King Djoser of the Third Dynasty was buried beneath the Step Pyramid at Saqqara: six stone platforms stacked one upon another, about 62 metres high. It is the oldest great building of cut stone in Egypt."),
            new Stone("Imhotep", "The Step Pyramid was designed by Imhotep, Djoser's vizier. His name was carved beside the king's on a statue base, a rare honour. Centuries later Egyptians worshipped him as a god of wisdom and medicine."),
            new Stone("The Bent Pyramid", "King Sneferu's pyramid at Dahshur rises at about 54 degrees, then changes to about 43 degrees partway up. The builders probably lowered the angle because the structure was showing signs of strain."),
            new Stone("The Red Pyramid", "Sneferu then built the Red Pyramid nearby at a gentler 43 degrees from the ground up. Named for the reddish tint of its stone, it stands about 105 metres high and became his tomb."),
        },
        new[]   // Level 2: the Great Pyramid
        {
            new Stone("Khufu's mountain", "The Great Pyramid was built for King Khufu around 2600 BC, over about 26 years. At about 146 metres it remained the tallest structure on Earth for more than 3,800 years, until the spire of Lincoln Cathedral rose higher in 1311."),
            new Stone("Two million blocks", "An estimated 2.3 million blocks went into the Great Pyramid, many weighing about 2.5 tonnes. The granite roof beams of the King's Chamber came from Aswan, more than 900 kilometres away; the largest weigh 25 to 80 tonnes."),
            new Stone("True north", "The sides of the Great Pyramid line up with north, south, east and west to within about a tenth of a degree. How the builders found the directions so precisely, by the stars or by the sun, is still debated."),
            new Stone("The diary of Merer", "In 2013 archaeologists at Wadi al-Jarf on the Red Sea found the oldest inscribed papyri known. Among them is the logbook of an inspector named Merer, whose crew shipped white limestone from the Tura quarries to Giza for Khufu's pyramid."),
            new Stone("Hidden spaces", "In 2017 scientists tracking cosmic-ray particles called muons found a large hidden void, at least 30 metres long, above the Grand Gallery of the Great Pyramid. In 2023 they confirmed a sealed corridor behind the north face."),
        },
        new[]   // Level 3: the plateau of Giza
        {
            new Stone("Khafre's pyramid", "Khufu's son Khafre built the second pyramid at Giza, about 136 metres high today. It stands on higher ground, so it can look taller than his father's, and near its peak it still keeps some of its smooth casing stones."),
            new Stone("The Great Sphinx", "The Great Sphinx, about 73 metres long and 20 metres high, was carved from the limestone of the plateau, most likely for Khafre. Around 1400 BC Thutmose IV cleared the sand from it and set up a stele telling of a dream that promised him the throne."),
            new Stone("Menkaure's pyramid", "The third pyramid, built for Menkaure, is the smallest of the three, first about 65 metres high. Its lowest courses were cased in red granite brought down the Nile from Aswan."),
            new Stone("Khufu's boat", "In 1954 Kamal el-Mallakh opened a sealed pit beside the Great Pyramid and found a dismantled boat of Lebanese cedar in 1,224 pieces. Rebuilt, it is 43.4 metres long and now rests in the Grand Egyptian Museum."),
        },
        new[]   // Level 4: the builders
        {
            new Stone("Paid workers", "The pyramids were not built by slaves. From 1990 the tombs of the workers were found beside the pyramids of Giza: they were buried with honour near their kings, and their bones show that injured men were given medical care."),
            new Stone("The lost city", "South of the Sphinx, archaeologist Mark Lehner uncovered a town of the pyramid builders with bakeries and storerooms. Modern estimates put the workforce at a few thousand to perhaps 30,000, far below the 100,000 told by Herodotus."),
            new Stone("Gangs with names", "Work crews named themselves after their king, such as the 'Friends of Khufu' and the 'Drunkards of Menkaure'. Crew marks painted in the sealed chambers above the King's Chamber are among the few places Khufu's name appears inside his pyramid."),
            new Stone("Wet sand", "A painting in the tomb of Djehutihotep, from about 1900 BC, shows 172 men hauling a colossal statue on a sledge while one man pours water on the sand ahead. In 2014 physicists showed that sand of the right dampness makes a sledge far easier to pull."),
        },
        new[]   // Level 5: words for eternity
        {
            new Stone("The Pyramid Texts", "The oldest religious writings known were carved inside the pyramid of Unas, last king of the Fifth Dynasty, around 2350 BC. Hundreds of spells cover the walls of his burial chamber to help the king rise and join the gods."),
            new Stone("The Book of the Dead", "From about 1550 BC Egyptians were buried with the Book of the Dead, illustrated scrolls of spells. In Spell 125 the heart is weighed against the feather of Maat while Thoth records the verdict and Ammit waits to devour the unworthy."),
            new Stone("Seventy days", "Making a mummy took about seventy days. The body was dried for weeks in natron salt, then wrapped in many layers of linen, with protective amulets tucked between the layers."),
            new Stone("The Sons of Horus", "The organs were kept in four canopic jars guarded by the Sons of Horus: Imsety, with a human head, for the liver; Hapy the baboon for the lungs; Duamutef the jackal for the stomach; and Qebehsenuef the falcon for the intestines."),
        },
        new[]   // Level 6: after the pyramids
        {
            new Stone("The Valley of the Kings", "After about 1550 BC the kings stopped building pyramids and were buried in rock-cut tombs in the Valley of the Kings at Thebes, perhaps to hide them from robbers. A natural pyramid-shaped peak, el-Qurn, rises above the valley."),
            new Stone("Tutankhamun", "On 4 November 1922 Howard Carter's team uncovered the first step down to Tutankhamun's tomb. The king's funerary mask holds more than 10 kilograms of gold, and his innermost coffin is made of solid gold."),
            new Stone("The pyramids of Kush", "The kings of Kush, in today's Sudan, built about 255 pyramids at El-Kurru, Nuri, Jebel Barkal and Meroe, more than twice Egypt's number. They are smaller and steeper, rising at about 70 degrees."),
            new Stone("Reading the signs", "The Rosetta Stone, found in 1799, carries one decree in hieroglyphs, Demotic and Greek. With its help Jean-Francois Champollion announced in 1822 that he could read hieroglyphs, after more than 1,400 years in which no one could."),
        },
    };

    static Stone[] For(int level) => stones[Mathf.Clamp(level - 1, 0, stones.Length - 1)];

    public static int Count(int level) => For(level).Length;

    public static string Id(int level, int index) => "history:" + level + ":" + index;

    public static Codex.Entry Entry(int level, int index)
    {
        Stone stone = For(level)[Mathf.Clamp(index, 0, Count(level) - 1)];
        return new Codex.Entry(Id(level, index), stone.title, stone.text);
    }

    public static int Read(GameState state, int level)
    {
        int read = 0;
        for (int i = 0; i < Count(level); i++) if (Codex.Has(state, Id(level, i))) read++;
        return read;
    }

    public static bool BonusPaid(GameState state, int level) => state.codex.Contains("historybonus:" + level);

    // ----- Placing the stones -----

    // Which stones (if any) a room holds. The stones are kept to the main rooms (never the
    // hidden "x-" chambers), spread evenly over them after the camp (room 0), so the history
    // bonus never needs a hidden chamber and the camp has none. Several may share a room.
    public static List<int> StonesIn(LevelData level, int roomIndex)
    {
        List<int> found = new List<int>();
        if (roomIndex < 1 || level.rooms.Length < 2) return found;
        List<int> candidates = new List<int>();
        for (int r = 1; r < level.rooms.Length; r++)
            if (!level.rooms[r].id.StartsWith("x-")) candidates.Add(r);
        if (candidates.Count < 2) { candidates.Clear(); for (int r = 1; r < level.rooms.Length; r++) candidates.Add(r); }
        int count = Count(level.number);
        for (int i = 0; i < count; i++)
            if (candidates[Mathf.Min(candidates.Count - 1, Mathf.FloorToInt((i + 0.5f) * candidates.Count / count))] == roomIndex) found.Add(i);
        return found;
    }

    // Builds one history stone: a round-topped stele with a gold-lettered panel, read with E.
    public static void Build(int level, int index, Vector3 position, float yaw, Transform parent)
    {
        GameObject root = Shapes.Root("History stone", parent, position);
        GameObject shape = Models.Spawn("decor_stele", root.transform, Vector3.zero, 1f, yaw);
        if (shape == null)
            Shapes.Part(PrimitiveType.Cube, "Stele", root.transform, new Vector3(0, 0.9f, 0), new Vector3(0.9f, 1.8f, 0.2f), Art.Carving("glyphs_wall", new Vector2(1, 1)));
        // A soft gold glow on the carving, so stones not yet read catch the eye in the lamplight.
        // Set back 1.1 m and kept soft: at 0.6 m and full strength it washed the carved face out to a flat glare.
        GameObject glow = Shapes.Root("History glow", root.transform, Quaternion.Euler(0, yaw, 0) * new Vector3(0, 1.5f, 1.1f));
        Atmosphere.PointLight(glow, new Color(1f, 0.8f, 0.45f), 2.4f, 0.45f, false);
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0, 1.1f, 0);
        collider.size = new Vector3(1.0f, 2.2f, 1.0f);
        Interactable use = root.AddComponent<Interactable>();
        use.kind = InteractKind.History;
        use.hotspotId = Id(level, index);
        use.label = Entry(level, index).title;
    }

    // ----- Reading -----

    public static void ReadStone(GameController game, Interactable target)
    {
        string[] parts = target.hotspotId.Split(':');
        if (parts.Length != 3 || !int.TryParse(parts[1], out int level) || !int.TryParse(parts[2], out int index)) return;
        Codex.Entry entry = Entry(level, index);
        GameState state = game.State;
        game.Say("<color=#E0B04A>" + entry.title + ".</color> " + entry.text, true);
        if (!Codex.Unlock(state, entry)) return;
        int read = Read(state, level), total = Count(level);
        if (read >= total && !BonusPaid(state, level))
        {
            state.codex.Add("historybonus:" + level);
            state.score += Bonus;
            game.Say("Every history stone on this level read. +" + Bonus + " points.");
            Sound.Play("relic", 0.6f, 0f);
        }
        else game.Say("History stones read on this level: " + read + " of " + total + ".");
    }
}
