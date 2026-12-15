using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Holds scene camera choices until you click Apply in Player Studio.</summary>
    [Serializable]
    internal sealed class PlayerCameraSceneSession
    {
        #region Serialized Fields

        [Header("Context")]
        [Tooltip("Scene player that will receive the camera setup.")]
        [SerializeField]
        private PlayerHost host;

        [Tooltip("Player camera rig saved when the draft was loaded.")]
        [SerializeField]
        private PlayerCameraRig original;

        [Tooltip("Saved camera references, pose and lens settings. Apply checks them for outside edits.")]
        [SerializeField]
        private string baseline = string.Empty;

        [Header("Draft")]
        [Tooltip("Camera to use. Leave empty to create a child camera on Apply.")]
        [SerializeField]
        private Camera view;

        [Tooltip("Camera focus anchor. Leave empty to use the player root and preset offset.")]
        [SerializeField]
        private Transform target;

        [Tooltip("Player child the camera can turn or hide in first person.")]
        [SerializeField]
        private Transform model;

        [Tooltip("Apply this scene setup even when the preset has no edits.")]
        [SerializeField]
        private bool synchronize;

        #endregion

        #region Properties

        /// <summary>Scene player to update on Apply.</summary>
        public PlayerHost Host => host;
        /// <summary>Camera to reuse. Null queues a new child camera.</summary>
        public Camera View => view;
        /// <summary>Focus anchor. Null uses the player root and offset.</summary>
        public Transform Target => target;
        /// <summary>Player child the rig can turn or hide.</summary>
        public Transform Model => model;
        /// <summary>Whether Apply needs to update the scene camera.</summary>
        public bool HasChanges => synchronize || (original != null && (original.View != view || original.Target != target || original.Model != model));

        #endregion

        #region Methods

        #region Session

        /// <summary>Loads the selected player's camera when no edits are pending.</summary>
        /// <param name="player">Scene player for the selected master preset.</param>
        public void Refresh(PlayerHost player)
        {
            // Keep the draft tied to its player until Apply or Discard.
            if (HasChanges)
                return;
            host = player;
            Discard();
        }

        /// <summary>Restores the camera choices from the scene.</summary>
        public void Discard()
        {
            // Read the current rig and save the values Apply will check.
            original = host != null ? host.GetComponent<PlayerCameraRig>() : null;
            view = original != null ? original.View : null;
            target = original != null ? original.Target : null;
            model = original != null ? original.Model : null;
            baseline = Capture(original);
            synchronize = false;
        }

        /// <summary>Queues a scene update even when the preset has no edits.</summary>
        public void RequestSynchronization()
        {
            synchronize = true;
        }

        /// <summary>Checks the scene against the camera values saved when the draft loaded.</summary>
        /// <param name="warning">Explains why Apply must stop, or is empty when the check passes.</param>
        /// <returns>True when the player is in a scene and its camera still matches the saved setup.</returns>
        public bool TryValidate(out string warning)
        {
            // Check the current rig, its references and the camera's pose and lens.
            warning = string.Empty;
            if (host == null || host.MasterPreset == null || !host.gameObject.scene.IsValid())
                warning = "Choose a loaded scene player before applying camera setup.";
            else if (host.GetComponent<PlayerCameraRig>() != original || Capture(original) != baseline)
                warning = "The scene camera changed outside this session. Discard to reload it before applying.";
            return warning.Length == 0;
        }

        /// <summary>Shows scene camera references below the Camera preset settings.</summary>
        /// <param name="owner">Window to record for Undo.</param>
        /// <param name="usesModel">Whether the preset turns or hides a model child.</param>
        /// <returns>True when the camera field changes. Menu choices queue updates in their callbacks.</returns>
        public bool Draw(UnityEngine.Object owner, bool usesModel)
        {
            // Show these fields only when a scene player is selected.
            if (host == null)
                return false;
            if (usesModel)
                PlayerHierarchyMenu.DrawTransform(new GUIContent("Model", "Player child the camera can turn or hide in first person."),
                    host.transform, model, false, owner, value => { model = value; synchronize = true; });
            PlayerHierarchyMenu.DrawTransform(new GUIContent("Focus Anchor", "Leave empty to use the player root and preset offset."),
                host.transform, target, true, owner, value => { target = value; synchronize = true; });
            EditorGUILayout.Space();
            EditorGUI.BeginChangeCheck();
            Camera camera = (Camera)StudioGUI.ObjectField(new GUIContent("Scene Camera", "Leave empty to create a child camera on Apply."), view, typeof(Camera), true);
            bool changed = EditorGUI.EndChangeCheck();
            if (!changed)
                return false;
            Undo.RecordObject(owner, "Edit Camera Setup Draft");
            view = camera;
            synchronize = true;
            return true;
        }

        /// <summary>Records the camera fields that Apply can change.</summary>
        /// <param name="rig">Current scene rig, if one exists.</param>
        /// <returns>Comparison string for the rig references and the camera's local pose and lens.</returns>
        private static string Capture(PlayerCameraRig rig)
        {
            // Saved scene object IDs stay stable across Play Mode.
            if (rig == null)
                return string.Empty;
            string result = PlayerStudioSceneReference.Capture(rig) + PlayerStudioSceneReference.Capture(rig.View)
                + PlayerStudioSceneReference.Capture(rig.Target) + PlayerStudioSceneReference.Capture(rig.Model);
            return rig.View != null ? result + rig.View.transform.localPosition.ToString("R")
                + rig.View.transform.localRotation.ToString("R") + rig.View.fieldOfView.ToString("R")
                + rig.View.nearClipPlane.ToString("R") + rig.View.farClipPlane.ToString("R") : result;
        }

        #endregion

        #endregion
    }
}
