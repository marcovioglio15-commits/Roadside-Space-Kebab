using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Shows which preset owns this Excel layout and where to edit it.</summary>
    [CustomEditor(typeof(ExcelExchangePreset))]
    internal sealed class ExcelExchangePresetEditor : UnityEditor.Editor
    {
        #region Methods

        /// <summary>Shows the linked preset and the actions that open Excel Exchange.</summary>
        public override void OnInspectorGUI()
        {
            ExcelExchangePreset preset = (ExcelExchangePreset)target;
            using (new EditorGUI.DisabledScope(true))
                StudioFieldGUI.ObjectField(new GUIContent("Linked Preset", "Preset that uses this workbook layout."), preset.Target, typeof(ScriptableObject), false);
            EditorGUILayout.LabelField(preset.Mappings.Length + " mappings", EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Open Import from Excel or Export to Excel from the linked preset's tool.", EditorStyles.wordWrappedMiniLabel);
            if (preset.Target != null && StudioButton.Draw(new GUIContent("Locate Preset", "Highlight the linked preset in the Project window.")))
                EditorGUIUtility.PingObject(preset.Target);
        }

        #endregion
    }
}
