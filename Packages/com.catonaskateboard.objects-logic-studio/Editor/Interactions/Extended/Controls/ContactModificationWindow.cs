using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits a shared contact modification in its own Apply and Discard window.</summary>
    public sealed class ContactModificationWindow : StudioAssetWindow
    {
        #region Properties

        /// <summary>Asset type accepted by this window.</summary>
        protected override System.Type AssetType => typeof(ContactModificationDefinition);

        #endregion
        #region Methods
        #region Window

        /// <summary>Opens the selected contact modification for editing.</summary>
        /// <param name="asset">Shared modification to edit.</param>
        public static void Open(ContactModificationDefinition asset)
        {
            GetWindow<ContactModificationWindow>("Contact Modification").Select(asset);
        }

        /// <summary>Checks the draft's filters, timing and effects before Apply.</summary>
        /// <param name="proposal">Modification draft to check.</param>
        /// <param name="issue">First setting to fix.</param>
        /// <returns>True if the definition can be saved.</returns>
        protected override bool Validate(ScriptableObject proposal, out string issue)
        {
            return ((ContactModificationDefinition)proposal).TryValidate(out issue);
        }

        #endregion
        #endregion
    }
}
