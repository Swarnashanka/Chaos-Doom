#nullable enable
using ChaosDoom.Runtime;
using UnityEngine;

namespace ChaosDoom.Networking
{
    /// <summary>
    /// Registers the Fusion session with the engine-independent bootstrap. This
    /// keeps <c>ChaosDoom.Runtime</c> free of a Fusion reference and lets the game
    /// fall back to offline play when the SDK is missing.
    /// </summary>
    internal static class FusionNetworkBootstrap
    {
        // Runs before the scene loads so MatchBootstrap's command-line/network.json
        // auto-start path sees the network delegates on the very first frame.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            NetworkBoot.StartNetworked = StartSession;
            NetworkBoot.StopNetworked = StopSession;
            LanDiscoveryBridge.Start = LanDiscoveryClient.Start;
            LanDiscoveryBridge.Stop = LanDiscoveryClient.Stop;
            LanDiscoveryBridge.Discovered = LanDiscoveryClient.Discovered;
        }

        private static bool StartSession(NetworkBootRequest request)
        {
            if (Object.FindAnyObjectByType<FusionMatchSession>() is not null) return true;

            var host = new GameObject("Chaos Doom Network Session");
            var session = host.AddComponent<FusionMatchSession>();
            session.Initialize(request);
            // LAN startup failures are surfaced by the session's own recovery
            // overlay (retry / edit IP / leave), so the session object stays alive
            // instead of silently dropping to an offline match.
            return true;
        }

        private static void StopSession()
        {
            foreach (FusionMatchSession session in
                     Object.FindObjectsByType<FusionMatchSession>(FindObjectsSortMode.None))
            {
                if (session != null) session.Shutdown();
            }
        }
    }
}
