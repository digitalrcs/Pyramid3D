// Projectile.cs
// A flying arrow, fire flask or trap dart. Each frame it moves along its
// path (with a little gravity) and checks what lies ahead. Arrows and darts
// hurt what they hit; a fire flask bursts into flame on impact.

using System.Collections.Generic;
using UnityEngine;

public class Projectile : MonoBehaviour
{
    public enum Kind { Arrow, Flask, Dart, Venom, Fireball, Dynamite, ScarabBomb }   // Dynamite: version 2.8. ScarabBomb: 2.17.

    public Kind kind;
    public Vector3 velocity;
    public float damage;
    public bool fromPlayer;      // Player projectiles hurt enemies; trap darts hurt the player.
    float life = 6f;

    public static Projectile Launch(Kind kind, Vector3 position, Vector3 velocity, float damage, bool fromPlayer)
    {
        GameObject root = new GameObject(kind.ToString());
        root.transform.position = position;
        root.transform.rotation = Quaternion.LookRotation(velocity);
        string modelName = kind == Kind.Arrow ? "weapon_arrow" : kind == Kind.Flask ? "weapon_flask" : kind == Kind.Dart ? "weapon_arrow" : kind == Kind.Dynamite ? "weapon_dynamite" : "";
        GameObject model = Models.Spawn(modelName, root.transform, Vector3.zero, kind == Kind.Dart ? 0.6f : 1f);
        if (kind == Kind.Venom || kind == Kind.Fireball)
        {
            // A glowing ball: green venom, or a burning orb of fire.
            Color colour = kind == Kind.Venom ? new Color(0.45f, 1f, 0.3f) : new Color(1f, 0.45f, 0.1f);
            model = Shapes.Part(PrimitiveType.Sphere, kind.ToString(), root.transform, Vector3.zero, Vector3.one * (kind == Kind.Venom ? 0.18f : 0.35f), Art.Glow(colour, 5f));
            WorldBuilder.AddGlow(root.transform, colour, kind == Kind.Venom ? 3f : 6f);
        }
        if (kind == Kind.ScarabBomb) model = Shapes.ItemModel("scarab bomb", root.transform);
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
        if (life <= 0f) { Destroy(gameObject); return; }

        float gravity = kind == Kind.Flask || kind == Kind.Dynamite || kind == Kind.ScarabBomb ? 9.8f : kind == Kind.Arrow ? 2f : kind == Kind.Venom ? 3f : 0f;
        velocity += Vector3.down * gravity * Time.deltaTime;
        Vector3 step = velocity * Time.deltaTime;

        if (Physics.Raycast(transform.position, step.normalized, out RaycastHit hit, step.magnitude + 0.05f, ~0, QueryTriggerInteraction.Ignore)
            && !PlayerController.IsPickup(hit.collider))   // Pickups on the floor never stop a shot.
        {
            Impact(hit);
            return;
        }
        transform.position += step;
        if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
    }

    void Impact(RaycastHit hit)
    {
        GameController game = GameController.Instance;
        Mummy enemy = hit.collider.GetComponentInParent<Mummy>();
        PlayerController player = hit.collider.GetComponentInParent<PlayerController>();

        if (kind == Kind.ScarabBomb)
        {
            ScarabSmoke.Explode(hit.point, damage);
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
        if (fromPlayer && thing != null) thing.Hit(transform.position);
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
        else Sound.PlayAt("arrow_hit", hit.point, 0.5f);

        // Leave arrows stuck in walls for a while.
        if (kind == Kind.Arrow && enemy == null && player == null)
        {
            transform.position = hit.point - velocity.normalized * 0.25f;
            enabled = false;
            Destroy(gameObject, 8f);
            return;
        }
        Destroy(gameObject);
    }
}

// A ball of fire from a thrown flask: hurts everything close by, then fades.
public class FireBurst : MonoBehaviour
{
    float age;
    Light glow;
    Transform ball;

