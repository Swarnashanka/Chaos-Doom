using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;
using UnityEditor.Android;
using UnityEngine;

namespace ChaosDoom.Editor
{
    /// <summary>
    /// Adds the Wi-Fi multicast/state permissions required by the hotspot LAN
    /// discovery socket (Android WifiManager.MulticastLock) to the generated
    /// Gradle manifests, and applies release privacy defaults to the
    /// application element (no cloud/adb backup, no cleartext HTTP traffic).
    /// INTERNET and ACCESS_NETWORK_STATE already come from the default player
    /// manifest, so only these extra permissions are injected. Works for export
    /// and direct APK/AAB builds without maintaining a full custom
    /// AndroidManifest.xml tied to one Unity activity template.
    /// </summary>
    public sealed class AndroidLanManifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 0;

        private static readonly string[] RequiredPermissions =
        {
            "android.permission.ACCESS_WIFI_STATE",
            "android.permission.CHANGE_WIFI_MULTICAST_STATE"
        };

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            try
            {
                string root = FindGradleRoot(path);
                var candidates = new List<string>
                {
                    Path.Combine(root, "unityLibrary", "src", "main", "AndroidManifest.xml"),
                    Path.Combine(root, "launcher", "src", "main", "AndroidManifest.xml"),
                    Path.Combine(root, "src", "main", "AndroidManifest.xml"),
                    Path.Combine(path, "src", "main", "AndroidManifest.xml")
                };

                int patched = 0;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string manifestPath in candidates)
                {
                    string fullPath = Path.GetFullPath(manifestPath);
                    if (!seen.Add(fullPath) || !File.Exists(fullPath)) continue;
                    if (PatchManifest(fullPath)) patched++;
                }

                Debug.Log($"[ChaosDoom] Android LAN manifest permissions/privacy checked/patched: {patched} manifest(s) under {root}");
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ChaosDoom] Could not patch Android LAN manifest permissions/privacy: {exception.Message}");
            }
        }

        private static string FindGradleRoot(string path)
        {
            string trimmed = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string name = Path.GetFileName(trimmed);
            if (string.Equals(name, "unityLibrary", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "launcher", StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetDirectoryName(trimmed) ?? trimmed;
            }

            return trimmed;
        }

        private static bool PatchManifest(string manifestPath)
        {
            XDocument document = XDocument.Load(manifestPath, LoadOptions.PreserveWhitespace);
            XElement? manifest = document.Root;
            if (manifest is null || manifest.Name.LocalName != "manifest") return false;

            XNamespace android = "http://schemas.android.com/apk/res/android";
            var existing = new HashSet<string>(StringComparer.Ordinal);
            foreach (XElement element in manifest.Elements("uses-permission"))
            {
                string? name = element.Attribute(android + "name")?.Value;
                if (!string.IsNullOrEmpty(name)) existing.Add(name);
            }

            bool changed = false;
            foreach (string permission in RequiredPermissions)
            {
                if (!existing.Add(permission)) continue;
                manifest.Add(new XElement(
                    "uses-permission",
                    new XAttribute(android + "name", permission)));
                changed = true;
            }

            XElement? application = manifest.Element("application");
            if (application is not null)
            {
                changed |= SetAndroidAttribute(application, android + "allowBackup", "false");
                changed |= SetAndroidAttribute(
                    application, android + "usesCleartextTraffic", "false");
            }

            if (!changed) return false;
            document.Save(manifestPath);
            Debug.Log($"[ChaosDoom] Updated Android manifest {manifestPath}");
            return true;
        }

        private static bool SetAndroidAttribute(XElement element, XName name, string value)
        {
            XAttribute? attribute = element.Attribute(name);
            if (attribute is not null &&
                string.Equals(attribute.Value, value, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            element.SetAttributeValue(name, value);
            Debug.Log(
                $"[ChaosDoom] Set {name.LocalName}={value} on <{element.Name.LocalName}>");
            return true;
        }
    }
}
