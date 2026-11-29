namespace SpellBrigadeCoopPause.Game;

using System;
using UnityEngine;

/// <summary>
/// Who paused, for the overlay. The colour is each player's own colour from the game's
/// <c>GameplayPlayerManager.GetPlayerDisplayInfo</c> (the Minimap mod uses it for teammate dots).
/// TODO: the player's Steam name, once the interop shows where the game keeps it.
/// </summary>
internal static class PlayerNames
{
    public static string Of(ulong clientId) => clientId == PauseNet.ServerClientId ? "The host" : "A teammate";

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
