using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Networking;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Prediction;
using ChaosDoom.Core.Replication;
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

        [UnityTest]
        public IEnumerator LanClient_PredictsReconcilesAndInterpolatesUnderLatencyJitterReorder()
        {
            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();

            var hostObject = new GameObject("LAN Prediction Host");
            var clientObject = new GameObject("LAN Prediction Client");
            var host = hostObject.AddComponent<FusionMatchSession>();
            var client = clientObject.AddComponent<FusionMatchSession>();

            try
            {
                host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
                // Host reorders some input packets; client snapshots are delayed
                // with jitter but stay ordered so the delta stream keeps working.
                host.ConfigureSimulatedNetwork(latencySeconds: 0.05f, jitterSeconds: 0.03f, reorder: true);
                Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");

                client.Initialize(CreateRequest("lanclient", tcpPort, discoveryPort));
                client.ConfigureSimulatedNetwork(latencySeconds: 0.05f, jitterSeconds: 0.02f, reorder: false);

                float deadline = Time.realtimeSinceStartup + 12f;
                while ((!client.IsConnected ||
                        client.LocalCombatantId < 0 ||
                        client.LatestSnapshot is null ||
                        client.Prediction is null ||
                        !client.Prediction.HasAuthoritativeBase) &&
                       Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.IsTrue(client.IsConnected, $"LAN client did not connect: {client.Status}");
                Assert.IsNotNull(client.Prediction, "Client prediction should be created on Welcome.");
                Assert.IsTrue(
                    client.Prediction!.HasAuthoritativeBase,
                    "Prediction should establish an authoritative base from the first snapshot.");

                int localId = client.LocalCombatantId;
                Assert.IsNotNull(host.Simulation?.Find(localId), "Host simulation should contain the client combatant.");

                float settleDeadline = Time.realtimeSinceStartup + 3f;
                while (host.RemoteInputsReceived == 0 && Time.realtimeSinceStartup < settleDeadline)
                {
                    yield return null;
                }
                Assert.Greater(host.RemoteInputsReceived, 0, "Host never received client input before the test.");

                TouchControls touch = client.Touch!;
                SetPrivateField(touch, "_forced", true);
                SetPrivateField(touch, "_uiVisible", true);

                Vec3 startPredicted = client.Prediction.Position;
                uint sequenceBeforeMove = client.Prediction.NextSequence;
                SetPrivateField(touch, "_stickVector", new Vector2(0f, 1f));

                // The local body must move from prediction before the server has
                // acknowledged any input created after movement started.
                float moveStarted = Time.realtimeSinceStartup;
                bool movedBeforeAck = false;
                while (Time.realtimeSinceStartup - moveStarted < 1.5f)
                {
                    yield return null;
                    Vec3 now = client.Prediction.Position;
                    float dx = now.X - startPredicted.X;
                    float dz = now.Z - startPredicted.Z;
                    if (dx * dx + dz * dz > 0.05f * 0.05f &&
                        client.Receiver.CurrentAckSequence <= sequenceBeforeMove)
                    {
                        movedBeforeAck = true;
                        break;
                    }
                }
                Assert.IsTrue(
                    movedBeforeAck,
                    "Local prediction did not move before the host acknowledged the movement input.");

                // Keep moving through several snapshot reconciliations.
                bool sawReplay = false;
                while (Time.realtimeSinceStartup - moveStarted < 0.75f)
                {
                    yield return null;
                    if (client.Prediction.ReplayedTicks > 0 && client.Prediction.ReconciliationCount > 1)
                    {
                        sawReplay = true;
                    }
                    Assert.LessOrEqual(
                        client.Prediction.MaxSmoothedCorrection,
                        ClientPrediction.MaxVisualOffset + 0.001f,
                        "Smoothing offset exceeded the visual budget.");
                }
                Assert.IsTrue(sawReplay, "Prediction never replayed pending inputs during reconciliation.");

                float reorderDeadline = Time.realtimeSinceStartup + 2f;
                while (host.SimulatedOutOfOrderPackets == 0 &&
                       Time.realtimeSinceStartup < reorderDeadline)
                {
                    yield return null;
                }
                Assert.Greater(host.SimulatedPacketsDelayed, 0, "Injected latency/jitter was not exercised.");
                Assert.Greater(client.SimulatedPacketsDelayed, 0, "Client snapshot delay was not exercised.");
                Assert.Greater(host.SimulatedOutOfOrderPackets, 0, "Injected packet reordering was not exercised.");
                Assert.Greater(host.RejectedInputs, 0, "Stale reordered input should be rejected by the host.");
                Assert.Less(
                    host.RejectedInputs,
                    host.RemoteInputsReceived,
                    "Valid input must keep flowing while stale reordered inputs are rejected.");

                // Stop moving and let the final inputs settle on the host.
                SetPrivateField(touch, "_stickVector", Vector2.zero);
                float convergeDeadline = Time.realtimeSinceStartup + 2.5f;
                float finalDistance = float.MaxValue;
                while (Time.realtimeSinceStartup < convergeDeadline)
                {
                    yield return null;
                    CombatantState authoritative = host.Simulation!.Find(localId)!;
                    Vec3 predicted = client.Prediction.Position;
                    float dx = predicted.X - authoritative.Position.X;
                    float dy = predicted.Y - authoritative.Position.Y;
                    float dz = predicted.Z - authoritative.Position.Z;
                    finalDistance = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (finalDistance < 0.15f &&
                        client.Prediction.RenderOffset.SqrMagnitude < 0.02f)
                    {
                        break;
                    }
                }
                Assert.Less(
                    finalDistance,
                    0.25f,
                    "Client prediction did not converge to the authoritative host state after input stopped.");
                Assert.Less(
                    client.Prediction.RenderOffset.Magnitude,
                    0.15f,
                    "Visual correction offset should decay once reconciled.");
                Assert.Greater(client.Receiver.KeyframesApplied, 0, "Client never applied a keyframe.");
                Assert.Greater(client.Receiver.DeltasApplied, 0, "Client never applied a delta.");
                Assert.IsNotNull(
                    client.LatestSnapshot!.Find(localId),
                    "Client snapshot should keep the local combatant present.");

                // Remote combatants should move smoothly between the 20 Hz
                // snapshots: watch a moving remote view change while the latest
                // snapshot tick stays the same.
                bool sawIntraSnapshotMotion = false;
                int trackedId = -1;
                int trackedTick = -1;
                Vector3 trackedRendered = default;
                float smoothDeadline = Time.realtimeSinceStartup + 4f;
                while (!sawIntraSnapshotMotion && Time.realtimeSinceStartup < smoothDeadline)
                {
                    yield return null;
                    MatchSnapshot? snapshot = client.LatestSnapshot;
                    if (snapshot is null) continue;

                    int movingId = -1;
                    for (int i = 0; i < snapshot.Combatants.Count; i++)
                    {
                        CombatantSnapshot candidate = snapshot.Combatants[i];
                        if (candidate.Id != localId &&
                            candidate.IsAlive &&
                            candidate.Velocity.SqrMagnitude > 1f)
                        {
                            movingId = candidate.Id;
                            break;
                        }
                    }
                    if (movingId < 0) continue;
                    if (!client.TryGetRenderedCombatant(movingId, out Vector3 rendered, out _)) continue;

                    if (movingId == trackedId && snapshot.Tick == trackedTick &&
                        (rendered - trackedRendered).sqrMagnitude > 1e-8f)
                    {
                        sawIntraSnapshotMotion = true;
                        break;
                    }

                    trackedId = movingId;
                    trackedTick = snapshot.Tick;
                    trackedRendered = rendered;
                }
                Assert.IsTrue(
                    sawIntraSnapshotMotion,
                    "Remote combatant view did not move between 20 Hz snapshots.");
            }
            finally
            {
                Object.Destroy(clientObject);
                Object.Destroy(hostObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator LanHost_RepliesToDiscoveryProbeOnLoopback()
        {
            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();
            var hostObject = new GameObject("LAN Discovery Host");
            var host = hostObject.AddComponent<FusionMatchSession>();
            try
            {
                host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
                Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");

                using var probe = new UdpClient(AddressFamily.InterNetwork);
                probe.Client.ReceiveTimeout = 3000;
                byte[] request = ChaosDoom.Core.Networking.LanDiscoveryProtocol.EncodeRequest();
                probe.Send(request, request.Length, "127.0.0.1", discoveryPort);

                var remote = new IPEndPoint(IPAddress.Any, 0);
                byte[] response = probe.Receive(ref remote);
                Assert.IsTrue(
                    ChaosDoom.Core.Networking.LanDiscoveryProtocol.TryDecodeResponse(
                        response,
                        out ChaosDoom.Core.Networking.LanAdvertisement advertisement),
                    "Host discovery response should decode.");
                Assert.AreEqual("mode.tdm", advertisement.GameMode);
                Assert.AreEqual(tcpPort, advertisement.TcpPort);
                Assert.AreEqual(4, advertisement.MaxPlayers);
                Assert.AreEqual(1, advertisement.PlayerCount);
                Assert.AreEqual($"chaos-lan-test-{tcpPort}", advertisement.SessionName);
            }
            finally
            {
                Object.Destroy(hostObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator LanFfa_SixteenPlayersSoakDisconnectAndRejoin()
        {
            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();
            var objects = new List<GameObject>();
            var clients = new List<FusionMatchSession>();
            var hostObject = new GameObject("LAN FFA 16 Host");
            objects.Add(hostObject);
            var host = hostObject.AddComponent<FusionMatchSession>();

            try
            {
                host.Initialize(CreateRequest(
                    "lanhost", tcpPort, discoveryPort, ffaMode: true, maxPlayers: 16));
                Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");
                Assert.AreEqual(1, host.ConnectedPlayers);

                const int clientCount = 15;
                for (int i = 0; i < clientCount; i++)
                {
                    var go = new GameObject($"LAN FFA Client {i + 1}");
                    var client = go.AddComponent<FusionMatchSession>();
                    objects.Add(go);
                    clients.Add(client);
                    client.Initialize(CreateRequest(
                        "lanclient", tcpPort, discoveryPort, ffaMode: true, maxPlayers: 16));
                }

                float deadline = Time.realtimeSinceStartup + 25f;
                while ((host.ConnectedPlayers < 16 ||
                        clients.Exists(client => client.LocalCombatantId < 0)) &&
                       Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.AreEqual(16, host.ConnectedPlayers, "All 16 FFA players should be connected.");
                var assigned = new HashSet<int> { host.LocalCombatantId };
                foreach (FusionMatchSession client in clients)
                {
                    Assert.IsTrue(client.IsConnected, $"A client failed to connect: {client.Status}");
                    Assert.GreaterOrEqual(client.LocalCombatantId, 0, "A client never received a Welcome.");
                    Assert.IsTrue(
                        assigned.Add(client.LocalCombatantId),
                        $"Combatant {client.LocalCombatantId} was assigned to two players.");
                }

                int startTick = host.Simulation!.TickCount;
                int startFrame = Time.frameCount;
                int startSnapshots = host.SnapshotsCaptured;
                int startPackets = host.SnapshotPacketsSent;
                long startBytes = host.BytesSent;
                int startInputs = host.RemoteInputsReceived;
                float startedAt = Time.realtimeSinceStartup;

                while (Time.realtimeSinceStartup - startedAt < 3f)
                {
                    yield return null;
                }

                float elapsed = Time.realtimeSinceStartup - startedAt;
                int ticks = host.Simulation.TickCount - startTick;
                int frames = Time.frameCount - startFrame;
                int snapshots = host.SnapshotsCaptured - startSnapshots;
                int packets = host.SnapshotPacketsSent - startPackets;
                long bytes = host.BytesSent - startBytes;
                int inputs = host.RemoteInputsReceived - startInputs;

                Debug.Log(
                    $"[LanLoadTest] 16-player FFA soak {elapsed:0.00}s: " +
                    $"hostTicks={ticks} frames={frames} snapshots={snapshots} " +
                    $"packets={packets} bytes={bytes} remoteInputs={inputs} " +
                    $"rejected={host.RejectedInputs}");

                Assert.Greater(ticks, 10, "Host simulation should keep ticking under 16-player load.");
                Assert.Greater(snapshots, 5, "Host should keep capturing snapshots under load.");
                Assert.Greater(packets, 50, "Host should broadcast snapshots to connected peers.");
                Assert.Greater(inputs, 0, "Host should receive remote inputs from LAN clients.");
                Assert.AreEqual(0, host.RejectedInputs, "Valid client inputs must not be rejected.");

                foreach (FusionMatchSession client in clients)
                {
                    Assert.IsNotNull(client.LatestSnapshot, "Every client should receive snapshots.");
                    Assert.Greater(client.Receiver.KeyframesApplied, 0, "Client missed the keyframe.");
                    Assert.Greater(client.Receiver.DeltasApplied, 0, "Client missed delta snapshots.");
                    Assert.IsNotNull(
                        client.LatestSnapshot.Find(client.LocalCombatantId),
                        "Client snapshot should contain its own combatant.");
                }

                // Disconnect one client. The host should drop the peer, free the
                // slot, and let a bot control that combatant so the match keeps
                // advancing.
                FusionMatchSession leaving = clients[0];
                int freedCombatant = leaving.LocalCombatantId;
                clients.RemoveAt(0);
                leaving.Shutdown();

                deadline = Time.realtimeSinceStartup + 10f;
                while (host.ConnectedPlayers > 15 && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.AreEqual(15, host.ConnectedPlayers, "Disconnected player should be removed.");
                int tickAfterLeave = host.Simulation.TickCount;
                float botCheckStarted = Time.realtimeSinceStartup;
                while (host.Simulation.TickCount <= tickAfterLeave &&
                       Time.realtimeSinceStartup - botCheckStarted < 3f)
                {
                    yield return null;
                }

                Assert.Greater(
                    host.Simulation.TickCount,
                    tickAfterLeave,
                    "Simulation should continue with bot takeover after a disconnect.");

                // A new client should be able to reclaim the freed slot.
                var rejoinObject = new GameObject("LAN FFA Rejoin Client");
                var rejoin = rejoinObject.AddComponent<FusionMatchSession>();
                objects.Add(rejoinObject);
                clients.Add(rejoin);
                rejoin.Initialize(CreateRequest(
                    "lanclient", tcpPort, discoveryPort, ffaMode: true, maxPlayers: 16));

                deadline = Time.realtimeSinceStartup + 10f;
                while ((host.ConnectedPlayers < 16 || rejoin.LocalCombatantId < 0) &&
                       Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.AreEqual(16, host.ConnectedPlayers, "Rejoining client should restore 16 players.");
                Assert.GreaterOrEqual(rejoin.LocalCombatantId, 0, "Rejoining client never got a combatant.");
                Assert.AreEqual(
                    freedCombatant,
                    rejoin.LocalCombatantId,
                    "Rejoining client should reclaim the freed combatant slot.");

                deadline = Time.realtimeSinceStartup + 5f;
                while (rejoin.LatestSnapshot is null && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.IsNotNull(rejoin.LatestSnapshot, "Rejoining client never received a snapshot.");
            }
            finally
            {
                foreach (GameObject go in objects)
                {
                    if (go != null) Object.Destroy(go);
                }
            }

            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator LanClient_InvalidAddressFailsWithRecoverableStateAndRetryJoins()
        {
            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();
            var hostObject = new GameObject("LAN Invalid Host");
            var clientObject = new GameObject("LAN Invalid Client");
            var host = hostObject.AddComponent<FusionMatchSession>();
            var client = clientObject.AddComponent<FusionMatchSession>();

            try
            {
                NetworkBootRequest badRequest = CreateRequest("lanclient", tcpPort, discoveryPort);
                badRequest.Config.LanHost = "192.168.1.999";
                client.Initialize(badRequest);

                Assert.AreEqual(NetworkSessionState.Failed, client.SessionState, client.Status);
                Assert.AreEqual(NetworkSessionFailure.InvalidAddress, client.Failure);
                Assert.IsTrue(client.CanRetry, "Invalid address should offer a retry action.");
                Assert.IsFalse(client.IsConnected);
                Assert.IsFalse(string.IsNullOrWhiteSpace(client.Flow.Title));
                Assert.IsFalse(string.IsNullOrWhiteSpace(client.Flow.RecoveryHint));
                Assert.IsFalse(string.IsNullOrWhiteSpace(client.Flow.Message));
                Assert.AreEqual("192.168.1.999", client.RetryAddress);

                host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
                Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");

                client.RetryAddress = "127.0.0.1";
                Assert.IsTrue(client.Retry(), $"Retry should start a fresh connection: {client.Status}");
                yield return WaitFor(
                    () => client.SessionState == NetworkSessionState.InMatch &&
                          client.LocalCombatantId >= 0 &&
                          client.LatestSnapshot is not null,
                    10f);

                Assert.AreEqual(NetworkSessionState.InMatch, client.SessionState, client.Status);
                Assert.IsTrue(client.IsConnected, client.Status);
                Assert.AreEqual(NetworkSessionFailure.None, client.Failure);
                Assert.GreaterOrEqual(client.LocalCombatantId, 0);
                Assert.IsNotNull(client.LatestSnapshot);
            }
            finally
            {
                Object.Destroy(clientObject);
                Object.Destroy(hostObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator LanClient_RefusedHostShowsRecoveryAndRetryConnects()
        {
            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();
            var clientObject = new GameObject("LAN Refused Client");
            GameObject? hostObject = null;
            var client = clientObject.AddComponent<FusionMatchSession>();

            try
            {
                client.Initialize(CreateRequest("lanclient", tcpPort, discoveryPort));
                yield return WaitFor(
                    () => client.SessionState is NetworkSessionState.Failed or NetworkSessionState.Disconnected,
                    8f);

                Assert.AreEqual(NetworkSessionState.Failed, client.SessionState, client.Status);
                Assert.AreEqual(NetworkSessionFailure.HostRefused, client.Failure, client.Status);
                Assert.IsTrue(client.CanRetry);
                Assert.IsFalse(client.IsConnected);
                Assert.IsFalse(string.IsNullOrWhiteSpace(client.Flow.RecoveryHint));
                Assert.AreEqual($"127.0.0.1:{tcpPort}", client.RetryAddress);

                hostObject = new GameObject("LAN Refused Host");
                var host = hostObject.AddComponent<FusionMatchSession>();
                host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
                Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");

                Assert.IsTrue(client.Retry(), $"Retry should connect to the new host: {client.Status}");
                yield return WaitFor(
                    () => client.SessionState == NetworkSessionState.InMatch &&
                          client.LocalCombatantId >= 0 &&
                          client.LatestSnapshot is not null,
                    10f);

                Assert.AreEqual(NetworkSessionState.InMatch, client.SessionState, client.Status);
                Assert.IsTrue(client.IsConnected, client.Status);
                Assert.AreEqual(NetworkSessionFailure.None, client.Failure);
            }
            finally
            {
                Object.Destroy(clientObject);
                if (hostObject != null) Object.Destroy(hostObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator LanClient_HostCloseNotifiesClientAndRetryReconnects()
        {
            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();
            var hostObject = new GameObject("LAN Closing Host");
            var clientObject = new GameObject("LAN Closing Client");
            GameObject? replacementObject = null;
            var host = hostObject.AddComponent<FusionMatchSession>();
            var client = clientObject.AddComponent<FusionMatchSession>();

            try
            {
                host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
                Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");
                client.Initialize(CreateRequest("lanclient", tcpPort, discoveryPort));
                yield return WaitFor(
                    () => client.SessionState == NetworkSessionState.InMatch &&
                          client.LatestSnapshot is not null,
                    10f);
                Assert.AreEqual(NetworkSessionState.InMatch, client.SessionState, client.Status);

                host.Shutdown();
                yield return WaitFor(() => client.SessionState == NetworkSessionState.Disconnected, 6f);

                Assert.AreEqual(NetworkSessionState.Disconnected, client.SessionState, client.Status);
                Assert.AreEqual(NetworkSessionFailure.HostClosed, client.Failure, client.Status);
                Assert.IsTrue(client.CanRetry);
                Assert.IsFalse(client.IsConnected);
                Assert.IsFalse(string.IsNullOrWhiteSpace(client.Flow.RecoveryHint));
                Assert.IsTrue(client.Flow.Message.StartsWith("HOST CLOSED", System.StringComparison.Ordinal));

                yield return null;
                replacementObject = new GameObject("LAN Closing Replacement Host");
                var replacement = replacementObject.AddComponent<FusionMatchSession>();
                replacement.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
                Assert.IsTrue(replacement.IsConnected, $"Replacement host did not start: {replacement.Status}");

                Assert.IsTrue(client.Retry(), $"Retry should reconnect after host close: {client.Status}");
                yield return WaitFor(
                    () => client.SessionState == NetworkSessionState.InMatch &&
                          client.LocalCombatantId >= 0 &&
                          client.LatestSnapshot is not null,
                    10f);

                Assert.AreEqual(NetworkSessionState.InMatch, client.SessionState, client.Status);
                Assert.IsTrue(client.IsConnected, client.Status);
                Assert.AreEqual(NetworkSessionFailure.None, client.Failure);
            }
            finally
            {
                Object.Destroy(clientObject);
                if (replacementObject != null) Object.Destroy(replacementObject);
                if (hostObject != null) Object.Destroy(hostObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator LanClient_FullSessionRejectionShowsSessionFullWithoutStayingConnected()
        {
            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();
            var hostObject = new GameObject("LAN Full Host");
            var firstObject = new GameObject("LAN Full Client 1");
            var secondObject = new GameObject("LAN Full Client 2");
            var host = hostObject.AddComponent<FusionMatchSession>();
            var first = firstObject.AddComponent<FusionMatchSession>();
            var second = secondObject.AddComponent<FusionMatchSession>();

            try
            {
                host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort, maxPlayers: 2));
                Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");

                first.Initialize(CreateRequest("lanclient", tcpPort, discoveryPort, maxPlayers: 2));
                yield return WaitFor(
                    () => first.SessionState == NetworkSessionState.InMatch &&
                          first.LatestSnapshot is not null &&
                          host.ConnectedPlayers == 2,
                    10f);
                Assert.AreEqual(NetworkSessionState.InMatch, first.SessionState, first.Status);
                Assert.AreEqual(2, host.ConnectedPlayers);

                second.Initialize(CreateRequest("lanclient", tcpPort, discoveryPort, maxPlayers: 2));
                yield return WaitFor(
                    () => second.SessionState is NetworkSessionState.Failed or NetworkSessionState.Disconnected,
                    8f);

                Assert.AreEqual(NetworkSessionState.Failed, second.SessionState, second.Status);
                Assert.AreEqual(NetworkSessionFailure.SessionFull, second.Failure, second.Status);
                Assert.IsTrue(second.CanRetry);
                Assert.IsFalse(second.IsConnected);
                Assert.IsFalse(string.IsNullOrWhiteSpace(second.Flow.RecoveryHint));
                Assert.AreEqual("SESSION FULL", second.Flow.Title);

                yield return null;
                Assert.AreEqual(2, host.ConnectedPlayers, "A rejected extra client must not occupy a slot.");
                Assert.AreEqual(NetworkSessionState.InMatch, first.SessionState, first.Status);
            }
            finally
            {
                Object.Destroy(secondObject);
                Object.Destroy(firstObject);
                Object.Destroy(hostObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator LanHost_BusyPortFailsThenRetryRecovers()
        {
            int discoveryPort = ReserveUdpPort();
            var blocker = new TcpListener(IPAddress.Any, 0);
            blocker.Start();
            int tcpPort = ((IPEndPoint)blocker.LocalEndpoint).Port;
            var hostObject = new GameObject("LAN Busy Port Host");
            var host = hostObject.AddComponent<FusionMatchSession>();

            try
            {
                LogAssert.Expect(
                    LogType.Error,
                    new System.Text.RegularExpressions.Regex("Chaos Doom LAN host failed"));
                host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
                Assert.AreEqual(NetworkSessionState.Failed, host.SessionState, host.Status);
                Assert.AreEqual(NetworkSessionFailure.HostStartFailed, host.Failure, host.Status);
                Assert.IsTrue(host.CanRetry);
                Assert.IsFalse(host.IsConnected);
                Assert.IsFalse(host.InLobby);
                Assert.IsFalse(string.IsNullOrWhiteSpace(host.Flow.RecoveryHint));

                blocker.Stop();
                blocker = null!;

                Assert.IsTrue(host.Retry(), $"Retry should bind the released port: {host.Status}");
                Assert.AreEqual(NetworkSessionState.Connected, host.SessionState, host.Status);
                Assert.IsTrue(host.IsConnected, host.Status);
                Assert.IsTrue(host.InLobby);
                Assert.AreEqual(1, host.ConnectedPlayers);
                Assert.AreEqual(NetworkSessionFailure.None, host.Failure);
            }
            finally
            {
                blocker?.Stop();
                Object.Destroy(hostObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator LanRematch_HostAndClientRestartFreshMatchWithNewSeed()
        {
            int tcpPort = ReserveTcpPort();
            int discoveryPort = ReserveUdpPort();
            var hostObject = new GameObject("LAN Rematch Host");
            var clientObject = new GameObject("LAN Rematch Client");
            var host = hostObject.AddComponent<FusionMatchSession>();
            var client = clientObject.AddComponent<FusionMatchSession>();

            try
            {
                host.Initialize(CreateRequest("lanhost", tcpPort, discoveryPort));
                Assert.IsTrue(host.IsConnected, $"LAN host did not start: {host.Status}");
                client.Initialize(CreateRequest("lanclient", tcpPort, discoveryPort));
                yield return WaitFor(
                    () => host.SessionState == NetworkSessionState.InMatch &&
                          client.SessionState == NetworkSessionState.InMatch &&
                          client.LocalCombatantId >= 0 &&
                          client.LatestSnapshot is not null &&
                          client.Prediction is not null,
                    10f);
                Assert.AreEqual(NetworkSessionState.InMatch, client.SessionState, client.Status);
                Assert.AreEqual(NetworkSessionState.InMatch, host.SessionState, host.Status);

                int initialSeed = host.Seed;
                int initialCombatant = client.LocalCombatantId;

                ForceMatchOver(host.Simulation!);
                yield return WaitFor(
                    () => host.SessionState == NetworkSessionState.MatchOver &&
                          client.SessionState == NetworkSessionState.MatchOver,
                    8f);
                Assert.AreEqual(NetworkSessionState.MatchOver, host.SessionState, host.Status);
                Assert.AreEqual(NetworkSessionState.MatchOver, client.SessionState, client.Status);
                Assert.IsFalse(string.IsNullOrWhiteSpace(host.Flow.RecoveryHint));

                // The client asks the host for a rematch.
                Assert.IsTrue(client.RequestRematch(), $"Rematch request failed: {client.Status}");
                Assert.IsTrue(client.RematchRequested);
                yield return WaitFor(
                    () => host.MatchNumber == 1 &&
                          client.MatchNumber == 1 &&
                          host.SessionState == NetworkSessionState.InMatch &&
                          client.SessionState == NetworkSessionState.InMatch &&
                          client.LatestSnapshot is not null &&
                          client.Prediction is not null,
                    8f);
                Assert.AreEqual(NetworkSessionState.InMatch, host.SessionState, host.Status);
                Assert.AreEqual(NetworkSessionState.InMatch, client.SessionState, client.Status);
                Assert.AreNotEqual(initialSeed, host.Seed, "Rematch must use a fresh seed.");
                Assert.AreEqual(host.Seed, client.Seed, "Client must reset to the host's rematch seed.");
                Assert.AreEqual(initialCombatant, client.LocalCombatantId);
                Assert.IsFalse(client.RematchRequested);
                Assert.AreEqual(NetworkSessionFailure.None, client.Failure);
                Assert.AreEqual(0, client.Receiver.RejectedPackets, "Fresh keyframe must apply cleanly.");

                yield return WaitFor(
                    () => client.LatestSnapshot is not null &&
                          client.LatestSnapshot.Tick > 0 &&
                          client.Prediction?.HasAuthoritativeBase == true,
                    5f);
                Assert.Greater(client.LatestSnapshot!.Tick, 0, "Rematch snapshots should advance.");
                Assert.IsTrue(client.IsConnected, client.Status);

                // The host can also start a rematch directly.
                ForceMatchOver(host.Simulation!);
                yield return WaitFor(
                    () => host.SessionState == NetworkSessionState.MatchOver &&
                          client.SessionState == NetworkSessionState.MatchOver,
                    8f);
                Assert.AreEqual(NetworkSessionState.MatchOver, host.SessionState, host.Status);
                Assert.AreEqual(NetworkSessionState.MatchOver, client.SessionState, client.Status);

                int seedAfterFirstRematch = host.Seed;
                Assert.IsTrue(host.RequestRematch(), "Host rematch failed.");
                yield return WaitFor(
                    () => host.MatchNumber == 2 &&
                          client.MatchNumber == 2 &&
                          host.SessionState == NetworkSessionState.InMatch &&
                          client.SessionState == NetworkSessionState.InMatch &&
                          client.LatestSnapshot is not null,
                    8f);
                Assert.AreEqual(NetworkSessionState.InMatch, client.SessionState, client.Status);
                Assert.AreNotEqual(seedAfterFirstRematch, host.Seed);
                Assert.AreEqual(host.Seed, client.Seed);
                Assert.IsTrue(client.IsConnected, client.Status);
            }
            finally
            {
                Object.Destroy(clientObject);
                Object.Destroy(hostObject);
            }

            yield return null;
        }

        private static void ForceMatchOver(MatchSimulation simulation)
        {
            // Advance one tick first so the authoritative snapshot tick increases
            // along with IsOver, matching how a real score/timer finish happens.
            simulation.Tick(System.Array.Empty<InputCommand>());
            MethodInfo finish = typeof(TdmMatch).GetMethod(
                "FinishWithLeader",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(finish, "TdmMatch.FinishWithLeader should exist.");
            finish!.Invoke(simulation.Match, null);
            Assert.IsTrue(simulation.IsOver, "Forced match over state should be observable.");
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, float timeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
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

        private static NetworkBootRequest CreateRequest(
            string mode,
            int tcpPort,
            int discoveryPort,
            bool ffaMode = false,
            int maxPlayers = 4)
        {
            NetworkConfigData config = ContentCatalog.LoadNetwork();
            config.Mode = mode;
            config.SessionName = "chaos-lan-test-" + tcpPort;
            config.MaxPlayers = maxPlayers;
            config.LanHost = mode == "lanclient" ? "127.0.0.1" : string.Empty;
            config.LanPort = tcpPort;
            config.LanDiscoveryPort = discoveryPort;
            config.GameMode = ffaMode ? "mode.ffa" : "mode.tdm";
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
