using System;
using UnityEngine;

// One audible contact per shot or swing. Shattering and enemy reactions
// are separate so a glancing hit does not sound like a broken jar.
internal static class CombatContact
{
    internal enum Force { Fist, Blade, Bullet, Arrow }

    internal static Stuff Surface(Collider hit)
    {
        var fragile = hit.GetComponentInParent<Breakable>();
        if (fragile)
            return fragile.jar ? Stuff.Clay : Debris.StuffOf(fragile.name);
        // A chest, weapon, lever and its handle need not have a renderer
        // on the physical box used for interaction.
        if (hit.GetComponentInParent<LeverBank>()) return Stuff.Metal;
        string label = hit.name;
        if (hit.TryGetComponent<Renderer>(out var renderer) && renderer.sharedMaterial)
        {
            if (Art.SurfaceOf(renderer.sharedMaterial,out Stuff known)) return known;
            label += " " + renderer.sharedMaterial.name;
        }
        bool Has(string word) => label.Contains(word, StringComparison.OrdinalIgnoreCase);
        if (Has("wood") || Has("cedar") || Has("chest") || Has("plank") || Has("timber") ||
            Has("crate") || Has("desk") || Has("counter") || Has("boat") || Has("ladder") || Has("barrel"))
            return Stuff.Wood;
        if (Has("iron") || Has("metal") || Has("bronze") || Has("brass") || Has("gold") || Has("torch") ||
            Has("brazier") || Has("lever") || Has("chain") || Has("bell") || Has("blade") || Has("gong"))
            return Stuff.Metal;
        if (Has("clay") || Has("pottery") || Has("jar")) return Stuff.Clay;
        return Stuff.Stone;
    }

    internal static string Clip(Force force, Stuff surface) => (force, surface) switch
    {
        (Force.Arrow,Stuff.Wood) => "arrow_wood",
        (Force.Arrow,Stuff.Metal) => "arrow_metal",
        (Force.Arrow,Stuff.Clay) => "arrow_clay",
        (Force.Arrow,_) => "arrow_stone",
        (Force.Bullet,Stuff.Wood) => "bullet_wood",
        (Force.Bullet,Stuff.Metal) => "bullet_metal",
        (Force.Bullet,Stuff.Clay) => "bullet_clay",
        (Force.Bullet,_) => "bullet_stone",
        (Force.Blade,Stuff.Wood) => "blade_wood",
        (Force.Blade,Stuff.Metal) => "blade_metal",
        (Force.Blade,Stuff.Clay) => "blade_clay",
        (Force.Blade,_) => "blade_stone",
        (_,Stuff.Wood) => "fist_wood",
        (_,Stuff.Metal) => "fist_metal",
        (_,Stuff.Clay) => "fist_clay",
        _ => "fist_stone"
    };

#if PYRAMID_QA
    internal static bool Audible { get; private set; }
    internal static string Last { get; private set; }
    internal static Vector3 Point { get; private set; }
    internal static int Count { get; private set; }
#endif

    internal static void At(Force force, Collider hit, Vector3 point, bool heavy = false)
    {
        var surface = Surface(hit);
        string sound = Clip(force, surface);
#if PYRAMID_QA
        Last = sound;
        Point = point;
        ++Count;
#endif
        float gain = force == Force.Bullet ? .90f : heavy ? .92f : .82f;
        if (surface == Stuff.Metal) gain *= .87f;
        Sound.PlayAt(sound, point, gain, force == Force.Bullet ? .075f : .115f);
#if PYRAMID_QA
        Audible = Sound.PlayingAt(sound,point);
#endif
    }
}
