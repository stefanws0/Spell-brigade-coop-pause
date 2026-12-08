namespace SpellBrigadeCoopPause.Game;

using System;
using System.Runtime.CompilerServices;
using UnityEngine;

/// <summary>
/// The countdown's sounds, borrowed from the game (it plays everything through FMOD): a tick on every number and a
/// "go" sound when the game starts again. If anything about FMOD is missing or fails, the countdown stays silent.
/// </summary>
internal static class PauseSound
{
    private static int _lastNumber;
    private static bool _wentGo;
    private static bool _broken;

    /// <summary>Self-test: ticks and go sounds played so far.</summary>
    public static int Played { get; private set; }

    public static void Number(int n)
    {
        _wentGo = false;
        if (n == _lastNumber) return;
        _lastNumber = n;
        if (n > 0) Play(ModConfig.TickSound.Value);
    }

    public static void Go()
    {
        _lastNumber = 0;
        if (_wentGo) return;
        _wentGo = true;
        Play(ModConfig.GoSound.Value);
    }

    public static void Reset()
    {
        _lastNumber = 0;
        _wentGo = false;
    }

    private static void Play(string path)
    {
        path = (path ?? "").Trim();
        if (_broken || path.Length == 0 || !ModConfig.Sounds.Value) return;
        try
        {
            PlayCore(path);
            Played++;
        }
        catch (Exception ex)
        {
            _broken = true;
            ModLog.Warn($"Countdown sound '{path}' could not be played ({ex.Message}); the countdown stays silent.");
        }
    }

    // separate method: a missing FMOD interop type surfaces as an exception inside the try above
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void PlayCore(string path)
    {
        if (!FMODUnity.RuntimeManager.IsInitialized) return;
        FMODUnity.RuntimeManager.StudioSystem.getEvent(path, out var description);
        description.isOneshot(out var oneShot);
        if (!oneShot) throw new InvalidOperationException("it is a looping sound");
        var cam = Camera.main;
        var at = cam != null ? cam.transform.position : Vector3.zero;
        var inst = FMODUnity.RuntimeManager.CreateInstance(path);
        inst.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(at));
        inst.setVolume(Mathf.Clamp01(ModConfig.SoundVolume.Value));
        inst.start();
        inst.release();
    }
}
