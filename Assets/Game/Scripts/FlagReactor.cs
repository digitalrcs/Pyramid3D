// FlagReactor.cs
// Watches for one puzzle flag. When the flag is set, it changes the world:
// a door sinks into the floor, a rope bridge appears, the ibis steps aside.

using UnityEngine;

public enum FlagEffect { Sink, Appear, Disappear, MoveTo }

public class FlagReactor : MonoBehaviour
{
    public string flag;
    public FlagEffect effect;
    public Vector3 target;      // For MoveTo: the world position to move to.
    public float speed = 1.5f;  // Metres per second for Sink and MoveTo.
    public float sinkDepth = 4f; // How far a door sinks before it is hidden.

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
        }
    }

    // Hides the object until its flag is set (used by bridges).
    public void SetVisible(bool visible)
    {
        foreach (Renderer part in GetComponentsInChildren<Renderer>(true)) part.enabled = visible;
        foreach (Collider part in GetComponentsInChildren<Collider>(true)) part.enabled = visible;
    }

    void Update()
    {
        if (!active || (effect != FlagEffect.Sink && effect != FlagEffect.MoveTo)) return;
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
