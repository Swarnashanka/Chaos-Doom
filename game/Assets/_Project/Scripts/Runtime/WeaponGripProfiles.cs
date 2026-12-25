#nullable enable
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Which right-hand bone frame a hero prefab uses. Human_Base and the
    /// generic dummy share the default frame; each rigged prototype hero gets
    /// its own solved wrist-to-palm offset and aim rotation.
    ///
    /// Every catalog primary resolves to its own baked prototype prefab on the
    /// shared convention (muzzle -X, top rail +Z, palm at the origin, already
    /// real-world sized); the M1 Tap sidearm uses its own lightweight
    /// procedural pistol. The grip profile only selects the prefab and the
    /// hand frame, so the same solved grip serves every authored weapon.
    /// </summary>
    public enum HeroGripRig
    {
        Human = 0,
        Rook = 1,
        Kestrel = 2,
        Wisp = 3,
        Lumen = 4,
    }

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
        public const string LobberResource = "Weapons/Lobber";
        public const string PocketStormResource = "Weapons/Pocket_Storm";
        public const string DoubleTroubleResource = "Weapons/Double_Trouble";
        public const string LonglookResource = "Weapons/Longlook";
        public const string NaildriverResource = "Weapons/Naildriver";
        public const string WhisperResource = "Weapons/Whisper";
        public const string PulsebowResource = "Weapons/Pulsebow";
        public const string RicochetResource = "Weapons/Ricochet";
        public const string NeedlerResource = "Weapons/Needler";
        public const string ArcCoilResource = "Weapons/Arc_Coil";
        public const string BoomtubeResource = "Weapons/Boomtube";
        public const string M1TapId = "weapon.m1_tap";

        /// <summary>
        /// Solved right-hand grip against Pistol_Idle_Loop for the prototype
        /// weapon meshes, which all share the convention: muzzle along local -X,
        /// top rail along local +Z, pistol-grip palm point at the origin. The
        /// hand offset puts that palm point in the right glove; the rotation
        /// aligns muzzle with character forward and the top rail with character
        /// up.
        /// </summary>
        public static readonly Vector3 HumanHandPosition = new(0.005f, 0.0f, -0.09f);
        public static readonly Vector3 HumanHandEuler = new(284.1f, 159.0f, 114.0f);

        /// <summary>
        /// Rook's hand bone frame differs from Human_Base, so the hero rig
        /// resolves its own wrist-to-palm offset. Both authored hero weapons
        /// share the muzzle -X / palm-origin convention, so the same solved
        /// grip works for the VK-7 and Lobber.
        /// </summary>
        public static readonly Vector3 RookHandPosition = new(0f, 0.13f, 0.02f);
        public static readonly Vector3 RookHandEuler = new(352.73f, 177.21f, 285.24f);

        /// <summary>
        /// Kestrel's hand bone frame differs again from both Human_Base and
        /// Rook, so her rig resolves its own wrist-to-palm offset and aim
        /// rotation. The Euler is the frame that aligns the shared weapon
        /// convention (muzzle -X, top rail +Z) with character forward/up in
        /// the Pistol_Idle_Loop aim pose; the position puts the palm point in
        /// her glove. Verified with the Kestrel preview sheet.
        /// </summary>
        public static readonly Vector3 KestrelHandPosition = new(0f, 0.13f, 0.02f);
        public static readonly Vector3 KestrelHandEuler = new(347.61f, 210.17f, 282.00f);

        /// <summary>
        /// Wisp's hand bone frame differs again from Human_Base, Rook and
        /// Kestrel, so her rig resolves its own wrist-to-palm offset and aim
        /// rotation. Verified with the Wisp preview sheet.
        /// </summary>
        public static readonly Vector3 WispHandPosition = new(0f, 0.13f, 0.02f);
        public static readonly Vector3 WispHandEuler = new(346.88f, 246.48f, 274.90f);

        /// <summary>
        /// Lumen's hand bone frame differs again from Human_Base, Rook,
        /// Kestrel and Wisp, so her rig resolves its own wrist-to-palm offset
        /// and aim rotation. Verified with the Lumen preview sheet.
        /// </summary>
        public static readonly Vector3 LumenHandPosition = new(0f, 0.13f, 0.02f);
        public static readonly Vector3 LumenHandEuler = new(343.72f, 254.53f, 282.40f);

        // Kept as the older Human_Base profile aliases for any callers that
        // still read the defaults directly.
        public static readonly Vector3 DefaultHandPosition = HumanHandPosition;
        public static readonly Vector3 DefaultHandEuler = HumanHandEuler;
        public static readonly Vector3 DefaultScale = Vector3.one;

        private static readonly WeaponGripProfile DefaultProfile = new(
            Vk7Resource, HumanHandPosition, HumanHandEuler, DefaultScale);

        // One profile per catalog weapon. Every prototype primary is exported
        // at real-world size, so all of them mount at unit scale; the catalog
        // id only picks which prefab to load.
        private static readonly WeaponGripProfile Vk7 = new(
            Vk7Resource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile Lobber = new(
            LobberResource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile PocketStorm = new(
            PocketStormResource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile DoubleTrouble = new(
            DoubleTroubleResource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile Longlook = new(
            LonglookResource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile Naildriver = new(
            NaildriverResource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile Whisper = new(
            WhisperResource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile Pulsebow = new(
            PulsebowResource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile Ricochet = new(
            RicochetResource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile Needler = new(
            NeedlerResource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile ArcCoil = new(
            ArcCoilResource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile Boomtube = new(
            BoomtubeResource, HumanHandPosition, HumanHandEuler, DefaultScale);

        private static readonly WeaponGripProfile M1Tap = new(
            string.Empty,
            new Vector3(0.022f, 0.170f, 0.036f),
            new Vector3(352.0f, 270.0f, 11.0f),
            new Vector3(1.00f, 1.00f, 1.00f),
            proceduralSidearm: true);

        public static WeaponGripProfile Default => DefaultProfile;

        public static WeaponGripProfile Resolve(string? weaponId, HeroGripRig rig = HeroGripRig.Human)
        {
            WeaponGripProfile profile = weaponId switch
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

            if (profile.ProceduralSidearm || rig == HeroGripRig.Human) return profile;
            return rig switch
            {
                HeroGripRig.Rook => new WeaponGripProfile(
                    profile.ResourcePath, RookHandPosition, RookHandEuler, profile.Scale),
                HeroGripRig.Kestrel => new WeaponGripProfile(
                    profile.ResourcePath, KestrelHandPosition, KestrelHandEuler, profile.Scale),
                HeroGripRig.Wisp => new WeaponGripProfile(
                    profile.ResourcePath, WispHandPosition, WispHandEuler, profile.Scale),
                HeroGripRig.Lumen => new WeaponGripProfile(
                    profile.ResourcePath, LumenHandPosition, LumenHandEuler, profile.Scale),
                _ => profile,
            };
        }
    }
}
