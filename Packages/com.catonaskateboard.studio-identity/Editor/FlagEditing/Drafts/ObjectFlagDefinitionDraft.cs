using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Keeps a draft copy of one flag until the window applies its edits.</summary>
    [Serializable]
    internal sealed class ObjectFlagDefinitionDraft
    {
        #region Fields

        [Tooltip("Saved flag being edited. Empty when creating a flag.")]
        public ObjectFlag Source;
        [Tooltip("Editable flag copy used by the window.")]
        public ObjectFlag Working;
        [Tooltip("Original flag data used to spot an outside edit.")]
        public string Baseline;
        [Tooltip("Definition is new and has no project asset yet.")]
        public bool Created;
        [Tooltip("Definition will be removed on Apply.")]
        public bool Deleted;

        #endregion
        #region Properties

        internal ObjectFlag Identity => Created ? Working : Source;
        internal bool Changed => Created ? !Deleted : Deleted || Working != null && JsonUtility.ToJson(Working) != Baseline;

        #endregion
    }
}
