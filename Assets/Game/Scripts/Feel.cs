// Feel.cs
// Version 2.17: small rewards for the senses, so every hit, kill and find feels good.
//   - A hit marker on the centre dot when a blow or shot lands (a red one for a kill),
//     with a soft tick, so the player knows at once that it connected.
//   - Kills close together are called out (DOUBLE, TRIPLE, WRATH OF SEKHMET for four or
//     more) with bonus score.
//   - Combo milestones (5, 10 and 20 blows in a row without being hurt) give a chime, a
//     callout and a small reward: stamina at 5, 5 life at 10, 10 coins at 20.
//   - Low health: a heartbeat and a red pulse at the edges of the screen below 25 life.
//   - Drinking a potion: a green glow at the edges while it works.
// Hud.cs draws what this class records; GameController and Mummy call it.

using UnityEngine;

public static class Feel
{
    public static float HitTime = -10f;      // When the last hit landed (unscaled time).
    public static bool HitKilled;            // That hit was a kill (red marker).
    public static float HealTime = -10f;     // When the last potion was drunk.
    public static string Callout = "";       // Big text under the centre dot (multi-kills, combos).
    public static float CalloutTime = -10f;

    static float lastKill = -10f;
    static int killChain;
    static float nextBeat;

    // A player's blow or shot landed. "killed": it was the finishing blow.
    public static void Hit(bool killed)
    {
        HitTime = Time.unscaledTime;
        HitKilled = killed;
        Sound.Play(killed ? "kill_confirm" : "hit_tick", killed ? 0.7f : 0.45f, 0.04f);
        if (killed) Kill();
    }

    // Counts kills that come within 1.5 seconds of each other.
    static void Kill()
    {
        killChain = Time.time - lastKill < 1.5f ? killChain + 1 : 1;
        lastKill = Time.time;
        if (killChain >= 2) MultiKill(killChain, null);
    }

    public static void MultiKill(int count, string title)
    {
        GameController game = GameController.Instance;
        if (game == null || game.State == null) return;
        string text = title ?? (count == 2 ? "DOUBLE!" : count == 3 ? "TRIPLE!" : "WRATH OF SEKHMET!");
        int bonus = 10 * count;
        game.State.score += bonus;
        Show(text + "  +" + bonus);
        Sound.Play("combo_up", 0.7f, 0f);
    }

    // Called by GameController.ComboHit with the new combo count.
    public static void Combo(int combo)
    {
        GameController game = GameController.Instance;
        if (game == null || game.State == null) return;
        GameState state = game.State;
        switch (combo)
        {
            case 5: state.stamina = state.maxStamina; Show("COMBO x5  Stamina restored"); break;
            case 10: state.health = Mathf.Min(state.maxHealth, state.health + 5f); Show("COMBO x10  +5 life"); break;
            case 20: state.purse += 10; Show("COMBO x20  +10 copper"); break;
            default: return;
        }
        Sound.Play("combo_up", 0.8f, 0f);
    }

    public static void Heal() => HealTime = Time.unscaledTime;

    static void Show(string text)
    {
        Callout = text;
        CalloutTime = Time.unscaledTime;
    }

    // How strongly the low-health pulse shows (0 when health is fine).
    public static float LowHealth(GameState state)
    {
        if (state == null || state.health <= 0f || state.health >= 25f) return 0f;
        float danger = 1f - state.health / 25f;
        return (0.35f + 0.65f * danger) * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f));
    }

    // Called every frame by GameController: the heartbeat while health is low.
    public static void Tick(GameController game)
    {
        if (game == null || game.State == null || game.Paused) return;
        float health = game.State.health;
        if (health <= 0f || health >= 25f || Time.unscaledTime < nextBeat) return;
        nextBeat = Time.unscaledTime + Mathf.Lerp(0.55f, 0.95f, health / 25f);   // Faster as it gets worse.
        Sound.Play("heartbeat", 0.7f, 0f);
    }
}
