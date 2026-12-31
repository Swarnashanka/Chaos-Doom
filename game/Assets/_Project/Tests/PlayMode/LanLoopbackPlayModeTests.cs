using System.Collections;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Simulation;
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

        [UnityTest]
        public IEnumerator LanSession_ShutdownDisposesTransportAndAllowsRehost()
        {
            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();

            var hostObject = new GameObject("LAN Shutdown Host");
            var host = hostObject.AddComponent<FusionMatchSession>();
            host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
            Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");

            host.Shutdown();
            yield return null;
            yield return null;

            Assert.IsTrue(host == null, "Shutdown should destroy the session object.");
            Assert.IsNull(
                Object.FindAnyObjectByType<FusionMatchSession>(),
                "No session should remain after shutdown.");

            var replacementObject = new GameObject("LAN Replacement Host");
            var replacement = replacementObject.AddComponent<FusionMatchSession>();
            try
            {
                replacement.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
                Assert.IsTrue(
                    replacement.IsConnected,
                    $"The same port should be reusable after shutdown: {replacement.Status}");
            }
            finally
            {
                Object.Destroy(replacementObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator NetworkBoot_StopNetworked_StopsLanSession()
        {
            Assert.IsNotNull(NetworkBoot.StopNetworked, "The Fusion bootstrap must register teardown.");

            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();
            var hostObject = new GameObject("LAN NetworkBoot Host");
            var host = hostObject.AddComponent<FusionMatchSession>();
            host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
            Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");

            NetworkBoot.StopNetworked!.Invoke();
            yield return null;
            yield return null;

            Assert.IsTrue(host == null, "NetworkBoot stop should destroy the session object.");
            Assert.IsNull(
                Object.FindAnyObjectByType<FusionMatchSession>(),
                "No session should remain after NetworkBoot stop.");
        }

        [UnityTest]
        public IEnumerator NetworkedMatch_ExitToMenuStopsSession()
        {
            foreach (MatchBootstrap existing in
                     Object.FindObjectsByType<MatchBootstrap>(FindObjectsSortMode.None))
            {
                Object.Destroy(existing.gameObject);
            }
            yield return null;
            yield return null;

            MatchLaunchSettings.RequestLaunch(
                "lanhost",
                "mode.tdm",
                "hero.rook",
                300f,
                scoreLimit: 0,
                maxPlayers: 8,
                sessionName: "chaos-lan-exit-test");

            var matchObject = new GameObject("Networked Match Exit Test");
            var match = matchObject.AddComponent<MatchBootstrap>();

            float deadline = Time.realtimeSinceStartup + 10f;
            FusionMatchSession? session = null;
            while ((session = Object.FindAnyObjectByType<FusionMatchSession>()) is null &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsNotNull(session, "The LAN host session did not start.");
            while (!session!.IsConnected && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(session.IsConnected, $"The LAN host did not connect: {session.Status}");

            match.ExitToMenu();
            yield return null;
            yield return null;

            Assert.IsTrue(match == null, "ExitToMenu should destroy the match object.");
            Assert.IsNull(
                Object.FindAnyObjectByType<FusionMatchSession>(),
                "ExitToMenu should also stop the networked session.");
            MatchLaunchSettings.ClearPending();
        }

        [UnityTest]
        public IEnumerator NetworkSession_CreatesTouchControlsAndMapsTouchToInput()
        {
            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();
            var hostObject = new GameObject("LAN Touch Host");
            var host = hostObject.AddComponent<FusionMatchSession>();
            try
            {
                host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
                Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");
                Assert.IsNotNull(host.Touch, "A non-dedicated network session should own touch controls.");

                TouchControls touch = host.Touch!;
                SetPrivateField(touch, "_stickVector", new Vector2(0.5f, -0.25f));
                SetTouchButtonField(touch, "_fire", held: true, pressed: false);
                SetTouchButtonField(touch, "_jump", held: true, pressed: false);
                SetTouchButtonField(touch, "_jet", held: true, pressed: false);
                SetTouchButtonField(touch, "_reload", held: false, pressed: true);
                SetTouchButtonField(touch, "_ability1", held: false, pressed: true);
                SetTouchButtonField(touch, "_ability2", held: false, pressed: true);
                SetTouchButtonField(touch, "_ultimate", held: false, pressed: true);
                SetTouchButtonField(touch, "_swap", held: false, pressed: true);
                SetTouchButtonField(touch, "_slam", held: false, pressed: true);

                MethodInfo latch = typeof(FusionMatchSession).GetMethod(
                    "LatchActionPresses", BindingFlags.Instance | BindingFlags.NonPublic)!;
                MethodInfo read = typeof(FusionMatchSession).GetMethod(
                    "ReadLocalInput", BindingFlags.Instance | BindingFlags.NonPublic)!;
                Assert.NotNull(latch);
                Assert.NotNull(read);

                latch.Invoke(host, null);
                var input = (InputCommand)read.Invoke(host, new object[] { host.LocalCombatantId })!;

                Assert.AreEqual(0.5f, input.MoveX, 0.001f);
                Assert.AreEqual(-0.25f, input.MoveZ, 0.001f);
                Assert.IsTrue(input.Fire);
                Assert.IsTrue(input.Jump);
                Assert.IsTrue(input.Jetpack);
                Assert.IsTrue(input.Reload);
                Assert.IsTrue(input.Ability1);
                Assert.IsTrue(input.Ability2);
                Assert.IsTrue(input.Ultimate);
                Assert.IsTrue(input.Swap);
                Assert.IsTrue(input.AirSlam);

                SetTouchButtonField(touch, "_melee", held: true, pressed: false);
                SetTouchButtonField(touch, "_grenade", held: true, pressed: false);
                var heldInput = (InputCommand)read.Invoke(host, new object[] { host.LocalCombatantId })!;
                Assert.IsTrue(heldInput.Melee);
                Assert.IsTrue(heldInput.Grenade);
            }
            finally
            {
                Object.Destroy(hostObject);
            }

            yield return null;
        }

        private static void SetPrivateField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(
                name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field, $"Missing private field {name}.");
            field!.SetValue(target, value);
        }

        private static void SetTouchButtonField(
            TouchControls touch, string fieldName, bool held, bool pressed)
        {
            FieldInfo buttonField = typeof(TouchControls).GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(buttonField, $"Missing touch button field {fieldName}.");
            object button = buttonField!.GetValue(touch)!;
            button.GetType().GetField("Held")!.SetValue(button, held);
            button.GetType().GetField("Pressed")!.SetValue(button, pressed);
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
