using System;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits an entry's pages in their own Apply and Discard window.</summary>
    public sealed class DialogueEntryWindow : StudioAssetWindow
    {
        #region Properties

        /// <summary>Asset type accepted by this window.</summary>
        protected override Type AssetType => typeof(DialogueEntry);

        #endregion

        #region Methods

        #region Window

        /// <summary>Opens the selected entry for editing.</summary>
        /// <param name="entry">Page sequence to edit.</param>
        public static void Open(DialogueEntry entry)
        {
            GetWindow<DialogueEntryWindow>("Dialogue Entry").Select(entry);
        }

        /// <summary>Checks page content and tags before saving the entry.</summary>
        /// <param name="proposal">Entry draft to check.</param>
        /// <param name="issue">First page or effect to fix.</param>
        /// <returns>True if the entry can be saved.</returns>
        protected override bool Validate(UnityEngine.ScriptableObject proposal, out string issue)
        {
            return ((DialogueEntry)proposal).TryValidate(out issue);
        }

        #endregion

        #endregion
    }
}
