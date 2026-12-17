using ChaosDoom.Core.Content;
using UnityEngine;

namespace ChaosDoom.Data
{
    /// <summary>
    /// Map metadata. The playable scene is loaded additively through
    /// Addressables; this asset never holds hard scene references.
    /// </summary>
    [CreateAssetMenu(menuName = "Chaos Doom/Map", fileName = "Map")]
    public sealed class MapDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string contentId = "map.rift_yard";
        public string displayName = "Riftyard";
        [TextArea(2, 4)] public string theme;
        [Tooltip("Addressables address of the additive map scene.")]
        public string sceneAddress = "Maps/Riftyard";

        [Header("Layout")]
        public Vector3 sizeMeters = new(85f, 40f, 85f);
        [Range(1, 5)] public int lanes = 3;
        [Range(0, 6)] public int verticalRoutes = 2;
        [Range(0, 6)] public int wallClimbRoutes = 1;
        public string[] hazards = { "crusher", "magnet_crane", "void" };

        [Header("Modes")]
        public GameModeId[] supportedModes =
        {
            GameModeId.TeamDeathmatch,
            GameModeId.FreeForAll,
            GameModeId.CaptureTheFlag,
            GameModeId.Chaos,
            GameModeId.KingOfTheHill
        };

        [Header("Spawning")]
        [Min(1)] public int teamASpawns = 4;
        [Min(1)] public int teamBSpawns = 4;
        [Min(1)] public int freeForAllSpawns = 8;

        [Header("Performance Budget")]
        [Min(1)] public int maxVisibleTriangles = 90_000;
        [Min(1)] public int maxDrawCalls = 120;

        public bool Supports(GameModeId mode) => System.Array.IndexOf(supportedModes, mode) >= 0;
    }
}
