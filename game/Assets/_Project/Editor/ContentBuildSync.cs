using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChaosDoom.Editor
{
    /// <summary>
    /// Copies the authoring catalogs into StreamingAssets so player builds can
    /// read them at runtime. The editor itself reads straight from
    /// <c>Assets/_Project/Data</c>, so this only runs for a build or when the
    /// menu item is used explicitly.
    /// </summary>
    public sealed class ContentBuildSync : IPreprocessBuildWithReport
    {
        private static readonly string[] Catalogs =
        {
            "heroes.json",
            "weapons.json",
            "abilities.json",
            "maps.json",
            "modes.json",
            "ranks.json",
            "network.json"
        };

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) => Sync();

        [MenuItem("Chaos Doom/Sync Content to StreamingAssets")]
        public static void Sync()
        {
            string sourceDirectory = Path.Combine(Application.dataPath, "_Project", "Data");
            string destinationDirectory = Path.Combine(Application.streamingAssetsPath, "Data");
            Directory.CreateDirectory(destinationDirectory);

            foreach (string catalog in Catalogs)
            {
                string source = Path.Combine(sourceDirectory, catalog);
                if (!File.Exists(source))
                {
                    Debug.LogWarning($"[Chaos Doom] Missing content catalog: {source}");
                    continue;
                }

                string destination = Path.Combine(destinationDirectory, catalog);
                File.Copy(source, destination, overwrite: true);
            }

            AssetDatabase.Refresh();
            Debug.Log($"[Chaos Doom] Synced {Catalogs.Length} catalogs to {destinationDirectory}");
        }
    }
}
