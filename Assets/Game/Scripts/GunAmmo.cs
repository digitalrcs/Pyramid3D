using System.Collections.Generic;
using UnityEngine;

// The pouch travels with an explorer, including supplies found before acquiring a gun.
// Unlimited suspends consumption. It never refills or discards a limited reserve.
[System.Serializable]
public sealed class GunAmmo
{
    public int pistol = 20, shotgun = 20;
    // A fresh expedition gets its own default. Saving a toggle never changes
    // another expedition or refills an empty pouch.
    public bool hasMode, limited;
    public static GunAmmo Start(int difficulty)
    {
        int count = difficulty >= 2 ? 10 : 20;
        return new GunAmmo { pistol = count, shotgun = count, hasMode = true, limited = difficulty > 0 };
    }

    public void Remember(bool finite)
    {
        hasMode = true;
        limited = finite;
    }

    public int opened; // Four personal chests per floor. Bit positions are part of the save format.
    public const int PerFloor = 4;
    // Independent bits keep every pre-existing excavation claim in place.
    public int caches;
    public const int CachesPerFloor = 3;
    const int Pistols = 120, Shells = 40;

    public int Count(string id) => id switch
    {
        "pistol" => pistol, "shotgun" => shotgun, _ => -1
    };

    public static int Capacity(string id) => id switch
    {
        "pistol" => Pistols, "shotgun" => Shells, _ => 0
    };

    public bool Change(string id, int amount)
    {
        int current = Count(id);
        if (current < 0 || amount < -current || amount > Capacity(id) - current) return false;
        switch (id)
        {
            case "pistol": pistol += amount; break;
            case "shotgun": shotgun += amount; break;
        }
        return true;
    }

    public void Clamp()
    {
        pistol = Mathf.Clamp(pistol, 0, Pistols);
        shotgun = Mathf.Clamp(shotgun, 0, Shells);
        opened &= 0xFFFFFF;
        caches &= (1 << (6 * CachesPerFloor)) - 1;
    }

    public bool Full => pistol == Pistols && shotgun == Shells;

    internal List<string> Refill(bool excavation, bool patrol = false)
    {
        int p = pistol, s = shotgun;
        pistol += patrol ? 12 : excavation ? 22 : 14;
        shotgun += patrol ? 3 : excavation ? 5 : 4;
        Clamp();
        var gains = new List<string>(excavation ? 5 : 3);
        if (pistol > p) gains.Add("Pistol +" + (pistol - p));
        if (shotgun > s) gains.Add("Shotgun +" + (shotgun - s));
        return gains;
    }
}
