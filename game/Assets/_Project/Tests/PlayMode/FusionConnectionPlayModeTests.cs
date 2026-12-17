using System;
using System.Collections;
using System.Threading.Tasks;
using ChaosDoom.Core.Content;
using ChaosDoom.Networking;
using ChaosDoom.Runtime;
using Fusion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// Optional live-cloud probe. It is explicit because it needs internet access
    /// and a valid Photon Fusion App ID; the normal PlayMode suite stays offline.
    /// </summary>
    public sealed class FusionConnectionPlayModeTests
    {
        [UnityTest]
        [Explicit("Requires Photon network access and the Fusion App ID in network.json.")]
        public IEnumerator Session_HostAndClientReplicateSnapshots()
        {
            string sessionName = "chaos-doom-e2e-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            var hostObject = new GameObject("Fusion Host Session");
            var clientObject = new GameObject("Fusion Client Session");
            var host = hostObject.AddComponent<FusionMatchSession>();
            var client = clientObject.AddComponent<FusionMatchSession>();

            host.Initialize(CreateRequest("host", sessionName));

            float deadline = Time.realtimeSinceStartup + 40f;
            while (!host.IsConnected && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(host.IsConnected, $"Host did not connect: {host.Status}");

            client.Initialize(CreateRequest("client", sessionName));

            deadline = Time.realtimeSinceStartup + 40f;
            while ((!client.IsConnected || client.LocalCombatantId < 0) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(client.IsConnected, $"Client did not connect: {client.Status}");
            Assert.GreaterOrEqual(client.LocalCombatantId, 0, "Client never received a combatant assignment.");

            yield return new WaitForSeconds(2f);

            Assert.IsNotNull(client.LatestSnapshot, "Client did not receive a snapshot.");
            Assert.Greater(client.Receiver.KeyframesApplied, 0, "Client never applied a keyframe.");
            Assert.Greater(client.Receiver.DeltasApplied, 0, "Client never applied a delta.");
            Assert.Greater(client.LatestSnapshot!.Tick, 0);

            Task clientShutdown = client.Runner!.Shutdown();
            Task hostShutdown = host.Runner!.Shutdown();
            deadline = Time.realtimeSinceStartup + 10f;
            while ((!clientShutdown.IsCompleted || !hostShutdown.IsCompleted) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            UnityEngine.Object.Destroy(clientObject);
            UnityEngine.Object.Destroy(hostObject);
        }

        private static NetworkBootRequest CreateRequest(string mode, string sessionName)
        {
            NetworkConfigData config = ContentCatalog.LoadNetwork();
            config.Mode = mode;
            config.SessionName = sessionName;
            config.MaxPlayers = 8;

            return new NetworkBootRequest
            {
                Config = config,
                Heroes = ContentCatalog.LoadHeroes(),
                Weapons = ContentCatalog.LoadWeapons(),
                Abilities = ContentCatalog.LoadAbilities(),
                Seed = 20261208
            };
        }

        [UnityTest]
        [Explicit("Requires Photon network access and the Fusion App ID in network.json.")]
        public IEnumerator Session_HostRunsAuthoritativeSimulation()
        {
            var host = new GameObject("Fusion Session Test");
            NetworkConfigData config = ContentCatalog.LoadNetwork();
            config.Mode = "host";
            config.SessionName = "chaos-doom-session-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            config.MaxPlayers = 8;

            var request = new NetworkBootRequest
            {
                Config = config,
                Heroes = ContentCatalog.LoadHeroes(),
                Weapons = ContentCatalog.LoadWeapons(),
                Abilities = ContentCatalog.LoadAbilities(),
                Seed = 20261208
            };

            var session = host.AddComponent<FusionMatchSession>();
            session.Initialize(request);

            float deadline = Time.realtimeSinceStartup + 40f;
            while (!session.IsConnected && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(session.IsConnected, $"Fusion session did not connect: {session.Status}");
            Assert.IsNotNull(session.Simulation);
            Assert.AreEqual(MatchNetworkRole.Host, session.Role);

            yield return new WaitForSeconds(2f);

            Assert.Greater(session.Simulation!.TickCount, 0, "The host simulation did not tick.");
            Assert.Greater(session.SnapshotsCaptured, 0, "The host did not capture snapshots.");

            Task shutdown = session.Runner!.Shutdown();
            deadline = Time.realtimeSinceStartup + 10f;
            while (!shutdown.IsCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            UnityEngine.Object.Destroy(host);
        }

        [UnityTest]
        [Explicit("Requires Photon network access and the Fusion App ID in network.json.")]
        public IEnumerator Fusion_HostStartsAndShutsDown()
        {
            var host = new GameObject("Fusion Smoke Test");
            var runner = host.AddComponent<NetworkRunner>();
            runner.ProvideInput = true;

            string session = "chaos-doom-smoke-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            Task<StartGameResult> start = runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Host,
                SessionName = session,
                PlayerCount = 8
            });

            float deadline = Time.realtimeSinceStartup + 30f;
            while (!start.IsCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(start.IsCompleted, "Fusion StartGame timed out.");
            if (start.IsFaulted)
            {
                Assert.Fail(start.Exception?.ToString() ?? "Fusion StartGame faulted.");
            }

            Assert.IsTrue(start.Result.Ok, $"Fusion host failed: {start.Result.ShutdownReason}");

            Task shutdown = runner.Shutdown();
            deadline = Time.realtimeSinceStartup + 10f;
            while (!shutdown.IsCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            UnityEngine.Object.Destroy(host);
        }
    }
}
