using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Keeps capsule edits across script reloads and checks the source preset before Apply.</summary>
    [Serializable]
    internal sealed class PlayerBodyEditSession
    {
        #region Serialized State

        [Header("Source")]
        [Tooltip("Saved Body preset being edited.")]
        [SerializeField]
        private PlayerBodyPreset source;

        [Header("Baseline")]
        [Tooltip("Saved radius last loaded from the Body preset.")]
        [SerializeField]
        private float originalRadius;

        [Tooltip("Saved height last loaded from the Body preset.")]
        [SerializeField]
        private float originalHeight;

        [Header("Draft")]
        [Tooltip("Pending capsule radius in metres.")]
        [SerializeField]
        private float radius;

        [Tooltip("Pending full capsule height in metres, including both caps.")]
        [SerializeField]
        private float height;

        #endregion

        #region Properties

        /// <summary>Body preset that receives changes on Apply.</summary>
        public PlayerBodyPreset Source => source;

        /// <summary>Radius shown in the draft controls.</summary>
        public float Radius => radius;

        /// <summary>Full capsule height shown in the draft controls.</summary>
        public float Height => height;

        /// <summary>Whether either dimension differs from the saved value. An unchanged NaN also matches.</summary>
        public bool HasChanges => !radius.Equals(originalRadius) || !height.Equals(originalHeight);

        #endregion

        #region Methods

        #region Draft

        /// <summary>Loads a Body preset when the current draft has no pending changes.</summary>
        /// <param name="asset">Saved Body preset to edit, or null to clear the draft.</param>
        /// <param name="warning">Receives the reason the preset could not be loaded.</param>
        /// <returns>True when the source was loaded or cleared.</returns>
        public bool TryOpen(PlayerBodyPreset asset, out string warning)
        {
            // Ask for Apply or Discard before switching away from pending edits.
            warning = string.Empty;
            if (HasChanges)
            {
                warning = "Apply or discard the current draft before changing the Body preset.";
                return false;
            }

            // Apply needs a saved destination.
            if (asset != null && !EditorUtility.IsPersistent(asset))
            {
                warning = "Select a Body preset saved in the Project window.";
                return false;
            }

            source = asset;
            Discard();
            return true;
        }

        /// <summary>Stores entered dimensions so invalid values can be corrected in the draft.</summary>
        /// <param name="newRadius">New radius in metres.</param>
        /// <param name="newHeight">New full height in metres.</param>
        public void SetDraft(float newRadius, float newHeight)
        {
            radius = newRadius;
            height = newHeight;
        }

        /// <summary>Checks the draft dimensions for Preview or Apply.</summary>
        /// <param name="settings">Receives the checked capsule dimensions, or the default value on failure.</param>
        /// <param name="warning">Receives the first dimension to fix.</param>
        /// <returns>True when the draft describes a usable capsule.</returns>
        public bool TryGetSettings(out PlayerBodySettings settings, out string warning)
        {
            return PlayerBodySettings.TryCreate(radius, height, out settings, out warning);
        }

        /// <summary>Replaces the draft with the current Body preset values.</summary>
        public void Discard()
        {
            // Reset the draft when the source was deleted or cleared.
            if (source == null)
            {
                originalRadius = 0f;
                originalHeight = 0f;
            }
            else
            {
                // Read invalid dimensions too so they can be fixed in the draft.
                using SerializedObject serialized = new SerializedObject(source);
                ReadDimensions(serialized, out originalRadius, out originalHeight);
            }

            SetDraft(originalRadius, originalHeight);
        }

        #endregion

        #region Apply

        /// <summary>Checks the draft and stages its properties for the shared Apply operation.</summary>
        /// <param name="changes">Receives pending properties for the caller to apply and dispose, if any.</param>
        /// <param name="warning">Receives the reason Apply must stop.</param>
        /// <returns>True when the draft passes the checks, including when there are no edits.</returns>
        public bool TryPrepareApply(out SerializedObject changes, out string warning)
        {
            // Save Body edits only in Edit Mode.
            warning = string.Empty;
            changes = null;
            if (EditorApplication.isPlayingOrWillChangePlaymode || source == null)
            {
                warning = "Apply requires Edit mode and an existing Body preset.";
                return false;
            }

            // Check the entered dimensions before preparing any writes.
            if (!TryGetSettings(out _, out warning))
                return false;

            if (!HasChanges)
                return true;

            // Check whether another editor has changed either saved dimension since the draft loaded.
            SerializedObject serialized = new SerializedObject(source);
            ReadDimensions(serialized, out float currentRadius, out float currentHeight);
            if (!currentRadius.Equals(originalRadius) || !currentHeight.Equals(originalHeight))
            {
                warning = "The Body changed outside this session. Discard to reload its current values.";
                serialized.Dispose();
                return false;
            }

            // Hand the pending properties to the caller for the shared Apply.
            changes = serialized;
            WriteDraft(changes);
            return true;
        }

        #endregion

        #region Serialization

        /// <summary>Copies the pending dimensions for Apply or a preset command.</summary>
        /// <param name="destination">Body properties to fill.</param>
        internal void WriteDraft(SerializedObject destination)
        {
            destination.FindProperty("radius").floatValue = radius;
            destination.FindProperty("height").floatValue = height;
        }

        /// <summary>Reads saved dimensions as entered so invalid values can be corrected.</summary>
        /// <param name="serialized">Source Body properties.</param>
        /// <param name="readRadius">Receives the saved radius.</param>
        /// <param name="readHeight">Receives the saved full height.</param>
        private static void ReadDimensions(SerializedObject serialized, out float readRadius, out float readHeight)
        {
            readRadius = serialized.FindProperty("radius").floatValue;
            readHeight = serialized.FindProperty("height").floatValue;
        }

        #endregion

        #endregion
    }
}
