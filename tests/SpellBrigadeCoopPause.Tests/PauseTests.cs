namespace SpellBrigadeCoopPause.Tests;

using SpellBrigadeCoopPause.Core;
using Xunit;

public class PauseStateTests
{
    [Fact]
    public void StateRoundTrips()
    {
        var s = new PauseState(PausePhase.Countdown, 3, 2500, 7);
        Assert.True(PauseState.TryDecode(s.Encode(), out var back));
        Assert.Equal(s, back);
        var v = new PauseState(PausePhase.Paused, 3, 0, 8, new ulong[] { 0, 5 }, 2);
        Assert.True(PauseState.TryDecode(v.Encode(), out var vb));
        Assert.Equal(v, vb);
        Assert.Equal(new ulong[] { 0, 5 }, vb.Voted);
        Assert.Equal(2, vb.Needed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("CP1;S;9;0;0;1;0;")]
    [InlineData("CP1;S;1;0;0;1")]
    [InlineData("CP1;S;1;0;0;1;2;x")]
    [InlineData("CP2;S;1;0;0;1;0;")]
    [InlineData("CP1;R;1")]
    [InlineData("CP1;S;1;0;-5;1;0;")]
    public void BadStatesAreRejected(string? payload) => Assert.False(PauseState.TryDecode(payload, out _));

    [Fact]
    public void RequestRoundTrips()
    {
        Assert.True(PauseRequestCodec.TryDecode(PauseRequestCodec.Encode(PauseRequest.Resume), out var r));
        Assert.Equal(PauseRequest.Resume, r);
        Assert.False(PauseRequestCodec.TryDecode("CP1;R;7", out _));
    }

    [Fact]
    public void DeniedRoundTrips()
    {
        Assert.True(PauseRequestCodec.TryDecodeDenied(PauseRequestCodec.EncodeDenied(4200), out var ms));
        Assert.Equal(4200, ms);
        Assert.False(PauseRequestCodec.TryDecodeDenied(new PauseState(PausePhase.Paused, 1, 0, 1).Encode(), out _));
        Assert.False(PauseState.TryDecode(PauseRequestCodec.EncodeDenied(1), out _));
    }
}

public class PauseSessionTests
{
    [Fact]
    public void PauseCountdownRun()
    {
        var s = new PauseSession();
        Assert.True(s.RequestPause(2));
        Assert.Equal(PausePhase.Paused, s.Phase);
        Assert.Equal(2ul, s.PausedBy);
        Assert.False(s.RequestPause(5)); // already paused: nothing changes
        Assert.Equal(2ul, s.PausedBy);

        Assert.True(s.StartCountdown(10f, 3f));
        Assert.Equal(PausePhase.Countdown, s.Phase);
        Assert.Equal(3000, s.Snapshot(10f, new HashSet<ulong> { 0 }, VoteRule.Majority).CountdownMs);
        Assert.Equal(1000, s.Snapshot(12f, new HashSet<ulong> { 0 }, VoteRule.Majority).CountdownMs);
        Assert.False(s.Tick(12.9f));
        Assert.True(s.Tick(13f));
        Assert.Equal(PausePhase.Running, s.Phase);
    }

    [Fact]
    public void PausingDuringCountdownStopsIt()
    {
        var s = new PauseSession();
        s.RequestPause(1);
        s.StartCountdown(0f, 3f);
        Assert.True(s.RequestPause(4));
        Assert.Equal(PausePhase.Paused, s.Phase);
        Assert.Equal(4ul, s.PausedBy);
        Assert.False(s.Tick(100f));
    }

    [Fact]
    public void PauserWaitsAfterTheirPauseEnds()
    {
        var s = new PauseSession();
        Assert.Equal(0f, s.CooldownLeft(2, 0f, 10f, 0));
        s.RequestPause(2);
        s.StartCountdown(100f, 3f); // whoever resumes, it is 2's cooldown
        Assert.Equal(10f, s.CooldownLeft(2, 100f, 10f, 0), 3);
        Assert.Equal(4f, s.CooldownLeft(2, 106f, 10f, 0), 3);
        Assert.Equal(0f, s.CooldownLeft(2, 110f, 10f, 0));
        Assert.Equal(0f, s.CooldownLeft(5, 100f, 10f, 0)); // only the pauser waits
        Assert.Equal(0f, s.CooldownLeft(2, 101f, 0f, 0)); // 0 turns it off
        s.ClearCooldowns();
        Assert.Equal(0f, s.CooldownLeft(2, 101f, 10f, 0));
    }

    [Fact]
    public void HostNeverWaits()
    {
        var s = new PauseSession();
        s.RequestPause(0);
        s.StartCountdown(0f, 3f);
        Assert.Equal(0f, s.CooldownLeft(0, 1f, 10f, 0));
    }

