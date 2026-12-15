using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows a preset's linked assets and opens their editors.</summary>
    internal abstract class ObjectPresetInspector : UnityEditor.Editor
    {
        #region Methods

        #region Inspector

        /// <summary>Draws the fields and actions available for each kind of preset.</summary>
        public override void OnInspectorGUI()
        {
            using EditorGUI.DisabledScope locked = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            serializedObject.Update();
            SerializedProperty description = serializedObject.FindProperty("Description");
            if (description != null)
                StudioFieldGUI.PropertyField(description, new GUIContent("Description", "A short note about this preset."));
            switch (target)
            {
                case ObjectGroupPreset group:
                    EditorGUILayout.LabelField(group.Group?.Title ?? "Settings group", EditorStyles.boldLabel);
                    if (GUILayout.Button(new GUIContent("Edit group preset", "Open this settings group.")))
                        ObjectGroupWindow.OpenPreset(group);
                    break;
                case ObjectInteractionPreset interaction:
                    for (int index = 0; index < (interaction.Groups?.Length ?? 0); index++)
                        Group(interaction, index);
                    break;
                case ObjectMasterPreset master:
                    StudioFieldGUI.PropertyField(serializedObject.FindProperty("SourcePrefab"), new GUIContent("Source prefab", "Prefab captured by this master. Export can include it."));
                    for (int index = 0; index < (master.Shared?.Length ?? 0); index++)
                    {
                        ObjectMasterPreset.SharedEntry shared = master.Shared[index];
                        StudioFieldGUI.PropertyField(serializedObject.FindProperty("Shared").GetArrayElementAtIndex(index).FindPropertyRelative("Preset"),
                            new GUIContent(string.IsNullOrEmpty(shared.Path) ? "Root shared settings" : shared.Path, "Choose the flags and shared settings for this object."));
                        if (shared.Preset != null && GUILayout.Button(new GUIContent("Edit shared settings", "Open the saved item and identity fields.")))
                            ObjectSharedPresetWindow.Open(shared.Preset);
                    }
                    for (int entryIndex = 0; entryIndex < (master.Interactions?.Length ?? 0); entryIndex++)
                    {
                        ObjectMasterPreset.InteractionEntry entry = master.Interactions[entryIndex];
                        StudioFieldGUI.PropertyField(serializedObject.FindProperty("Interactions").GetArrayElementAtIndex(entryIndex).FindPropertyRelative("Preset"),
                            new GUIContent(entry.Name, "Choose the main preset for this interaction."));
                        if (entry.Preset != null)
                        {
                            if (GUILayout.Button(new GUIContent("Make local copy", "Save a copy of the card preset and use it in this master.")))
                            {
                                ObjectInteractionPreset copy = ObjectPresetCopy.Save(entry.Preset);
                                if (copy != null)
                                {
                                    // Point this master at the copy. Other masters keep their links.
                                    Undo.RecordObject(master, "Copy main preset");
                                    entry.Preset = copy;
                                    EditorUtility.SetDirty(master);
                                    AssetDatabase.SaveAssetIfDirty(master);
                                    serializedObject.Update();
                                }
                            }
                            for (int index = 0; index < (entry.Preset.Groups?.Length ?? 0); index++)
                                Group(entry.Preset, index);
                        }
                    }
                    if (GUILayout.Button(new GUIContent("Export configuration", "Review the assets before saving a Unity package.")))
                        ObjectMasterExportWindow.Open(master);
                    break;
                case ObjectSharedPreset shared:
                    EditorGUILayout.LabelField((shared.Components?.Length ?? 0) + " shared components", EditorStyles.miniLabel);
                    if (GUILayout.Button(new GUIContent("Edit shared settings", "Open the saved item and identity fields.")))
                        ObjectSharedPresetWindow.Open(shared);
                    break;
            }
            if (GUILayout.Button(new GUIContent("Find references", "See which saved assets use this preset.")))
                ObjectPresetUsageWindow.Open(target);
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>Shows a linked group preset and buttons to edit or copy it.</summary>
        /// <param name="owner">Card preset linked to the group.</param>
        /// <param name="index">Group reference to edit.</param>
        private static void Group(ObjectInteractionPreset owner, int index)
        {
            ObjectGroupPreset preset = owner.Groups[index];
            using SerializedObject data = new SerializedObject(owner);
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            StudioFieldGUI.PropertyField(data.FindProperty("Groups").GetArrayElementAtIndex(index), new GUIContent(preset?.Group?.Title ?? "Missing group", "Choose a reusable preset for this group."));
            data.ApplyModifiedProperties();
            using (new EditorGUI.DisabledScope(preset == null))
            {
                if (GUILayout.Button(new GUIContent("Edit", "Edit this group preset."), GUILayout.Width(45f)))
                    ObjectGroupWindow.OpenPreset(preset);
                if (GUILayout.Button(new GUIContent("Copy", "Save a separate group preset and use it here."), GUILayout.Width(45f)))
                {
                    ObjectGroupPreset copy = ObjectPresetCopy.Save(preset);
                    if (copy != null)
                    {
                        Undo.RecordObject(owner, "Copy group preset");
                        owner.Groups[index] = copy;
                        EditorUtility.SetDirty(owner);
                        AssetDatabase.SaveAssetIfDirty(owner);
                    }
                }
            }
        }

        #endregion

        #endregion
    }
}
