// Carnage.cs
// What flies when a blow lands, chosen to suit each enemy: torn linen and
// dust from Mummies, bone chips from skeletons, green ichor and chitin from
// scarabs and scorpions, scales and venom from cobras, dark blood and fur from
// bats, spectral mist from wraiths, embers from fire priests. Hits leave marks
// on the floor that stay for a while, and on High the dead break apart.
//
// Creatures with blood (bats, cobras, Anubis; dark dried blood from Mummies;
// green ichor from scarabs and scorpions) spray droplets that splash where
// they land, carry wound marks, and leave spreading pools (see Blood.cs).
//
// Settings > Gameplay > Carnage: Off, Normal or High.

using System.Collections.Generic;
using UnityEngine;

public static class Carnage
{
    public static readonly string[] Levels = { "Off", "Normal", "High" };
    static int Level => Parental.Blocks(Parental.Lock.Carnage) ? 0 : Mathf.Clamp(Settings.Current.gore, 0, 2);   // Parental controls can lock it off.

    struct Look { public Color chunk, splash, mark; public bool glow; public float size; }

    static Look LookFor(EnemyKind kind)
    {
        switch (kind)
        {
            case EnemyKind.Skeleton: return new Look { chunk = new Color(0.86f, 0.82f, 0.7f), splash = new Color(0.75f, 0.7f, 0.6f), mark = new Color(0.55f, 0.5f, 0.42f), size = 0.07f };
            case EnemyKind.Scarab: case EnemyKind.Scorpion: return new Look { chunk = new Color(0.06f, 0.06f, 0.05f), splash = new Color(0.35f, 0.55f, 0.1f), mark = new Color(0.22f, 0.32f, 0.06f), size = kind == EnemyKind.Scarab ? 0.04f : 0.08f };
            case EnemyKind.Cobra: return new Look { chunk = new Color(0.12f, 0.4f, 0.2f), splash = new Color(0.3f, 0.6f, 0.15f), mark = new Color(0.18f, 0.3f, 0.08f), size = 0.05f };
            case EnemyKind.Bat: return new Look { chunk = new Color(0.12f, 0.08f, 0.07f), splash = new Color(0.4f, 0.04f, 0.04f), mark = new Color(0.25f, 0.03f, 0.03f), size = 0.04f };
            case EnemyKind.Wraith: return new Look { chunk = new Color(0.3f, 0.7f, 0.62f), splash = new Color(0.4f, 0.9f, 0.8f), mark = new Color(0.2f, 0.4f, 0.36f), glow = true, size = 0.08f };
            case EnemyKind.Priest: return new Look { chunk = new Color(0.25f, 0.08f, 0.03f), splash = new Color(1f, 0.45f, 0.1f), mark = new Color(0.12f, 0.08f, 0.06f), glow = true, size = 0.05f };
            case EnemyKind.Boss: return new Look { chunk = new Color(0.08f, 0.07f, 0.06f), splash = new Color(0.45f, 0.32f, 0.08f), mark = new Color(0.25f, 0.18f, 0.05f), size = 0.09f };
            default: return new Look { chunk = new Color(0.8f, 0.74f, 0.6f), splash = new Color(0.55f, 0.48f, 0.36f), mark = new Color(0.35f, 0.28f, 0.2f), size = 0.07f };   // Mummy and guardian: linen and dust.
        }
    }

    // The fluid each creature bleeds (alpha 0: none, such as bone, mist and embers).
    static Color FluidFor(EnemyKind kind)
    {
        switch (kind)
        {
            case EnemyKind.Skeleton: case EnemyKind.Wraith: case EnemyKind.Priest: return Color.clear;
            case EnemyKind.Scarab: case EnemyKind.Scorpion: return new Color(0.32f, 0.42f, 0.05f, 1f);   // Green-yellow ichor.
            case EnemyKind.Mummy: case EnemyKind.Guardian: return new Color(0.3f, 0.07f, 0.03f, 1f);    // Old, dark, dried blood.
            case EnemyKind.Boss: return new Color(0.38f, 0.02f, 0.02f, 1f);
            default: return new Color(0.5f, 0.02f, 0.02f, 1f);                                         // Fresh red blood.
        }
    }

    static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
    static Material Paint(Color colour, bool glow)
    {
        if (materials.TryGetValue(colour, out Material found)) return found;
        Material material = glow ? Art.Glow(colour, 1.5f) : Art.Plain("carnage" + colour, colour, 0f, 0.35f);
        materials[colour] = material;
        return material;
    }

