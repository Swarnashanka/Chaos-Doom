#nullable enable

namespace ChaosDoom.Core.Content
{
    /// <summary>
    /// Runtime network configuration shared by the client and dedicated server.
    /// The Fusion App ID is a public application identifier, not a secret: it is
    /// embedded in every client build. Keep credentials out of this file.
    /// </summary>
    public sealed class NetworkConfigData
    {
        public string AppIdFusion { get; set; } = string.Empty;
        public string PlayFabTitleId { get; set; } = string.Empty;
        public string AppVersion { get; set; } = "0.1.0";
        public string FixedRegion { get; set; } = string.Empty;
        public int TickRate { get; set; } = 30;

        /// <summary>
        /// <c>offline</c> runs the local bot match; <c>host</c> starts a Fusion
        /// session and simulates; <c>server</c>/<c>dedicated</c> starts a headless
        /// authoritative session with no local player; <c>client</c> joins a
        /// session and renders the authoritative snapshots. Command-line switches
        /// can override it.
        /// </summary>
        public string Mode { get; set; } = "offline";

        public string SessionName { get; set; } = "chaos-doom-dev";
        public int MaxPlayers { get; set; } = 8;

        /// <summary>
        /// Resolves an optional command-line override into one of the four
        /// supported roles. <c>dedicated</c> is normalised to <c>server</c>, and
        /// anything unknown falls back to <c>offline</c> so a typo starts a
        /// playable match instead of failing to boot.
        /// </summary>
        public string ResolveMode(string? overrideMode)
        {
            string mode = (string.IsNullOrWhiteSpace(overrideMode) ? Mode : overrideMode)
                ?.Trim()
                .ToLowerInvariant() ?? "offline";

            switch (mode)
            {
                case "host":
                case "server":
                case "client":
                case "offline":
                    return mode;
                case "dedicated":
                    return "server";
                default:
                    return "offline";
            }
        }
    }
}
