namespace SpellBrigadeCoopPause.Core;

using System.Collections.Generic;

/// <summary>
/// Each player's own view of the pause, fed by the host's <see cref="PauseState"/> messages (the host feeds its
/// own). It runs the countdown on the local clock, so it ends on time even if the host's "running" message is a
/// little late, and it lets go of the game by itself if the host goes quiet while paused.
/// </summary>
public sealed class PauseView
{
    /// <summary>How long a frozen game waits for the host's next message before it unfreezes by itself.</summary>
    public const float HostSilenceSeconds = 6f;

    /// <summary>How long "GO!" stays on screen after the countdown.</summary>
    public const float GoSeconds = 0.7f;

    private PausePhase _phase = PausePhase.Running;
    private ulong _pausedBy;
    private float _countdownEndsAt;
    private float _lastHeard;
    private float _goUntil = -1f;
    private int _epoch = -1;

    public PausePhase Phase => _phase;

    /// <summary>True once any message from the host arrived since the last <see cref="Reset"/>.</summary>
    public bool HeardFromHost => _epoch >= 0;

    public ulong PausedBy => _pausedBy;

    /// <summary>While paused: who voted to go on, and how many votes are needed.</summary>
    public IReadOnlyList<ulong> Voted { get; private set; } = new ulong[0];

    public int Needed { get; private set; }

    public bool HasVoted(ulong client)
    {
        foreach (var v in Voted)
            if (v == client) return true;
        return false;
    }

    /// <summary>True while the game should stand still: paused, or counting down.</summary>
    public bool Frozen => _phase != PausePhase.Running;

    /// <summary>
    /// Takes a message from the host. Older messages (lower epoch) are ignored. Returns true if it changed what this
    /// player sees.
    /// </summary>
    public bool Apply(PauseState state, float now)
    {
        if (state.Epoch < _epoch) return false;
        _lastHeard = now;
        // Votes can change without a new epoch (a voter left), so always take the latest count.
        Voted = state.Voted;
        Needed = state.Needed;
        if (state.Epoch == _epoch)
        {
            // A repeat (heartbeat): only correct a countdown that drifted by more than a frame or two.
            if (_phase == PausePhase.Countdown && state.Phase == PausePhase.Countdown)
            {
                float endsAt = now + state.CountdownMs / 1000f;
                if (endsAt < _countdownEndsAt - 0.05f) _countdownEndsAt = endsAt;
            }

            return false;
        }

        var before = _phase;
        _epoch = state.Epoch;
        _pausedBy = state.PausedBy;
        if (state.Phase == PausePhase.Countdown && state.CountdownMs <= 0)
        {
            _phase = PausePhase.Running;
        }
        else
        {
            _phase = state.Phase;
            if (_phase == PausePhase.Countdown) _countdownEndsAt = now + state.CountdownMs / 1000f;
        }

        if (before != PausePhase.Running && _phase == PausePhase.Running) _goUntil = now + GoSeconds;
        return true;
    }

    /// <summary>Runs the local countdown and the silent-host failsafe. Returns true if it unfroze the game.</summary>
    public bool Tick(float now, bool hostSendsHeartbeats)
    {
        if (_phase == PausePhase.Countdown && now >= _countdownEndsAt)
        {
            _phase = PausePhase.Running;
            _goUntil = now + GoSeconds;
            return true;
        }

        if (Frozen && hostSendsHeartbeats && now - _lastHeard > HostSilenceSeconds)
        {
            _phase = PausePhase.Running;
            _goUntil = -1f;
            return true;
        }

        return false;
    }

    /// <summary>Forget everything (left the session, run ended). Returns true if the game was frozen.</summary>
    public bool Reset()
    {
        bool wasFrozen = Frozen;
        _phase = PausePhase.Running;
        _pausedBy = 0;
        _epoch = -1;
        Voted = new ulong[0];
        Needed = 0;
        _goUntil = -1f;
        return wasFrozen;
    }

    /// <summary>The number to show during the countdown: 3, 2, 1. 0 when not counting down.</summary>
    public int CountdownNumber(float now)
    {
        if (_phase != PausePhase.Countdown) return 0;
        float left = _countdownEndsAt - now;
        if (left <= 0f) return 0;
        int n = (int)left;
        return left > n ? n + 1 : n;
    }

    /// <summary>True for a moment after the game starts again, to show "GO!".</summary>
    public bool ShowGo(float now) => _phase == PausePhase.Running && now < _goUntil;
}
