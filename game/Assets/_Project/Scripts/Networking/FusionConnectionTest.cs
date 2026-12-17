#nullable enable
using System;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;

namespace ChaosDoom.Networking
{
    /// <summary>
    /// Minimal Fusion connectivity probe. It proves the App ID, SDK import, and
    /// Photon cloud path work before gameplay replication is layered on top.
    /// Add it to a scene, press Play, then start a host in one client and join
    /// from a second client/standalone build.
    /// </summary>
    public sealed class FusionConnectionTest : MonoBehaviour
    {
        public string sessionName = "chaos-doom-smoke";
        public int playerCount = 8;

        private NetworkRunner? _runner;
        private string _status = "idle";
        private bool _starting;

        private void OnGUI()
        {
            if (GUILayout.Button("Start Host", GUILayout.Width(160f))) _ = StartAsync(GameMode.Host);
            if (GUILayout.Button("Join Session", GUILayout.Width(160f))) _ = StartAsync(GameMode.Client);
            if (GUILayout.Button("Shutdown", GUILayout.Width(160f))) _ = ShutdownAsync();

            GUILayout.Label($"Fusion: {_status}");
            if (_runner is not null && _runner.IsRunning)
            {
                GUILayout.Label($"Session {_runner.SessionInfo.Name}  players {_runner.SessionInfo.PlayerCount}");
                GUILayout.Label($"Local player {_runner.LocalPlayer}");
            }
        }

        private async Task StartAsync(GameMode mode)
        {
            if (_starting || (_runner is not null && _runner.IsRunning)) return;
            _starting = true;

            try
            {
                if (_runner is null)
                {
                    _runner = gameObject.AddComponent<NetworkRunner>();
                    _runner.ProvideInput = true;
                }

                _status = $"starting {mode}...";
                StartGameResult result = await _runner.StartGame(new StartGameArgs
                {
                    GameMode = mode,
                    SessionName = sessionName,
                    PlayerCount = playerCount
                });

                _status = result.Ok
                    ? $"{mode} connected as {_runner.LocalPlayer}"
                    : $"{mode} failed: {result.ShutdownReason}";
            }
            catch (Exception exception)
            {
                _status = $"error: {exception.Message}";
                Debug.LogException(exception);
            }
            finally
            {
                _starting = false;
            }
        }

        private async Task ShutdownAsync()
        {
            if (_runner is null) return;
            await _runner.Shutdown();
            _status = "idle";
        }
    }
}

