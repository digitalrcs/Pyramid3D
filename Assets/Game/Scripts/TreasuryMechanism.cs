using System.Collections.Generic;
using UnityEngine;

// The same controls are used by mouse, keyboard, gamepad and co-op. Only the
// host advances a moving machine. Clients interpolate between its key frames.
internal sealed class TreasuryMechanism : MonoBehaviour
{
    internal const float Reach = 5.9f;
    internal TreasuryPlay Play { get; private set; }
    internal readonly Dictionary<int, Interactable> buttons = new();
    internal PuzzleData Puzzle { get; private set; }
    internal TreasuryArt Artistry { get; private set; }
    GameObject treasure;
    bool received;
    GameController Game => GameController.Instance;

    internal void Build(LevelData level, BoxCollider box, string title)
    {
        Puzzle = System.Array.Find(level.puzzles, p => p.flag == TreasuryState.Flag);
        Play = new TreasuryPlay(new TreasuryState { floor = level.number }, Game.State.difficulty >= 2);
        box.center = new Vector3(0, 1.67f, .088f);
        box.size = new Vector3(5.42f, 3.34f, .56f);
        Artistry = new TreasuryArt(this, title);
    }

    internal void Prize(Transform root, Vector3 at, Quaternion rotation)
    {
        treasure = Artistry.Prize(root, at, rotation);
        Refresh(false);
    }

    internal Vector3 Approach => transform.TransformPoint(0, .08f, -4.25f);

    // A saved spot beside the old levers can now be inside the stone case
    // or too close to read the panel. Keep existing puzzle positions exact.
    internal void ClearOldLevers(SaveGame.Place place)
    {
        if (place.treasury != null && place.treasury.floor > 0) return;
        var checkpoint = transform.InverseTransformPoint(place.checkpoint);
        if (Mathf.Abs(checkpoint.x) < 3.1f && Mathf.Abs(checkpoint.y) < 2f && Mathf.Abs(checkpoint.z) < .9f)
            place.checkpoint = Approach;
        if (place.room != "x-levers") return;
        var at = transform.InverseTransformPoint(place.position);
        if (Mathf.Abs(at.x) >= 3.1f || Mathf.Abs(at.y) >= 2f || at.z <= -3f || at.z > .9f) return;
        place.position = Approach;
        place.facing = transform.eulerAngles.y;
    }

    internal void Restore(TreasuryState save, bool open)
    {
        int level = Play.Floor;
        bool current = save != null && save.Valid(level) && save.released == open;
        if (!current)
        {
            save = new TreasuryState { floor = level };
            if (open)
            {
                // An expedition from before the seal existed has already
                // received its original treasury reward. Don't pay retroactively.
                save.RestoreOpen();
                save.claimed = true;
            }
        }
        Play = new TreasuryPlay(save, Game.State.difficulty >= 2);
        Refresh(false);
    }

    internal void Unseal()
    {
        if (Play.state.released) return;
        Play.state.RestoreOpen();
        Refresh(false);
    }

    internal bool Reading(Transform eye)
    {
        var at = transform.InverseTransformPoint(eye.position);
        return at.z < -.45f && at.z > -6.35f && Mathf.Abs(at.x) < 3.65f &&
            Vector3.Dot(eye.forward, (transform.TransformPoint(0,1.7f,0)-eye.position).normalized) > .665f;
    }

    internal Vector3 Station(int index) => transform.TransformPoint((index - 1) * 1.45f, 0, -3.82f);
    internal int Ring => TreasuryState.Witness(Play.state.seals, Play.legend);
    internal bool Aligned(Vector3 feet)
    {
        Vector3 delta = feet - Station(Ring);
        return Mathf.Abs(delta.y) < 1.2f && delta.x * delta.x + delta.z * delta.z <= .66f * .66f;
    }

    internal string Prompt(int id) => id == TreasuryState.Prize ? "Take the sun seal  +35 copper" : Artistry.Prompt(id);

