using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Checks that camera look input uses either pointer deltas or a continuous direction.</summary>
    public static class PlayerLookActionCompatibility
    {
        #region Methods

        #region Validation

        /// <summary>Checks the saved bindings before the camera subscribes or the picker shows the action.</summary>
        /// <param name="action">Vector action to inspect before subscribing or presenting it in a menu.</param>
        /// <param name="displacement">True for pointer delta. False for a continuous rate such as a stick.</param>
        /// <returns>True when the action shape and every configured binding have the requested units.</returns>
        public static bool IsCompatible(InputAction action, bool displacement)
        {
            // Pointer and stick values have different units, so keep them in separate actions.
            if (action == null || action.type == InputActionType.Button || action.expectedControlType != "Vector2")
                return false;
            foreach (InputBinding binding in action.bindings)
            {
                if (binding.isPartOfComposite || string.IsNullOrEmpty(binding.effectivePath))
                    continue;
                string layout = binding.isComposite ? null : InputControlPath.TryGetControlLayout(binding.effectivePath);
                bool delta = layout != null && (layout == "Delta" || InputSystem.IsFirstLayoutBasedOnSecond(layout, "Delta"));
                if (delta != displacement)
                    return false;
            }
            return true;
        }

        #endregion

        #endregion
    }
}
