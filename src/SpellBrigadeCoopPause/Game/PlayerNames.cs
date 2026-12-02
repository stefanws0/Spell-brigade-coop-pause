namespace SpellBrigadeCoopPause.Game;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// Who paused, for the overlay:
///  * the name is the player's display name from their <c>GameplayPlayerIdentity.GetDisplayName()</c> (the Arcane mod
///    reads the local wizard's name the same way), matched by <c>OwnerClientId</c>. Looked up again at most every 2 s.
///    Falls back to "The host" / "A teammate" if no identity has a name for that client;
///  * the colour is the player's own colour from <c>GameplayPlayerManager.GetPlayerDisplayInfo</c> (as the Minimap mod
///    colours teammate dots).
/// </summary>
internal static class PlayerNames
{
    private const float LookSeconds = 2f;
    private const int MaxLength = 24;

    private static readonly Dictionary<ulong, string> Names = new();
    private const float SearchSeconds = 30f;
    private static float _nextLook = -1f;
    private static float _nextSearch = -1f;

    /// <summary>The client ids of every wizard in the run (from the same lookup as the names).</summary>
    public static IEnumerable<ulong> PlayerIds
    {
        get
        {
            float now = Time.unscaledTime;
            if (now >= _nextLook) Refresh(now);
            return Ids;
        }
    }

    private static readonly HashSet<ulong> Ids = new();

    public static string Of(ulong clientId)
    {
        float now = Time.unscaledTime;
        if (now >= _nextLook) Refresh(now);
        if (Names.TryGetValue(clientId, out var name)) return name;
        return clientId == PauseNet.ServerClientId ? "The host" : "A teammate";
    }

    private static void Refresh(float now)
    {
        _nextLook = now + LookSeconds;
        try
        {
            ModLog.StepOnce("names", "first GameplayPlayerIdentity name lookup");
            Names.Clear();
            Ids.Clear();
            // The game's own list of the wizards in the run: reading it costs nothing. Searching the whole level
            // for them instead (every object the game has loaded) cost the host a dropped frame every 2 s.
            Il2CppSystem.Collections.Generic.List<GameplayPlayerIdentity>? listed = null;
            try
            {
                var mgr = GameplayPlayerManager.Instance;
                listed = mgr != null ? mgr.Identities : null;
            }
            catch
            {
                listed = null;
            }

            if (listed != null)
            {
                for (int i = 0; i < listed.Count; i++) Note(listed[i]);
            }
            else if (now >= _nextSearch)
            {
                // no player manager (menus, or a game update moved it): search, but rarely
                _nextSearch = now + SearchSeconds;
                foreach (var obj in UObject.FindObjectsOfType(Il2CppType.Of<GameplayPlayerIdentity>()))
                    Note(obj?.TryCast<GameplayPlayerIdentity>());
            }

            ModLog.InfoOnce("names-found", $"Player names for the pause screen: {Names.Count} found.");
        }
        catch (Exception ex)
        {
            _nextLook = now + 30f;
            ModLog.ErrorThrottled("player-name", ex, now, 60f);
        }
    }

    private static void Note(GameplayPlayerIdentity? identity)
    {
        if (identity == null) return;
        Ids.Add(identity.OwnerClientId);
        string? name = identity.GetDisplayName();
        if (string.IsNullOrWhiteSpace(name)) return;
        name = name.Trim();
        if (name.Length > MaxLength) name = name.Substring(0, MaxLength - 1) + "…";
        Names[identity.OwnerClientId] = name;
    }

    /// <summary>"Bob", "Bob and Ann", "Bob, Ann and Cy".</summary>
    public static string List(IReadOnlyList<ulong> clients)
    {
        var names = new List<string>();
        foreach (var c in clients) names.Add(Names.TryGetValue(c, out var n) ? n : (c == PauseNet.ServerClientId ? "The host" : "A teammate"));
        if (names.Count <= 1) return names.Count == 1 ? names[0] : "";
        return string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[^1];
    }

    public static Color? ColorOf(ulong clientId)
    {
        try
        {
            var mgr = GameplayPlayerManager.Instance;
            var info = mgr != null ? mgr.GetPlayerDisplayInfo(clientId) : null;
            if (info == null) return null;
            Color c = info.Color;
            c.a = 1f;
            return c;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("player-color", ex, Time.unscaledTime, 60f);
            return null;
        }
    }
}
