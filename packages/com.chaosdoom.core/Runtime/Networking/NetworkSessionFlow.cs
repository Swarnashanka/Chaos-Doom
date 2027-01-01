#nullable enable
using System;

namespace ChaosDoom.Core.Networking
{
    /// <summary>Lifecycle state of a LAN/online match session.</summary>
    public enum NetworkSessionState
    {
        Idle,
        Connecting,
        Connected,
        InMatch,
        MatchOver,
        Disconnected,
        Failed,
        Closed
    }

    /// <summary>
    /// Engine-independent failure/disconnect reason carried from the LAN
    /// transport (and protocol rejection messages) to the launcher HUD. Each
    /// reason maps to a player-facing title and recovery hint so every failure
    /// path offers a clear next action instead of a stuck screen.
    /// </summary>
    public enum NetworkSessionFailure
    {
        None,
        InvalidAddress,
        HostRefused,
        Timeout,
        HostUnreachable,
        HostClosed,
        ConnectionLost,
        SessionFull,
        HostStartFailed,
        ConnectionFailed,
        ProtocolMismatch
    }

    /// <summary>
    /// Authoritative session lifecycle shared by the runtime UI and tests:
    /// idle -> connecting -> connected -> in-match -> match-over, with explicit
    /// failed/disconnected/closed exits. It owns only state and messaging; the
    /// Unity session drives the actual sockets/simulation and renders recovery
    /// actions from this flow.
    /// </summary>
    public sealed class NetworkSessionFlow
    {
        public NetworkSessionState State { get; private set; } = NetworkSessionState.Idle;
        public NetworkSessionFailure Failure { get; private set; } = NetworkSessionFailure.None;
        public string Detail { get; private set; } = string.Empty;

        public bool IsConnecting => State == NetworkSessionState.Connecting;
        public bool IsConnected =>
            State == NetworkSessionState.Connected ||
            State == NetworkSessionState.InMatch ||
            State == NetworkSessionState.MatchOver;
        public bool IsMatchOver => State == NetworkSessionState.MatchOver;
        public bool IsTerminal =>
            State == NetworkSessionState.Failed ||
            State == NetworkSessionState.Disconnected ||
            State == NetworkSessionState.Closed;
        public bool CanRetry =>
            State == NetworkSessionState.Failed ||
            State == NetworkSessionState.Disconnected;

        public string Title => TitleFor(Failure, State);
        public string RecoveryHint => RecoveryHintFor(Failure, State);

        public string Message
        {
            get
            {
                if (State != NetworkSessionState.Failed && State != NetworkSessionState.Disconnected)
                {
                    return Title;
                }

                return string.IsNullOrWhiteSpace(Detail)
                    ? Title
                    : $"{Title}: {Detail}";
            }
        }

        /// <summary>Starts a fresh connection attempt from any resting state.</summary>
        public void BeginConnecting()
        {
            State = NetworkSessionState.Connecting;
            Failure = NetworkSessionFailure.None;
            Detail = string.Empty;
        }

        public void MarkConnected()
        {
            if (State == NetworkSessionState.Connecting ||
                State == NetworkSessionState.Connected)
            {
                State = NetworkSessionState.Connected;
                Failure = NetworkSessionFailure.None;
                Detail = string.Empty;
            }
        }

        public void MarkInMatch()
        {
            if (State == NetworkSessionState.Connecting ||
                State == NetworkSessionState.Connected ||
                State == NetworkSessionState.InMatch ||
                State == NetworkSessionState.MatchOver)
            {
                State = NetworkSessionState.InMatch;
                Failure = NetworkSessionFailure.None;
                Detail = string.Empty;
            }
        }

        public void MarkMatchOver()
        {
            if (State == NetworkSessionState.InMatch)
            {
                State = NetworkSessionState.MatchOver;
            }
        }

        public void Fail(NetworkSessionFailure failure, string? detail = null)
        {
            if (failure == NetworkSessionFailure.None) failure = NetworkSessionFailure.ConnectionFailed;
            if (State == NetworkSessionState.Closed) return;

            State = NetworkSessionState.Failed;
            Failure = failure;
            Detail = string.IsNullOrWhiteSpace(detail)
                ? DefaultDetailFor(failure)
                : detail!.Trim();
        }

        public void Disconnect(NetworkSessionFailure failure, string? detail = null)
        {
            if (failure == NetworkSessionFailure.None) failure = NetworkSessionFailure.ConnectionLost;
            if (State == NetworkSessionState.Closed) return;

            State = NetworkSessionState.Disconnected;
            Failure = failure;
            Detail = string.IsNullOrWhiteSpace(detail)
                ? DefaultDetailFor(failure)
                : detail!.Trim();
        }