    // A blow lands: a burst of bits and a splash, and a mark on the floor below.
    public static void Hit(Mummy enemy, Vector3 from, float damage)
    {
        if (Level == 0 || enemy == null) return;
        Look look = LookFor(enemy.kind);
        Vector3 at = enemy.transform.position + Vector3.up * (enemy.Flying ? 1.7f : enemy.Height * 0.6f);
        Vector3 away = at - from;
        away.y = 0;
        away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
        int count = (Level == 2 ? 12 : 6) + Mathf.Min(8, Mathf.RoundToInt(damage / 15f));
        Color fluid = FluidFor(enemy.kind);
        if (fluid.a > 0f)
        {
            // Blood: a spray that splashes floor and walls, and a wound mark on the body.
            Blood.Spray(at, away, fluid, (Level == 2 ? 26 : 14) + Mathf.Min(20, Mathf.RoundToInt(damage / 6f)), 1f);
            Blood.Wound(enemy, from, fluid);
            Burst(at, away, count / 3, look, 1f, enemy.kind);      // A few bits of linen, chitin or scale as well.
        }
        else
        {
            Burst(at, away, count, look, 1f, enemy.kind);
            if (enemy.kind != EnemyKind.Wraith) Mark(enemy.transform.position + away * Random.Range(0.3f, 1.2f), look, Level == 2 ? 0.7f : 0.45f);
        }
    }

