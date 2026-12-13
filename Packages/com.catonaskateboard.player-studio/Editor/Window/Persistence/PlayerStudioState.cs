using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Stores the Player Studio drafts, selection and layout for Undo and workspace recovery.</summary>
    [Serializable]
    internal sealed class PlayerStudioState
    {
        #region Serialized Fields

        [Header("Player Studio Session")]
        [Tooltip("Pending capsule dimensions and their saved values.")]
        public PlayerBodyEditSession Body = new PlayerBodyEditSession();

        [Tooltip("Selected master and pending preset assignments.")]
        public PlayerStudioSelection Selection = new PlayerStudioSelection();

        [Tooltip("Pending movement, gravity, jump, crouch and sound settings.")]
        public PlayerLocomotionEditSession Locomotion = new PlayerLocomotionEditSession();

        [Tooltip("Pending Input Actions for the player.")]
        public PlayerModuleEditSession Input = new PlayerModuleEditSession();

        [Tooltip("Pending Camera preset settings.")]
        public PlayerModuleEditSession Camera = new PlayerModuleEditSession();

        [Tooltip("Pending tools, arms and visual slots.")]
        public PlayerModuleEditSession Tools = new PlayerModuleEditSession();

        [Tooltip("Pending scene camera, focus anchor and model links.")]
        public PlayerCameraSceneSession CameraScene = new PlayerCameraSceneSession();

        [Tooltip("Tabs kept open and the selected module.")]
        public PlayerStudioModuleTabs Modules = new PlayerStudioModuleTabs();

        [Tooltip("Shows the scene preview pane.")]
        public bool PreviewOpen = true;

        [Tooltip("Shows the module settings pane.")]
        public bool ModulesOpen = true;

        [Tooltip("Shows the player placement controls.")]
        public bool PlacementOpen;

        [Tooltip("Scene player selected for editing.")]
        public PlayerHost PreviewHost = null;

        [Tooltip("Options for placing a player prefab in the scene.")]
        public PlayerStudioPlacement Placement = new PlayerStudioPlacement();

        [Tooltip("Pending player transform and the pose to compare on Apply.")]
        public PlayerTransformEditSession Transform = new PlayerTransformEditSession();

        [Tooltip("Transform panel visibility and handle settings.")]
        public PlayerPreviewTransformEditor TransformView = new PlayerPreviewTransformEditor();

        #endregion

        #region Properties

        /// <summary>Whether any preset or scene draft has pending changes.</summary>
        public bool HasChanges => Selection.HasChanges(Body) || Locomotion.HasChanges
            || Transform.HasChanges || Input.HasChanges || Camera.HasChanges || CameraScene.HasChanges || Tools.HasChanges;

        #endregion
    }
}
