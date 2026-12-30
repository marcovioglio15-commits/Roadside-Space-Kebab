using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Offers matching presets, including groups saved inside a master asset.</summary>
    internal static class ObjectPresetPicker
    {
        #region Methods

        /// <summary>Lists compatible assets only when the user opens the picker.</summary>
        /// <typeparam name="T">Kind of preset to list.</typeparam>
        /// <param name="selected">Currently selected preset.</param>
        /// <param name="matches">Checks whether a preset can be used in the current settings.</param>
        /// <param name="select">Receives the selected preset or null for local settings.</param>
        internal static void Draw<T>(T selected, Predicate<T> matches, Action<T> select) where T : ScriptableObject
        {
            GUIContent caption = new GUIContent(selected != null ? selected.name : "Choose preset",
                "Show compatible presets from the project.");
            if (!EditorGUILayout.DropdownButton(caption, FocusType.Keyboard, EditorStyles.popup))
                return;
            GenericMenu menu = new GenericMenu { allowDuplicateNames = true };
            menu.AddItem(new GUIContent("None"), selected == null, () => select(null));
            HashSet<string> visited = new HashSet<string>();
            List<T> presets = new List<T>();
            foreach (string type in new[] { typeof(T).Name, nameof(ObjectInteractionPreset), nameof(ObjectMasterPreset) })
                foreach (string guid in AssetDatabase.FindAssets("t:" + type))
                    if (visited.Add(guid))
                        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                            if (asset is T preset && matches(preset))
                                presets.Add(preset);
            presets.Sort((left, right) => string.Compare(left.name, right.name, StringComparison.OrdinalIgnoreCase));
            menu.AddSeparator(string.Empty);
            if (presets.Count == 0)
                menu.AddDisabledItem(new GUIContent("No compatible presets"));
            foreach (T preset in presets)
            {
                string path = AssetDatabase.GetAssetPath(preset);
                string name = preset.name.Replace('/', '／');
                string label = AssetDatabase.IsSubAsset(preset)
                    ? System.IO.Path.GetFileNameWithoutExtension(path) + "/" + name : name;
                menu.AddItem(new GUIContent(label, path), selected == preset, () => select(preset));
            }
            menu.DropDown(GUILayoutUtility.GetLastRect());
        }

        #endregion
    }
}
