#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Owns the runtime copies of the Riftyard materials (so the baked assets
    /// are never mutated and the copies are released with the arena) and
    /// animates the slow rift pulse and the drifting void-water ripples.
    /// </summary>
    public sealed class RiftyardAmbience : MonoBehaviour
    {
        private readonly List<Material> _owned = new List<Material>();
        private Material? _rift;
        private Material? _water;
        private Color _riftBaseEmission = Color.black;
        private Color _riftBaseColor = Color.white;
        private Vector2 _waterBaseOffset;

        /// <summary>Takes ownership of a runtime material so it is destroyed with the arena.</summary>
        public Material Own(Material material)
        {
            _owned.Add(material);
            return material;
        }

        /// <summary>
        /// Creates a private runtime copy of the baked material for
        /// <paramref name="key"/> (e.g. <c>RF_Deck</c>), or null when the
        /// material asset is not present in the build.
        /// </summary>
        public Material? CreateTexturedMaterial(string key)
        {
            string shortKey = key.StartsWith("RF_", System.StringComparison.Ordinal) ? key.Substring(3) : key;
            Material? source = RiftyardArt.LoadMaterial(shortKey);
            if (source is null) return null;
            var copy = new Material(source) { name = source.name + " (Runtime)" };
            _owned.Add(copy);
            return copy;
        }

        /// <summary>Attaches the animated rift / water materials (first call wins).</summary>
        public void Bind(Material? rift, Material? water)
        {
            if (_rift is null && rift is not null)
            {
                _rift = rift;
                _riftBaseEmission = rift.HasProperty("_EmissionColor") ? rift.GetColor("_EmissionColor") : Color.black;
                _riftBaseColor = rift.HasProperty("_Color") ? rift.GetColor("_Color") : Color.white;
            }
            if (_water is null && water is not null)
            {
                _water = water;
                _waterBaseOffset = water.HasProperty("_BumpMap") ? water.GetTextureOffset("_BumpMap") : Vector2.zero;
            }
        }

        private void Update()
        {
            float t = Time.time;
            if (_rift is not null)
            {
                float pulse = 0.84f + 0.16f * Mathf.Sin(t * 1.6f) + 0.05f * Mathf.Sin(t * 5.1f + 1.1f);
                if (_rift.HasProperty("_EmissionColor")) _rift.SetColor("_EmissionColor", _riftBaseEmission * pulse);
                if (_rift.HasProperty("_Color")) _rift.SetColor("_Color", _riftBaseColor * (0.92f + 0.08f * pulse));
            }
            if (_water is not null && _water.HasProperty("_BumpMap"))
            {
                _water.SetTextureOffset("_BumpMap", _waterBaseOffset + new Vector2(t * 0.011f, t * 0.007f));
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] is not null) Destroy(_owned[i]);
            }
            _owned.Clear();
            _rift = null;
            _water = null;
        }
    }
}
