using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Offers tool identities from the additional entries saved in Player Studio.</summary>
    internal static class TemporaryWeaponControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows the current binding and opens the available additional weapons.</summary>
        /// <param name="settings">Detached weapon settings.</param>
        /// <param name="sections">Retained settings foldouts.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            // Keep the property associated with the existing context and preset commands.
            if (!sections.Draw("Additional Weapon", "Choose an additional weapon configured in Player Studio.", settings, "Tool"))
                return;
            SerializedProperty tool = settings.FindPropertyRelative("Tool");
            if (!ObjectGroupScope.Allows(tool))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Additional Tool", tool.tooltip));
            Rect row = field.GetRect(EditorGUIUtility.singleLineHeight);
            StudioFieldMenu.Context(row, tool);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(tool));
            Rect value = field.ValueRect(row);
            string label = tool.objectReferenceValue is PlayerTool selected ? selected.DisplayName : "Select Additional Tool";
            if (GUI.Button(value, label, EditorStyles.popup))
                ShowMenu(tool, value);
        }

        /// <summary>Builds the menu when opened so newly saved presets appear immediately.</summary>
        /// <param name="property">Tool identity receiving the selection.</param>
        /// <param name="rect">Popup anchor.</param>
        private static void ShowMenu(SerializedProperty property, Rect rect)
        {
            GenericMenu menu = new GenericMenu();
            HashSet<PlayerTool> seen = new HashSet<PlayerTool>();
            foreach (string guid in AssetDatabase.FindAssets("t:PlayerToolsPreset"))
            {
                PlayerToolsPreset preset = AssetDatabase.LoadAssetAtPath<PlayerToolsPreset>(AssetDatabase.GUIDToAssetPath(guid));
                if (preset == null || preset.AdditionalTools == null)
                    continue;
                foreach (PlayerAdditionalTool entry in preset.AdditionalTools)
                    if (entry?.Tool != null && seen.Add(entry.Tool))
                        menu.AddItem(new GUIContent(preset.name + "/" + entry.Tool.DisplayName), property.objectReferenceValue == entry.Tool,
                            StudioFieldMenu.DelayedEdit(property, current => current.objectReferenceValue = entry.Tool));
            }
            if (seen.Count == 0)
                menu.AddDisabledItem(new GUIContent("Add a weapon in Player Studio first"));
            menu.DropDown(rect);
        }

        #endregion
        #endregion
    }
}

