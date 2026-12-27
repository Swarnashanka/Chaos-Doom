#nullable enable
using System;
using System.Collections.Generic;
using ChaosDoom.Core.Networking;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Optional bridge from the engine-independent menu to the hotspot/LAN UDP
    /// discovery probe. <c>ChaosDoom.Networking</c> fills these delegates at
    /// runtime; WebGL excludes that assembly, so the menu treats discovery as
    /// unavailable there instead of referencing socket code from Runtime.
    /// </summary>
    public static class LanDiscoveryBridge
    {
        public static Action? Start { get; set; }
        public static Action? Stop { get; set; }
        public static Func<IReadOnlyList<LanDiscoveredHost>>? Discovered { get; set; }

        public static bool IsAvailable => Start is not null && Discovered is not null;

        public static void Reset()
        {
            Start = null;
            Stop = null;
            Discovered = null;
        }
    }
}
