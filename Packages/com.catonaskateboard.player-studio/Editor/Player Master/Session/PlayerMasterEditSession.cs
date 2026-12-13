using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Keeps the master's pending preset assignments and checks for outside changes on Apply.</summary>
    [Serializable]
    internal sealed class PlayerMasterEditSession
    {
        #region Serialized State

        [Header("Source")]
        [Tooltip("Master preset that receives the slot assignments on Apply.")]
        [SerializeField]
        private PlayerMasterPreset source;

        [Header("Baseline")]
        [Tooltip("Body assignment last loaded from the master.")]
        [SerializeField]
        private PlayerBodyPreset originalBody;

        [Tooltip("Whether the master had a Body when the draft loaded.")]
        [SerializeField]
        private bool hadOriginalBody;

        [Tooltip("Input assignment last loaded from the master.")]
        [SerializeField]
        private PlayerInputPreset originalInput;

        [Tooltip("Whether the master had an Input preset when the draft loaded.")]
        [SerializeField]
        private bool hadOriginalInput;

        [Tooltip("Locomotion assignment last loaded from the master.")]
        [SerializeField]
        private PlayerLocomotionPreset originalLocomotion;

        [Tooltip("Whether the master had a Locomotion preset when the draft loaded.")]
        [SerializeField]
        private bool hadOriginalLocomotion;

        [Tooltip("Camera assignment last loaded from the master.")]
        [SerializeField]
        private PlayerCameraPreset originalCamera;

        [Tooltip("Whether the master had a Camera preset when the draft loaded.")]
        [SerializeField]
        private bool hadOriginalCamera;

        [Tooltip("Tools assignment last loaded from the master.")]
        [SerializeField]
        private PlayerToolsPreset originalTools;

        [Tooltip("Whether the master had a Tools preset when the draft loaded.")]
        [SerializeField]
        private bool hadOriginalTools;

        [Header("Draft")]
        [Tooltip("Required Body preset to assign on Apply.")]
        [SerializeField]
        private PlayerBodyPreset bodyPreset;

        [Tooltip("Input preset to assign on Apply. Leave empty to skip local input setup.")]
        [SerializeField]
        private PlayerInputPreset inputPreset;

        [Tooltip("Optional Locomotion preset to assign on Apply.")]
        [SerializeField]
        private PlayerLocomotionPreset locomotionPreset;

        [Tooltip("Optional Camera preset to assign on Apply.")]
        [SerializeField]
        private PlayerCameraPreset cameraPreset;

        [Tooltip("Records a Camera choice so Apply can detect a deleted preset.")]
        [SerializeField]
        private bool hadCamera;

        [Tooltip("Optional Tools preset to assign on Apply.")]
        [SerializeField]
        private PlayerToolsPreset toolsPreset;

        [Tooltip("Records a Tools choice so Apply can detect a deleted preset.")]
        [SerializeField]
        private bool hadTools;

        [Tooltip("Keeps the draft marked as edited if a preset is deleted or reloaded.")]
        [SerializeField]
        private bool hasChanges;

        #endregion

        #region Properties

        /// <summary>Master preset to update on Apply.</summary>
        public PlayerMasterPreset Source => source;

        /// <summary>Body chosen in the draft.</summary>
        public PlayerBodyPreset BodyPreset => bodyPreset;

        /// <summary>Input preset chosen in the draft, if any.</summary>
        public PlayerInputPreset InputPreset => inputPreset;

        /// <summary>Locomotion preset chosen in the draft, if any.</summary>
        public PlayerLocomotionPreset LocomotionPreset => locomotionPreset;

        /// <summary>Camera preset chosen in the draft, if any.</summary>
        public PlayerCameraPreset CameraPreset => cameraPreset;

        /// <summary>Tools preset chosen in the draft, if any.</summary>
        public PlayerToolsPreset ToolsPreset => toolsPreset;

        /// <summary>Whether the slot edits are still pending.</summary>
        public bool HasChanges => hasChanges;

        #endregion

        #region Methods

        #region Draft

        /// <summary>Loads the master's slots after the window has handled any previous edits.</summary>
        /// <param name="master">Saved master preset, or null to clear the draft.</param>
        public void Open(PlayerMasterPreset master)
        {
            source = master;
            Discard();
        }

        /// <summary>Stores the preset choices for the next Apply.</summary>
        /// <param name="body">Chosen Body. The draft can show an empty slot until you fill it.</param>
        /// <param name="input">Optional Input preset.</param>
        /// <param name="locomotion">Optional Locomotion preset.</param>
        /// <param name="camera">Optional Camera preset.</param>
        /// <param name="tools">Optional Tools preset.</param>
        public void SetDraft(PlayerBodyPreset body, PlayerInputPreset input, PlayerLocomotionPreset locomotion, PlayerCameraPreset camera, PlayerToolsPreset tools)
        {
            // Update pending state on a new choice so a missing reference cannot silently clear the draft.
            bodyPreset = body;
            inputPreset = input;
            locomotionPreset = locomotion;
            if (!ReferenceEquals(cameraPreset, camera))
                hadCamera = camera != null;
            cameraPreset = camera;
            if (!ReferenceEquals(toolsPreset, tools))
                hadTools = tools != null;
            toolsPreset = tools;
            hasChanges = bodyPreset != originalBody || inputPreset != originalInput || locomotionPreset != originalLocomotion
                || (hadOriginalBody && originalBody == null) || (hadOriginalInput && originalInput == null)
                || (hadOriginalLocomotion && originalLocomotion == null)
                || cameraPreset != originalCamera
                || (hadOriginalCamera && originalCamera == null) || (hadCamera && cameraPreset == null)
                || toolsPreset != originalTools || hadOriginalTools && originalTools == null || hadTools && toolsPreset == null;
        }

        /// <summary>Reloads all saved master slots and clears the pending assignments.</summary>
        public void Discard()
        {
            // Remember which slots had an asset so a later deletion can be caught.
            originalBody = source != null ? source.BodyPreset : null;
            hadOriginalBody = originalBody != null;
            bodyPreset = originalBody;
            originalInput = source != null ? source.InputPreset : null;
            hadOriginalInput = originalInput != null;
            inputPreset = originalInput;
            originalLocomotion = source != null ? source.LocomotionPreset : null;
            hadOriginalLocomotion = originalLocomotion != null;
            locomotionPreset = originalLocomotion;
            originalCamera = source != null ? source.CameraPreset : null;
            hadOriginalCamera = originalCamera != null;
            cameraPreset = originalCamera;
            hadCamera = hadOriginalCamera;
            originalTools = source != null ? source.ToolsPreset : null;
            hadOriginalTools = originalTools != null;
            toolsPreset = originalTools;
            hadTools = hadOriginalTools;
            hasChanges = false;
        }

        /// <summary>Reads the saved dimensions of the Body selected in the draft.</summary>
        /// <param name="settings">Receives the capsule dimensions for preview.</param>
        /// <param name="warning">Receives the reason the Body is missing or invalid.</param>
        /// <returns>True when the Body is saved and its dimensions are valid.</returns>
        public bool TryGetSettings(out PlayerBodySettings settings, out string warning)
        {
            // The slot preview reads the selected asset's saved dimensions.
            settings = default;
            warning = string.Empty;
            if (bodyPreset == null || !EditorUtility.IsPersistent(bodyPreset))
            {
                warning = "Choose a Body asset saved in the Project window for this slot.";
                return false;
            }

            return bodyPreset.TryGetSettings(out settings, out warning);
        }

        #endregion

        #region Apply

        /// <summary>Stages the slot references after checking the chosen presets and saved assignments.</summary>
        /// <param name="changes">Receives pending properties for the caller to apply and dispose, if any.</param>
        /// <param name="warning">Receives the reason Apply must stop.</param>
        /// <returns>True when the choices pass the checks, including when there are no edits.</returns>
        public bool TryPrepareApply(out SerializedObject changes, out string warning)
        {
            // Changes need an existing master in Edit Mode.
            warning = string.Empty;
            changes = null;
            if (EditorApplication.isPlayingOrWillChangePlaymode || source == null)
            {
                warning = "Apply Slot requires Edit mode and an existing master.";
                return false;
            }

            // Check the asset links here. The Apply batch checks module settings together.
            if (bodyPreset == null || hadCamera && cameraPreset == null || hadTools && toolsPreset == null)
            {
                warning = "Choose an available Body and replace or explicitly clear any deleted optional preset.";
                return false;
            }
            foreach (ScriptableObject asset in new ScriptableObject[] { bodyPreset, inputPreset, locomotionPreset, cameraPreset, toolsPreset })
                if (asset != null && !EditorUtility.IsPersistent(asset))
                {
                    warning = "Choose preset assets saved in the Project window.";
                    return false;
                }
            if (!hasChanges)
                return true;

            // Compare against the loaded assignments, including any preset deleted since then.
            if (source.BodyPreset != originalBody || source.InputPreset != originalInput || source.LocomotionPreset != originalLocomotion
                || source.CameraPreset != originalCamera
                || source.ToolsPreset != originalTools || hadOriginalTools && originalTools == null
                || (hadOriginalCamera && originalCamera == null)
                || (hadOriginalBody && originalBody == null) || (hadOriginalInput && originalInput == null)
                || (hadOriginalLocomotion && originalLocomotion == null))
            {
                warning = "The master's preset slots changed outside this session. Discard to reload their current assignments.";
                return false;
            }

            // Pass the pending master properties to the shared Apply operation.
            changes = new SerializedObject(source);
            WriteDraft(changes);
            return true;
        }

        /// <summary>Copies the draft slot references into pending master properties.</summary>
        /// <param name="destination">Master properties to fill.</param>
        internal void WriteDraft(SerializedObject destination)
        {
            destination.FindProperty("bodyPreset").objectReferenceValue = bodyPreset;
            destination.FindProperty("inputPreset").objectReferenceValue = inputPreset;
            destination.FindProperty("locomotionPreset").objectReferenceValue = locomotionPreset;
            destination.FindProperty("cameraPreset").objectReferenceValue = cameraPreset;
            destination.FindProperty("toolsPreset").objectReferenceValue = toolsPreset;
        }

        #endregion

        #endregion
    }
}
