// Blood.cs
// Realistic blood and ichor for Carnage.cs: a spray of droplets that fly,
// fall and splash where they land (floor or wall), wound marks that stick to
// the enemy that was hit, and a pool that spreads beneath the fallen.
//
// Stains are HDRP decal projectors using the textures painted by
// ArtSource/make_blood.py, tinted per creature (red blood, dark dried blood
// for Mummies, green-yellow ichor for scarabs and scorpions). Only the newest
// stains are kept, so long fights do not slow the game down.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

public static class Blood
{
    static readonly Queue<GameObject> stains = new Queue<GameObject>();
    static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    static Material dropletLook;
    static int MaxStains => Settings.Current.gore >= 2 ? 240 : 100;
    static float StainLife => Settings.Current.gore >= 2 ? 600f : 120f;

    // The decal material for a tint and a texture (blood_splat_1..4, blood_pool, blood_drips).
    static Material Decal(Color tint, string texture)
    {
        string key = texture + tint;
        if (materials.TryGetValue(key, out Material found)) return found;
        Material baseDecal = Resources.Load<Material>("Materials/BaseDecal");
        if (baseDecal == null) return null;
        Material material = new Material(baseDecal);
        var colour = Resources.Load<Texture2D>("Textures/" + texture);
        if (!colour) { Object.Destroy(material); return null; }
        colour.wrapMode = TextureWrapMode.Clamp;
        material.SetTexture("_BaseColorMap", colour);
        material.SetFloat("_MaskBlendSrc", 0f); // The same alpha for wetness and pigment.
        material.SetColor("_BaseColor", tint);
        if (material.HasProperty("_DecalBlend")) material.SetFloat("_DecalBlend", 1f);   // Full strength; the texture's own alpha shapes it.
        materials[key] = material;
        return material;
    }

    // A stain on a surface (floor or wall) at a point, facing out along its normal.
    public static GameObject Stain(Vector3 point, Vector3 normal, Color tint, float size, string texture = null, Transform stickTo = null)
    {
        if (texture == null)
            texture = Mathf.Abs(normal.y) < 0.5f && Random.value < 0.5f ? "blood_drips" : "blood_splat_" + Random.Range(1, 5);
        Material material = Decal(tint, texture);
        if (material == null) return null;
        GameObject holder = new GameObject("Stain");
        holder.SetActive(false); // HDRP validates the decal material immediately on enable.
        Vector3 up = Mathf.Abs(normal.y) < 0.5f ? Vector3.up : Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward;
        holder.transform.SetPositionAndRotation(point, Quaternion.LookRotation(-normal, up));
        if (stickTo != null) holder.transform.SetParent(stickTo, true);
        else if (GameController.Instance?.View?.root is Transform floor && floor)
            holder.transform.SetParent(floor, true);
        DecalProjector projector = holder.AddComponent<DecalProjector>();
        projector.material = material;
        projector.size = new Vector3(size, size * (texture == "blood_drips" ? 1.4f : 1f), stickTo ? .22f : .083f);
        projector.pivot = Vector3.zero;
        projector.fadeFactor = Random.Range(0.85f, 1f);
        projector.drawDistance = 60f;
        holder.SetActive(true);
        stains.Enqueue(holder);
        while (stains.Count > MaxStains) { GameObject old = stains.Dequeue(); if (old != null) Object.Destroy(old); }
        Object.Destroy(holder, StainLife);
        return holder;
    }

    // Droplets fly out from a wound and splash where they land.
    public static void Spray(Vector3 at, Vector3 away, Color tint, int count, float force)
    {
        if (dropletLook == null) dropletLook = Art.Plain("blood droplet", new Color(0.3f, 0.02f, 0.02f), 0f, 0.85f);
        Material look = tint.g > tint.r ? Art.Plain("ichor droplet", tint, 0f, 0.85f) : dropletLook;
        for (int i = 0; i < count; i++)
        {
            GameObject drop = new GameObject("Droplet");
            if (GameController.Instance?.View?.root is Transform floor && floor) drop.transform.SetParent(floor);
            drop.transform.position = at + Random.insideUnitSphere * 0.12f;
            GameObject ball = Shapes.Part(PrimitiveType.Sphere, "Drop", drop.transform, Vector3.zero, Vector3.one * Random.Range(0.015f, 0.04f), look);
            Droplet droplet = drop.AddComponent<Droplet>();
            droplet.ball = ball.transform;
            droplet.tint = tint;
            droplet.velocity = (away * Random.Range(1.5f, 4.5f) + Random.insideUnitSphere * 1.8f + Vector3.up * Random.Range(0.5f, 3f)) * force;
            droplet.size = Random.Range(0.18f, 0.5f);
        }
    }

