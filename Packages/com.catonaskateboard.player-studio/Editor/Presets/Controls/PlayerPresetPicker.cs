using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Lets you select, create or duplicate an asset for a preset slot.</summary>
    internal static class PlayerPresetPicker
    {
        #region Methods

        #region Controls

        /// <summary>Shows a preset picker with New and Duplicate buttons.</summary>
        /// <typeparam name="T">Preset type accepted by this slot.</typeparam>
        /// <param name="label">Slot name and tooltip.</param>
        /// <param name="current">Asset currently selected in the draft.</param>
        /// <returns>The selected or created asset. Cancel keeps the current selection.</returns>
        internal static T Draw<T>(GUIContent label, T current) where T : ScriptableObject
        {
            // New and Duplicate save the asset now. Apply assigns it to the slot later.
            using (new EditorGUILayout.HorizontalScope())
            {
                current = (T)StudioGUI.ObjectField(label, current, typeof(T), false);
                if (GUILayout.Button(new GUIContent("New", "Create a default preset and select it for this slot."), GUILayout.Width(42f)))
                    current = Create(current, false);
                using (new EditorGUI.DisabledScope(current == null))
                    if (GUILayout.Button(new GUIContent("Duplicate", "Copy the saved preset. Its asset references stay shared."), GUILayout.Width(70f)))
                        current = Create(current, true);
            }
            return current;
        }

        #endregion

        #region Assets

        /// <summary>Asks where to save the new or duplicated preset.</summary>
        /// <typeparam name="T">Requested preset type.</typeparam>
        /// <param name="current">Source used only by Duplicate.</param>
        /// <param name="duplicate">Whether to copy the selected preset's saved values.</param>
        /// <returns>The created asset, or the current selection when cancelled.</returns>
        private static T Create<T>(T current, bool duplicate) where T : ScriptableObject
        {
            // Duplicate reads the selected preset. Draft edits stay in the window.
            string path = EditorUtility.SaveFilePanelInProject(duplicate ? "Duplicate preset" : "New preset",
                duplicate ? current.name + " Copy" : typeof(T).Name, "asset", "Choose where to save the configuration.");
            if (string.IsNullOrEmpty(path))
                return current;
            T created = CreateAtPath<T>(path, duplicate ? current : null);
            GUI.changed = true;
            return created;
        }

        /// <summary>Saves a fresh preset or copy at a unique asset path.</summary>
        /// <typeparam name="T">Requested preset type.</typeparam>
        /// <param name="path">Requested project asset path.</param>
        /// <param name="source">Optional asset to duplicate.</param>
        /// <returns>The newly saved preset.</returns>
        internal static T CreateAtPath<T>(string path, T source) where T : ScriptableObject
        {
            // Use the type defaults for New and keep references when duplicating.
            T created = source != null ? Object.Instantiate(source) : ScriptableObject.CreateInstance<T>();
            created.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(created, AssetDatabase.GenerateUniqueAssetPath(path));
            if (source == null && created is PlayerMasterPreset master)
            {
                // Give a new master its own Body sub-asset so it starts with a valid capsule.
                PlayerBodyPreset body = ScriptableObject.CreateInstance<PlayerBodyPreset>();
                body.name = "Body";
                AssetDatabase.AddObjectToAsset(body, master);
                using SerializedObject data = new SerializedObject(master);
                data.FindProperty("bodyPreset").objectReferenceValue = body;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssetIfDirty(created);
            return created;
        }

        #endregion

        #endregion
    }
}
