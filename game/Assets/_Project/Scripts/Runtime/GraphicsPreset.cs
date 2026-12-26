#nullable enable
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Graphics quality presets for different devices.
    /// </summary>
    public enum GraphicsPreset
    {
        /// <summary>Low quality for older phones.</summary>
        Low,

        /// <summary>Medium quality for most devices (default).</summary>
        Medium,

        /// <summary>High quality for desktops and recent flagships.</summary>
        High
    }
}