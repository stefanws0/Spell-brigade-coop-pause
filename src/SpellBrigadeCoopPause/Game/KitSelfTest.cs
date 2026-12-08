namespace SpellBrigadeCoopPause.Game;

using System;
using System.Collections;
using SpellBrigadeCoopPause.Core;
using UnityEngine;

/// <summary>
/// Hands-free check with the Test Kit (soft dependency, by reflection): pauses as if the key was pressed, votes to go
/// on, and looks at the overlay, the frozen clock and the countdown sounds. Only runs in an armed self-test session.
/// </summary>
internal static class KitSelfTest
{
    private const string Mod = "CoopPause";
    private static readonly Type? Api = Type.GetType("SpellBrigadeTestKit.SelfTestApi, SpellBrigadeTestKit");

    public static void Register()
    {
        try
        {
            Api?.GetMethod("AddStep")?.Invoke(null, new object[] { Mod, "pause, vote, countdown with sounds", 780, (Func<IEnumerator>)PauseAndResume });
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Self-test: couldn't register with the Test Kit ({ex.GetType().Name}: {ex.Message}).");
        }
    }

    private static void Capture(string label) => Api?.GetMethod("Capture")?.Invoke(null, new object[] { Mod, label });
    private static bool Check(bool ok, string what) => Api?.GetMethod("Check")?.Invoke(null, new object[] { Mod, ok, what }) is true;
    private static void Mark(string text) => Api?.GetMethod("Mark")?.Invoke(null, new object[] { Mod, text });

    private static IEnumerator PauseAndResume()
    {
        var look0 = ModConfig.Look.Value;
        ModConfig.Look.Value = OverlayLook.Plain; // first pass: the plain look, whatever the setting says
        float scale0 = Time.timeScale;
        int sounds0 = PauseSound.Played;
        PauseRunner.TestRequest(PauseRequest.Pause);
        yield return 1f;
        Check(PauseRunner.TestPhase == PausePhase.Paused, "paused after the request");
        Check(Time.timeScale == 0f, $"the game clock stands still while paused (timeScale {Time.timeScale})");
        Capture("paused");
        yield return 0.3f; // the capture is taken at the end of a later frame: stay paused until it is
        PauseRunner.TestRequest(PauseRequest.Resume);
        yield return 0.08f;
        Capture("countdown-3-pop");
        yield return 0.4f;
        Check(PauseRunner.TestPhase == PausePhase.Countdown, $"the vote started the countdown (phase {PauseRunner.TestPhase})");
        Capture("countdown-3");
        yield return 1f;
        Capture("countdown-2");
        yield return 1f;
        Capture("countdown-1");
        yield return 0.8f;
        Capture("go");
        yield return 1.5f;
        Check(PauseRunner.TestPhase == PausePhase.Running, "running again after the countdown");
        Check(Time.timeScale > 0f, $"the game clock runs again (timeScale {Time.timeScale}, was {scale0})");
        int played = PauseSound.Played - sounds0;
        Mark($"countdown sounds played: {played} (3 ticks + GO expected with the default 3 s countdown)");
        Check(played == 4, $"a tick on 3, 2, 1 and a sound on GO ({played} played)");

        // second pass: the banner look
        ModConfig.Look.Value = OverlayLook.Banner;
        try
        {
            PauseRunner.TestRequest(PauseRequest.Pause);
            yield return 1f;
            Check(PauseOverlay.BannerShown, "the banner look shows its band while paused");
            Capture("banner-paused");
            yield return 0.3f;
            PauseRunner.TestRequest(PauseRequest.Resume);
            yield return 0.5f;
            Capture("banner-countdown-3");
            yield return 4.3f;
            Check(PauseRunner.TestPhase == PausePhase.Running, "running again after the banner pass");
        }
        finally
        {
            ModConfig.Look.Value = look0;
        }
    }
}
