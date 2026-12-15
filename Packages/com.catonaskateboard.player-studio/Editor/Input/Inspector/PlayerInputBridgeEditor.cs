using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows input wiring and the movement value received during Play.</summary>
    [CustomEditor(typeof(PlayerInputBridge))]
    internal sealed class PlayerInputBridgeEditor : UnityEditor.Editor
    {
        #region Labels

        private static readonly GUIContent movementLabel = new GUIContent("Received Movement", "Latest movement input for this player. Zero when the bridge or action is inactive.");

        #endregion

        #region Methods

        #region Inspector

        /// <summary>Draws the component settings and shows movement and connection warnings during Play.</summary>
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (!Application.isPlaying)
                return;

            // Read the cached value the motor receives from the bridge.
            PlayerInputBridge bridge = (PlayerInputBridge)target;
            using (new EditorGUI.DisabledScope(true))
                StudioGUI.Vector2Field(movementLabel, bridge.Movement);

            if (bridge.ConnectionWarning.Length > 0)
                EditorGUILayout.HelpBox(bridge.ConnectionWarning, MessageType.Warning);
        }

        /// <summary>Updates the live movement value while the game runs.</summary>
        /// <returns>True while a runtime value can change in this Inspector.</returns>
        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        #endregion

        #endregion
    }
}
