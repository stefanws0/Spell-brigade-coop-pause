namespace SpellBrigadeCoopPause.Game;

using System;
using System.Collections.Generic;
using SpellBrigadeCoopPause.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Once per frame, on unscaled time (it has to keep running while the game stands still):
///  1. reads the pause key and asks the host (or, as the host or alone, decides straight away);
///  2. as the host: ends countdowns, broadcasts every change and repeats the state each second while paused;
///  3. freezes or unfreezes the game (<see cref="Time.timeScale"/>) and draws the overlay.
/// The host has to run the mod: enemies, spawns and timers run on the host's game, so its time scale is what
/// stops the world for everyone.
/// </summary>
public class PauseRunner : MonoBehaviour
{
    private const float HeartbeatSeconds = 1f;

    private static readonly PauseSession Session = new();
    private static readonly PauseView View = new();
    private static readonly TimeScaleKeeper Keeper = new();
    private static readonly ModdedRoster Roster = new();
    private static List<ulong> _missing = new();
    private static string _missingKey = "";
    private static float _nextHello;

    private static bool _wasConnected;
    private static bool _wasInRun;
    private static int _broadcastEpoch = -1;
    private static float _nextHeartbeat;
    private static float _askedAt = -1f;
    private static float _noHostModUntil = -1f;
    private static float _deniedUntil = -1f;
    private static string _deniedText = "";
    private static bool _menuPaused;
    private static bool _menuSawPause;
    private const float NoAnswerSeconds = 2f;

    public PauseRunner(IntPtr ptr) : base(ptr)
    {
    }

    public static void Init()
    {
        PauseNet.RequestReceived = OnRequest;
        PauseNet.StateReceived = state => View.Apply(state, Time.unscaledTime);
        PauseNet.HelloReceived = client => Roster.Hello(client, Time.unscaledTime);
        PauseNet.MissingReceived = missing => _missing = missing;
        PauseNet.DeniedReceived = ms => ShowDenied(ms / 1000f, Time.unscaledTime);
    }

