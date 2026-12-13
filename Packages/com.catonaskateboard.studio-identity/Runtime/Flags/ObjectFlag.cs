using UnityEngine;

namespace CatOnASkateboard.StudioIdentity
{
    /// <summary>Defines a flag that items, recipes and interaction filters can share by asset reference.</summary>
    [CreateAssetMenu(fileName = "Object Flag", menuName = "Object Flag")]
    public sealed class ObjectFlag : ScriptableObject
    {
        #region Fields

        [Header("Object Flag")]
        [Tooltip("Name shown in flag pickers. Renaming the flag keeps existing references connected.")]
        public string DisplayName = "New Flag";
        [Tooltip("Group used by flag pickers and group filters, for example Ingredients or Characters.")]
        public string Group = string.Empty;
        [Tooltip("Short explanation shown when choosing this flag.")]
        [TextArea(1, 3)]
        public string Description = string.Empty;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks whether the flag has a name for the picker.</summary>
        /// <param name="warning">Message shown when the flag has no name.</param>
        /// <returns>True if the name contains text.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.IsNullOrWhiteSpace(DisplayName) ? "Give this object flag a name." : string.Empty;
            return warning.Length == 0;
        }

        /// <summary>Reports a missing flag name when the asset is edited.</summary>
        private void OnValidate()
        {
            if (!TryValidate(out string warning))
                Debug.LogWarning(warning, this);
        }

        #endregion

        #endregion
    }
}
