namespace SpellBrigadeCoopPause.Game;

using System;
using Il2CppInterop.Runtime;
using SpellBrigadeCoopPause.Core;
using Unity.Collections;
using Unity.Netcode;

/// <summary>
/// The mod's own Netcode named message (the same way the Minimap mod shares found objectives):
///  * players send their pause/resume requests to the host;
///  * the host decides (<see cref="PauseSession"/>) and sends the resulting <see cref="PauseState"/> to everyone,
///    again every second while the game is paused so late joiners catch up and a lost message can't strand anyone.
/// Players without the mod never see these messages. If the host doesn't have the mod, requests go nowhere.
/// </summary>
internal static class PauseNet
{
    public const string MessageName = "SpellBrigadeCoopPause.State";
    public const ulong ServerClientId = 0;

    private static CustomMessagingManager.HandleNamedMessageDelegate? _handler; // kept alive for IL2CPP
    private static IntPtr _registeredOn;

    /// <summary>A request arrived at the host: (sender, request).</summary>
    public static Action<ulong, PauseRequest>? RequestReceived;

    /// <summary>A state arrived from the host.</summary>
    public static Action<PauseState>? StateReceived;

    /// <summary>The host refused our pause (cooldown): milliseconds until we may pause again.</summary>
    public static Action<int>? DeniedReceived;

    public static NetworkManager? Manager
    {
        get
        {
            try
            {
                return NetworkManager.Singleton;
            }
            catch
            {
                return null;
            }
        }
    }

    public static bool Connected(NetworkManager? nm) => nm != null && nm.IsListening && nm.CustomMessagingManager != null;

    public static bool IsHost(NetworkManager? nm) => Connected(nm) && nm!.IsServer;

    public static ulong LocalClientId(NetworkManager? nm) => Connected(nm) ? nm!.LocalClientId : ServerClientId;

    /// <summary>True if this client id is still in the session (host only; true when it can't tell).</summary>
    public static bool IsConnected(NetworkManager? nm, ulong client)
    {
        try
        {
            if (!IsHost(nm)) return true;
            return client == ServerClientId || nm!.ConnectedClients.ContainsKey(client);
        }
        catch
        {
            return true;
        }
    }

    /// <summary>Registers the handler on the current session's messaging manager (a new one each session).</summary>
    public static void EnsureHandler(NetworkManager? nm)
    {
        if (!Connected(nm))
        {
            _registeredOn = IntPtr.Zero;
            return;
        }

        var cmm = nm!.CustomMessagingManager;
        if (_registeredOn == cmm.Pointer) return;
        ModLog.Step("PauseNet: registering the named message handler");
        _handler ??= DelegateSupport.ConvertDelegate<CustomMessagingManager.HandleNamedMessageDelegate>(
            new Action<ulong, FastBufferReader>(OnReceived));
        cmm.RegisterNamedMessageHandler(MessageName, _handler);
        _registeredOn = cmm.Pointer;
        ModLog.Info($"Listening for co-op pause messages ({(nm.IsServer ? "host" : "client")}, client id {nm.LocalClientId}).");
    }

    public static void SendRequest(NetworkManager nm, PauseRequest request) =>
        Send(nm, PauseRequestCodec.Encode(request), toServer: true);

    public static void SendDenied(NetworkManager nm, ulong client, int msLeft) =>
        Send(nm, PauseRequestCodec.EncodeDenied(msLeft), toServer: false, to: client);

    public static void Broadcast(NetworkManager nm, PauseState state) => Send(nm, state.Encode(), toServer: false);

    private static void Send(NetworkManager nm, string payload, bool toServer, ulong? to = null)
    {
        try
        {
            var writer = new FastBufferWriter(payload.Length * 2 + 64, Allocator.Temp, -1);
            try
            {
                writer.WriteValueSafe(payload, false);
                var cmm = nm.CustomMessagingManager;
                if (toServer) cmm.SendNamedMessage(MessageName, ServerClientId, writer, NetworkDelivery.ReliableSequenced);
                else if (to != null) cmm.SendNamedMessage(MessageName, to.Value, writer, NetworkDelivery.ReliableSequenced);
                else cmm.SendNamedMessageToAll(MessageName, writer, NetworkDelivery.ReliableSequenced);
            }
            finally
            {
                writer.Dispose();
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("send", ex, UnityEngine.Time.unscaledTime);
        }
    }

    private static void OnReceived(ulong sender, FastBufferReader reader)
    {
        try
        {
            reader.ReadValueSafe(out string payload, false);
            var nm = Manager;
            if (IsHost(nm))
            {
                if (PauseRequestCodec.TryDecode(payload, out var request)) RequestReceived?.Invoke(sender, request);
                // The host's own state broadcast may come back to it; it already knows its state.
                return;
            }

            if (sender != ServerClientId) return; // only the host decides
            if (PauseState.TryDecode(payload, out var state)) StateReceived?.Invoke(state);
            else if (PauseRequestCodec.TryDecodeDenied(payload, out var msLeft)) DeniedReceived?.Invoke(msLeft);
            else ModLog.WarnOnce("bad-payload", $"Ignored a co-op pause message this version doesn't understand: '{payload}'.");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("receive", ex, UnityEngine.Time.unscaledTime);
        }
    }
}
