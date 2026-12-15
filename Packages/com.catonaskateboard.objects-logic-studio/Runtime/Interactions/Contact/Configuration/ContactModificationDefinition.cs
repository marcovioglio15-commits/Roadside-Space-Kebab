using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores a contact rule that can be shared by several objects.</summary>
    [CreateAssetMenu(menuName = "Objects Logic Studio/Contact Modification")]
    public sealed class ContactModificationDefinition : ScriptableObject
    {
        #region Fields

        [Header("Contact Modification")]
        [Tooltip("Flag filters, timing and changes to apply when contact matches.")]
        public ContactModificationRule Settings = new ContactModificationRule();

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks the rule settings before it is applied to an object.</summary>
        /// <param name="warning">Receives the first setting to fix.</param>
        /// <returns>True when the shared rule passes.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Configure this contact modification.";
            return Settings != null && Settings.TryValidate(out warning);
        }

        #endregion
        #endregion
    }
}
