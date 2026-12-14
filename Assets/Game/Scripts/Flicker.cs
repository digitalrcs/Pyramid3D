using UnityEngine;

// Slow breathing plus short gusts, without strobing or touching the RNG that
// selects loot. Skip changes when the flame is off, distant or the game paused.
[RequireComponent(typeof(Light))]
public sealed class Flicker : MonoBehaviour
{
    Light flame;
    float baseIntensity, seed, nextSample;
    Color tint;
    public float amount = 1f;

    void Start()
    {
        flame = GetComponent<Light>();
        baseIntensity = flame.intensity;
        tint = flame.color;
        var p = transform.position;
        seed = Mathf.Repeat(p.x * .73f + p.z * 1.33f + p.y * .43f, 113f);
    }

    void Update()
    {
        float t = Time.time;
        if (!flame.enabled || t < nextSample || Time.deltaTime == 0f) return;
        var player = GameController.Instance?.Player;
        if (player && !IntroFilm.Playing)
        {
            float d = (player.transform.position - transform.position).sqrMagnitude;
            if (d > 36 * 36) { nextSample = t + .45f; return; }
            nextSample = t + (d > 14 * 14 ? .12f : .027f);
        }
        float slow = Mathf.PerlinNoise(seed, t * 2.45f) - .5f;
        float fast = Mathf.PerlinNoise(seed + 4.63f, t * 8.65f) - .5f;
        float lift = (.4f * slow + .15f * fast) * amount;
        flame.intensity = baseIntensity * (1f + lift);
        flame.color = new Color(tint.r, tint.g * (1f + .32f * lift), tint.b * (1f + .56f * lift));
    }
}
