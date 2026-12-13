using CatOnASkateboard.StudioColors.Editor;
using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Picks tool targets by path and scene camera targets by reference.</summary>
    internal static class PlayerHierarchyMenu
    {
        #region Methods

        #region Controls

        /// <summary>Shows tool targets below the chosen root and saves the selected relative path.</summary>
        /// <param name="property">Path field on the preset or draft.</param>
        /// <param name="root">Hierarchy to browse.</param>
        /// <param name="label">Field label and tooltip.</param>
        /// <param name="allowRoot">Whether the root is a valid choice.</param>
        /// <param name="owner">Window to record for Undo, or null for a saved preset.</param>
        /// <param name="capture">Optional callback that stores the new path in a draft.</param>
        internal static void DrawPath(SerializedProperty property, Transform root, GUIContent label, bool allowRoot,
            UnityEngine.Object owner = null, Action capture = null)
        {
            // Show the saved path even if it no longer resolves.
            SerializedObject data = property.serializedObject;
            string key = property.propertyPath;
            string current = property.stringValue;
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect rect = layout.GetRect(EditorGUIUtility.singleLineHeight);
            StudioFieldMenu.Context(rect, property);
            using StudioFieldColors colors = new StudioFieldColors(rect, StudioFieldColors.Key(property));
            using EditorGUI.PropertyScope scope = new EditorGUI.PropertyScope(rect, label, property);
            rect = layout.ValueRect(rect);
            using EditorGUI.DisabledScope disabled = new EditorGUI.DisabledScope(root == null);
            if (!EditorGUI.DropdownButton(rect, new GUIContent(current.Length == 0 ? allowRoot ? "Root" : "Select Child" : current,
                root == null ? "Choose a hierarchy to browse." : current), FocusType.Keyboard))
                return;
            Show(rect, root, PlayerHierarchy.Resolve(root, current), allowRoot, false, selected =>
            {
                // Recheck the references when the menu closes. The selection may have changed.
                if (root == null || selected == null || data.targetObject == null)
                    return;
                if (owner != null)
                    Undo.RecordObject(owner, "Select Tool Hierarchy Target");
                data.Update();
                data.FindProperty(key).stringValue = AnimationUtility.CalculateTransformPath(selected, root);
                if (capture != null)
                    capture();
                else
                {
                    data.ApplyModifiedProperties();
                    StudioFieldMenu.Notify(data.targetObject);
                }
                Notify(owner);
            });
        }

        /// <summary>Shows a player hierarchy picker for an optional scene camera reference.</summary>
        /// <param name="label">Field label and tooltip.</param>
        /// <param name="root">Player hierarchy to browse.</param>
        /// <param name="current">Transform currently assigned, if any.</param>
        /// <param name="allowRoot">Whether the player root may be selected.</param>
        /// <param name="owner">Window to record for Undo.</param>
        /// <param name="assign">Callback that stores the selected reference in the draft.</param>
        internal static void DrawTransform(GUIContent label, Transform root, Transform current, bool allowRoot,
            UnityEngine.Object owner, Action<Transform> assign)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect rect = layout.ValueRect(layout.GetRect(EditorGUIUtility.singleLineHeight));
            using EditorGUI.DisabledScope disabled = new EditorGUI.DisabledScope(root == null);
            if (EditorGUI.DropdownButton(rect, new GUIContent(current != null ? current.name : "None"), FocusType.Keyboard))
                Show(rect, root, current, allowRoot, true, selected =>
                {
                    Undo.RecordObject(owner, "Select Player Hierarchy Target");
                    assign(selected);
                    Notify(owner);
                });
        }

        #endregion

        #region Menu

        /// <summary>Opens a menu with unambiguous paths in the chosen hierarchy.</summary>
        /// <param name="rect">Position of the dropdown button.</param>
        /// <param name="root">Root of the hierarchy to browse.</param>
        /// <param name="current">Current selection.</param>
        /// <param name="allowRoot">Whether the root itself is offered.</param>
        /// <param name="optional">Whether a None command is offered.</param>
        /// <param name="assign">Receives the chosen transform.</param>
        private static void Show(Rect rect, Transform root, Transform current, bool allowRoot, bool optional, Action<Transform> assign)
        {
            GenericMenu menu = new GenericMenu();
            if (optional)
                menu.AddItem(new GUIContent("None"), current == null, () => assign(null));
            if (allowRoot)
                menu.AddItem(new GUIContent("Root (" + root.name + ")"), current == root, () => assign(root));
            // Disable any path that cannot resolve to the listed child.
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root)
                    continue;
                string path = AnimationUtility.CalculateTransformPath(child, root);
                GUIContent label = new GUIContent("Hierarchy/" + path + "/Select");
                if (PlayerHierarchy.Resolve(root, path) != child)
                    menu.AddDisabledItem(new GUIContent(label.text + " (ambiguous name)"));
                else
                    menu.AddItem(label, current == child, () => assign(child));
            }
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No children"));
            menu.DropDown(rect);
        }

        /// <summary>Refreshes the window after a menu choice changes the draft.</summary>
        /// <param name="owner">Window that owns the draft.</param>
        private static void Notify(UnityEngine.Object owner)
        {
            if (owner is PlayerStudioWindow window)
                window.HandleDraftChanged();
            else if (owner is EditorWindow editor)
                editor.Repaint();
        }

        #endregion

        #endregion
    }
}
