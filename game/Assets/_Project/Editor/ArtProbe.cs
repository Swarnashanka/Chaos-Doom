using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ChaosDoom.Editor
{
    /// <summary>
    /// Verifies the imported art pipeline (Sculta -&gt; GLB -&gt; Blender -&gt; FBX).
    /// Logs metres-per-asset so a scale regression is caught before it reaches a
    /// scene: the core simulation assumes 1 unit = 1 metre everywhere.
    /// Run headless with
    /// <c>-executeMethod ChaosDoom.Editor.ArtProbe.ReportAll</c>.
    /// </summary>
    public static class ArtProbe
    {
        private const string ArtRoot = "Assets/_Project/Art";

        [MenuItem("Chaos Doom/Art/Report Imported Assets")]
        public static void ReportAll()
        {
            var guids = AssetDatabase.FindAssets("t:Model", new[] { ArtRoot });
            var paths = new List<string>(guids.Length);
            foreach (var guid in guids)
            {
                paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            }
            paths.Sort(System.StringComparer.Ordinal);

            var report = new StringBuilder();
            report.Append("[ArtProbe] assets=").Append(paths.Count);

            foreach (var path in paths)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null)
                {
                    report.Append("\n[ArtProbe] MISSING ").Append(path);
                    continue;
                }

                var filters = asset.GetComponentsInChildren<MeshFilter>();
                var has = false;
                var min = Vector3.zero;
                var max = Vector3.zero;
                var triangles = 0;
                var materials = new HashSet<string>();

                foreach (var filter in filters)
                {
                    var mesh = filter.sharedMesh;
                    if (mesh == null)
                    {
                        continue;
                    }

                    triangles += mesh.triangles.Length / 3;
                    foreach (var material in filter.GetComponent<Renderer>().sharedMaterials)
                    {
                        if (material != null)
                        {
                            materials.Add(material.name);
                        }
                    }

                    var bounds = mesh.bounds;
                    for (var corner = 0; corner < 8; corner++)
                    {
                        var point = new Vector3(
                            (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                            (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                            (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                        var world = filter.transform.TransformPoint(point);
                        if (!has)
                        {
                            min = world;
                            max = world;
                            has = true;
                        }
                        else
                        {
                            min = Vector3.Min(min, world);
                            max = Vector3.Max(max, world);
                        }
                    }
                }

                var size = has ? max - min : Vector3.zero;
                var names = new List<string>(materials);
                names.Sort(System.StringComparer.Ordinal);
                report.Append('\n')
                    .Append("[ArtProbe] ").Append(asset.name)
                    .Append(" size=").Append(size.x.ToString("0.00")).Append('x')
                    .Append(size.y.ToString("0.00")).Append('x').Append(size.z.ToString("0.00"))
                    .Append(" tris=").Append(triangles)
                    .Append(" parts=").Append(filters.Length)
                    .Append(" mats=").Append(string.Join(",", names));
            }

            Debug.Log(report.ToString());
        }
    }
}
