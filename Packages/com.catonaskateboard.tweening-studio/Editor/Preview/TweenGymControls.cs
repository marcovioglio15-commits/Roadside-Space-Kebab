using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Edits prefab placement independently of the tween data.</summary>
    internal static class TweenGymControls
    {
        #region Methods

        /// <summary>Shows props, binding fields and context asset actions.</summary>
        /// <param name="context">Temporary layout receiving the edits.</param>
        /// <param name="preset">Preset providing any reusable named slots.</param>
        /// <param name="hasSubject">Whether a separate animated prefab already owns Root.</param>
        /// <param name="selection">Index selected in the context list.</param>
        /// <returns>True when the gym proxies need rebuilding.</returns>
        internal static bool Draw(TweenGymContext context, TweenPreset preset, bool hasSubject, ref int selection)
        {
            EditorGUILayout.LabelField("Placed Prefabs", EditorStyles.boldLabel);
            bool changed = Drop(context, ref selection);
            for (int index = 0; index < context.Objects.Length; index++)
            {
                GameObject prefab = context.Objects[index].Prefab;
                if (GUILayout.Toggle(selection == index, prefab != null ? prefab.name : "Prefab", EditorStyles.miniButton))
                    selection = index;
            }
            if (StudioFields.Button("Add Prefab", "Add a prefab entry to this gym."))
            {
                Add(context, null, ref selection);
                changed = true;
            }
            if (selection >= 0 && selection < context.Objects.Length)
            {
                using SerializedObject serialized = new SerializedObject(context);
                SerializedProperty entries = serialized.FindProperty(nameof(context.Objects));
                SerializedProperty entry = entries.GetArrayElementAtIndex(selection);
                StudioFields.Draw(entry, "Prefab");
                GameObject prefab = entry.FindPropertyRelative("Prefab").objectReferenceValue as GameObject;
                DrawBinding(entry, prefab, preset, hasSubject);
                TweenPointFields.Coordinates(entry.FindPropertyRelative("Position"), TweenAxes.XYZ);
                TweenPointFields.Coordinates(entry.FindPropertyRelative("Rotation"), TweenAxes.XYZ, "Rotation (°)");
                StudioVectorControls.Draw(entry.FindPropertyRelative("Scale"), 0.1f, 10f);
                if (StudioFields.Button("Remove Prefab", "Remove this prefab from the gym."))
                {
                    entries.DeleteArrayElementAtIndex(selection);
                    selection = Mathf.Min(selection, entries.arraySize - 1);
                }
                changed |= serialized.ApplyModifiedProperties();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StudioFields.Button("Save Context", "Save placements and slot bindings as an editor asset."))
                    Save(context);
                if (StudioFields.Button("Load Context", "Copy the Tween Gym selected in the Project window."))
                {
                    if (Selection.activeObject is TweenGymContext source)
                    {
                        Undo.RecordObject(context, "Load tween gym");
                        EditorUtility.CopySerialized(source, context);
                        context.hideFlags = HideFlags.HideAndDontSave;
                        selection = -1;
                        changed = true;
                    }
                    else
                        EditorUtility.DisplayDialog("Load Tween Gym", "Select a saved Tween Gym asset in the Project window.", "OK");
                }
            }
            if (context.Objects.Length > 0 && StudioFields.Button("Reset Gym", "Clear the prefab list and keep the tween draft."))
            {
                Undo.RecordObject(context, "Reset tween gym");
                context.Objects = Array.Empty<TweenGymObject>();
                selection = -1;
                changed = true;
            }
            return changed;
        }

        /// <summary>Assigns a named binding and its target without typing a slot or path.</summary>
        /// <param name="entry">Selected context entry.</param>
        /// <param name="prefab">Prefab hierarchy supplying the available paths.</param>
        /// <param name="preset">Preset providing saved binding names.</param>
        /// <param name="hasSubject">Whether a separate animated prefab already owns Root.</param>
        private static void DrawBinding(SerializedProperty entry, GameObject prefab, TweenPreset preset, bool hasSubject)
        {
            SerializedProperty slot = entry.FindPropertyRelative("Slot");
            string value = slot.stringValue;
            using (new EditorGUI.DisabledScope(prefab == null))
                if (EditorGUILayout.DropdownButton(new GUIContent(string.IsNullOrEmpty(value) ? "Bind Track Target" : "Binding   " + value,
                    "Bind a saved track to this prefab. Use Animated Prefab for the default Root."), FocusType.Passive))
                {
                    GenericMenu menu = new GenericMenu();
                    menu.AddItem(new GUIContent("Unbound"), value.Length == 0, StudioFieldMenu.DelayedEdit(slot, field => field.stringValue = string.Empty));
                    HashSet<string> slots = new HashSet<string>(StringComparer.Ordinal);
                    if (!hasSubject)
                        slots.Add(TweenPreset.Root);
                    if (preset?.Tracks != null)
                        foreach (TweenTrack track in preset.Tracks)
                            if (track != null && !string.IsNullOrEmpty(track.Slot) && TweenPreset.HierarchyPath(track.Slot) == null)
                                slots.Add(track.Slot);
                    foreach (string binding in slots)
                        menu.AddItem(new GUIContent(binding), value == binding, StudioFieldMenu.DelayedEdit(slot, field =>
                        {
                            SerializedProperty entries = field.serializedObject.FindProperty("Objects");
                            for (int index = 0; index < entries.arraySize; index++)
                            {
                                SerializedProperty other = entries.GetArrayElementAtIndex(index).FindPropertyRelative("Slot");
                                if (other.propertyPath != field.propertyPath && other.stringValue == binding)
                                    other.stringValue = string.Empty;
                            }
                            field.stringValue = binding;
                        }));
                    menu.ShowAsContext();
                }
            if (prefab == null || string.IsNullOrEmpty(value))
                return;
            SerializedProperty path = entry.FindPropertyRelative("Path");
            using StudioFieldLayout layout = new StudioFieldLayout(new GUIContent("Target", path.tooltip));
            Rect rect = layout.GetRect(EditorGUIUtility.singleLineHeight);
            if (!GUI.Button(layout.ValueRect(rect), new GUIContent(string.IsNullOrEmpty(path.stringValue) ? "Root" : path.stringValue), EditorStyles.popup))
                return;
            GenericMenu targets = new GenericMenu();
            string selected = string.Empty;
            GenericMenu.MenuFunction apply = StudioFieldMenu.DelayedEdit(path, field => field.stringValue = selected);
            StudioHierarchyMenu.AddPaths(targets, prefab.transform, string.Empty, path.stringValue, chosen =>
            {
                selected = chosen;
                apply();
            });
            targets.ShowAsContext();
        }

        /// <summary>Adds prefab assets dropped on the context pane.</summary>
        /// <param name="context">Current context.</param>
        /// <param name="selection">Last added entry if a drop is accepted.</param>
        /// <returns>True after adding a prefab.</returns>
        private static bool Drop(TweenGymContext context, ref int selection)
        {
            Rect area = GUILayoutUtility.GetRect(GUIContent.none, EditorStyles.helpBox, GUILayout.Height(27f), GUILayout.ExpandWidth(true));
            GUI.Box(area, new GUIContent("Drop Prefabs", "Add Project prefab assets to the gym."), EditorStyles.helpBox);
            Event input = Event.current;
            if (input.type is not (EventType.DragUpdated or EventType.DragPerform) || !area.Contains(input.mousePosition))
                return false;
            bool accepted = false;
            foreach (Object asset in DragAndDrop.objectReferences)
                if (asset is GameObject item && EditorUtility.IsPersistent(item))
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (input.type == EventType.DragPerform)
                    {
                        Add(context, item, ref selection);
                        accepted = true;
                    }
                }
            if (accepted)
                DragAndDrop.AcceptDrag();
            input.Use();
            return accepted;
        }

        /// <summary>Appends a context entry and selects it.</summary>
        /// <param name="context">Layout that receives the new prop.</param>
        /// <param name="asset">Prefab asset, or null until one is selected.</param>
        /// <param name="selection">Index of the new entry.</param>
        private static void Add(TweenGymContext context, GameObject asset, ref int selection)
        {
            Undo.RecordObject(context, "Add preview prefab");
            selection = context.Objects.Length;
            Array.Resize(ref context.Objects, selection + 1);
            context.Objects[selection] = new TweenGymObject { Prefab = asset };
        }

        /// <summary>Saves a copy of the current context as a project asset.</summary>
        /// <param name="context">Temporary layout and bindings.</param>
        private static void Save(TweenGymContext context)
        {
            string path = EditorUtility.SaveFilePanelInProject("Save Tween Gym", "Tween Gym", "asset", "Choose where to save the gym context.");
            if (string.IsNullOrEmpty(path))
                return;
            TweenGymContext asset = Object.Instantiate(context);
            asset.hideFlags = HideFlags.None;
            AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath(path));
            AssetDatabase.SaveAssetIfDirty(asset);
        }

        #endregion
    }
}
