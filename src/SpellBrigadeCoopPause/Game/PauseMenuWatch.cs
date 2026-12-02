namespace SpellBrigadeCoopPause.Game;

using System;
using Il2CppInterop.Runtime;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// Watches the game's own Escape menu (<c>PauseMenuManager.IsOpen</c>, the same check the Dash mod uses) so opening
/// it can pause everyone and closing it can resume. Looked up every 2 s until found, again whenever it's destroyed.
/// </summary>
internal static class PauseMenuWatch
{
    private const float LookSeconds = 2f;
    private const float SearchSeconds = 20f;
    private static float _nextSearch;

    private static PauseMenuManager? _menu;
    private static float _nextLook;
    private static bool _open;

    /// <summary>Whether the Escape menu is open right now (false if it can't be found).</summary>
    public static bool IsOpen => _open;

    /// <summary>Reads the menu once per frame. Returns +1 when it just opened, -1 when it just closed, else 0.</summary>
    public static int Update(float now)
    {
        bool open = false;
        try
        {
            if (_menu == null && now >= _nextLook)
            {
                _nextLook = now + LookSeconds;
                ModLog.StepOnce("menu-find", "first PauseMenuManager lookup");
                // the game keeps a pointer to its Escape menu: no need to search the level for it
                try { _menu = PauseMenuManager.Instance; }
                catch { _menu = null; }
                if (_menu == null && now >= _nextSearch)
                {
                    _nextSearch = now + SearchSeconds;
                    var found = UObject.FindObjectsOfType(Il2CppType.Of<PauseMenuManager>(), true);
                    if (found != null && found.Length > 0) _menu = found[0]?.TryCast<PauseMenuManager>();
                }

                if (_menu != null) ModLog.InfoOnce("menu-found", "Found the game's Escape menu.");
            }

            open = _menu != null && _menu.IsOpen;
        }
        catch (Exception ex)
        {
            _menu = null;
            ModLog.ErrorThrottled("menu", ex, now, 60f);
        }

        if (open == _open) return 0;
        _open = open;
        return open ? 1 : -1;
    }
}