    [Fact]
    public void ZeroCountdownResumesAtOnce()
    {
        var s = new PauseSession();
        s.RequestPause(0);
        Assert.True(s.StartCountdown(0f, 0f));
        Assert.Equal(PausePhase.Running, s.Phase);
    }

    [Fact]
    public void EveryChangeBumpsTheEpoch()
    {
        var s = new PauseSession();
        int e0 = s.Epoch;
        s.RequestPause(1);
        s.StartCountdown(0f, 1f);
        s.Tick(1f);
        Assert.Equal(e0 + 3, s.Epoch);
        Assert.False(s.ForceRun());
        Assert.Equal(e0 + 3, s.Epoch);
    }
}

public class PauseViewTests
{
    [Fact]
    public void FollowsTheHost()
    {
        var v = new PauseView();
        Assert.False(v.Frozen);
        Assert.True(v.Apply(new PauseState(PausePhase.Paused, 2, 0, 1), 0f));
        Assert.True(v.Frozen);
        Assert.Equal(2ul, v.PausedBy);
        Assert.True(v.Apply(new PauseState(PausePhase.Countdown, 2, 3000, 2), 1f));
        Assert.Equal(3, v.CountdownNumber(1f));
        Assert.Equal(3, v.CountdownNumber(1.5f));
        Assert.Equal(2, v.CountdownNumber(2.01f));
        Assert.Equal(1, v.CountdownNumber(3.99f));
        Assert.True(v.Frozen);
        Assert.True(v.Tick(4f, true)); // ends on the local clock
        Assert.False(v.Frozen);
        Assert.True(v.ShowGo(4.1f));
        Assert.False(v.ShowGo(4f + PauseView.GoSeconds));
    }

    [Fact]
    public void IgnoresOlderMessages()
    {
        var v = new PauseView();
        v.Apply(new PauseState(PausePhase.Paused, 1, 0, 5), 0f);
        Assert.False(v.Apply(PauseState.Running(4), 0.1f));
        Assert.True(v.Frozen);
    }

    [Fact]
    public void UnfreezesWhenTheHostGoesQuiet()
    {
        var v = new PauseView();
        v.Apply(new PauseState(PausePhase.Paused, 1, 0, 1), 0f);
        Assert.False(v.Tick(PauseView.HostSilenceSeconds - 0.1f, true));
        v.Apply(new PauseState(PausePhase.Paused, 1, 0, 1), PauseView.HostSilenceSeconds - 0.1f); // heartbeat
        Assert.False(v.Tick(PauseView.HostSilenceSeconds + 1f, true));
        Assert.True(v.Tick(2f * PauseView.HostSilenceSeconds + 1f, true));
        Assert.False(v.Frozen);
    }

    [Fact]
    public void HostNeverTimesItselfOut()
    {
        var v = new PauseView();
        v.Apply(new PauseState(PausePhase.Paused, 0, 0, 1), 0f);
        Assert.False(v.Tick(1000f, false));
        Assert.True(v.Frozen);
    }

    [Fact]
    public void LateJoinerMidCountdown()
    {
        var v = new PauseView();
        v.Apply(new PauseState(PausePhase.Countdown, 0, 1200, 9), 50f);
        Assert.Equal(2, v.CountdownNumber(50f));
        Assert.True(v.Tick(51.3f, true));
    }

    [Fact]
    public void ResetUnfreezesAndForgetsTheEpoch()
    {
        var v = new PauseView();
        v.Apply(new PauseState(PausePhase.Paused, 1, 0, 9), 0f);
        Assert.True(v.Reset());
        Assert.False(v.HeardFromHost);
        Assert.True(v.Apply(new PauseState(PausePhase.Paused, 1, 0, 1), 1f)); // a new host starts again at 1
    }
}

public class TimeScaleKeeperTests
{
    [Fact]
    public void FreezesAndGivesBack()
    {
        var k = new TimeScaleKeeper();
        Assert.Null(k.Update(false, 1f));
        Assert.Equal(0f, k.Update(true, 1f));
        Assert.Null(k.Update(true, 0f));
        Assert.Equal(1f, k.Update(false, 0f));
        Assert.False(k.Holding);
    }

    [Fact]
    public void RemembersWhatTheGameSetWhileHeld()
    {
        var k = new TimeScaleKeeper();
        k.Update(true, 0f); // the game was already at 0 (its own menu)
        Assert.Equal(0f, k.Update(true, 1f)); // menu closed: the game set 1, we hold 0
        Assert.Equal(1f, k.Update(false, 0f)); // give back 1, not the 0 we started from
    }
}

public class ModdedRosterTests
{
    [Fact]
    public void ListsPlayersWhoNeverSaidHello()
    {
        var r = new ModdedRoster();
        r.Hello(3, 0f);
        Assert.Equal(new ulong[] { 5, 7 }, r.Missing(new ulong[] { 7, 0, 3, 5, 5 }, 0, 1f));
    }

