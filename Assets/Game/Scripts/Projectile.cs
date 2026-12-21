// Projectile.cs
// A flying arrow, fire flask or trap dart. Each frame it moves along its
// path (with a little gravity) and checks what lies ahead. Arrows and darts
// hurt what they hit; a fire flask bursts into flame on impact.

using System.Collections.Generic;
using UnityEngine;

public class Projectile : MonoBehaviour
{
    public enum Kind { Arrow, Flask, Dart, Venom, Fireball, Dynamite, ScarabBomb, IbisFeed }   // Dynamite: version 2.8. ScarabBomb: 2.17.

    public Kind kind;
    public Vector3 velocity;
    public float damage;
    public bool fromPlayer;      // Player projectiles hurt enemies; trap darts hurt the player.
    float life = 6f;

    public static Projectile Launch(Kind kind, Vector3 position, Vector3 velocity, float damage, bool fromPlayer)
    {
        GameObject root = new GameObject(kind.ToString());
        root.transform.SetParent(GameController.Instance?.View?.root, false);
        root.transform.position = position;
        root.transform.rotation = Quaternion.LookRotation(velocity);
        string modelName = kind == Kind.Arrow ? "weapon_arrow" : kind == Kind.Flask ? "weapon_flask" : kind == Kind.Dart ? "weapon_arrow" : kind == Kind.Dynamite ? "weapon_dynamite" : "";
        GameObject model = Models.Spawn(modelName, root.transform, Vector3.zero, kind == Kind.Dart ? 0.6f : 1f);
        if (kind == Kind.Venom)
        {
            Color colour = new Color(.45f, 1f, .3f);
            model = Shapes.Part(PrimitiveType.Sphere, kind.ToString(), root.transform, Vector3.zero, Vector3.one * .18f, Art.Glow(colour, 5f));
            WorldBuilder.AddGlow(root.transform, colour, 3f);
        }
        if (kind is Kind.Flask or Kind.Fireball or Kind.Dynamite)
        {
            // The projectile's local forward follows its velocity. Let the
            // airflow draw the flame back, independently of the tumbling pot.
            bool orb = kind == Kind.Fireball;
            float width = orb ? .87f : kind == Kind.Flask ? .38f : .14f;
            var flame = Firelight.Plume(root.transform, Vector3.forward * (orb ? .21f : 0),
                width, width * 1.66f, 1.16f, 2.3f, 57);
            flame.transform.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.back + Vector3.up * .17f);
            if (orb)
            {
                model = flame;
                WorldBuilder.AddGlow(root.transform, new Color(1, .43f, .08f), 6f);
            }
        }
        if (kind == Kind.ScarabBomb) model = Shapes.ItemModel("scarab bomb", root.transform);
        if (kind == Kind.IbisFeed) model = IbisGrain.Pouch(root.transform);
        if (model != null)
        {
            // Arrows are modelled pointing forward; the flask tumbles.
            if (kind == Kind.Flask || kind == Kind.Dynamite || kind == Kind.ScarabBomb) model.AddComponent<Hover>();
        }
        else
        {
            Material look = kind == Kind.Flask ? Art.Named("clay") : Art.Wood();
            Shapes.Part(PrimitiveType.Cube, "Shaft", root.transform, Vector3.zero, kind == Kind.Flask ? Vector3.one * 0.15f : new Vector3(0.03f, 0.03f, 0.6f), look);
        }
        if (kind == Kind.Flask) WorldBuilder.AddGlow(root.transform, new Color(1f, 0.6f, 0.2f), 3f);
        if (kind == Kind.Dynamite) WorldBuilder.AddGlow(root.transform, new Color(1f, 0.8f, 0.4f), 2f);   // The fizzing fuse.

