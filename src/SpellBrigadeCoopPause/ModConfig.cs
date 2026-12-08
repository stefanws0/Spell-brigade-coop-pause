namespace SpellBrigadeCoopPause;

using BepInEx.Configuration;
using SpellBrigadeCoopPause.Core;

/// <summary>BepInEx/config/com.stefanws0.spellbrigadecooppause.cfg</summary>
/// <summary>How the pause text is dressed.</summary>
public enum OverlayLook
{
    Plain,
    Banner,
}

internal static class ModConfig
{
    public static ConfigEntry<OverlayLook> Look = null!;
    public static ConfigEntry<bool> Enabled = null!;
    public static ConfigEntry<string> PauseKey = null!;
    public static ConfigEntry<bool> PauseWithMenu = null!;
    public static ConfigEntry<float> CountdownSeconds = null!;
    public static ConfigEntry<bool> Sounds = null!;
    public static ConfigEntry<float> SoundVolume = null!;
    public static ConfigEntry<string> TickSound = null!;
    public static ConfigEntry<string> GoSound = null!;
    public static ConfigEntry<VoteRule> ResumeVote = null!;
    public static ConfigEntry<bool> HostCanForce = null!;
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
        Look = cfg.Bind("Overlay", "Look", OverlayLook.Banner,
            "How the pause text looks. Banner: a dark band with gold lines across the middle of the screen, the game stays " +
            "visible above and below. Plain: text over the darkened game. Can be changed while playing.");
        Sounds = cfg.Bind("Sound", "Enabled", true, "The countdown ticks on every number and plays a sound on GO (borrowed from the game's own sounds).");
        SoundVolume = cfg.Bind("Sound", "Volume", 0.8f, new ConfigDescription("Volume of the countdown sounds.", new AcceptableValueRange<float>(0f, 1f)));
        TickSound = cfg.Bind("Sound", "Tick", "event:/UI/Missions/UI_Missions_TimerTick", "The tick on 3, 2, 1: one of the game's own sound events (event:/ path). Empty = silent.");
        GoSound = cfg.Bind("Sound", "Go", "event:/UI/Missions/UI_Missions_Ready", "The sound on GO: one of the game's own sound events (event:/ path). Empty = silent.");
        ResumeVote = cfg.Bind("General", "ResumeVote", VoteRule.Majority,
            "How many players with the mod must press the pause key (vote) before the countdown starts. Majority: more " +
            "than half (2 of 2, 2 of 3, 3 of 4). Half: at least half (1 of 2, 2 of 3, 2 of 4). All: everyone. " +
            "The host's setting is the one that counts.");
        HostCanForce = cfg.Bind("General", "HostCanForce", true,
            "The host can start the countdown without enough votes by pressing the pause key again after voting.");
        PauseCooldownSeconds = cfg.Bind("General", "PauseCooldownSeconds", 10f, new ConfigDescription(
            "After a pause ends, the player who paused must wait this long before pausing again (the host never waits). " +
            "The host's setting is the one that counts. 0 turns it off.",
            new AcceptableValueRange<float>(0f, 120f)));
    }
}
