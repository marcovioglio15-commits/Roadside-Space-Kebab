using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws mesh, material and visibility changes used by Slice, contact and assembly.</summary>
    internal static class ItemAppearanceControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows appearance changes and uses one prefab to pick all targets.</summary>
        /// <param name="settings">Appearance settings in the draft.</param>
        /// <param name="explicitSource">True to pick a sample when the changes affect another object.</param>
        /// <param name="suggested">Sample prefab already provided by the caller, if any.</param>
        internal static void Draw(SerializedProperty settings, bool explicitSource = false, GameObject suggested = null)
        {
            settings.isExpanded = StudioArrayGUI.Foldout(settings, new GUIContent(settings.displayName, settings.tooltip));
            if (!settings.isExpanded)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            GameObject source = HierarchyPathMenu.Source(settings, explicitSource, suggested);
            DrawList(settings.FindPropertyRelative("Meshes"), source, true);
            DrawList(settings.FindPropertyRelative("Materials"), source, false);
            DrawVisibility(settings.FindPropertyRelative("Visibility"), source);
        }

        /// <summary>Shows which renderers each step shows or hides.</summary>
        /// <param name="array">Visibility changes on this appearance step.</param>
        /// <param name="source">Object supplying the available renderers.</param>
        private static void DrawVisibility(SerializedProperty array, GameObject source)
        {
            array.isExpanded = StudioArrayGUI.Foldout(array, new GUIContent("Renderer Visibility", array.tooltip));
            if (!array.isExpanded)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            for (int index = 0; index < array.arraySize; index++)
            {
                if (StudioArrayGUI.Header(array, index, new GUIContent("Renderer " + (index + 1), "Show or hide an existing renderer.")))
                    break;
                SerializedProperty entry = array.GetArrayElementAtIndex(index);
                if (!entry.isExpanded)
                    continue;
                using StudioIndentScope entryIndent = new StudioIndentScope();
                HierarchyPathMenu.Draw(entry.FindPropertyRelative("Path"), source, false);
                HoverControls.Field(entry, "Visible");
            }
            StudioArrayGUI.Add(array, "Add Renderer Visibility", () => new ItemVisibilitySettings());
        }

        /// <summary>Draws each mesh or material replacement and its target picker.</summary>
        /// <param name="array">Mesh or material replacement list.</param>
        /// <param name="source">Prefab whose paths the picker lists.</param>
        /// <param name="mesh">True for mesh replacements with optional collider updates.</param>
        internal static void DrawList(SerializedProperty array, GameObject source, bool mesh)
        {
            array.isExpanded = StudioArrayGUI.Foldout(array, new GUIContent(array.displayName, array.tooltip));
            if (!array.isExpanded)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            for (int index = 0; index < array.arraySize; index++)
            {
                SerializedProperty entry = array.GetArrayElementAtIndex(index);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField((mesh ? "Mesh " : "Renderer ") + (index + 1), EditorStyles.boldLabel);
                    if (GUILayout.Button(new GUIContent("−", "Remove this replacement."), GUILayout.Width(26f)))
                    {
                        // Stop drawing this pass after removing a row.
                        array.DeleteArrayElementAtIndex(index);
                        break;
                    }
                }
                if (mesh)
                    HoverControls.Field(entry, "PrimaryMesh");
                if (!mesh || !entry.FindPropertyRelative("PrimaryMesh").boolValue)
                    HierarchyPathMenu.Draw(entry.FindPropertyRelative("Path"), source, mesh);
                HoverControls.Field(entry, mesh ? "Mesh" : "Materials");
                if (mesh)
                    HoverControls.Field(entry, "UpdateCollider");
            }
            StudioArrayGUI.Add(array, mesh ? "Add Mesh Replacement" : "Add Material Replacement",
                () => mesh ? new ContactMeshReplacement() : new ItemMaterialReplacement());
        }

        #endregion

        #endregion
    }
}
