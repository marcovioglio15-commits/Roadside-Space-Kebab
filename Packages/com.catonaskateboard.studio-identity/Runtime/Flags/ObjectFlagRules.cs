using System.Collections.Generic;

namespace CatOnASkateboard.StudioIdentity
{
    /// <summary>Chooses whether one or every selected flag must be present.</summary>
    public enum ObjectFlagMatch { Any, All }
    /// <summary>Chooses how a successful interaction updates an object's runtime flags.</summary>
    public enum ObjectFlagOperation { Replace, Add, Remove, Toggle, Clear }

    /// <summary>Checks the flag lists and operations used by identities and interaction filters.</summary>
    public static class ObjectFlagRules
    {
        #region Methods

        #region Validation

        /// <summary>Checks that an operation read from a preset can change an identity.</summary>
        /// <param name="operation">Change requested by the caller.</param>
        /// <returns>True for a defined operation.</returns>
        public static bool IsValidOperation(ObjectFlagOperation operation)
        {
            return operation is ObjectFlagOperation.Replace or ObjectFlagOperation.Add or ObjectFlagOperation.Remove
                or ObjectFlagOperation.Toggle or ObjectFlagOperation.Clear;
        }

        /// <summary>Checks a flag list before a tool applies it or an interaction uses it.</summary>
        /// <param name="flags">Proposed flag selection.</param>
        /// <param name="allowEmpty">Whether an empty identity or filter is permitted.</param>
        /// <param name="warning">Message that identifies the first missing, repeated or unnamed flag.</param>
        /// <returns>True if the list and each flag pass the check.</returns>
        public static bool TryValidate(IReadOnlyList<ObjectFlag> flags, bool allowEmpty, out string warning)
        {
            warning = "The object flag selection is missing.";
            if (flags == null)
                return false;
            warning = "Select at least one object flag.";
            if (!allowEmpty && flags.Count == 0)
                return false;
            // Report the selected entry as saved so it is easy to find in the picker.
            HashSet<ObjectFlag> unique = new HashSet<ObjectFlag>();
            for (int index = 0; index < flags.Count; index++)
            {
                ObjectFlag flag = flags[index];
                if (flag == null)
                {
                    warning = $"Object flag entry {index + 1} is unassigned or references a deleted asset.";
                    return false;
                }
                if (!unique.Add(flag))
                {
                    warning = $"Object flag '{flag.DisplayName}' is selected more than once (entry {index + 1}).";
                    return false;
                }
                if (!flag.TryValidate(out warning))
                {
                    warning = $"Object flag entry {index + 1}: {warning}";
                    return false;
                }
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
