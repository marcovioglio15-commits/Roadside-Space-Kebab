using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Edits one Transform draft through fields and scene handles.</summary>
    [Serializable]
    internal sealed class PlayerTransformDraftView
    {
        #region Serialized State

        [Header("Transform Handles")]
        [Tooltip("Active handle for moving, rotating or scaling the draft.")]
        [SerializeField]
        private int toolIndex;

        [Tooltip("Aligns the move handle with the draft rotation.")]
        [SerializeField]
        private bool localAxes;

        #endregion

        #region Labels

        private static readonly GUIContent positionLabel = new GUIContent("Position", "Position relative to the parent, in metres.");
        private static readonly GUIContent rotationLabel = new GUIContent("Rotation", "Local rotation in degrees. Keep the Character Controller upright.");
        private static readonly GUIContent scaleLabel = new GUIContent("Scale", "Local scale. The Character Controller needs a world scale of one on each axis.");
        private static readonly GUIContent axesLabel = new GUIContent("Local Axes", "Aligns the move handle with the draft rotation. The fields always show local values.");
        private static readonly GUIContent[] toolLabels =
        {
            new GUIContent("Move", "Drag an arrow or plane to change the draft position."),
            new GUIContent("Rotate", "Drag a ring to turn the draft."),
            new GUIContent("Scale", "Drag a handle to change the draft scale.")
        };

        #endregion

        #region Methods

        #region Panel

        /// <summary>Shows local transform fields and picks the active scene handle.</summary>
        /// <param name="session">Transform draft shared with the handles.</param>
        /// <param name="owner">Window to record for Undo.</param>
        /// <returns>True when a local transform value changes.</returns>
        public bool Draw(PlayerTransformEditSession session, UnityEngine.Object owner)
        {
            // Keep the fields visible if the source disappears while edits are pending.
            if (session.Source == null && !session.HasChanges)
                return false;

            // Handle preferences live on the window and leave the draft values alone.
            toolIndex = GUILayout.Toolbar(toolIndex, toolLabels);
            if (toolIndex == 0)
                localAxes = StudioGUI.Toggle(axesLabel, localAxes);

            // Leave room for all three axes in a narrow dock.
            float previousWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 65f;
            EditorGUI.BeginChangeCheck();
            Vector3 position = StudioGUI.Vector3Field(positionLabel, session.Position);
            Vector3 euler = StudioGUI.Vector3Field(rotationLabel, session.Euler);
            Vector3 scale = StudioGUI.Vector3Field(scaleLabel, session.Scale);
            EditorGUIUtility.labelWidth = previousWidth;
            if (!EditorGUI.EndChangeCheck())
                return false;

            Undo.RecordObject(owner, "Edit Player Transform Draft");
            session.SetDraft(position, euler, scale);
            return true;
        }

        #endregion

        #region Handles

        /// <summary>Uses the active scene handle to change the draft transform.</summary>
        /// <param name="session">Draft that converts between local and world coordinates.</param>
        /// <param name="owner">Window to record for Undo.</param>
        /// <returns>True when dragging a handle changes the draft.</returns>
        public bool DrawHandles(PlayerTransformEditSession session, UnityEngine.Object owner)
        {
            // Leave gestures to scene navigation and allow edits only in Edit Mode.
            if (session.Source == null || EditorApplication.isPlayingOrWillChangePlaymode
                || Tools.viewToolActive || !session.TryValidateNumbers(out _))
                return false;

            // Update only the position, rotation or scale controlled by the active handle.
            Vector3 position = session.Position;
            Vector3 euler = session.Euler;
            Vector3 scale = session.Scale;
            EditorGUI.BeginChangeCheck();
            switch (toolIndex)
            {
                case 0:
                    position = session.ToLocalPosition(Handles.PositionHandle(session.WorldPosition,
                        localAxes ? session.WorldRotation : Quaternion.identity));
                    break;
                case 1:
                    euler = session.ToLocalEuler(Handles.RotationHandle(session.WorldRotation, session.WorldPosition));
                    break;
                case 2:
                    scale = Handles.ScaleHandle(scale, session.WorldPosition, session.WorldRotation,
                        HandleUtility.GetHandleSize(session.WorldPosition));
                    break;
            }

            if (!EditorGUI.EndChangeCheck())
                return false;

            // Record the draft edit. The player moves when Apply runs.
            Undo.RecordObject(owner, "Edit Player Transform Draft");
            session.SetDraft(position, euler, scale);
            return true;
        }

        #endregion

        #endregion
    }
}