    // One folded, double-sided fleck of wing membrane. A single particle
    // system throws the fragments out from the bat's actual flight height.
    static Mesh wing;
    internal static void BatBurst(Vector3 at)
    {
        if (!wing)
        {
            wing = new Mesh { name = "Torn wing" };
            Vector3[] face = {
                new(-.56f,0,-.12f), new(-.19f,.13f,.32f), new(.55f,-.08f,.19f),
                new(.09f,.05f,-.04f), new(-.15f,-.05f,-.34f) };
            // Separate back-face vertices so opposing normals do not cancel.
            wing.vertices = new[] { face[0],face[1],face[2],face[3],face[4],
                face[0],face[1],face[2],face[3],face[4] };
            wing.triangles = new[] { 0,1,3, 3,1,2, 0,3,4, 8,7,6, 8,6,5, 9,8,5 };
            wing.RecalculateNormals();
        }
        var cloud = new GameObject("Bat burst");
        cloud.transform.SetParent(GameController.Instance?.View?.root, false);
        cloud.transform.position = at;
        BurstCloud.Dust(cloud.transform, .8f);
        var ps = cloud.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.31f,.74f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.9f,5.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(.044f,.22f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0, 2*Mathf.PI);
        main.gravityModifier = 1.15f;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .13f;
        var spin = ps.rotationOverLifetime;
        spin.enabled = spin.separateAxes = true;
        spin.x = new ParticleSystem.MinMaxCurve(-15,15);
        spin.y = new ParticleSystem.MinMaxCurve(-12,12);
        spin.z = new ParticleSystem.MinMaxCurve(-8,8);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(.15f,1,1,0));
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = wing;
        renderer.sharedMaterial = Paint(LookFor(EnemyKind.Bat).chunk, false);
        ps.Play();
        ps.Emit(46);
        Object.Destroy(cloud, 1.1f);
        Sound.PlayAt("bat_screech", at, .53f, .16f);
        Sound.PlayAt("impact", at, .7f, .09f);
        if (Level > 0)
            Blood.Spray(at, Vector3.up, FluidFor(EnemyKind.Bat), Level == 2 ? 44 : 22, 1.32f);
    }

    // The end: on High the body breaks into pieces; on Normal a larger burst and pool.
    public static void Death(Mummy enemy)
    {
        if (Level == 0 || enemy == null) return;
        Look look = LookFor(enemy.kind);
        Vector3 at = enemy.transform.position + Vector3.up * (enemy.Flying ? 1.7f : enemy.Height * 0.5f);
        Burst(at, Vector3.up, Level == 2 ? 24 : 12, look, 1.5f, enemy.kind);
        // Version 2.5: on Normal, a few larger pieces of the creature as well (bones from a
        // skeleton, shell from a scarab, wrappings from a Mummy). High breaks it apart below.
        if (Level == 1 && enemy.kind != EnemyKind.Boss)
        {
            Bounds body = new Bounds(at, new Vector3(0.6f, enemy.Height * 0.6f, 0.6f));
            Debris.Scatter(PiecesOf(enemy.kind)[0].Item1, body, at + Vector3.down, 6, Mathf.Clamp(enemy.Height, 0.4f, 2f), new List<Material> { Paint(LookFor(enemy.kind).chunk, false) }, 1f, 8f);
        }
        Color fluid = FluidFor(enemy.kind);
        if (fluid.a > 0f)
        {
            Blood.Spray(at, Vector3.up, fluid, Level == 2 ? 50 : 26, 1.2f);
            float size = (Level == 2 ? 2.4f : 1.6f) * Mathf.Clamp(enemy.Height, .5f, 2.6f) / 1.9f;
            if (Level == 2 && !enemy.IsBoss) Blood.Pool(enemy.transform.position, fluid, size);
            else enemy.SettlePool(fluid, size);
        }
        // Version 2.6.2: a skeleton leaves only its scattered bones, no stain beneath it.
        else if (enemy.kind != EnemyKind.Wraith && enemy.kind != EnemyKind.Skeleton && !enemy.Flying) Mark(enemy.transform.position, look, Level == 2 ? 1.6f : 1f);
        if (Level == 2 && enemy.kind != EnemyKind.Boss) BreakApart(enemy);
    }

    static void Burst(Vector3 at, Vector3 away, int count, Look look, float force, EnemyKind kind)
    {
        (Stuff, float)[] stuffs = PiecesOf(kind);
        for (int i = 0; i < count; i++)
        {
            bool splash = i % 3 != 0;
            Color colour = splash ? look.splash : look.chunk;
            float size = look.size * Random.Range(0.5f, 1.4f) * (splash ? 0.6f : 1f);
            GameObject bit;
            if (splash)
                bit = Shapes.Part(PrimitiveType.Sphere, "Bit", null, at + Random.insideUnitSphere * 0.2f, Vector3.one * size, Paint(colour, look.glow), true);
            else
            {
                // A small piece of what the creature is made of (bone, shell, linen...).
                bit = Debris.Piece(stuffs[(i / 3) % stuffs.Length].Item1, Mathf.Max(0.3f, look.size * 5f), Paint(colour, look.glow));
                bit.transform.position = at + Random.insideUnitSphere * 0.2f;
                bit.transform.rotation = Random.rotation;
            }
            bit.layer = 2;
            Rigidbody body = bit.AddComponent<Rigidbody>();
            body.mass = 0.05f;
            body.linearVelocity = (away * Random.Range(1.5f, 4f) + Random.insideUnitSphere * 2f + Vector3.up * Random.Range(1f, 3.5f)) * force;
            body.angularVelocity = Random.insideUnitSphere * 15f;
            Object.Destroy(bit, splash ? Random.Range(0.8f, 1.6f) : Random.Range(3f, 6f));
        }
    }

    // A stain of dust or soot on the floor that fades after a while.
    // Version 2.6.2: a soft, ragged splash painted onto the floor (the same kind of
    // decal as the blood stains), instead of a flat round disc that looked like an object.
    static void Mark(Vector3 floor, Look look, float size)
    {
        if (!Physics.Raycast(floor + Vector3.up * 0.8f, Vector3.down, out RaycastHit ground, 2f, ~0, QueryTriggerInteraction.Ignore)) return;
        Color dust = look.mark;
        dust.a = 0.55f;
        Blood.Stain(ground.point, ground.normal, dust, size * Random.Range(1f, 1.4f));
    }

    // What each creature breaks into, and in what share.
    static (Stuff, float)[] PiecesOf(EnemyKind kind)
    {
        switch (kind)
        {
            case EnemyKind.Skeleton: return new[] { (Stuff.Bone, 1f) };
            case EnemyKind.Scarab: case EnemyKind.Scorpion: return new[] { (Stuff.Chitin, 0.8f), (Stuff.Bone, 0.2f) };
            case EnemyKind.Guardian: return new[] { (Stuff.Stone, 0.6f), (Stuff.Metal, 0.4f) };
            case EnemyKind.Cobra: case EnemyKind.Bat: return new[] { (Stuff.Chitin, 0.5f), (Stuff.Bone, 0.5f) };
            case EnemyKind.Priest: return new[] { (Stuff.Linen, 0.6f), (Stuff.Bone, 0.4f) };
            default: return new[] { (Stuff.Linen, 0.6f), (Stuff.Bone, 0.4f) };   // Mummies and wraiths: wrappings and bones.
        }
    }

    // Shatters the body into pieces of its own materials, which tumble away.
    static void BreakApart(Mummy enemy)
    {
        Bounds bounds = new Bounds(enemy.transform.position + Vector3.up * enemy.Height * 0.5f, Vector3.one * 0.3f);
        List<Material> looks = new List<Material>();
        foreach (Renderer part in enemy.GetComponentsInChildren<Renderer>())
        {
            bounds.Encapsulate(part.bounds);
            if (part.sharedMaterial != null && looks.Count < 4 && !looks.Contains(part.sharedMaterial)) looks.Add(part.sharedMaterial);
            part.enabled = false;
        }
        if (looks.Count == 0) return;
        float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        int count = Mathf.Clamp(Mathf.RoundToInt(size * 12), 10, 26);
        // Version 2.5: the body breaks into pieces of what the creature is made of.
        Vector3 from = bounds.center + Vector3.down * 0.2f;
        foreach ((Stuff stuff, float share) in PiecesOf(enemy.kind))
            Debris.Scatter(stuff, bounds, from, Mathf.Max(2, Mathf.RoundToInt(count * share)), size,
                stuff == Stuff.Bone && enemy.kind != EnemyKind.Skeleton ? new List<Material> { Art.Ivory() } : looks, 1.2f, 10f);
    }
}
