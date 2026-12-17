#nullable enable
using ChaosDoom.Networking;
using UnityEditor;
using UnityEngine;

namespace ChaosDoom.Editor
{
    /// <summary>Adds the Fusion connectivity probe to the open scene.</summary>
    public static class FusionTestMenu
    {
        [MenuItem("Chaos Doom/Networking/Add Fusion Connection Test")]
        public static void AddToScene()
        {
            FusionConnectionTest? existing = Object.FindAnyObjectByType<FusionConnectionTest>();
            if (existing is not null)
            {
                Selection.activeGameObject = existing.gameObject;
                EditorGUIUtility.PingObject(existing.gameObject);
                return;
            }

            var host = new GameObject("Fusion Connection Test");
            host.AddComponent<FusionConnectionTest>();
            Selection.activeGameObject = host;
            Undo.RegisterCreatedObjectUndo(host, "Add Fusion Connection Test");
            EditorGUIUtility.PingObject(host);
        }
    }
}
