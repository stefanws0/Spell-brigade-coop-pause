namespace SpellBrigadeCoopPause.Core;

/// <summary>
/// The host's copy of the pause: the only one that decides. Players' requests come in here, and every change bumps
/// <see cref="PauseState.Epoch"/> so the runner knows to broadcast. Times are the host's unscaled seconds.
/// </summary>
public sealed class PauseSession
{
    private PausePhase _phase = PausePhase.Running;
    private ulong _pausedBy;
    private float _countdownEndsAt;
    private int _epoch;

    public PausePhase Phase => _phase;

    public ulong PausedBy => _pausedBy;

    public int Epoch => _epoch;

    /// <summary>
    /// Pause, from running or in the middle of a countdown (that stops the countdown and the pauser becomes whoever
    /// pressed last). Pausing while already paused changes nothing. Returns true if the state changed.
    /// </summary>
    public bool RequestPause(ulong client)
    {
        if (_phase == PausePhase.Paused) return false;
        _phase = PausePhase.Paused;
        _pausedBy = client;
        _epoch++;
        return true;
    }

    /// <summary>
    /// Start the countdown, if paused and this player may resume (anyone, or with <paramref name="onlyPauser"/> only
    /// the player who paused, though the host always may). A countdown of 0 resumes straight away.
    /// </summary>
    public bool RequestResume(ulong client, float now, float countdownSeconds, bool onlyPauser, ulong hostClient)
    {
        if (_phase != PausePhase.Paused) return false;
        if (onlyPauser && client != _pausedBy && client != hostClient) return false;
        _epoch++;
        if (countdownSeconds <= 0f)
        {
            _phase = PausePhase.Running;
            return true;
        }

        _phase = PausePhase.Countdown;
        _countdownEndsAt = now + countdownSeconds;
        return true;
    }

    /// <summary>Ends the countdown once its time is up. Returns true if the state changed.</summary>
    public bool Tick(float now)
    {
        if (_phase != PausePhase.Countdown || now < _countdownEndsAt) return false;
        _phase = PausePhase.Running;
        _epoch++;
        return true;
    }

    /// <summary>Back to running at once (run ended, the pauser left, ...). Returns true if the state changed.</summary>
    public bool ForceRun()
    {
        if (_phase == PausePhase.Running) return false;
        _phase = PausePhase.Running;
        _epoch++;
        return true;
    }

    public PauseState Snapshot(float now)
    {
        int ms = _phase == PausePhase.Countdown ? Ms(_countdownEndsAt - now) : 0;
        return new PauseState(_phase, _phase == PausePhase.Running ? 0 : _pausedBy, ms, _epoch);
    }

    private static int Ms(float seconds) => seconds <= 0f ? 0 : (int)(seconds * 1000f + 0.5f);
}
