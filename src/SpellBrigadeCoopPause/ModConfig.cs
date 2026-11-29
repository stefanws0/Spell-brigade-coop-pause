namespace SpellBrigadeCoopPause;

using BepInEx.Configuration;

/// <summary>BepInEx/config/com.stefanws0.spellbrigadecooppause.cfg</summary>
internal static class ModConfig
{
    public static ConfigEntry<bool> Enabled = null!;
    public static ConfigEntry<string> PauseKey = null!;
    public static ConfigEntry<bool> PauseWithMenu = null!;
    public static ConfigEntry<float> CountdownSeconds = null!;
    public static ConfigEntry<bool> OnlyPauserResumes = null!;
    public static ConfigEntry<float> PauseCooldownSeconds = null!;

    public static void Init(ConfigFile cfg)
    {
        Enabled = cfg.Bind("General", "Enabled", true,
            "Let any player pause the run for everyone. As the host, turning this off also ignores your teammates' requests.");
        PauseKey = cfg.Bind("General", "PauseKey", "P",
            "Key that pauses everyone, and when paused starts the countdown to resume. A Unity Input System key name " +
            "(P, F9, Backquote, ...).");
        PauseWithMenu = cfg.Bind("General", "PauseWithMenu", true,
            "Opening the game's Escape menu also pauses everyone, and closing it starts the countdown (only if your " +
            "menu started the pause).");
        CountdownSeconds = cfg.Bind("General", "CountdownSeconds", 3f, new ConfigDescription(
            "Countdown before the game goes on after someone resumes. The host's setting is the one everyone gets. 0 resumes at once.",
            new AcceptableValueRange<float>(0f, 10f)));
        OnlyPauserResumes = cfg.Bind("General", "OnlyPauserResumes", false,
            "Only the player who paused (or the host) can resume. The host's setting is the one that counts. If that " +
            "player leaves, anyone can resume.");
        PauseCooldownSeconds = cfg.Bind("General", "PauseCooldownSeconds", 10f, new ConfigDescription(
            "After a pause ends, the player who paused must wait this long before pausing again (the host never waits). " +
            "The host's setting is the one that counts. 0 turns it off.",
            new AcceptableValueRange<float>(0f, 120f)));
    }
}
