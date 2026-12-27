#nullable enable
using System;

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
        /// Fusion session and renders the authoritative snapshots; <c>lanhost</c>
        /// and <c>lanclient</c> use the direct TCP hotspot/LAN transport with no
        /// internet or cloud service. Command-line switches can override it.
        /// </summary>
        public string Mode { get; set; } = "offline";

        public string SessionName { get; set; } = "chaos-doom-dev";
        public int MaxPlayers { get; set; } = 16;

        /// <summary>Local TCP port used by the <c>lanhost</c>/<c>lanclient</c> transport.</summary>
        public int LanPort { get; set; } = 47800;

        /// <summary>UDP port a LAN host listens on for hotspot/LAN discovery probes.</summary>
        public int LanDiscoveryPort { get; set; } = 47801;

        /// <summary>
        /// Host address entered in the LAN menu for <c>lanclient</c>. Accepts
        /// <c>host</c> or <c>host:port</c>; empty means the host was not supplied.
        /// </summary>
        public string LanHost { get; set; } = string.Empty;

        /// <summary>
        /// Selected game mode id (`mode.tdm`, `mode.ffa`, ...). The legacy short
        /// form (`tdm`, `ffa`) is accepted and normalised by
        /// <see cref="NormalizeGameMode"/>.
        /// </summary>
        public string GameMode { get; set; } = "mode.tdm";

        /// <summary>Match timer in seconds (60-600 from the menu).</summary>
        public float DurationSeconds { get; set; } = 300f;

        /// <summary>Kill limit; 0 means the winner is the leader when time expires.</summary>
        public int ScoreLimit { get; set; }

        /// <summary>Hero id selected by the local player (from `heroes.json`).</summary>
        public string Hero { get; set; } = "hero.rook";

        public bool IsFreeForAll => string.Equals(NormalizeGameMode(GameMode), "mode.ffa", StringComparison.Ordinal);

        /// <summary>Normalises a mode id to the catalog's `mode.`-prefixed form.</summary>
        public static string NormalizeGameMode(string? mode)
        {
            string value = (mode ?? string.Empty).Trim().ToLowerInvariant();
            if (value.Length == 0) return "mode.tdm";
            return value.StartsWith("mode.", StringComparison.Ordinal) ? value : "mode." + value;
        }

        /// <summary>
        /// Resolves an optional command-line override into one of the supported
        /// roles. <c>dedicated</c> is normalised to <c>server</c>, and anything
        /// unknown falls back to <c>offline</c> so a typo starts a playable
        /// match instead of failing to boot.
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
                case "lanhost":
                case "lanclient":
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