    static readonly RaycastHit[] poolHits = new RaycastHit[12];

    // A pool that spreads slowly beneath a body.
    public static void Pool(Vector3 at, Color tint, float size)
    {
        // The wound can be under the explorer who dealt the last blow.
        // A character standing over it must not intercept the floor projection.
        int hits = Physics.RaycastNonAlloc(at + Vector3.up * .72f, Vector3.down, poolHits, 3.8f, ~0, QueryTriggerInteraction.Ignore);
        RaycastHit ground = default;
        for (int i = 0; i < hits; i++)
        {
            var h = poolHits[i];
            if (h.normal.y < .65f || (ground.collider && h.distance >= ground.distance)
                || h.collider.GetComponentInParent<Mummy>() || h.collider.GetComponentInParent<PlayerController>()
                || h.collider.GetComponentInParent<RemoteExplorer>()) continue;
            ground = h;
        }
        if (!ground.collider) return;
        GameObject pool = Stain(ground.point, ground.normal, tint, 0.3f, "blood_pool");
        if (pool != null) pool.AddComponent<Spread>().target = size;
    }

    // A wound mark on the enemy's body, on the side the blow came from.
    public static void Wound(Mummy enemy, Vector3 from, Color tint)
    {
        Vector3 centre = enemy.transform.position + Vector3.up * (enemy.Flying ? 1.7f : enemy.Height * Random.Range(0.45f, 0.8f));
        Vector3 toward = from - centre;
        toward.y = 0;
        toward = toward.sqrMagnitude > 0.01f ? toward.normalized : enemy.transform.forward;
        Vector3 surface = centre + toward * 0.25f;
        Stain(surface, toward, tint, Random.Range(0.25f, 0.45f), "blood_splat_" + Random.Range(1, 5), enemy.transform);
    }

    // The stain grows to its full size over a few seconds.
    class Spread : MonoBehaviour
    {
        public float target;
        DecalProjector projector;
        float grown = 0.3f;

        void Start() { projector = GetComponent<DecalProjector>(); }

        void Update()
        {
            if (projector == null) return;
            grown = Mathf.MoveTowards(grown, target, Time.deltaTime * target / 4f);
            projector.size = new Vector3(grown, grown, .083f);
            if (grown >= target) Destroy(this);
        }
    }
}

// One drop in flight: falls under gravity and splashes where it lands.
public class Droplet : MonoBehaviour
{
    public Vector3 velocity;
    public Color tint;
    public float size;
    public Transform ball;
    float life = 2.5f;

    void Update()
    {
        life -= Time.deltaTime;
        if (life <= 0f) { Destroy(gameObject); return; }
        velocity += Vector3.down * 9.8f * Time.deltaTime;
        Vector3 step = velocity * Time.deltaTime;
        if (Physics.Raycast(transform.position, step.normalized, out RaycastHit hit, step.magnitude + 0.02f, ~0, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<Mummy>() == null && hit.collider.GetComponentInParent<PlayerController>() == null)
        {
            Blood.Stain(hit.point, hit.normal, tint, size);
            Destroy(gameObject);
            return;
        }
        transform.position += step;
        if (ball != null && velocity.sqrMagnitude > 0.1f)
        {
            ball.rotation = Quaternion.LookRotation(velocity);
            float stretch = Mathf.Clamp(velocity.magnitude * 0.25f, 1f, 3f);
            ball.localScale = new Vector3(ball.localScale.x, ball.localScale.x, ball.localScale.x * stretch);
        }
    }
}
