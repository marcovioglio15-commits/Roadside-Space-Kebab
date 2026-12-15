using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Shows how a list import will update existing items.</summary>
    internal static class ExcelCollectionControls
    {
        #region Fields

        private static readonly GUIContent[] modes =
        {
            new GUIContent("Update Existing", "Update matched items and keep their unmapped fields."),
            new GUIContent("Update and Add", "Update matched items and add new ones. New unmapped fields use defaults."),
            new GUIContent("Replace All", "Rebuild the list from these rows. Unmapped fields use defaults.")
        };

        #endregion
        #region Methods

        /// <summary>Draws the import mode for the selected list.</summary>
        /// <param name="mode">Current import policy.</param>
        /// <returns>The selected import mode.</returns>
        internal static ExcelCollectionPolicy Draw(ExcelCollectionPolicy mode)
        {
            EditorGUILayout.LabelField(new GUIContent("Import Mode", "Choose how rows change the preset list."), EditorStyles.boldLabel);
            ExcelCollectionPolicy selected = (ExcelCollectionPolicy)StudioFieldGUI.Popup(GUIContent.none, (int)mode, modes);
            EditorGUILayout.LabelField(selected switch
            {
                ExcelCollectionPolicy.ReplaceCollection => "Replace the list. Unmapped fields use defaults.",
                ExcelCollectionPolicy.Merge => "Update existing items and add missing ones.",
                _ => "Update existing items. Keep unmapped fields."
            }, EditorStyles.wordWrappedMiniLabel);
            return selected;
        }

        #endregion
    }
}