    public static void Explode(Vector3 position, float damage, bool fromPlayer)
    {
        GameObject root = new GameObject("Fire burst");
        root.transform.position = position + Vector3.up * 0.3f;
        FireBurst burst = root.AddComponent<FireBurst>();
        burst.ball = Shapes.Part(PrimitiveType.Sphere, "Fireball", root.transform, Vector3.zero, Vector3.one * 0.5f, Art.Glow(new Color(1f, 0.45f, 0.1f), 6f)).transform;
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
        float t = age / 0.8f;
        ball.localScale = Vector3.one * Mathf.Lerp(0.5f, 4.5f, Mathf.Sqrt(Mathf.Clamp01(t)));
        glow.intensity = Mathf.Lerp(Atmosphere.Brightness(40f), 0f, t);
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
    readonly List<Transform> balls = new List<Transform>();
    readonly List<Vector3> drift = new List<Vector3>();

    public static void Explode(Vector3 position, float damage)
    {
        GameObject root = new GameObject("Dynamite blast");
        root.transform.position = position + Vector3.up * 0.4f;
        Blast blast = root.AddComponent<Blast>();
        // A cluster of fireballs that billow outward, so the flash has a ragged shape.
        for (int i = 0; i < 7; i++)
        {
            Vector3 way = i == 0 ? Vector3.zero : Random.onUnitSphere * 0.7f + Vector3.up * 0.3f;
            Color heat = i == 0 ? new Color(1f, 0.7f, 0.3f) : new Color(1f, Random.Range(0.35f, 0.55f), 0.1f);
            blast.balls.Add(Shapes.Part(PrimitiveType.Sphere, "Fireball", root.transform, way * 0.3f, Vector3.one * 0.6f, Art.Glow(heat, i == 0 ? 9f : 6f)).transform);
            blast.drift.Add(way);
        }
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
        // The fireballs swell for a third of a second, then shrink away as they rise.
        float swell = Mathf.Sqrt(Mathf.Clamp01(t * 3f)) * (1f - Mathf.Clamp01((t - 0.25f) / 0.35f));
        for (int i = 0; i < balls.Count; i++)
        {
            balls[i].localScale = Vector3.one * Mathf.Max(0.01f, swell * (i == 0 ? 4.5f : 3f));
            balls[i].localPosition = drift[i] * (0.3f + t * 3.5f) + Vector3.up * t * 1.2f;
            balls[i].gameObject.SetActive(swell > 0.02f);
        }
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
    readonly List<Transform> puffs = new List<Transform>();
    readonly List<Vector3> drift = new List<Vector3>();
    readonly HashSet<Mummy> stung = new HashSet<Mummy>();

    public static void Explode(Vector3 position, float damage)
    {
        GameObject root = new GameObject("Scarab smoke");
        root.transform.position = position + Vector3.up * 0.3f;
        ScarabSmoke smoke = root.AddComponent<ScarabSmoke>();
        smoke.sting = damage;
        // Small puffs that roll out low along the floor (HDRP materials here are opaque, so
        // the cloud is drawn as many small puffs rather than one big see-through ball).
        for (int i = 0; i < 14; i++)
        {
            Vector3 way = Random.onUnitSphere; way.y = Mathf.Abs(way.y) * 0.15f;
            Color tint = Color.Lerp(new Color(0.55f, 0.62f, 0.45f), new Color(0.75f, 0.7f, 0.5f), Random.value);
            smoke.puffs.Add(Shapes.Part(PrimitiveType.Sphere, "Puff", root.transform, way * 0.3f, Vector3.one * 0.5f, Art.Glow(tint, 0.6f)).transform);
            smoke.drift.Add(way);
        }
        smoke.glow = Atmosphere.PointLight(root, new Color(0.7f, 1f, 0.55f), 9f, 18f, false);
        Sound.PlayAt("scarab_bomb", position, 1f, 0.05f);
        GameController.Instance?.Shake(0.12f);
        smoke.Check();
    }

    // Kills the scarabs in the cloud and stings the rest (once each).
    void Check()
    {
        foreach (Collider other in Physics.OverlapSphere(transform.position, Radius, ~0, QueryTriggerInteraction.Ignore))
        {
            Mummy enemy = other.GetComponentInParent<Mummy>();
            if (enemy == null || enemy.IsDead) continue;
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
        // The puffs billow out to the cloud's edge, then thin away.
        float size = Mathf.Sqrt(Mathf.Clamp01(t * 4f)) * (1f - Mathf.Clamp01((t - 0.7f) / 0.3f));
        for (int i = 0; i < puffs.Count; i++)
        {
            puffs[i].localScale = new Vector3(1f, 0.6f, 1f) * Mathf.Max(0.01f, size * (0.6f + (i % 3) * 0.25f));
            puffs[i].localPosition = drift[i] * Mathf.Lerp(0.3f, Radius * 0.75f, Mathf.Clamp01(t * 2.5f)) + Vector3.up * t * 0.5f;
        }
        glow.intensity = Mathf.Lerp(Atmosphere.Brightness(18f), 0f, t);
        if (t >= 1f)
        {
            if (killed >= 3) Feel.MultiKill(killed, "SWARM CLEANSED");
            Destroy(gameObject);
        }
    }
}
