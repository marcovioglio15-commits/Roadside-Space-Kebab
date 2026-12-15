using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Gives a set of effect values a name within its own token category.</summary>
    [Serializable]
    public sealed class DialogueNamedTextEffect : DialogueTextEffectValues
    {
        #region Fields

        [Tooltip("Name used by tokens in this category. Names ignore letter case and cannot contain brackets, slashes or equals signs.")]
        public string Name;

        #endregion
    }
}
