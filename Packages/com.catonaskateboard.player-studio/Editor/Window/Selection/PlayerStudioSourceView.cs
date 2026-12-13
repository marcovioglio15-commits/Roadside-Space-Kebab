using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows the master picker and the Body opened for editing.</summary>
    internal static class PlayerStudioSourceView
    {
        #region Labels

        private static readonly GUIContent masterLabel = new GUIContent("Master", "Choose the master whose preset slots you want to edit.");
        private static readonly GUIContent targetLabel = new GUIContent("Editing Body", "Body that receives dimension edits on Apply. Every master using it gets the new size.");

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Shows the master picker and reports a new choice to the window.</summary>
        /// <param name="selection">Current preset selection.</param>
        /// <param name="mode">Receives Master, the source used by this picker.</param>
        /// <param name="master">Receives the chosen master preset.</param>
        /// <param name="body">Receives null. The caller follows the master's Body slot.</param>
        /// <returns>True when the picker changes the source.</returns>
        public static bool Draw(PlayerStudioSelection selection, out PlayerStudioSourceMode mode, out PlayerMasterPreset master, out PlayerBodyPreset body)
        {
            EditorGUI.BeginChangeCheck();
            mode = PlayerStudioSourceMode.Master;
            body = null;
            master = PlayerPresetPicker.Draw(masterLabel, selection.Master);
            return EditorGUI.EndChangeCheck();
        }

        /// <summary>Shows the Body that opened the dimensions draft, even if the master slot changes.</summary>
        /// <param name="session">Current Body draft.</param>
        public static void DrawTarget(PlayerBodyEditSession session)
        {
            using (new EditorGUI.DisabledScope(true))
                StudioGUI.ObjectField(targetLabel, session.Source, typeof(PlayerBodyPreset), false);
        }

        #endregion

        #endregion
    }
}
