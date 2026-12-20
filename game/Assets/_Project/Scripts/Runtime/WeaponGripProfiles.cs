#nullable enable
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// How a held weapon sits in the right-hand socket. One profile exists per
    /// catalog weapon id so the animation layer can present the whole roster on
    /// the shared humanoid without per-weapon prefabs. Primaries currently share
    /// the VK-7 placeholder mesh scaled and gripped per silhouette; the M1 Tap
    /// sidearm uses its own lightweight procedural pistol.
    /// </summary>
    public readonly struct WeaponGripProfile
    {
        /// <summary>Resources path (no extension). Empty selects the procedural model.</summary>
        public string ResourcePath { get; }

        public Vector3 HandPosition { get; }
        public Vector3 HandEuler { get; }
        public Vector3 Scale { get; }
        public bool ProceduralSidearm { get; }

        public WeaponGripProfile(
            string resourcePath,
            Vector3 handPosition,
            Vector3 handEuler,
            Vector3 scale,
            bool proceduralSidearm = false)
        {
            ResourcePath = resourcePath;
            HandPosition = handPosition;
            HandEuler = handEuler;
            Scale = scale;
            ProceduralSidearm = proceduralSidearm;
        }
    }

    public static class WeaponGripProfiles
    {
        public const string Vk7Resource = "Weapons/VK7_Chatter";
        public const string M1TapId = "weapon.m1_tap";

        /// <summary>
        /// Solved right-hand grip for the VK-7 rifle against Pistol_Idle_Loop:
        /// the gun's muzzle (model -X) points along the character's forward axis
        /// and its pistol grip sits at the hand bone origin.
        /// </summary>
        public static readonly Vector3 DefaultHandPosition = new(0.019f, 0.180f, 0.029f);
        public static readonly Vector3 DefaultHandEuler = new(354.3f, 272.3f, 12.9f);
        public static readonly Vector3 DefaultScale = Vector3.one;

        private static readonly WeaponGripProfile DefaultProfile = new(
            Vk7Resource, DefaultHandPosition, DefaultHandEuler, DefaultScale);

        // Per-weapon silhouette tuning keyed by catalog id. Scale X stretches
        // along the barrel (muzzle is -X); Y/Z thicken the body.
        private static readonly WeaponGripProfile Vk7 = new(
            Vk7Resource,
            new Vector3(0.019f, 0.180f, 0.029f),
            new Vector3(354.3f, 272.3f, 12.9f),
            new Vector3(1.00f, 1.00f, 1.00f));

        private static readonly WeaponGripProfile PocketStorm = new(
            Vk7Resource,
            new Vector3(0.020f, 0.172f, 0.026f),
            new Vector3(352.5f, 271.5f, 13.5f),
            new Vector3(0.82f, 0.90f, 0.88f));

        private static readonly WeaponGripProfile DoubleTrouble = new(
            Vk7Resource,
            new Vector3(0.020f, 0.182f, 0.030f),
            new Vector3(354.0f, 272.0f, 11.5f),
            new Vector3(1.06f, 1.12f, 1.08f));

        private static readonly WeaponGripProfile Longlook = new(
            Vk7Resource,
            new Vector3(0.019f, 0.184f, 0.030f),
            new Vector3(354.5f, 272.5f, 12.0f),
            new Vector3(1.18f, 0.92f, 0.92f));

        private static readonly WeaponGripProfile Naildriver = new(
            Vk7Resource,
            new Vector3(0.019f, 0.182f, 0.030f),
            new Vector3(354.0f, 272.3f, 12.0f),
            new Vector3(1.12f, 1.12f, 1.10f));

        private static readonly WeaponGripProfile Whisper = new(
            Vk7Resource,
            new Vector3(0.019f, 0.186f, 0.032f),
            new Vector3(354.8f, 272.6f, 12.4f),
            new Vector3(1.30f, 0.88f, 0.88f));

        private static readonly WeaponGripProfile Pulsebow = new(
            Vk7Resource,
            new Vector3(0.019f, 0.180f, 0.030f),
            new Vector3(354.3f, 272.3f, 12.9f),
            new Vector3(1.08f, 0.95f, 0.95f));

        private static readonly WeaponGripProfile Ricochet = new(
            Vk7Resource,
            new Vector3(0.020f, 0.178f, 0.030f),
            new Vector3(354.0f, 272.0f, 13.2f),
            new Vector3(1.00f, 1.10f, 1.10f));

        private static readonly WeaponGripProfile Needler = new(
            Vk7Resource,
            new Vector3(0.020f, 0.175f, 0.028f),
            new Vector3(353.0f, 271.8f, 13.0f),
            new Vector3(0.90f, 1.05f, 1.02f));

        private static readonly WeaponGripProfile ArcCoil = new(
            Vk7Resource,
            new Vector3(0.019f, 0.184f, 0.030f),
            new Vector3(354.5f, 272.5f, 12.5f),
            new Vector3(1.10f, 1.05f, 1.02f));

        private static readonly WeaponGripProfile Boomtube = new(
            Vk7Resource,
            new Vector3(0.022f, 0.195f, 0.032f),
            new Vector3(354.0f, 272.0f, 11.0f),
            new Vector3(1.05f, 1.38f, 1.32f));

        private static readonly WeaponGripProfile Lobber = new(
            Vk7Resource,
            new Vector3(0.022f, 0.190f, 0.032f),
            new Vector3(354.0f, 272.0f, 11.5f),
            new Vector3(1.00f, 1.28f, 1.24f));

        private static readonly WeaponGripProfile M1Tap = new(
            string.Empty,
            new Vector3(0.022f, 0.170f, 0.036f),
            new Vector3(352.0f, 270.0f, 11.0f),
            new Vector3(1.00f, 1.00f, 1.00f),
            proceduralSidearm: true);

        public static WeaponGripProfile Default => DefaultProfile;

        public static WeaponGripProfile Resolve(string? weaponId)
        {
            return weaponId switch
            {
                "weapon.vk7_chatter" => Vk7,
                "weapon.pocket_storm" => PocketStorm,
                "weapon.double_trouble" => DoubleTrouble,
                "weapon.longlook" => Longlook,
                "weapon.naildriver" => Naildriver,
                "weapon.whisper" => Whisper,
                "weapon.pulsebow" => Pulsebow,
                "weapon.ricochet" => Ricochet,
                "weapon.needler" => Needler,
                "weapon.arc_coil" => ArcCoil,
                "weapon.boomtube" => Boomtube,
                "weapon.lobber" => Lobber,
                "weapon.m1_tap" => M1Tap,
                _ => DefaultProfile
            };
        }
    }
}
