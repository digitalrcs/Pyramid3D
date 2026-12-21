using UnityEngine;

// The same friendship lasts the whole expedition. Each accepted pouch
// starts a new six-kill visit. A throw in flight is never a saved purchase.
internal static class IbisFeed
{
    internal static void SyncSlot(GameState state)
    {
        if (state.ibisFeed > 0)
        {
            if (!state.weapons.Contains("ibisfeed")) state.weapons.Add("ibisfeed");
            return;
        }
        state.weapons.Remove("ibisfeed");
        if (state.weapon == "ibisfeed") state.weapon = state.weapons[^1];
    }

    internal static bool CanThrow(GameController game)
    {
        var s = game.State;
        if (game.View.feedFlight || game.View.feedRequestedUntil > Time.unscaledTime) return false;
        if (!s.ibisFriend) game.Say("First feed grain to the ibis at the level 1 arch.");
        else if (s.ibisFeed <= 0) game.Say("Buy ibis feed at the trader for 50 copper.");
        else if (s.IbisRemaining > 0)
            game.Say($"Your ibis is still helping ({s.IbisRemaining}/{GameState.IbisLimit} hunts left). You kept the pouch.");
        else if (Underworld.InWater(game.Player.transform.position))
            game.Say("Return to dry ground to scatter ibis feed.");
        else return true;
        return false;
    }

    // A pouch that clips a wall or a creature drops its grain at the foot
    // of that surface. Never damage the target or open a secret wall.
    internal static void Land(GameController game, Vector3 hit, Vector3 normal)
    {
        var state = game.State;
        if (state.ibisFeed <= 0 || !state.ibisFriend || state.IbisRemaining > 0 ||
            state.won || game.Ascending || game.DeathTimer > 0) return;
        Vector3 at = hit + normal * .12f;
        if (normal.y < .76f && PlayerController.ShotCast(at, Vector3.down, 8, out var lower)) at = lower.point;
        if (!FloorRoute.Ground(at, out var spot))
        {
            game.Say("Aim at dry ground. You kept the feed.");
            return;
        }

        if (Coop.Active && Coop.IsClient)
        {
            game.View.feedRequestedUntil = Time.unscaledTime + 5f;
            Coop.Send("FEED", spot.x, spot.y, spot.z);
        }
        else Call(game, spot, false);
    }

    // The host settles simultaneous throws in message order. Only the
    // explorer whose call succeeded spends a pouch.
    internal static void Request(GameController game, Vector3 point)
    {
        if (Coop.Partner && !Coop.Partner.Fallen && !game.State.won && !game.Ascending &&
            game.State.ibisFriend && game.State.IbisRemaining == 0 &&
            (point - Coop.Partner.transform.position).sqrMagnitude <= 25f * 25f &&
            FloorRoute.Ground(point, out var feet))
            Call(game, feet, true);
        else Coop.Send("FEEDKEPT");
    }

    static void Call(GameController game, Vector3 spot, bool guest)
    {
        if (Coop.Active) Coop.Send("IBISRETURN", guest ? 1 : 0, spot.x, spot.y, spot.z);
        Accept(game, spot, !guest);
    }

    internal static void Accept(GameController game, Vector3 spot, bool spend)
    {
        game.View.feedRequestedUntil = 0;
        var s = game.State;
        if (!s.ibisFriend || s.IbisRemaining != 0 || !(spot.sqrMagnitude < 1e8f)) return;
        if (spend && s.ibisFeed > 0)
        {
            --s.ibisFeed;
            SyncSlot(s);
        }
        s.ibisKills = 0;
        if (!game.View.ibis)
            game.View.ibis = IbisCompanion.Build(Shapes.Root("Sacred ibis", game.View.root, spot), false);
        game.View.ibis.Recall(game, spot);
        IbisGrain.Scatter(game.View.root, spot);
        Sound.PlayAt("ibis_call", spot + Vector3.up, .52f, .04f);
        game.Say(Settings.Current.hideIbis ? "Your ibis is helping unseen. Six scarab hunts remain." :
            "Your ibis returns to hunt six more scarabs.", true);
        game.SaveSoon();
    }
}
