using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets a Temporary Weapon card pick a tool from Player Studio's additional weapons.</summary>
    internal static class TemporaryWeaponControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows the selected tool and opens the list of additional weapons.</summary>
        /// <param name="settings">Temporary Weapon settings in the draft.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (!sections.Draw("Additional Weapon", "Pick a weapon from Player Studio's additional tools.", settings, "Tool"))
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

        /// <summary>Lists each additional tool once, using current Player Studio presets.</summary>
        /// <param name="property">Draft field that receives the tool.</param>
        /// <param name="rect">Popup anchor.</param>
        private static void ShowMenu(SerializedProperty property, Rect rect)
        {
            GenericMenu menu = new GenericMenu();
            HashSet<PlayerTool> seen = new HashSet<PlayerTool>();
            // The same tool can appear in more than one preset.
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

