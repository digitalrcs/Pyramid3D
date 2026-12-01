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
        new WeaponInfo { id = "khopesh", display = "Khopesh", model = "khopesh", damage = 30, heavyFactor = 2f, reach = 1.4f, radius = 1f, cooldown = 0.55f, stamina = 12 },
        new WeaponInfo { id = "spear", display = "Spear", model = "weapon_spear", damage = 26, heavyFactor = 2.2f, reach = 2.4f, radius = 0.7f, cooldown = 0.65f, stamina = 14 },
        new WeaponInfo { id = "axe", display = "War axe", model = "weapon_axe", damage = 44, heavyFactor = 2.2f, reach = 1.5f, radius = 1.1f, cooldown = 0.95f, stamina = 22 },
        new WeaponInfo { id = "bow", display = "Bow", model = "weapon_bow", damage = 45, heavyFactor = 1f, reach = 0f, radius = 0f, cooldown = 0.6f, stamina = 10, ranged = true },
        new WeaponInfo { id = "flask", display = "Fire flask", model = "weapon_flask", damage = 70, heavyFactor = 1f, reach = 0f, radius = 3f, cooldown = 0.9f, stamina = 8, ranged = true },
    };

    public static WeaponInfo Get(string id)
    {
        foreach (WeaponInfo weapon in All) if (weapon.id == id) return weapon;
        return All[0];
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
            default: return null;
        }
    }

    // Items that are counted rather than carried in the satchel.
    public static bool IsSupply(string item) =>
        item == "arrows" || item == "fire flasks" || item == "healing potion" || item == "shield" || FromItem(item) != null
        || item.StartsWith("gold coin") || item == "golden idol" || item == "magic armor" || item == "crystal of thoth";
}
