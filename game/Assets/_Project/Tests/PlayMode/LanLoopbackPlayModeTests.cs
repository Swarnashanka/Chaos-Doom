using System.Collections;
using System.Net;
using System.Net.Sockets;
using ChaosDoom.Core.Content;
using ChaosDoom.Networking;
using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// Offline loopback verification of the direct TCP hotspot/LAN transport.
    /// The host and client sockets talk over 127.0.0.1 on ephemeral ports so the
    /// test needs no internet, Fusion cloud session, Wi-Fi hotspot or router.
    /// </summary>
    public sealed class LanLoopbackPlayModeTests
    {
        [UnityTest]
        public IEnumerator LanHostAndClient_ReplicateSnapshotsAndInputs()
        {
            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();

            var hostObject = new GameObject("LAN Host Session");
            var clientObject = new GameObject("LAN Client Session");
            var host = hostObject.AddComponent<FusionMatchSession>();
            var client = clientObject.AddComponent<FusionMatchSession>();

            try
            {
                host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
                Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");
                Assert.IsTrue(host.IsLanSession);
                Assert.GreaterOrEqual(host.LocalCombatantId, 0);

                client.Initialize(CreateRequest("lanclient", tcpPort, discoveryPort));

                float deadline = Time.realtimeSinceStartup + 10f;
                while ((!client.IsConnected || client.LocalCombatantId < 0) &&
                       Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.IsTrue(client.IsConnected, $"LAN client did not connect: {client.Status}");
                Assert.IsTrue(client.IsLanSession);
                Assert.GreaterOrEqual(client.LocalCombatantId, 0, "LAN client never received a Welcome.");
                Assert.AreNotEqual(
                    host.LocalCombatantId,
                    client.LocalCombatantId,
                    "Host and client must own distinct combatants.");

                yield return new WaitForSeconds(2f);

                Assert.IsNotNull(client.LatestSnapshot, "LAN client did not receive a snapshot.");
                Assert.Greater(client.Receiver.KeyframesApplied, 0, "LAN client never applied a keyframe.");
                Assert.Greater(client.Receiver.DeltasApplied, 0, "LAN client never applied a delta.");
                Assert.Greater(client.InputPacketsSent, 0, "LAN client never sent input.");
                Assert.Greater(client.LatestSnapshot!.Tick, 0);
                Assert.Greater(host.Simulation!.TickCount, 0, "LAN host simulation did not tick.");
                Assert.Greater(host.RemoteInputsReceived, 0, "LAN host never received client input.");
                Assert.Greater(host.SnapshotsCaptured, 0, "LAN host did not capture snapshots.");
            }
            finally
            {
                // Stop the client first so the host sees a clean disconnect,
                // then destroy both; OnDestroy disposes the TCP/UDP transport.
                UnityEngine.Object.Destroy(clientObject);
                UnityEngine.Object.Destroy(hostObject);
            }

            yield return null;
        }

        private static NetworkBootRequest CreateRequest(string mode, int tcpPort, int discoveryPort)
        {
            NetworkConfigData config = ContentCatalog.LoadNetwork();
            config.Mode = mode;
            config.SessionName = "chaos-lan-test-" + tcpPort;
            config.MaxPlayers = 4;
            config.LanHost = mode == "lanclient" ? "127.0.0.1" : string.Empty;
            config.LanPort = tcpPort;
            config.LanDiscoveryPort = discoveryPort;
            config.GameMode = "mode.tdm";
            config.DurationSeconds = 300f;
            config.ScoreLimit = 0;
            config.Hero = "hero.rook";

            return new NetworkBootRequest
            {
                Config = config,
                Heroes = ContentCatalog.LoadHeroes(),
                Weapons = ContentCatalog.LoadWeapons(),
                Abilities = ContentCatalog.LoadAbilities(),
                Seed = 20261227
            };
        }

        private static int ReserveTcpPort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        private static int ReserveUdpPort()
        {
            using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            return ((IPEndPoint)client.Client.LocalEndPoint!).Port;
        }
    }
}
