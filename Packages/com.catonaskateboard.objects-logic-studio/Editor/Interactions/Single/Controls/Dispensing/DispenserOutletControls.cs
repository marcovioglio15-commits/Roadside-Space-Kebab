using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits dispenser outlet poses in fields or in the shared point layout window.</summary>
    internal static class DispenserOutletControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows the outlet list and opens the preview when a workspace is available.</summary>
        /// <param name="settings">Dispenser settings in the draft or preset.</param>
        internal static void Draw(SerializedProperty settings)
        {
            if (!ObjectGroupScope.Allows(settings.FindPropertyRelative("Outlets")))
                return;
            if (settings.serializedObject.targetObject is ObjectWorkspace workspace
                && StudioButton.Draw(new GUIContent("Outlet Layout", "Place output points against the dispenser preview.")))
            {
                // Include changes made in the Inspector before opening the layout.
                settings.serializedObject.ApplyModifiedProperties();
                OutletLayoutWindow.Open(workspace, ObjectPointLayout.Outlets);
            }
            SerializedProperty outlets = settings.FindPropertyRelative("Outlets");
            for (int index = 0; index < outlets.arraySize; index++)
            {
                if (StudioArrayGUI.Header(outlets, index, new GUIContent("Outlet " + (index + 1), outlets.tooltip)))
                    break;
                SerializedProperty outlet = outlets.GetArrayElementAtIndex(index);
                if (!outlet.isExpanded)
                    continue;
                using StudioIndentScope outletContent = new StudioIndentScope();
                HoverControls.Field(outlet, "Position");
                HoverControls.Field(outlet, "Rotation");
            }
            StudioArrayGUI.Add(outlets, "Add Outlet", () => new DispenserOutlet());
        }

        #endregion
        #endregion
    }
}