        Projectile projectile = root.AddComponent<Projectile>();
        projectile.kind = kind;
        projectile.velocity = velocity;
        projectile.damage = damage;
        projectile.fromPlayer = fromPlayer;
        return projectile;
    }

    void Update()
    {
        GameController game = GameController.Instance;
        if (game != null && game.Paused) return;
        life -= Time.deltaTime;
        if (life <= 0f)
        {
            if (kind == Kind.IbisFeed && game && game.View?.feedFlight == this)
                game.Say("The feed missed the floor. You kept the pouch.");
            Destroy(gameObject);
            return;
        }

        float gravity = kind is Kind.Flask or Kind.Dynamite or Kind.ScarabBomb or Kind.IbisFeed ? 9.8f : kind == Kind.Arrow ? 2f : kind == Kind.Venom ? 3f : 0f;
        velocity += Vector3.down * gravity * Time.deltaTime;
        Vector3 step = velocity * Time.deltaTime;

        // A moving arrow can cross both a pickup and a wall in a single
        // frame. Ignore the pickup without discarding the rest of the ray.
        RaycastHit hit;
        bool struck = fromPlayer
            ? PlayerController.ShotCast(transform.position, step.normalized, step.magnitude + .05f, out hit)
            : Physics.Raycast(transform.position, step.normalized, out hit, step.magnitude + .05f, ~0, QueryTriggerInteraction.Ignore)
                && !PlayerController.IsPickup(hit.collider);
        if (struck)
        {
            Impact(hit);
            return;
        }
        transform.position += step;
        if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
        if (kind == Kind.IbisFeed) transform.Rotate((6f - life) * 375f, 0, 0);
    }

    void Impact(RaycastHit hit)
    {
        GameController game = GameController.Instance;
        if (kind == Kind.IbisFeed)
        {
            if (game.View.feedFlight == this) IbisFeed.Land(game, hit.point, hit.normal);
            Destroy(gameObject);
            return;
        }
        Mummy enemy = hit.collider.GetComponentInParent<Mummy>();
        PlayerController player = hit.collider.GetComponentInParent<PlayerController>();

        if (kind == Kind.ScarabBomb)
        {
            // Sample the playable side of a wall, even on an exact cell boundary.
            ScarabSmoke.Explode(hit.point + hit.normal * .045f, damage);
            Destroy(gameObject);
            return;
        }
        if (kind == Kind.Dynamite)
        {
            Blast.Explode(hit.point, damage);
            Destroy(gameObject);
            return;
        }
        if (kind == Kind.Flask || kind == Kind.Fireball)
        {
            FireBurst.Explode(hit.point, damage, fromPlayer);
            Destroy(gameObject);
            return;
        }
        Breakable thing = hit.collider.GetComponentInParent<Breakable>();
        bool arrowContact = fromPlayer && kind == Kind.Arrow && !enemy && !player;
        if (arrowContact) CombatContact.At(CombatContact.Force.Arrow, hit.collider, hit.point);
        bool shattered = fromPlayer && thing && thing.Hit(transform.position, arrowContact);
        if (fromPlayer && enemy != null && !enemy.IsDead)
        {
            enemy.TakeHit(damage, transform.position - velocity.normalized, false, "bow");
            Sound.PlayAt("arrow_hit", hit.point, 0.9f);
        }
        else if (!fromPlayer && player != null)
        {
            player.ReceiveHit(damage, transform.position - velocity.normalized * 2f, false, null);
            Sound.PlayAt("dart_hit", hit.point, 0.8f);
        }
        else if (!arrowContact) Sound.PlayAt("arrow_hit", hit.point, 0.5f);

        // Leave arrows stuck in walls for a while.
        if (!shattered && kind == Kind.Arrow && enemy == null && player == null)
        {
            transform.position = hit.point - velocity.normalized * 0.25f;
            enabled = false;
            Destroy(gameObject, 8f);
            return;
        }
        Destroy(gameObject);
    }
}

// The initial flash deals damage. The flames and cooling smoke are visual.
public class FireBurst : MonoBehaviour
{
    float age;
    Light glow;
    BurstCloud cloud;

    public static void Explode(Vector3 position, float damage, bool fromPlayer)
    {
        GameObject root = new GameObject("Fire burst");
        root.transform.SetParent(GameController.Instance?.View?.root, false);
        root.transform.position = position + Vector3.up * 0.3f;
        FireBurst burst = root.AddComponent<FireBurst>();
        burst.cloud = BurstCloud.Attach(root.transform, 3, 3.1f);
        burst.glow = Atmosphere.PointLight(root, new Color(1f, 0.55f, 0.2f), 12f, 40f, false);
        Sound.PlayAt("fire_burst", position, 1f, 0.05f);

        const float radius = 3f;
        foreach (Collider other in Physics.OverlapSphere(position, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            Mummy enemy = other.GetComponentInParent<Mummy>();
            if (enemy != null && !enemy.IsDead) enemy.TakeHit(damage, position, true, fromPlayer ? "flask" : null);
            Breakable thing = other.GetComponentInParent<Breakable>();
            if (thing != null) { thing.Hit(position); thing.Hit(position); }
        }
        PlayerController player = GameController.Instance != null ? GameController.Instance.Player : null;
        if (player != null && Vector3.Distance(player.transform.position, position) < radius * 0.8f)
            player.ReceiveHit(fromPlayer ? 15f : damage, position, true, null);
        GameController.Instance?.Shake(0.25f);
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = age / 1.45f;
        if (cloud) cloud.Step(age, t);
        glow.intensity = Atmosphere.Brightness(54f) * Mathf.Clamp01(1 - t * 1.45f) * (.89f + .11f * Mathf.Sin(age * 34));
        if (t >= 1f) Destroy(gameObject);
    }
}

// Version 2.8: a dynamite blast. Everything within eight metres is struck, hardest at the
// middle (the full damage) and still at least 60 in 100 of it at the edge, which is
// enough to fell every enemy in an ordinary room. Jars and statues in reach shatter.
// The thrower is hurt too if they stand within four metres.
public class Blast : MonoBehaviour
{
    public const float Radius = 8f;
    float age;
    Light glow;
    BurstCloud cloud;

