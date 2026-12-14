// Hover.cs
// Slowly turns and bobs a collectable item so it catches the eye.

using UnityEngine;

public class Hover : MonoBehaviour
{
    public bool FaceExplorer;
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
        if (!FaceExplorer) { transform.Rotate(0f, 40f * Time.deltaTime, 0f); return; }
        var player = GameController.Instance?.Player;
        if (!player || !player.view) return;
        Vector3 eye = player.view.transform.position - transform.position;
        if (eye.sqrMagnitude < .001f) return;
        // Keep the face of the relief legible as the player approaches.
        float turn = Mathf.Atan2(eye.x, eye.z) * Mathf.Rad2Deg;
        float angle = Mathf.Atan2(eye.y, new Vector2(eye.x, eye.z).magnitude) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(-Mathf.Clamp(angle, 0f, 21f), turn + Mathf.Sin(Time.time + seed) * 12f, 0);
    }
}
