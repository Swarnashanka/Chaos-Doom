#nullable enable
namespace ChaosDoom.Core.Simulation
{
    /// <summary>
    /// The two firearm slots every combatant carries (GDD 02 §3.1). Melee is
    /// always available on its own input and never occupies a firearm slot.
    /// </summary>
    public enum WeaponSlot
    {
        Primary = 0,
        Sidearm = 1
    }

    /// <summary>
    /// Fallback builders for universal gear. The live values ship in
    /// <c>weapons.json</c>; these constants keep hand-built test combatants and
    /// catalog-less harnesses playable, and a content test asserts the JSON row
    /// matches the same stats.
    /// </summary>
    public static class WeaponDefaults
    {
        public const string M1TapId = "weapon.m1_tap";

        /// <summary>M1 Tap pistol (GDD 02 §5.1): the universal sidearm.</summary>
        public static WeaponState M1Tap()
        {
            return new WeaponState(
                weaponId: M1TapId,
                displayName: "M1 Tap",
                damage: 22f,
                pellets: 1,
                headshotMultiplier: 1.6f,
                rangeOptimal: 20f,
                rangeMax: 35f,
                falloffMin: 0.6f,
                roundsPerMinute: 300f,
                magazineSize: 12,
                reloadSeconds: 1.2f,
                spreadDegrees: 0.5f,
                moveSpeedMultiplier: 1f);
        }
    }
}