    public static void Explode(Vector3 position, float damage)
    {
        GameObject root = new GameObject("Dynamite blast");
        root.transform.SetParent(GameController.Instance?.View?.root, false);
        root.transform.position = position + Vector3.up * 0.4f;
        Blast blast = root.AddComponent<Blast>();
        blast.cloud = BurstCloud.Attach(root.transform, 4.8f, 4.4f);
        // Stone chips and grit thrown out across the room.
        Bounds spot = new Bounds(position + Vector3.up * 0.3f, Vector3.one * 0.6f);
        Debris.Scatter(Stuff.Stone, spot, position - Vector3.up, 26, 0.16f, new List<Material> { Art.Sandstone(new Vector2(1, 1)) }, 2.6f, 5f);
        blast.glow = Atmosphere.PointLight(root, new Color(1f, 0.7f, 0.35f), 25f, 120f, false);
        Sound.PlayAt("fire_burst", position, 1f, 0.05f);
        Sound.PlayAt("heavy_hit", position, 1f, 0.05f);
        Sound.Play("dynamite_boom", 1f, 0.05f);      // Version 2.17: its own deep boom (was the pistol shot).

        foreach (Collider other in Physics.OverlapSphere(position, Radius, ~0, QueryTriggerInteraction.Ignore))
        {
            Mummy enemy = other.GetComponentInParent<Mummy>();
            if (enemy != null && !enemy.IsDead)
            {
                float share = 1f - 0.4f * Mathf.Clamp01(Vector3.Distance(enemy.transform.position, position) / Radius);
                enemy.TakeHit(damage * share, position, true, "dynamite");
            }
            Breakable thing = other.GetComponentInParent<Breakable>();
            if (thing != null) { thing.Hit(position); thing.Hit(position); thing.Hit(position); }
        }
        PlayerController player = GameController.Instance != null ? GameController.Instance.Player : null;
        if (player != null && Vector3.Distance(player.transform.position, position) < Radius * 0.5f)
            player.ReceiveHit(30f, position, true, null);
        GameController.Instance?.Shake(0.9f);
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = age / 1.4f;
        if (cloud) cloud.Step(age, t);
        glow.intensity = Mathf.Lerp(Atmosphere.Brightness(120f), 0f, Mathf.Clamp01(t * 1.6f));
        if (t >= 1f) Destroy(gameObject);
    }
}

// Version 2.17: the scarab bomb's burst. A cloud of bitter natron and incense smoke that
// hangs for three seconds: every scarab inside it (six metres), or crawling into it, dies;
// other enemies only take a small sting. The explorer is not hurt.
public class ScarabSmoke : MonoBehaviour
{
    public const float Radius = 6f, Seconds = 3f;
    float age, nextCheck, sting;
    int killed;
    Light glow;
    BurstCloud cloud;
    readonly HashSet<Mummy> stung = new HashSet<Mummy>();

    public static void Explode(Vector3 position, float damage)
    {
        GameObject root = new GameObject("Scarab smoke");
        root.transform.SetParent(GameController.Instance?.View?.root, false);
        root.transform.position = position + Vector3.up * 0.3f;
        ScarabSmoke smoke = root.AddComponent<ScarabSmoke>();
        smoke.sting = damage;
        smoke.cloud = BurstCloud.Attach(root.transform, Radius, 2.3f, true);
        smoke.glow = Atmosphere.PointLight(root, new Color(.22f, 1f, .31f), 7f, 8f, false);
        Sound.PlayAt("scarab_bomb", position, 1f, 0.05f);
        GameController.Instance?.Shake(0.12f);
        smoke.Check();
        var game = GameController.Instance;
        if (game) game.View?.natron?.Burst(game, position);
    }

    // Kills the scarabs in the cloud and stings the rest (once each).
    void Check()
    {
        foreach (Collider other in Physics.OverlapSphere(transform.position, Radius, ~0, QueryTriggerInteraction.Ignore))
        {
            Mummy enemy = other.GetComponentInParent<Mummy>();
            if (enemy == null || enemy.IsDead) continue;
            if (!GameController.Instance.View.natron.SamePlace(transform.position, enemy.transform.position)) continue;
            if (enemy.kind == EnemyKind.Scarab) { enemy.TakeHit(enemy.health + 1000f, transform.position, true, "scarabbomb"); killed++; }
            else if (stung.Add(enemy)) enemy.TakeHit(sting, transform.position, false, "scarabbomb");
        }
    }

    void Update()
    {
        GameController game = GameController.Instance;
        if (game != null && game.Paused) return;
        age += Time.deltaTime;
        float t = age / Seconds;
        if (age >= nextCheck) { nextCheck = age + 0.25f; Check(); }
        if (cloud) cloud.Step(age, t);
        glow.intensity = Mathf.Lerp(Atmosphere.Brightness(8f), 0f, t);
        if (t >= 1f)
        {
            if (killed >= 3) Feel.MultiKill(killed, "SWARM CLEANSED");
            Destroy(gameObject);
        }
    }
}