        public void Close()
        {
            State = NetworkSessionState.Closed;
            Failure = NetworkSessionFailure.None;
            Detail = string.Empty;
        }

        public void Reset()
        {
            State = NetworkSessionState.Idle;
            Failure = NetworkSessionFailure.None;
            Detail = string.Empty;
        }

        public static string TitleFor(
            NetworkSessionFailure failure,
            NetworkSessionState state = NetworkSessionState.Failed)
        {
            switch (failure)
            {
                case NetworkSessionFailure.InvalidAddress: return "INVALID HOST ADDRESS";
                case NetworkSessionFailure.HostRefused: return "HOST REFUSED CONNECTION";
                case NetworkSessionFailure.Timeout: return "HOST DID NOT ANSWER";
                case NetworkSessionFailure.HostUnreachable: return "HOST UNREACHABLE";
                case NetworkSessionFailure.HostClosed: return "HOST CLOSED THE MATCH";
                case NetworkSessionFailure.ConnectionLost: return "CONNECTION LOST";
                case NetworkSessionFailure.SessionFull: return "SESSION FULL";
                case NetworkSessionFailure.HostStartFailed: return "COULD NOT START LAN HOST";
                case NetworkSessionFailure.ConnectionFailed: return "CONNECTION FAILED";
                case NetworkSessionFailure.ProtocolMismatch: return "VERSION MISMATCH";
                default:
                    return state switch
                    {
                        NetworkSessionState.Connecting => "CONNECTING",
                        NetworkSessionState.Connected => "CONNECTED",
                        NetworkSessionState.InMatch => "MATCH LIVE",
                        NetworkSessionState.MatchOver => "MATCH OVER",
                        NetworkSessionState.Disconnected => "DISCONNECTED",
                        NetworkSessionState.Failed => "CONNECTION FAILED",
                        NetworkSessionState.Closed => "SESSION CLOSED",
                        _ => "IDLE"
                    };
            }
        }

        public static string RecoveryHintFor(
            NetworkSessionFailure failure,
            NetworkSessionState state = NetworkSessionState.Failed)
        {
            switch (failure)
            {
                case NetworkSessionFailure.InvalidAddress:
                    return "Enter a host IP such as 192.168.43.1 or pick a discovered host.";
                case NetworkSessionFailure.HostRefused:
                    return "No host is listening there. Check the IP and that the host tapped HOST HOTSPOT, then retry.";
                case NetworkSessionFailure.Timeout:
                    return "The host did not answer. Make sure both devices are on the same hotspot, then retry.";
                case NetworkSessionFailure.HostUnreachable:
                    return "The address is not reachable. Check both devices are on the same Wi-Fi or hotspot, then retry.";
                case NetworkSessionFailure.HostClosed:
                    return "The host ended the session. Retry to reconnect or return to the lobby.";
                case NetworkSessionFailure.ConnectionLost:
                    return "The link to the host dropped. Check Wi-Fi and retry, or return to the lobby.";
                case NetworkSessionFailure.SessionFull:
                    return "This match is already full. Ask the host for a new session or return to the lobby.";
                case NetworkSessionFailure.HostStartFailed:
                    return "The host port may already be in use. Close any other host on this device and try again.";
                case NetworkSessionFailure.ProtocolMismatch:
                    return "Both devices must run the same Chaos Doom build. Update the app and retry.";
                case NetworkSessionFailure.ConnectionFailed:
                    return "Check the host IP and local network connection, then retry or return to the lobby.";
                default:
                    return state == NetworkSessionState.MatchOver
                        ? "Start a fresh rematch with the same players, or leave to the lobby."
                        : string.Empty;
            }
        }

        public static string DefaultDetailFor(NetworkSessionFailure failure)
        {
            switch (failure)
            {
                case NetworkSessionFailure.InvalidAddress:
                    return "Enter a host IP like 192.168.43.1 or pick a discovered host.";
                case NetworkSessionFailure.HostRefused:
                    return "The host is not accepting connections at that address.";
                case NetworkSessionFailure.Timeout:
                    return "The connection attempt timed out.";
                case NetworkSessionFailure.HostUnreachable:
                    return "The host address could not be reached.";
                case NetworkSessionFailure.HostClosed:
                    return "The host closed the session.";
                case NetworkSessionFailure.ConnectionLost:
                    return "Connection to the host was lost.";
                case NetworkSessionFailure.SessionFull:
                    return "The host has no free player slots.";
                case NetworkSessionFailure.HostStartFailed:
                    return "Could not listen for players on the LAN port.";
                case NetworkSessionFailure.ProtocolMismatch:
                    return "The host is running a different protocol version.";
                case NetworkSessionFailure.ConnectionFailed:
                    return "Could not connect to the host.";
                default:
                    return string.Empty;
            }
        }
    }
}
