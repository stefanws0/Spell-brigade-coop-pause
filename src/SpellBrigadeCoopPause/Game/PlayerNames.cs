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
    private static float _nextLook = -1f;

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
            foreach (var obj in UObject.FindObjectsOfType(Il2CppType.Of<GameplayPlayerIdentity>()))
            {
                var identity = obj?.TryCast<GameplayPlayerIdentity>();
                if (identity == null) continue;
                string? name = identity.GetDisplayName();
                if (string.IsNullOrWhiteSpace(name)) continue;
                name = name.Trim();
                if (name.Length > MaxLength) name = name.Substring(0, MaxLength - 1) + "…";
                Names[identity.OwnerClientId] = name;
            }

            ModLog.InfoOnce("names-found", $"Player names for the pause screen: {Names.Count} found.");
        }
        catch (Exception ex)
        {
            _nextLook = now + 30f;
            ModLog.ErrorThrottled("player-name", ex, now, 60f);
        }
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
