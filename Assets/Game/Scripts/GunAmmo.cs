using System.Collections.Generic;
using UnityEngine;

// The pouch travels with an explorer, including supplies found before acquiring a gun.
// Unlimited suspends consumption. It never refills or discards a limited reserve.
[System.Serializable]
public sealed class GunAmmo
{
    public int pistol = 20, shotgun = 20, rifle = 20;
    public int opened; // Four personal chests per floor. Bit positions are part of the save format.
    public const int PerFloor = 4;
    const int Pistols = 120, Shells = 40, Rifles = 40;

    public int Count(string id) => id switch
    {
        "pistol" => pistol, "shotgun" => shotgun, "rifle" => rifle, _ => -1
    };

    public static int Capacity(string id) => id switch
    {
        "pistol" => Pistols, "shotgun" => Shells, "rifle" => Rifles, _ => 0
    };

    public bool Change(string id, int amount)
    {
        int current = Count(id);
        if (current < 0 || amount < -current || amount > Capacity(id) - current) return false;
        switch (id)
        {
            case "pistol": pistol += amount; break;
            case "shotgun": shotgun += amount; break;
            case "rifle": rifle += amount; break;
        }
        return true;
    }

    public void Clamp()
    {
        pistol = Mathf.Clamp(pistol, 0, Pistols);
        shotgun = Mathf.Clamp(shotgun, 0, Shells);
        rifle = Mathf.Clamp(rifle, 0, Rifles);
        opened &= 0xFFFFFF;
    }

    public bool Full => pistol == Pistols && shotgun == Shells && rifle == Rifles;

    internal List<string> Refill(bool excavation)
    {
        int p = pistol, s = shotgun, r = rifle;
        pistol += excavation ? 22 : 14;
        shotgun += excavation ? 5 : 4;
        rifle += excavation ? 3 : 2;
        Clamp();
        var gains = new List<string>(excavation ? 5 : 3);
        if (pistol > p) gains.Add("Pistol +" + (pistol - p));
        if (shotgun > s) gains.Add("Shotgun +" + (shotgun - s));
        if (rifle > r) gains.Add("Rifle +" + (rifle - r));
        return gains;
    }
}
