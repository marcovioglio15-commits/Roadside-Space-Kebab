using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Shows the preset picker and fields shared by the Studio Identity tabs.</summary>
    internal static class ObjectFlagPresetGUI
    {
        #region Methods
        #region Presets

        /// <summary>Restores the tab preset and lets the user pick or create another one.</summary>
        /// <typeparam name="T">Asset type used by the tab.</typeparam>
        /// <param name="preset">Selected preset. Updated when the selection changes.</param>
        internal static void Draw<T>(ref T preset) where T : ScriptableObject
        {
            // Try the remembered asset before looking for another preset of the same type.
            if (preset == null)
            {
                string saved = EditorPrefs.GetString("StudioIdentity." + typeof(T).Name, string.Empty);
                preset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(saved));
                string[] found = preset == null ? AssetDatabase.FindAssets("t:" + typeof(T).Name) : System.Array.Empty<string>();
                if (found.Length > 0)
                    preset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(found[0]));
            }
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            T chosen = (T)EditorGUILayout.ObjectField(new GUIContent("Tab Preset", "Asset that stores settings for this tab."), preset, typeof(T), false);
            if (chosen != preset)
            {
                preset = chosen;
                EditorPrefs.SetString("StudioIdentity." + typeof(T).Name, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(preset)));
            }
            if (GUILayout.Button(new GUIContent("New", "Create another preset for this tab."), GUILayout.Width(48f)))
            {
                string path = EditorUtility.SaveFilePanelInProject("Create Tab Preset", typeof(T).Name, "asset", "Choose the preset location.");
                if (path.Length == 0)
                    return;
                preset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(preset, path);
                AssetDatabase.SaveAssetIfDirty(preset);
                EditorPrefs.SetString("StudioIdentity." + typeof(T).Name, AssetDatabase.AssetPathToGUID(path));
            }
        }

        /// <summary>Draws the chosen preset fields and saves edits with Unity Undo.</summary>
        /// <param name="preset">Asset to edit.</param>
        /// <param name="fields">Serialized field names to show.</param>
        /// <returns>True when a field changed.</returns>
        internal static bool Fields(ScriptableObject preset, params string[] fields)
        {
            using SerializedObject data = new SerializedObject(preset);
            foreach (string field in fields)
                EditorGUILayout.PropertyField(data.FindProperty(field));
            if (!data.ApplyModifiedProperties())
                return false;
            return true;
        }

        #endregion
        #endregion
    }
}
