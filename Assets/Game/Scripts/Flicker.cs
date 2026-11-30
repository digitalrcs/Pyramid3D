// Flicker.cs
// Makes a light waver gently, like a flame.

using UnityEngine;

public class Flicker : MonoBehaviour
{
    Light flame;
    float baseIntensity;
    float seed;

    void Start()
    {
        flame = GetComponent<Light>();
        baseIntensity = flame.intensity;
        seed = Random.value * 100f;
    }

    void Update()
    {
        float wave = Mathf.PerlinNoise(seed, Time.time * 3f);
        flame.intensity = baseIntensity * (0.8f + wave * 0.35f);
    }
}
