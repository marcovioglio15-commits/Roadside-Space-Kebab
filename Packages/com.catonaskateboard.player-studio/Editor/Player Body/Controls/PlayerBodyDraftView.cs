using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows capsule size controls for the Body draft.</summary>
    internal static class PlayerBodyDraftView
    {
        #region Labels

        private static readonly GUIContent radiusLabel = new GUIContent("Radius (m)", "Capsule radius. Use a value greater than zero.");
        private static readonly GUIContent heightLabel = new GUIContent("Height (m)", "Full capsule height including both caps. Use at least twice the radius.");

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Stores edits to the capsule size in the window draft.</summary>
        /// <param name="session">Body draft shown in the controls.</param>
        /// <param name="undoTarget">Window to record for Undo.</param>
        /// <returns>True when either dimension changes.</returns>
        public static bool Draw(PlayerBodyEditSession session, Object undoTarget)
        {
            // Read the same fields as the Body Inspector, including entered values that need correction.
            EditorGUI.BeginChangeCheck();
            float radius = StudioGUI.FloatField<PlayerBodyPreset>(radiusLabel, session.Radius, "radius");
            float height = StudioGUI.FloatField<PlayerBodyPreset>(heightLabel, session.Height, "height");
            if (!EditorGUI.EndChangeCheck())
                return false;

            // Record the draft edit on the window. Apply saves it to the preset later.
            Undo.RecordObject(undoTarget, "Edit Body Draft");
            session.SetDraft(radius, height);
            return true;
        }

        #endregion

        #endregion
    }
}
