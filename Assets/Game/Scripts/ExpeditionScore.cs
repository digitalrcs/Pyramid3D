internal static class ExpeditionScore
{
    public const int Victory = 250;
    public const int Keeper = 2000;

    // The caller transitions the run to won once, whether the throne was invoked here or remotely.
    public static bool AwardVictory(GameState state)
    {
        bool all = state.coins >= Secrets.TotalCoins && state.idols >= Secrets.IdolLevels;
        state.score += Victory + (all ? Keeper : 0);
        return all;
    }
}
