#nullable enable
using System;
using System.Reflection;
using ChaosDoom.Core.Content;
using ChaosDoom.Runtime;
using UnityEditor;
using UnityEngine;

namespace ChaosDoom.Editor
{
    /// <summary>
    /// Applies the project's network settings to Fusion's PhotonAppSettings asset.
    /// Fusion's SDK is imported as a .unitypackage (not a UPM dependency), so this
    /// hook stays reflection-based and compiles before and after the SDK arrives.
    /// On the first domain reload after import it fills an empty App ID; the menu
    /// item forces a rewrite after dashboard changes.
    /// </summary>
    public static class FusionSetup
    {
        private const string SettingsTypeName = "Fusion.Photon.Realtime.PhotonAppSettings";
        private const string DownloadUrl =
            "https://doc.photonengine.com/fusion/current/getting-started/sdk-download";

        [MenuItem("Chaos Doom/Apply Fusion App ID")]
        public static void ApplyFromMenu() => Apply(force: true, logWhenMissing: true);

        [InitializeOnLoadMethod]
        private static void AutoApply()
        {
            // Importing the SDK triggers a domain reload, so this runs again after
            // the Photon types exist. It only fills an empty App ID.
            EditorApplication.delayCall += () => Apply(force: false, logWhenMissing: false);
        }

        private static void Apply(bool force, bool logWhenMissing)
        {
            NetworkConfigData config;
            try
            {
                config = ContentCatalog.LoadNetwork();
            }
            catch (Exception exception)
            {
                if (logWhenMissing)
                {
                    Debug.LogError($"[Chaos Doom] Could not read network.json: {exception.Message}");
                }

                return;
            }

            Type? settingsType = FindSettingsType();
            if (settingsType is null)
            {
                if (logWhenMissing)
                {
                    Debug.Log(
                        "[Chaos Doom] Fusion is not imported yet. Download the Fusion 2.1 SDK, " +
                        "import the .unitypackage, then run Chaos Doom > Apply Fusion App ID. " +
                        $"SDK: {DownloadUrl}");
                }

                return;
            }

            string[] guids = AssetDatabase.FindAssets($"t:{settingsType.Name}");
            if (guids.Length == 0)
            {
                if (logWhenMissing)
                {
                    Debug.LogWarning(
                        "[Chaos Doom] Found the Fusion SDK but no PhotonAppSettings asset. " +
                        "Open Tools > Fusion > Realtime Settings once, then run " +
                        "Chaos Doom > Apply Fusion App ID.");
                }

                return;
            }

            int applied = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                if (asset is null) continue;

                var serialized = new SerializedObject(asset);
                SerializedProperty? appSettings = serialized.FindProperty("AppSettings")
                                                  ?? serialized.FindProperty("appSettings");
                if (appSettings is null)
                {
                    Debug.LogWarning(
                        $"[Chaos Doom] '{path}' has no AppSettings field; Fusion's serialized " +
                        "layout changed. Set the App ID from Tools > Fusion > Realtime Settings.");
                    continue;
                }

                SerializedProperty? appId = appSettings.FindPropertyRelative("AppIdFusion");
                if (appId is null) continue;

                if (!force && !string.IsNullOrEmpty(appId.stringValue)) continue;

                appId.stringValue = config.AppIdFusion;

                SerializedProperty? appVersion = appSettings.FindPropertyRelative("AppVersion");
                if (appVersion is not null && !string.IsNullOrWhiteSpace(config.AppVersion))
                {
                    appVersion.stringValue = config.AppVersion;
                }

                SerializedProperty? region = appSettings.FindPropertyRelative("FixedRegion");
                if (region is not null && !string.IsNullOrWhiteSpace(config.FixedRegion))
                {
                    region.stringValue = config.FixedRegion;
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                applied++;
            }

            if (applied == 0) return;

            AssetDatabase.SaveAssets();
            Debug.Log(
                $"[Chaos Doom] Applied Fusion App ID {config.AppIdFusion} to " +
                $"{applied} PhotonAppSettings asset(s).");
        }

        private static Type? FindSettingsType()
        {
            Type? type = Type.GetType($"{SettingsTypeName}, Fusion.Runtime");
            if (type is not null) return type;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                type = assemblies[i].GetType(SettingsTypeName, throwOnError: false);
                if (type is not null) return type;
            }

            return null;
        }
    }
}