    public void Update()
    {
        float now = Time.unscaledTime;
        try
        {
            var nm = PauseNet.Manager;
            PauseNet.EnsureHandler(nm);
            bool connected = PauseNet.Connected(nm);
            bool host = !connected || PauseNet.IsHost(nm); // alone or not networked: we decide
            bool inRun = InRun();

            if (connected != _wasConnected)
            {
                _wasConnected = connected;
                LeaveSession(connected ? "joined a session" : "left the session");
            }

            if (_wasInRun && !inRun) EndRun(nm, host, now);
            _wasInRun = inRun;

            int menu = PauseMenuWatch.Update(now);
            if (inRun && ModConfig.Enabled.Value) HandleInput(nm, host, menu, now);
            else _menuPaused = false;

            if (connected && !host && now >= _nextHello)
            {
                _nextHello = now + ModdedRoster.HelloSeconds;
                PauseNet.SendHello(nm!);
            }

            if (host)
            {
                if (Session.Tick(now)) ModLog.Info("Countdown over: back to the game.");
                Publish(nm, connected, now);
            }

            if (View.Tick(now, hostSendsHeartbeats: connected && !host) && !host)
                ModLog.Info("Unfrozen (countdown over, or the host stopped answering).");
            if (View.HeardFromHost) _askedAt = -1f;
            else if (_askedAt >= 0f && now - _askedAt > NoAnswerSeconds)
            {
                _askedAt = -1f;
                _noHostModUntil = now + 4f;
                ModLog.Warn("The host didn't answer the pause request: it probably doesn't have Co-op Pause installed.");
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("runner", ex, now);
        }
    }

    /// <summary>After everything else has run this frame, so the game can't sneak a frame through.</summary>
    public void LateUpdate()
    {
        float now = Time.unscaledTime;
        try
        {
            var set = Keeper.Update(View.Frozen, Time.timeScale);
            if (set != null)
            {
                ModLog.StepOnce($"timescale-{set.Value}", $"first Time.timeScale = {set.Value}");
                Time.timeScale = set.Value;
            }

            DrawOverlay(now);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("late", ex, now);
        }
    }

    /// <summary>Marks a normal quit, so the next start can tell a crash from a clean exit.</summary>
    public void OnApplicationQuit()
    {
        if (Keeper.Holding) Time.timeScale = 1f;
        ModLog.Step(ModLog.CleanExit);
    }

    // ---------------------------------------------------------------- input and requests

    /// <summary>
    /// The pause key toggles. With <c>PauseWithMenu</c>, opening the Escape menu pauses everyone and closing it
    /// resumes, but only a pause that this menu started: closing it doesn't undo a teammate's pause, and if someone
    /// already resumed while the menu was open, closing it does nothing.
    /// </summary>
    private static void HandleInput(NetworkManager? nm, bool host, int menu, float now)
    {
        if (PausePressed())
        {
            _menuPaused = false;
            Ask(nm, host, now, View.Phase == PausePhase.Paused ? PauseRequest.Resume : PauseRequest.Pause);
            return;
        }

        if (_menuPaused)
        {
            if (View.Phase == PausePhase.Paused) _menuSawPause = true;
            else if (_menuSawPause) _menuPaused = false; // someone else resumed already
        }

        if (!ModConfig.PauseWithMenu.Value) return;
        if (menu > 0 && View.Phase != PausePhase.Paused)
        {
            _menuPaused = true;
            _menuSawPause = false;
            ModLog.Info("Escape menu opened: pausing everyone.");
            Ask(nm, host, now, PauseRequest.Pause);
        }
        else if (menu < 0 && _menuPaused)
        {
            _menuPaused = false;
            ModLog.Info("Escape menu closed: resuming.");
            Ask(nm, host, now, PauseRequest.Resume);
        }
    }

    private static void Ask(NetworkManager? nm, bool host, float now, PauseRequest request)
    {
        if (host)
        {
            OnRequest(PauseNet.LocalClientId(nm), request);
            return;
        }

        ModLog.Info($"Asking the host to {(request == PauseRequest.Pause ? "pause" : "resume")}.");
        PauseNet.SendRequest(nm!, request);
        if (!View.HeardFromHost && _askedAt < 0f) _askedAt = now;
    }

    /// <summary>Host side: a request from a player (or from the host itself).</summary>
    private static void OnRequest(ulong client, PauseRequest request)
    {
        float now = Time.unscaledTime;
        if (!ModConfig.Enabled.Value || !InRun()) return;
        var nm = PauseNet.Manager;
        bool changed;
        if (request == PauseRequest.Pause)
        {
            float wait = Session.Phase == PausePhase.Paused
                ? 0f
                : Session.CooldownLeft(client, now, ModConfig.PauseCooldownSeconds.Value, PauseNet.ServerClientId);
            if (wait > 0f)
            {
                ModLog.Info($"Player {client} may not pause for another {wait:0.0} s (cooldown).");
                if (client == PauseNet.LocalClientId(nm)) ShowDenied(wait, now);
                else if (PauseNet.Connected(nm)) PauseNet.SendDenied(nm!, client, (int)(wait * 1000f));
                return;
            }

            changed = Session.RequestPause(client);
            if (changed) ModLog.Info($"Paused by player {client}.");
        }
        else
        {
            // If the player who paused has left, anyone may resume.
            bool onlyPauser = ModConfig.OnlyPauserResumes.Value && PauseNet.IsConnected(nm, Session.PausedBy);
            changed = Session.RequestResume(client, now, ModConfig.CountdownSeconds.Value, onlyPauser, PauseNet.ServerClientId);
            if (changed) ModLog.Info($"Player {client} resumes: {ModConfig.CountdownSeconds.Value:0.#} s countdown.");
            else if (Session.Phase == PausePhase.Paused) ModLog.Info($"Player {client} may not resume (only the player who paused can).");
        }

        if (changed) Publish(nm, PauseNet.Connected(nm), now);
    }

    private static string MissingLine()
    {
        if (_missing.Count == 0) return "";
        string verb = _missing.Count == 1 ? "doesn't" : "don't";
        return $"\n{PlayerNames.List(_missing)} {verb} have Co-op Pause: they can still move";
    }

    private static void ShowDenied(float secondsLeft, float now)
    {
        int s = (int)System.Math.Ceiling(secondsLeft);
        _deniedText = $"You can pause again in {s} s";
        _deniedUntil = now + 2f;
        _askedAt = -1f; // the host answered
        _menuPaused = false; // a refused menu pause must not resume someone else's pause when the menu closes
    }

    private static bool PausePressed()
    {
        var kb = Keyboard.current;
        if (kb == null) return false;
        var name = ModConfig.PauseKey.Value;
        if (string.IsNullOrEmpty(name) || !Enum.TryParse(name, true, out Key key) || key == Key.None) return false;
        var control = kb[key];
        return control != null && control.wasPressedThisFrame;
    }

    // ---------------------------------------------------------------- host: publishing

    private static void Publish(NetworkManager? nm, bool connected, float now)
    {
        var state = Session.Snapshot(now);
        bool changed = state.Epoch != _broadcastEpoch;
        if (changed)
        {
            _broadcastEpoch = state.Epoch;
            View.Apply(state, now);
        }

        if (!connected) return;
        bool heartbeat = Session.Phase != PausePhase.Running && now >= _nextHeartbeat;
        if (!changed && !heartbeat) return;
        _nextHeartbeat = now + HeartbeatSeconds;
        PauseNet.Broadcast(nm!, state);
        if (Session.Phase != PausePhase.Running) PublishMissing(nm!, now);
    }

    /// <summary>Host: who in the run has no mod, sent with every pause message so it stays current.</summary>
    private static void PublishMissing(NetworkManager nm, float now)
    {
        _missing = Roster.Missing(PlayerNames.PlayerIds, PauseNet.ServerClientId, now);
        var key = string.Join(",", _missing);
        if (key != _missingKey)
        {
            _missingKey = key;
            ModLog.Info(_missing.Count == 0 ? "Everyone in the run has Co-op Pause." : $"Players without Co-op Pause: {key}.");
        }

        PauseNet.BroadcastMissing(nm, _missing);
    }

    private static void EndRun(NetworkManager? nm, bool host, float now)
    {
        if (host && Session.ForceRun())
        {
            ModLog.Info("Run over while paused: unpaused.");
            Publish(nm, PauseNet.Connected(nm), now);
        }

        Session.ClearCooldowns();
        if (View.Reset()) ModLog.Info("Run over: unfrozen.");
    }

    private static void LeaveSession(string why)
    {
        Session.ForceRun();
        Session.ClearCooldowns();
        Roster.Clear();
        _missing = new List<ulong>();
        _missingKey = "";
        _nextHello = 0f;
        _broadcastEpoch = -1;
        _askedAt = -1f;
        if (View.Reset()) ModLog.Info($"Unfrozen: {why}.");
    }

    private static bool InRun()
    {
        try
        {
            var rm = RunManager.Instance;
            return rm != null && rm.runHasStarted;
        }
        catch
        {
            return false;
        }
    }

    // ---------------------------------------------------------------- overlay

    private static void DrawOverlay(float now)
    {
        if (!ModConfig.Enabled.Value)
        {
            PauseOverlay.Hide();
            return;
        }

        var nm = PauseNet.Manager;
        if (PauseMenuWatch.IsOpen)
        {
            PauseOverlay.Hide(); // the player is looking at the game's own menu
            return;
        }

        string key = ModConfig.PauseKey.Value.ToUpperInvariant();
        switch (View.Phase)
        {
            case PausePhase.Paused:
            {
                bool mine = View.PausedBy == PauseNet.LocalClientId(nm);
                bool mayResume = !ModConfig.OnlyPauserResumes.Value || mine || PauseNet.IsHost(nm);
                string who = mine ? "You paused" : $"{PlayerNames.Of(View.PausedBy)} paused";
                string hint = (mayResume ? $"{who}  ·  press {key} to resume" : who) + MissingLine();
                PauseOverlay.Show("PAUSED", hint, true, PlayerNames.ColorOf(View.PausedBy), now);
                return;
            }
            case PausePhase.Countdown:
                PauseOverlay.Show(View.CountdownNumber(now).ToString(), $"press {key} to pause again" + MissingLine(), true, null, now);
                return;
            default:
                if (View.ShowGo(now)) PauseOverlay.Show("GO!", "", false, null, now);
                else if (now < _deniedUntil) PauseOverlay.Show("", _deniedText, false, null, now);
                else if (now < _noHostModUntil) PauseOverlay.Show("", "Can't pause: the host needs Co-op Pause installed", false, null, now);
                else PauseOverlay.Hide();
                return;
        }
    }
}
