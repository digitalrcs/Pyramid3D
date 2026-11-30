// FlagReactor.cs
// Watches for one puzzle flag. When the flag is set, it changes the world:
// a door sinks into the floor, a rope bridge appears, the ibis steps aside.

using UnityEngine;

public enum FlagEffect { Sink, Appear, Disappear, MoveTo, Spin, Tilt }

public class FlagReactor : MonoBehaviour
{
    public string flag;
    public FlagEffect effect;
    public Vector3 target;      // For MoveTo: the world position to move to.
    public float speed = 1.5f;  // Metres per second for Sink and MoveTo.
    public float sinkDepth = 4f; // How far a door sinks before it is hidden.
    public Vector3 spinAxis = Vector3.forward; // For Spin: local axis to turn around.
    public float spinSeconds = 4f;             // For Spin: how long it turns.
    public Vector3 tiltTo;                     // For Tilt: the local rotation (degrees) to ease toward.

    float spinLeft;

    bool active;
    Vector3 goal;

    // Called by GameController whenever any flag is set (and once at start).
    public void Check(GameState state)
    {
        if (active || !state.flags.Contains(flag)) return;
        active = true;
        switch (effect)
        {
            case FlagEffect.Appear:
                SetVisible(true);
                enabled = false;
                break;
            case FlagEffect.Disappear:
                gameObject.SetActive(false);
                break;
            case FlagEffect.Sink:
                goal = transform.position + Vector3.down * sinkDepth;
                break;
            case FlagEffect.MoveTo:
                goal = target;
                break;
            case FlagEffect.Spin:
                spinLeft = spinSeconds;
                break;
        }
    }

    // Hides the object until its flag is set (used by bridges).
    public void SetVisible(bool visible)
    {
        foreach (Renderer part in GetComponentsInChildren<Renderer>(true)) part.enabled = visible;
        foreach (Collider part in GetComponentsInChildren<Collider>(true)) part.enabled = visible;
        foreach (Light part in GetComponentsInChildren<Light>(true)) part.enabled = visible;
    }

    void Update()
    {
        if (!active) return;
        if (effect == FlagEffect.Spin)
        {
            // Turns quickly, then slows to a stop.
            spinLeft -= Time.deltaTime;
            transform.Rotate(spinAxis, 180f * Mathf.Clamp01(spinLeft / spinSeconds) * Time.deltaTime, Space.Self);
            if (spinLeft <= 0f) enabled = false;
            return;
        }
        if (effect == FlagEffect.Tilt)
        {
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, Quaternion.Euler(tiltTo), 20f * Time.deltaTime);
            return;
        }
        if (effect != FlagEffect.Sink && effect != FlagEffect.MoveTo) return;
        transform.position = Vector3.MoveTowards(transform.position, goal, speed * Time.deltaTime);
        if (effect == FlagEffect.MoveTo && (goal - transform.position).sqrMagnitude > 0.001f)
        {
            Vector3 heading = goal - transform.position;
            heading.y = 0;
            if (heading.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(heading);
        }
        if ((goal - transform.position).sqrMagnitude < 0.0001f)
        {
            if (effect == FlagEffect.Sink) gameObject.SetActive(false);
            enabled = false;
        }
    }
}
