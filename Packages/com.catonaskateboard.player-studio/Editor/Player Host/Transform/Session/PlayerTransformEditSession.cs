using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Keeps local Transform edits in a draft and checks the scene for conflicts before Apply.</summary>
    [Serializable]
    internal sealed class PlayerTransformEditSession
    {
        #region Serialized State

        [Header("Source")]
        [Tooltip("Scene player that receives the Transform on Apply.")]
        [SerializeField]
        private PlayerHost source;

        [Header("Baseline")]
        [Tooltip("Parent when the draft was loaded. Discard and reload after reparenting.")]
        [SerializeField]
        private Transform originalParent;

        [Tooltip("Saved parent world matrix used to place the draft handles.")]
        [SerializeField]
        private Matrix4x4 originalParentMatrix;

        [Tooltip("Saved parent world rotation. Scale is stored separately in the matrix.")]
        [SerializeField]
        private Quaternion originalParentRotation;

        [Tooltip("Records whether the player had a parent when the draft loaded.")]
        [SerializeField]
        private bool hadParent;

        [Tooltip("Scene handle saved when the draft loaded.")]
        [SerializeField]
        private ulong originalScene;

        [Tooltip("Local position captured before editing.")]
        [SerializeField]
        private Vector3 originalPosition;

        [Tooltip("Local rotation captured before editing, without Euler conversion.")]
        [SerializeField]
        private Quaternion originalRotation;

        [Tooltip("Saved local rotation in degrees, as shown in the draft fields.")]
        [SerializeField]
        private Vector3 originalEuler;

        [Tooltip("Local scale captured before editing.")]
        [SerializeField]
        private Vector3 originalScale;

        [Header("Draft")]
        [Tooltip("Local position to set on Apply.")]
        [SerializeField]
        private Vector3 position;

        [Tooltip("Local rotation in degrees to set on Apply.")]
        [SerializeField]
        private Vector3 euler;

        [Tooltip("Local scale to set on Apply. Invalid values raise a warning.")]
        [SerializeField]
        private Vector3 scale;

        [Header("Play Recovery")]
        [Tooltip("Saved player ID used to reconnect the draft after Play Mode.")]
        [SerializeField]
        private string sourceIdentity;

        [Tooltip("Saved parent ID used to restore the reference after Play Mode.")]
        [SerializeField]
        private string parentIdentity;

        #endregion

        #region Properties

        /// <summary>Scene player that owns this draft.</summary>
        public PlayerHost Source => source;

        /// <summary>Local position shown beside the viewport.</summary>
        public Vector3 Position => position;

        /// <summary>Local Euler angles shown beside the viewport.</summary>
        public Vector3 Euler => euler;

        /// <summary>Local scale shown beside the viewport.</summary>
        public Vector3 Scale => scale;

        /// <summary>Whether the draft pose differs from the values last loaded.</summary>
        public bool HasChanges => !position.Equals(originalPosition) || !euler.Equals(originalEuler) || !scale.Equals(originalScale);

        /// <summary>World matrix of the draft pose using the saved parent matrix.</summary>
        public Matrix4x4 WorldMatrix => originalParentMatrix * Matrix4x4.TRS(position, Quaternion.Euler(euler), scale);

        /// <summary>World rotation of the draft handle using the saved parent rotation.</summary>
        public Quaternion WorldRotation => originalParentRotation * Quaternion.Euler(euler);

        /// <summary>World position of the feet in the draft pose.</summary>
        public Vector3 WorldPosition => originalParentMatrix.MultiplyPoint3x4(position);

        #endregion

        #region Methods

        #region Draft

        /// <summary>Loads a player after the window has handled any pending edits.</summary>
        /// <param name="host">Loaded scene player, or null when clearing the context.</param>
        public void Open(PlayerHost host)
        {
            source = host;
            Discard();
        }

        /// <summary>Stores field or handle edits in the draft, including values that need correction.</summary>
        /// <param name="newPosition">New local position.</param>
        /// <param name="newEuler">New local rotation in degrees.</param>
        /// <param name="newScale">New local scale.</param>
        public void SetDraft(Vector3 newPosition, Vector3 newEuler, Vector3 newScale)
        {
            position = newPosition;
            euler = newEuler;
            scale = newScale;
        }

        /// <summary>Converts the move handle position using the parent matrix saved with the draft.</summary>
        /// <param name="worldPosition">Position returned by Unity's movement handle.</param>
        /// <returns>The matching local position for the numeric fields.</returns>
        public Vector3 ToLocalPosition(Vector3 worldPosition)
        {
            return originalParentMatrix.inverse.MultiplyPoint3x4(worldPosition);
        }

        /// <summary>Converts the rotate handle result using the parent rotation saved with the draft.</summary>
        /// <param name="worldRotation">Rotation returned by Unity's rotation handle.</param>
        /// <returns>Local Euler angles for the draft fields.</returns>
        public Vector3 ToLocalEuler(Quaternion worldRotation)
        {
            return (Quaternion.Inverse(originalParentRotation) * worldRotation).eulerAngles;
        }

        /// <summary>Replaces the draft and its saved comparison values with the current scene pose.</summary>
        public void Discard()
        {
            // Use an identity parent frame for root objects or a missing player.
            originalParent = source != null ? source.transform.parent : null;
            hadParent = originalParent != null;
            originalParentMatrix = hadParent ? originalParent.localToWorldMatrix : Matrix4x4.identity;
            originalParentRotation = hadParent ? originalParent.rotation : Quaternion.identity;
            originalScene = source != null ? source.gameObject.scene.handle.GetRawData() : 0;
            originalPosition = source != null ? source.transform.localPosition : Vector3.zero;
            originalRotation = source != null ? source.transform.localRotation : Quaternion.identity;
            originalEuler = source != null ? source.transform.localEulerAngles : Vector3.zero;
            originalScale = source != null ? source.transform.localScale : Vector3.one;
            SetDraft(originalPosition, originalEuler, originalScale);
        }

        #endregion

        #region Validation

        /// <summary>Checks that the draft fields and the resulting world pose can be used by the handles.</summary>
        /// <param name="warning">Receives a warning for invalid numbers or a non-invertible parent matrix.</param>
        /// <returns>True when the values are finite and the parent matrix can be inverted.</returns>
        public bool TryValidateNumbers(out string warning)
        {
            // World-to-local handles need an invertible parent matrix.
            warning = string.Empty;
            if (!IsFinite(position) || !IsFinite(euler) || !IsFinite(scale)
                || !float.IsFinite(originalParentMatrix.determinant) || Mathf.Approximately(originalParentMatrix.determinant, 0f)
                || !IsFinite(WorldPosition) || !IsFinite(WorldMatrix.lossyScale))
                warning = "Enter finite Transform values and use a parent with a non-zero scale.";

            return warning.Length == 0;
        }

        /// <summary>Checks the scene and the Body binding before Apply moves the player.</summary>
        /// <param name="preset">Pending preset properties, if Apply is saving a single preset.</param>
        /// <param name="warning">Receives the first scene conflict or incompatible setting.</param>
        /// <param name="batch">Pending preset edits, when Apply is saving several modules together.</param>
        /// <returns>True when the draft passes the checks or has no changes.</returns>
        public bool TryValidate(SerializedObject preset, out string warning, PlayerPresetBatch batch = null)
        {
            // Leave preset-only Apply alone when the pose has no changes.
            warning = string.Empty;
            if (!HasChanges)
                return true;

            if (EditorApplication.isPlayingOrWillChangePlaymode || source == null || EditorUtility.IsPersistent(source)
                || !source.gameObject.scene.IsValid() || !source.gameObject.scene.isLoaded)
            {
                warning = "The Transform draft requires its loaded player in Edit mode. Discard before choosing another player.";
                return false;
            }

            // Check the scene, local pose and parent frame for edits since the draft loaded.
            if (source.transform.parent != originalParent || (hadParent && originalParent == null)
                || !(originalParent != null ? originalParent.localToWorldMatrix : Matrix4x4.identity).Equals(originalParentMatrix)
                || source.gameObject.scene.handle.GetRawData() != originalScene || !source.transform.localPosition.Equals(originalPosition)
                || !source.transform.localRotation.Equals(originalRotation) || !source.transform.localScale.Equals(originalScale))
            {
                warning = "The player Transform, parent or scene changed outside this session. Discard to reload the current pose.";
                return false;
            }

            if (!TryValidateNumbers(out warning) || source.MasterPreset == null)
            {
                if (warning.Length == 0)
                    warning = "The scene player needs an applied master before confirming its Transform.";
                return false;
            }

            // Check the Body settings that will be active after this Apply.
            PlayerBodySettings settings;
            bool valid = batch != null ? PlayerBodySceneChange.TryReadCandidate(batch, source.MasterPreset, out settings, out warning)
                : preset != null && (preset.targetObject == source.MasterPreset || preset.targetObject == source.MasterPreset.BodyPreset)
                ? PlayerBodySceneChange.TryReadCandidate(preset, out settings, out warning)
                : source.MasterPreset.TryGetBodySettings(out settings, out warning);
            return valid && TryValidateBody(source, settings, out warning);
        }

        /// <summary>Checks the Body using the draft pose for its owner and the scene pose for other players.</summary>
        /// <param name="host">Player affected by Apply.</param>
        /// <param name="settings">Capsule dimensions to check.</param>
        /// <param name="warning">Receives the reason the pose and binding are incompatible.</param>
        /// <returns>True when the player's Body binding accepts the pose.</returns>
        public bool TryValidateBody(PlayerHost host, PlayerBodySettings settings, out string warning)
        {
            // Derive world scale and up direction without moving the scene player.
            Vector3 worldScale = host == source && HasChanges ? WorldMatrix.lossyScale : host.transform.lossyScale;
            Vector3 worldUp = host == source && HasChanges ? WorldRotation * Vector3.up : host.transform.up;
            switch (host.BodyBinding)
            {
                case PlayerBodyBinding.CharacterController:
                    return PlayerCharacterControllerBody.TryValidate(host.BodyController, host.transform, settings, worldScale, worldUp, out warning);
                case PlayerBodyBinding.ConfigurationOnly:
                    warning = worldScale == Vector3.one ? string.Empty : "Player Host requires unit world scale. Scale a visual child instead.";
                    break;
                default:
                    warning = "The player uses an unsupported Body binding.";
                    break;
            }

            return warning.Length == 0;
        }

        /// <summary>Rejects NaN and infinity in a draft position, rotation or scale.</summary>
        /// <param name="value">Position, Euler angles or scale to inspect.</param>
        /// <returns>True when all components are finite.</returns>
        private static bool IsFinite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }

        #endregion

        #region Application

        /// <summary>Applies the checked pose to the scene and records it in the caller's Undo group.</summary>
        public void ApplyValidated()
        {
            if (!HasChanges)
                return;

            Undo.RegisterCompleteObjectUndo(source.transform, "Apply Player Transform");
            source.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(euler));
            source.transform.localScale = scale;
            if (PrefabUtility.IsPartOfPrefabInstance(source.transform))
                PrefabUtility.RecordPrefabInstancePropertyModifications(source.transform);
        }

        #endregion

        #region Play Recovery

        /// <summary>Saves the player and parent IDs before entering Play Mode.</summary>
        public void CaptureSceneReferences()
        {
            sourceIdentity = PlayerStudioSceneReference.Capture(source);
            parentIdentity = PlayerStudioSceneReference.Capture(originalParent);
        }

        /// <summary>Resolves missing references after Play Mode and refreshes the scene handle.</summary>
        public void RestoreSceneReferences()
        {
            // Reload by saved ID. Keep the saved pose and parent matrix for the Apply check.
            if (source == null)
                source = PlayerStudioSceneReference.Resolve<PlayerHost>(sourceIdentity);
            if (originalParent == null)
                originalParent = PlayerStudioSceneReference.Resolve<Transform>(parentIdentity);
            if (source != null)
                originalScene = source.gameObject.scene.handle.GetRawData();
        }

        #endregion

        #endregion
    }
}
