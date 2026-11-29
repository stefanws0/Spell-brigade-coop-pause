namespace SpellBrigadeCoopPause.Core;

using System.Collections.Generic;
using System.Linq;

/// <summary>How many of the voters must vote before the countdown starts.</summary>
public enum VoteRule
{
    /// <summary>More than half: 2 of 2, 2 of 3, 3 of 4.</summary>
    Majority = 0,

    /// <summary>At least half: 1 of 2, 2 of 3, 2 of 4.</summary>
    Half = 1,

    /// <summary>Everyone.</summary>
    All = 2,
}

public static class VoteRules
{
    public static int Needed(int voters, VoteRule rule)
    {
        if (voters <= 1) return 1;
        return rule switch
        {
            VoteRule.Half => (voters + 1) / 2,
            VoteRule.All => voters,
            _ => voters / 2 + 1,
        };
    }
}

/// <summary>
/// The host's copy of the pause: the only one that decides. Players' requests come in here, and every change bumps
/// <see cref="PauseState.Epoch"/> so the runner knows to broadcast. Times are the host's unscaled seconds.
///
/// Resuming goes by vote: while paused, each player with the mod can vote to go on, and once enough of them have
/// (<see cref="VoteRules.Needed"/>) the countdown starts. The host can also force it.
/// </summary>
public sealed class PauseSession
{
    private PausePhase _phase = PausePhase.Running;
    private ulong _pausedBy;
    private float _countdownEndsAt;
    private int _epoch;
    private readonly Dictionary<ulong, float> _resumedAt = new();
    private readonly HashSet<ulong> _votes = new();

    public PausePhase Phase => _phase;

    public ulong PausedBy => _pausedBy;

    public int Epoch => _epoch;

    public bool HasVoted(ulong client) => _votes.Contains(client);

    /// <summary>
    /// Pause, from running or in the middle of a countdown (that stops the countdown and the pauser becomes whoever
    /// pressed last). Pausing while already paused changes nothing. Returns true if the state changed.
    /// </summary>
    public bool RequestPause(ulong client)
    {
        if (_phase == PausePhase.Paused) return false;
        _phase = PausePhase.Paused;
        _pausedBy = client;
        _votes.Clear();
        _epoch++;
        return true;
    }

    /// <summary>A vote to go on. Only while paused. Returns true if it was a new vote.</summary>
    public bool Vote(ulong client)
    {
        if (_phase != PausePhase.Paused || !_votes.Add(client)) return false;
        _epoch++;
        return true;
    }

    /// <summary>Takes a vote back. Returns true if there was one.</summary>
    public bool Unvote(ulong client)
    {
        if (_phase != PausePhase.Paused || !_votes.Remove(client)) return false;
        _epoch++;
        return true;
    }

    /// <summary>Votes from players who can vote right now (someone who left, or lost the mod, no longer counts).</summary>
    public List<ulong> VotesFrom(ICollection<ulong> voters) => _votes.Where(voters.Contains).OrderBy(v => v).ToList();

    /// <summary>Starts the countdown if enough of <paramref name="voters"/> have voted. Returns true if it started.</summary>
    public bool TryResumeByVote(ICollection<ulong> voters, VoteRule rule, float now, float countdownSeconds)
    {
        if (_phase != PausePhase.Paused) return false;
        if (VotesFrom(voters).Count < VoteRules.Needed(voters.Count, rule)) return false;
        return StartCountdown(now, countdownSeconds);
    }

    /// <summary>
    /// Start the countdown now (enough votes, or the host forcing it). A countdown of 0 resumes straight away. The
    /// pauser's cooldown starts here.
    /// </summary>
    public bool StartCountdown(float now, float countdownSeconds)
    {
        if (_phase != PausePhase.Paused) return false;
        _epoch++;
        _votes.Clear();
        _resumedAt[_pausedBy] = now;
        if (countdownSeconds <= 0f)
        {
            _phase = PausePhase.Running;
            return true;
        }

        _phase = PausePhase.Countdown;
        _countdownEndsAt = now + countdownSeconds;
        return true;
    }

    /// <summary>
    /// Seconds before this player may pause again: <paramref name="cooldown"/> after the last pause they started was
    /// resumed. The host is never limited. 0 means they may pause now.
    /// </summary>
    public float CooldownLeft(ulong client, float now, float cooldown, ulong hostClient)
    {
        if (client == hostClient || cooldown <= 0f || !_resumedAt.TryGetValue(client, out var at)) return 0f;
        float left = at + cooldown - now;
        return left > 0f ? left : 0f;
    }

    /// <summary>Forget all cooldowns (new run, new session).</summary>
    public void ClearCooldowns() => _resumedAt.Clear();

    /// <summary>Ends the countdown once its time is up. Returns true if the state changed.</summary>
    public bool Tick(float now)
    {
        if (_phase != PausePhase.Countdown || now < _countdownEndsAt) return false;
        _phase = PausePhase.Running;
        _epoch++;
        return true;
    }

    /// <summary>Back to running at once (run ended, ...). Returns true if the state changed.</summary>
    public bool ForceRun()
    {
        if (_phase == PausePhase.Running) return false;
        _phase = PausePhase.Running;
        _votes.Clear();
        _epoch++;
        return true;
    }

    /// <param name="voters">Who can vote right now, for the vote count and how many are needed.</param>
    public PauseState Snapshot(float now, ICollection<ulong> voters, VoteRule rule)
    {
        int ms = _phase == PausePhase.Countdown ? Ms(_countdownEndsAt - now) : 0;
        bool paused = _phase == PausePhase.Paused;
        return new PauseState(_phase, _phase == PausePhase.Running ? 0 : _pausedBy, ms, _epoch,
            paused ? VotesFrom(voters) : new List<ulong>(), paused ? VoteRules.Needed(voters.Count, rule) : 0);
    }

    private static int Ms(float seconds) => seconds <= 0f ? 0 : (int)(seconds * 1000f + 0.5f);
}
