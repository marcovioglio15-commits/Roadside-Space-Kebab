using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Keeps edits to the list of named flag groups until Apply.</summary>
    [Serializable]
    internal sealed class ObjectFlagGroupDraft
    {
        #region Fields

        [Tooltip("Preset that saves groups, including groups with no flags yet.")]
        public ObjectFlagGroupsPreset Source;
        [Tooltip("Original named groups.")]
        public List<string> Baseline = new List<string>();
        [Tooltip("Group names to write on Apply.")]
        public List<string> Values = new List<string>();

        #endregion
        #region Properties

        internal bool Changed => !Baseline.SequenceEqual(Values);

        #endregion
    }
}
