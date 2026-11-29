namespace SpellBrigadeCoopPause.Core;

/// <summary>
/// Holds the game's time scale at 0 while frozen and gives back the right value afterwards. If the game changes the
/// time scale itself while we hold it (say its own pause menu closes and sets 1), that is remembered as the value to
/// give back, so we never leave the game stuck at 0 or undo something it decided.
/// </summary>
public sealed class TimeScaleKeeper
{
    private float? _gameWants;

    public bool Holding => _gameWants != null;

    /// <summary>The value to set this frame, or null to leave the time scale alone.</summary>
    public float? Update(bool frozen, float current)
    {
        if (frozen)
        {
            if (_gameWants == null || current != 0f) _gameWants = current;
            return current != 0f ? 0f : null;
        }

        if (_gameWants == null) return null;
        var restore = _gameWants.Value;
        _gameWants = null;
        return restore != current ? restore : null;
    }
}
