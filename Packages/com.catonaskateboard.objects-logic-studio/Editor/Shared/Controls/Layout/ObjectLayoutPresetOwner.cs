using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets a layout save to its preset after the preset window closes.</summary>
    [Serializable]
    internal sealed class ObjectLayoutPresetOwner
    {
        #region Fields

        [Header("Preset")]
        [Tooltip("Sample used to find the preset's local references.")]
        public GameObject Preview;
        [Tooltip("Preset that receives the saved layout.")]
        public ObjectGroupPreset Preset;
        [Tooltip("Group containing the fields this layout can edit.")]
        public ObjectGroupInfo Group;
        [Tooltip("Saved preset version used to detect outside edits.")]
        public string Stamp;
        [Tooltip("Whether the sample can resolve the local references needed to save.")]
        public bool CanSave;

        #endregion

        #region Methods

        #region Persistence

        /// <summary>Saves the layout fields and updates the version used to check for conflicts.</summary>
        /// <param name="document">Preset draft kept open by the layout.</param>
        /// <param name="proposal">Copy of the draft with the new poses.</param>
        /// <param name="paths">Layout fields to save.</param>
        /// <param name="fillThreshold">Item count for Actual Item Fill, if used by this layout.</param>
        internal void Apply(ObjectWorkspace document, ObjectWorkspace proposal, string[] paths, int fillThreshold)
        {
            Stamp = ObjectGroupPresetStore.WriteLayout(Preset, Group, document, proposal, paths, fillThreshold, Stamp, CanSave, out _);
        }

        #endregion

        #endregion
    }
}
