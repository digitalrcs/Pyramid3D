// Hover.cs
// Slowly turns and bobs a collectable item so it catches the eye.

using UnityEngine;

public class Hover : MonoBehaviour
{
    Vector3 startPosition;
    float seed;

    void Start()
    {
        startPosition = transform.localPosition;
        seed = Random.value * 10f;
    }

    void Update()
    {
        transform.localPosition = startPosition + Vector3.up * (0.08f + Mathf.Sin(Time.time * 2f + seed) * 0.05f);
        transform.Rotate(0f, 40f * Time.deltaTime, 0f);
    }
}
