namespace SpellBrigadeCoopPause.Core;

using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>
/// Host side: which players run the mod. Every modded client says hello ("CP1;H") when it joins and every few
/// seconds after; a player whose last hello is older than <see cref="ForgetSeconds"/> counts as not modded again.
/// The host compares that with everyone in the run and tells all players who is missing ("CP1;M;id,id"), so the pause
/// screen can say who can still move.
/// </summary>
public sealed class ModdedRoster
{
    public const float HelloSeconds = 5f;
    public const float ForgetSeconds = 3f * HelloSeconds;

    private readonly Dictionary<ulong, float> _lastHello = new();

    public void Hello(ulong client, float now) => _lastHello[client] = now;

    public void Clear() => _lastHello.Clear();

    public bool IsModded(ulong client, float now) =>
        _lastHello.TryGetValue(client, out var at) && now - at <= ForgetSeconds;

    /// <summary>Every client that said hello recently.</summary>
    public IEnumerable<ulong> Modded(float now) => _lastHello.Where(e => now - e.Value <= ForgetSeconds).Select(e => e.Key);

    /// <summary>The players in the run (other than the host) who haven't said hello, sorted.</summary>
    public List<ulong> Missing(IEnumerable<ulong> players, ulong hostClient, float now) =>
        players.Where(p => p != hostClient && !IsModded(p, now)).Distinct().OrderBy(p => p).ToList();

    public static string EncodeHello() => PauseState.Prefix + ";H";

    public static bool IsHello(string? payload) => payload == PauseState.Prefix + ";H";

    /// <summary>"CP1;M;3,5" (or "CP1;M;" when everyone has the mod).</summary>
    public static string EncodeMissing(IEnumerable<ulong> missing) =>
        PauseState.Prefix + ";M;" + string.Join(",", missing.Select(m => m.ToString(CultureInfo.InvariantCulture)));

    public static bool TryDecodeMissing(string? payload, out List<ulong> missing)
    {
        missing = new List<ulong>();
        var head = PauseState.Prefix + ";M;";
        if (payload == null || !payload.StartsWith(head, System.StringComparison.Ordinal)) return false;
        var rest = payload.Substring(head.Length);
        if (rest.Length == 0) return true;
        foreach (var part in rest.Split(','))
        {
            if (!ulong.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var id)) return false;
            missing.Add(id);
        }

        return true;
    }
}
