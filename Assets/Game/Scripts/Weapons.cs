// Weapons.cs
// The player's weapons and what each one does. Weapons are found in the
// pyramid and kept for the rest of the expedition (they do not take space
// in the satchel). Numbers are per blow, before a heavy attack's bonus.
//
//   Fists     - always available, weak and quick.
//   Khopesh   - the curved sword: balanced.
//   Spear     - long reach thrust; keeps Mummies at a distance.
//   War axe   - slow and heavy; staggers even guardians.
//   Bow       - hold to draw, release to shoot; needs arrows.
//   Fire flask - thrown; bursts into flame that hurts everything nearby.
//
// Version 2.8: three more, sold only at the trader's stall in the camp (Shop.cs):
//   Bronze mace   - a heavy flanged club; smashes bone and shell.
//   Hunting rifle - one huge, slow shot that fells almost anything; never runs dry.
//   Dynamite      - thrown; the blast clears a whole room (sold three sticks at a time).
//
// Version 2.17: the scarab bomb, a small sealed clay pot of natron, resin and burning
// incense. Thrown, it bursts into a cloud of bitter smoke that kills every scarab within
// six metres and only stings other enemies. Found in jars, dropped by scarab swarms'
// rooms and sold at the stall (two at a time).

public class WeaponInfo
{
    public string id;            // Used in the save file and the item name lookup.
    public string display;       // Shown on screen.
    public string model;         // Blender model in Resources/Models (may be missing).
    public float damage;         // Light attack damage.
    public float heavyFactor;    // Heavy attack multiplies damage by this.
    public float reach;          // Metres in front of the player.
    public float radius;         // Size of the strike area.
    public float cooldown;       // Seconds between light attacks.
    public float stamina;        // Stamina for a light attack (heavy costs double).
    public bool ranged;          // Bow and flask use projectiles instead of a strike.
}

public static class Weapons
{
    public static readonly WeaponInfo[] All =
    {
        new WeaponInfo { id = "fists", display = "Fists", model = "", damage = 10, heavyFactor = 1.8f, reach = 1.1f, radius = 0.8f, cooldown = 0.45f, stamina = 8 },
        new WeaponInfo { id = "pistol", display = "Pistol", model = "weapon_pistol", damage = 24, heavyFactor = 1f, reach = 0f, radius = 0f, cooldown = 0.45f, stamina = 0, ranged = true },
        new WeaponInfo { id = "khopesh", display = "Khopesh", model = "khopesh", damage = 30, heavyFactor = 2f, reach = 1.4f, radius = 1f, cooldown = 0.55f, stamina = 12 },
        new WeaponInfo { id = "spear", display = "Spear", model = "weapon_spear", damage = 26, heavyFactor = 2.2f, reach = 2.4f, radius = 0.7f, cooldown = 0.65f, stamina = 14 },
        new WeaponInfo { id = "axe", display = "War axe", model = "weapon_axe", damage = 44, heavyFactor = 2.2f, reach = 1.5f, radius = 1.1f, cooldown = 0.95f, stamina = 22 },
        new WeaponInfo { id = "bow", display = "Bow", model = "weapon_bow", damage = 45, heavyFactor = 1f, reach = 0f, radius = 0f, cooldown = 0.6f, stamina = 10, ranged = true },
        // Version 2.6: found in the hidden armoury on Level 2. Twice the pistol's damage,
        // a wider blast, a slower reload, and like the pistol it never runs out.
        new WeaponInfo { id = "shotgun", display = "Shotgun", model = "", damage = 48, heavyFactor = 1f, reach = 0f, radius = 0f, cooldown = 0.85f, stamina = 0, ranged = true },
        new WeaponInfo { id = "flask", display = "Fire flask", model = "weapon_flask", damage = 70, heavyFactor = 1f, reach = 0f, radius = 3f, cooldown = 0.9f, stamina = 8, ranged = true },
        new WeaponInfo { id = "mace", display = "Bronze mace", model = "weapon_mace", damage = 40, heavyFactor = 2.3f, reach = 1.4f, radius = 1.05f, cooldown = 0.7f, stamina = 16 },
        new WeaponInfo { id = "rifle", display = "Hunting rifle", model = "weapon_rifle", damage = 320, heavyFactor = 1f, reach = 0f, radius = 0f, cooldown = 1.8f, stamina = 0, ranged = true },
        new WeaponInfo { id = "dynamite", display = "Dynamite", model = "weapon_dynamite", damage = 500, heavyFactor = 1f, reach = 0f, radius = 8f, cooldown = 1.2f, stamina = 8, ranged = true },
        // Version 2.17: no Blender model yet; Shapes.ScarabBomb builds it from simple shapes.
        new WeaponInfo { id = "scarabbomb", display = "Scarab bomb", model = "", damage = 15, heavyFactor = 1f, reach = 0f, radius = 6f, cooldown = 1f, stamina = 6, ranged = true },
    };

