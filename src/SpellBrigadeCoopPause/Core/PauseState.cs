namespace SpellBrigadeCoopPause.Core;

using System;
using System.Globalization;

public enum PausePhase : byte
{
    Running = 0,
    Paused = 1,
    Countdown = 2,
}

/// <summary>
/// What the host tells everyone: the phase, who paused, how much of the countdown is left (milliseconds, so it
/// doesn't depend on anyone's clock) and a number that goes up with every change, so an old message that arrives
/// late can't undo a newer one.
/// </summary>
public readonly struct PauseState : IEquatable<PauseState>
{
    public const string Prefix = "CP1";

    public PauseState(PausePhase phase, ulong pausedBy, int countdownMs, int epoch)
    {
        Phase = phase;
        PausedBy = pausedBy;
        CountdownMs = countdownMs < 0 ? 0 : countdownMs;
        Epoch = epoch;
    }

    public PausePhase Phase { get; }

    /// <summary>The client id of the player who paused (0 is the host). Meaningless while running.</summary>
    public ulong PausedBy { get; }

    /// <summary>Countdown time left when the host sent this. Only used in <see cref="PausePhase.Countdown"/>.</summary>
    public int CountdownMs { get; }

    public int Epoch { get; }

    public static PauseState Running(int epoch) => new(PausePhase.Running, 0, 0, epoch);

    /// <summary>"CP1;S;phase;pausedBy;countdownMs;epoch"</summary>
    public string Encode() =>
        string.Join(";", Prefix, "S", ((byte)Phase).ToString(CultureInfo.InvariantCulture),
            PausedBy.ToString(CultureInfo.InvariantCulture), CountdownMs.ToString(CultureInfo.InvariantCulture),
            Epoch.ToString(CultureInfo.InvariantCulture));

    public static bool TryDecode(string? payload, out PauseState state)
    {
        state = default;
        if (payload == null) return false;
        var parts = payload.Split(';');
        if (parts.Length != 6 || parts[0] != Prefix || parts[1] != "S") return false;
        if (!byte.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var phase) || phase > 2) return false;
        if (!ulong.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var by)) return false;
        if (!int.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out var ms)) return false;
        if (!int.TryParse(parts[5], NumberStyles.None, CultureInfo.InvariantCulture, out var epoch)) return false;
        state = new PauseState((PausePhase)phase, by, ms, epoch);
        return true;
    }

    public bool Equals(PauseState other) =>
        Phase == other.Phase && PausedBy == other.PausedBy && CountdownMs == other.CountdownMs && Epoch == other.Epoch;

    public override bool Equals(object? obj) => obj is PauseState other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Phase, PausedBy, CountdownMs, Epoch);

    public override string ToString() => Encode();
}

/// <summary>What a player asks the host for: pause, or start the countdown to resume.</summary>
public enum PauseRequest : byte
{
    Pause = 1,
    Resume = 2,
}

public static class PauseRequestCodec
{
    /// <summary>"CP1;D;msLeft": the host's answer to a pause request refused by the cooldown.</summary>
    public static string EncodeDenied(int msLeft) =>
        string.Join(";", PauseState.Prefix, "D", (msLeft < 0 ? 0 : msLeft).ToString(CultureInfo.InvariantCulture));

    public static bool TryDecodeDenied(string? payload, out int msLeft)
    {
        msLeft = 0;
        if (payload == null) return false;
        var parts = payload.Split(';');
        return parts.Length == 3 && parts[0] == PauseState.Prefix && parts[1] == "D" &&
               int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out msLeft);
    }

    /// <summary>"CP1;R;request"</summary>
    public static string Encode(PauseRequest request) =>
        string.Join(";", PauseState.Prefix, "R", ((byte)request).ToString(CultureInfo.InvariantCulture));

    public static bool TryDecode(string? payload, out PauseRequest request)
    {
        request = default;
        if (payload == null) return false;
        var parts = payload.Split(';');
        if (parts.Length != 3 || parts[0] != PauseState.Prefix || parts[1] != "R") return false;
        if (!byte.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var r)) return false;
        if (r != (byte)PauseRequest.Pause && r != (byte)PauseRequest.Resume) return false;
        request = (PauseRequest)r;
        return true;
    }
}