    bool CanReach(Interactable target, bool guest)
    {
        if (guest && (!Coop.Active || !Coop.IsHost || !Coop.Partner || Coop.Partner.Fallen)) return false;
        var player = guest ? Coop.Partner.transform : Game.Player.transform;
        var point = target.Shape.bounds.center;
        var eye = player.position + Vector3.up * 1.48f;
        var delta = point - eye;
        if (delta.sqrMagnitude > (Reach + .45f) * (Reach + .45f)) return false;
        if (target.control != TreasuryState.Prize && transform.InverseTransformPoint(eye).z >= -.2f) return false;
        // Input rays already resolve individual buttons on the local computer.
        // On the host, also block actions through stone or across a closed door.
        if (Physics.Linecast(eye, point, out var hit, ~0, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(player) && !hit.transform.IsChildOf(target.transform)) return false;
        if (target.control == 3 && Play.Floor == 4 && guest &&
            Vector3.Dot(player.forward, Vector3.ProjectOnPlane(delta, Vector3.up).normalized) < .78f) return false;
        return true;
    }

    internal void Press(int id, bool guest = false, int revision = -1)
    {
        if (!buttons.TryGetValue(id, out var target) || !target.isActiveAndEnabled ||
            !Play.Available(id) || !Game.State.FlagsSet(Puzzle.requires) || !CanReach(target, guest)) return;
        if (guest && revision != Play.revision) { Share(); return; }
        if (Coop.Active && Coop.IsClient)
        {
            Coop.Send("PRESS", id, Play.revision);
            return;
        }
        var player = guest ? Coop.Partner.transform : Game.Player.transform;
        if (Play.Press(id, guest ? 1 : 0, Aligned(player.position)))
            Publish(Play.result == TrialResult.Paid ? TreasuryPlay.Purse :
                Play.result == TrialResult.Star ? TreasuryPlay.Extra : 0);
    }

    void Publish(int coins = 0)
    {
        Refresh(true);
        Pay(coins);
        Share(coins);
        if (Play.result == TrialResult.Open) Game.UnlockTreasury(Puzzle);
        if (!Play.replay) Game.SaveSoon();
    }

    internal void Share(int coins = 0)
    {
        if (Coop.Active && Coop.IsHost) Coop.Send("VAULT", JsonUtility.ToJson(Play), coins);
    }

    internal void Receive(string json, int coins)
    {
        if (!Coop.IsClient || !Coop.Active || json.Length > 1800) return;
        var next = JsonUtility.FromJson<TreasuryPlay>(json);
        if (next == null || !next.Valid(Play.Floor) || next.legend != Play.legend ||
            received && next.revision <= Play.revision) return;
        bool reward = received && ((coins == TreasuryPlay.Purse && next.state.claimed && !Play.state.claimed) ||
            (coins == TreasuryPlay.Extra && next.Floor == 3 && next.state.star && !Play.state.star));
        Play = next;
        Refresh(received);
        received = true;
        if (reward) Pay(coins);
    }

    void Pay(int coins)
    {
        if (coins == 0) return;
        Game.State.purse += coins;
        Game.Say((coins == TreasuryPlay.Purse ? "Sun seal" : "Harbour star") + "    +" + coins + " copper", true);
        Sound.Play("weapon_pickup", .6f, .07f);
        Game.SaveSoon();
    }

    void Refresh(bool animate)
    {
        if (treasure) treasure.SetActive(!Play.state.claimed);
        foreach (var pair in buttons)
        {
            bool available = Play.Available(pair.Key);
            pair.Value.enabled = pair.Value.Shape.enabled = available;
            if (available) pair.Value.label = Prompt(pair.Key);
        }
        Artistry.Refresh(animate);
        if (!animate || Play.result == TrialResult.Paid) return;
        bool fault = TreasuryArt.Fault(Play.result);
        Sound.PlayAt(fault ? "door_grind" : "dial_click", transform.position, fault ? .36f : .47f, .055f);
        if (fault && (Game.Player.transform.position - transform.position).sqrMagnitude < 60)
            Game.Say(Artistry.Feedback(), true);
    }

    void Update()
    {
        var g = Game;
        if (g == null || g.View?.mechanism != this || !g.Player || !Coop.Active && g.Paused) return;
        bool authority = !Coop.Active || !Coop.IsClient;
        if (authority && Play.owner == 1 && (!Coop.Active || !Coop.Partner || Coop.Partner.Fallen))
        {
            Play.StopRecording();
            Publish();
        }
        if (Play.Tick(Time.deltaTime, authority)) Publish();
        Artistry.Animate(g.Player, Time.deltaTime);
    }

    void OnDestroy() => Artistry?.Dispose();
}

public partial class GameController
{
    internal void UnlockTreasury(PuzzleData puzzle) => SolvePuzzle(puzzle);
}
