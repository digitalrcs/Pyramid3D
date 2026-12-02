// Projectile.cs
// A flying arrow, fire flask or trap dart. Each frame it moves along its
// path (with a little gravity) and checks what lies ahead. Arrows and darts
// hurt what they hit; a fire flask bursts into flame on impact.

using UnityEngine;

public class Projectile : MonoBehaviour
{
    public enum Kind { Arrow, Flask, Dart, Venom, Fireball }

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
        string modelName = kind == Kind.Arrow ? "weapon_arrow" : kind == Kind.Flask ? "weapon_flask" : kind == Kind.Dart ? "weapon_arrow" : "";
        GameObject model = Models.Spawn(modelName, root.transform, Vector3.zero, kind == Kind.Dart ? 0.6f : 1f);
        if (kind == Kind.Venom || kind == Kind.Fireball)
        {
            // A glowing ball: green venom, or a burning orb of fire.
            Color colour = kind == Kind.Venom ? new Color(0.45f, 1f, 0.3f) : new Color(1f, 0.45f, 0.1f);
            model = Shapes.Part(PrimitiveType.Sphere, kind.ToString(), root.transform, Vector3.zero, Vector3.one * (kind == Kind.Venom ? 0.18f : 0.35f), Art.Glow(colour, 5f));
            WorldBuilder.AddGlow(root.transform, colour, kind == Kind.Venom ? 3f : 6f);
        }
        if (model != null)
        {
            // Arrows are modelled pointing forward; the flask tumbles.
            if (kind == Kind.Flask) model.AddComponent<Hover>();
        }
        else
        {
            Material look = kind == Kind.Flask ? Art.Named("clay") : Art.Wood();
            Shapes.Part(PrimitiveType.Cube, "Shaft", root.transform, Vector3.zero, kind == Kind.Flask ? Vector3.one * 0.15f : new Vector3(0.03f, 0.03f, 0.6f), look);
        }
        if (kind == Kind.Flask) WorldBuilder.AddGlow(root.transform, new Color(1f, 0.6f, 0.2f), 3f);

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

        float gravity = kind == Kind.Flask ? 9.8f : kind == Kind.Arrow ? 2f : kind == Kind.Venom ? 3f : 0f;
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
