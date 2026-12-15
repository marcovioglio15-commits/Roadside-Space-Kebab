using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Keeps the original field and pending flag selection until Apply.</summary>
    [Serializable]
    internal sealed class ObjectFlagSelectionDraft
    {
        #region Fields

        [Tooltip("Field location and original flags from the scan.")]
        public ObjectFlagField Field;
        [Tooltip("Saved field signature checked against changes made outside this window.")]
        public string Baseline;
        [Tooltip("Flag selection to write on Apply.")]
        public ObjectFlag[] Values = Array.Empty<ObjectFlag>();
        [Tooltip("Clear a broken single-flag reference even if it already appears as None.")]
        public bool CleanMissing;

        #endregion
        #region Properties

        internal bool Changed => CleanMissing || !Field.Flags.SequenceEqual(Values);

        #endregion
    }
}