    // Version 2.17: firearms are held and fired differently from blades (grip, pose, sound).
    public static bool IsGun(string id) => id == "pistol" || id == "shotgun" || id == "rifle";

    // Weapons that need both hands, so the lamp hangs from the belt in third person.
    public static bool TwoHanded(string id) => id == "bow" || id == "shotgun" || id == "rifle";

    public static WeaponInfo Get(string id)
    {
        foreach (WeaponInfo weapon in All) if (weapon.id == id) return weapon;
        return All[0];
    }

    // How well a weapon works against each kind of enemy (1 = normal). Shown to the
    // player as "Effective!" or "Barely scratches it" the first time it matters.
    public static float Effect(string weapon, EnemyKind kind)
    {
        switch (weapon)
        {
            case "fists": return kind == EnemyKind.Scarab ? 1.5f : kind == EnemyKind.Boss || kind == EnemyKind.Guardian || kind == EnemyKind.Scorpion ? 0.6f : 1f;
            case "pistol": return kind == EnemyKind.Bat ? 2f : kind == EnemyKind.Cobra ? 1.4f : kind == EnemyKind.Wraith ? 0.2f : kind == EnemyKind.Skeleton ? 0.6f
                         : kind == EnemyKind.Guardian || kind == EnemyKind.Scorpion ? 0.5f : kind == EnemyKind.Boss ? 0.4f : 0.9f;
            case "khopesh": return kind == EnemyKind.Mummy || kind == EnemyKind.Priest ? 1.5f : kind == EnemyKind.Cobra ? 1.3f : 1f;
            case "spear": return kind == EnemyKind.Cobra || kind == EnemyKind.Bat ? 1.7f : kind == EnemyKind.Scarab ? 1.4f : 1f;
            case "axe": return kind == EnemyKind.Skeleton ? 1.8f : kind == EnemyKind.Guardian || kind == EnemyKind.Scorpion ? 1.6f : 1f;
            case "shotgun": return kind == EnemyKind.Bat || kind == EnemyKind.Scarab ? 1.8f : kind == EnemyKind.Wraith ? 0.4f : kind == EnemyKind.Boss ? 0.6f : 1f;
            case "bow": return kind == EnemyKind.Bat ? 2f : kind == EnemyKind.Priest ? 1.4f : 1f;
            case "flask": return kind == EnemyKind.Mummy || kind == EnemyKind.Wraith ? 2f : kind == EnemyKind.Scarab ? 2f : 1f;
            case "mace": return kind == EnemyKind.Skeleton || kind == EnemyKind.Priest ? 1.7f : kind == EnemyKind.Scarab || kind == EnemyKind.Scorpion ? 1.5f : 1f;
            case "rifle": return kind == EnemyKind.Wraith ? 0.6f : 1f;
            case "dynamite": return 1f;
            case "scarabbomb": return 1f;     // Scarabs are killed outright (see ScarabSmoke).
            default: return 1f;
        }
    }

    // The weapon (if any) that picking up this item gives.
    public static string FromItem(string item)
    {
        switch (item)
        {
            case "bronze khopesh": return "khopesh";
            case "spear": return "spear";
            case "war axe": return "axe";
            case "bow": return "bow";
            case "shotgun": return "shotgun";
            case "bronze mace": return "mace";
            case "hunting rifle": return "rifle";
            default: return null;
        }
    }

    // Basic gear each co-op explorer gets for themselves: when one picks it up, the other
    // still finds their own copy there. Everything else (relics, keys, tablets, treasure)
    // is shared, and is gone for both once one explorer takes it.
    public static bool IsPersonal(string item) =>
        item == "lamp" || FromItem(item) != null || item == "arrows" || item == "fire flasks" || item == "scarab bombs"
        || item == "healing potion" || item == "shield" || item == "magic armor";

    // Items that are counted rather than carried in the satchel.
    public static bool IsSupply(string item) =>
        item == "arrows" || item == "fire flasks" || item == "scarab bombs" || item == "healing potion" || item == "shield" || FromItem(item) != null
        || item.StartsWith("gold coin") || item == "coin chest" || item == "golden idol" || item == "magic armor" || item == "crystal of thoth" || Collectibles.Is(item);
}
