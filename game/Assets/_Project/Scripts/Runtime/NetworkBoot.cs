#nullable enable
using System;
using ChaosDoom.Core.Content;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Everything the networked bootstrap needs after the content catalogs have
    /// been prepared. Passed through <see cref="NetworkBoot.StartNetworked"/> so
    /// <c>ChaosDoom.Runtime</c> never has to reference the Fusion assembly.
    /// </summary>
    public sealed class NetworkBootRequest
    {
        public NetworkConfigData Config { get; set; } = new NetworkConfigData();
        public HeroCatalogData Heroes { get; set; } = new HeroCatalogData();
        public WeaponCatalogData Weapons { get; set; } = new WeaponCatalogData();
        public AbilityCatalogData Abilities { get; set; } = new AbilityCatalogData();
        public int Seed { get; set; }
    }

    /// <summary>
    /// Handoff point between the engine-independent match bootstrap and the
    /// optional netcode assembly. The Fusion adapter fills
    /// <see cref="StartNetworked"/> at runtime; when the SDK is absent, the
    /// bootstrap falls back to an offline match instead of failing to load.
    /// </summary>
    public static class NetworkBoot
    {
        public static Func<NetworkBootRequest, bool>? StartNetworked { get; set; }

        /// <summary>
        /// Tears down the active networked session, if any. The Fusion adapter
        /// fills this at runtime so <c>ChaosDoom.Runtime</c> can stop a LAN or
        /// online match without referencing the netcode assembly.
        /// </summary>
        public static Action? StopNetworked { get; set; }

        public static bool IsAvailable => StartNetworked is not null;
    }
}
