#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ChaosDoom.Core.Content;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Loads the shipped JSON catalogs. In the editor the source of truth is
    /// <c>Assets/_Project/Data</c>; player builds read the copy synced into
    /// StreamingAssets by the build preprocessor.
    ///
    /// Platforms that package StreamingAssets inside an archive (Android, WebGL)
    /// cannot use <see cref="File"/> on that path. Call <see cref="Prepare"/> as a
    /// coroutine once at boot; it fetches the catalogs with
    /// <see cref="UnityWebRequest"/> and keeps their text in memory, after which
    /// the synchronous <see cref="Load{T}"/> API works everywhere.
    /// Desktop and the editor read StreamingAssets directly and skip the fetch.
    /// </summary>
    public static class ContentCatalog
    {
        /// <summary>Every catalog synced into StreamingAssets/Data.</summary>
        public static readonly string[] CatalogFiles =
        {
            "heroes.json",
            "weapons.json",
            "abilities.json",
            "maps.json",
            "modes.json",
            "ranks.json",
            "network.json"
        };

        private static readonly JsonSerializerSettings Settings = new()
        {
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Ignore
        };

        private static readonly Dictionary<string, string> MemoryFiles = new(StringComparer.OrdinalIgnoreCase);
        private static bool _prepared;

        /// <summary>
        /// True when StreamingAssets is a URL/archive path rather than a real
        /// directory (Android, WebGL). Desktop and the editor return false.
        /// </summary>
        public static bool NeedsDownload =>
            Application.platform == RuntimePlatform.WebGLPlayer ||
            Application.platform == RuntimePlatform.Android ||
            Application.streamingAssetsPath.IndexOf("://", StringComparison.Ordinal) >= 0;

        public static HeroCatalogData LoadHeroes() => Load<HeroCatalogData>("heroes.json");
        public static WeaponCatalogData LoadWeapons() => Load<WeaponCatalogData>("weapons.json");
        public static AbilityCatalogData LoadAbilities() => Load<AbilityCatalogData>("abilities.json");
        public static NetworkConfigData LoadNetwork() => Load<NetworkConfigData>("network.json");

        public static T Load<T>(string fileName) where T : class
        {
            if (!MemoryFiles.TryGetValue(fileName, out string? text))
            {
                string path = ResolvePath(fileName);
                if (!File.Exists(path))
                {
                    string hint = NeedsDownload && !_prepared
                        ? " Call ContentCatalog.Prepare() (coroutine) before loading on this platform."
                        : string.Empty;
                    throw new FileNotFoundException(
                        $"Content catalog '{fileName}' was not found. Expected at {path}.{hint}", path);
                }

                text = File.ReadAllText(path);
            }

            T? value = JsonConvert.DeserializeObject<T>(text, Settings);
            return value ?? throw new InvalidOperationException($"Could not parse content catalog '{fileName}'.");
        }

        /// <summary>
        /// Loads the catalogs into memory on platforms where StreamingAssets is
        /// archived or served over HTTP. Safe to call on every platform; it is a
        /// no-op when files are readable directly.
        /// </summary>
        /// <param name="onError">Receives a message if a catalog cannot be fetched.</param>
        public static IEnumerator Prepare(Action<string>? onError = null)
        {
            if (_prepared) yield break;

            if (!NeedsDownload)
            {
                _prepared = true;
                yield break;
            }

            string baseUrl = Application.streamingAssetsPath.TrimEnd('/');
            foreach (string file in CatalogFiles)
            {
                string url = $"{baseUrl}/Data/{file}";
                using UnityWebRequest request = UnityWebRequest.Get(url);
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError?.Invoke(
                        $"Could not read content catalog '{file}' from StreamingAssets: {request.error}");
                    yield break;
                }

                MemoryFiles[file] = request.downloadHandler.text;
            }

            _prepared = true;
        }

        public static string ResolvePath(string fileName)
        {
#if UNITY_EDITOR
            string editorPath = Path.Combine(Application.dataPath, "_Project", "Data", fileName);
            if (File.Exists(editorPath)) return editorPath;
#endif
            return Path.Combine(Application.streamingAssetsPath, "Data", fileName);
        }
    }
}