    [Fact]
    public void ForgetsSilentPlayers()
    {
        var r = new ModdedRoster();
        r.Hello(3, 0f);
        Assert.True(r.IsModded(3, ModdedRoster.ForgetSeconds));
        Assert.False(r.IsModded(3, ModdedRoster.ForgetSeconds + 0.1f));
    }

    [Fact]
    public void MissingRoundTrips()
    {
        Assert.True(ModdedRoster.TryDecodeMissing(ModdedRoster.EncodeMissing(new ulong[] { 2, 9 }), out var back));
        Assert.Equal(new ulong[] { 2, 9 }, back);
        Assert.True(ModdedRoster.TryDecodeMissing(ModdedRoster.EncodeMissing(new ulong[0]), out var none));
        Assert.Empty(none);
        Assert.False(ModdedRoster.TryDecodeMissing("CP1;M;x", out _));
        Assert.True(ModdedRoster.IsHello(ModdedRoster.EncodeHello()));
        Assert.False(PauseState.TryDecode(ModdedRoster.EncodeHello(), out _));
    }
}

public class VoteTests
{
    [Theory]
    [InlineData(1, VoteRule.Majority, 1)]
    [InlineData(2, VoteRule.Majority, 2)]
    [InlineData(3, VoteRule.Majority, 2)]
    [InlineData(4, VoteRule.Majority, 3)]
    [InlineData(2, VoteRule.Half, 1)]
    [InlineData(3, VoteRule.Half, 2)]
    [InlineData(4, VoteRule.Half, 2)]
    [InlineData(3, VoteRule.All, 3)]
    [InlineData(1, VoteRule.All, 1)]
    public void Needed(int voters, VoteRule rule, int needed) => Assert.Equal(needed, VoteRules.Needed(voters, rule));

    [Fact]
    public void TwoOfThreeStartsTheCountdown()
    {
        var s = new PauseSession();
        var voters = new HashSet<ulong> { 0, 1, 2 };
        s.RequestPause(1);
        Assert.True(s.Vote(1));
        Assert.False(s.Vote(1)); // no double votes
        Assert.False(s.TryResumeByVote(voters, VoteRule.Majority, 0f, 3f));
        Assert.True(s.Vote(2));
        Assert.True(s.TryResumeByVote(voters, VoteRule.Majority, 0f, 3f));
        Assert.Equal(PausePhase.Countdown, s.Phase);
    }

    [Fact]
    public void OnePlayerCannotResumeADuoAlone()
    {
        var s = new PauseSession();
        var voters = new HashSet<ulong> { 0, 1 };
        s.RequestPause(1);
        s.Vote(1);
        Assert.False(s.TryResumeByVote(voters, VoteRule.Majority, 0f, 3f));
    }

    [Fact]
    public void VotesFromPlayersWhoLeftDontCount_ButFewerVotersCanTipIt()
    {
        var s = new PauseSession();
        s.RequestPause(0);
        s.Vote(0);
        s.Vote(7);
        Assert.Equal(new ulong[] { 0 }, s.VotesFrom(new HashSet<ulong> { 0, 1, 2 }));
        Assert.False(s.TryResumeByVote(new HashSet<ulong> { 0, 1, 2 }, VoteRule.Majority, 0f, 3f));
        Assert.True(s.TryResumeByVote(new HashSet<ulong> { 0 }, VoteRule.Majority, 0f, 3f)); // everyone else left
    }

    [Fact]
    public void UnvoteAndNewPauseClearVotes()
    {
        var s = new PauseSession();
        s.RequestPause(0);
        s.Vote(1);
        Assert.True(s.Unvote(1));
        Assert.False(s.HasVoted(1));
        s.Vote(1);
        s.StartCountdown(0f, 3f);
        Assert.False(s.Vote(1)); // not paused any more
        s.RequestPause(2);
        Assert.False(s.HasVoted(1));
    }

    [Fact]
    public void SnapshotCarriesTheVotes()
    {
        var s = new PauseSession();
        s.RequestPause(0);
        s.Vote(2);
        var state = s.Snapshot(0f, new HashSet<ulong> { 0, 2, 3 }, VoteRule.Majority);
        Assert.Equal(new ulong[] { 2 }, state.Voted);
        Assert.Equal(2, state.Needed);
        var v = new PauseView();
        v.Apply(state, 0f);
        Assert.True(v.HasVoted(2));
        Assert.False(v.HasVoted(0));
    }
}
