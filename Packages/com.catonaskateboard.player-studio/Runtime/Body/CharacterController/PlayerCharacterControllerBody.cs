using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Checks and applies the Player Studio body size to an existing CharacterController.</summary>
    public static class PlayerCharacterControllerBody
    {
        #region Methods

        #region Validation

        /// <summary>Checks whether the player in its current pose can use the body size.</summary>
        /// <param name="controller">CharacterController assigned on the player root.</param>
        /// <param name="owner">Player root transform.</param>
        /// <param name="settings">Body radius and height to check.</param>
        /// <param name="warning">Explains the first problem with the size, component, or pose.</param>
        /// <returns>True when the current player can use the requested capsule.</returns>
        public static bool TryValidate(CharacterController controller, Transform owner, PlayerBodySettings settings, out string warning)
        {
            return TryValidate(controller, owner, settings, owner != null ? owner.lossyScale : Vector3.zero,
                owner != null ? owner.up : Vector3.zero, out warning);
        }

        /// <summary>Checks a draft pose and capsule before the editor applies them.</summary>
        /// <param name="controller">CharacterController assigned on the player root.</param>
        /// <param name="owner">Player root used to check component ownership.</param>
        /// <param name="settings">Proposed capsule dimensions.</param>
        /// <param name="worldScale">World scale of the proposed root.</param>
        /// <param name="worldUp">Up direction of the proposed root rotation.</param>
        /// <param name="warning">Explains why the proposed setup cannot be used.</param>
        /// <returns>True when the pose and size can be applied to this controller.</returns>
        public static bool TryValidate(CharacterController controller, Transform owner, PlayerBodySettings settings,
            Vector3 worldScale, Vector3 worldUp, out string warning)
        {
            // A default settings value can reach this method with a zero radius.
            if (!PlayerBodySettings.TryCreate(settings.Radius, settings.Height, out _, out warning))
                return false;

            // The player root marks the capsule's feet.
            if (controller == null || owner == null || controller.transform != owner)
            {
                warning = "Assign a CharacterController on the same GameObject as the Player Host.";
                return false;
            }

            // The capsule must stay upright at world scale one. Turning around its up axis is fine.
            if (worldScale != Vector3.one || worldUp != Vector3.up)
            {
                warning = "The CharacterController body requires unit world scale and an upright root. Rotate or scale a visual child instead.";
                return false;
            }

            // A Rigidbody on the root or above it would also move the player.
            if (owner.GetComponentInParent<Rigidbody>(true) != null)
            {
                warning = "Remove the Rigidbody from this root or its ancestors before using the CharacterController body binding.";
                return false;
            }

            // Check the step offset against the new height before Unity receives either dimension.
            if (!float.IsFinite(controller.stepOffset) || controller.stepOffset < 0f || controller.stepOffset > settings.Height)
            {
                warning = "CharacterController Step Offset must be finite, non-negative and no greater than the Body height.";
                return false;
            }

            return true;
        }

        #endregion

        #region Configuration

        /// <summary>Checks and applies the requested capsule size to the player.</summary>
        /// <param name="controller">Existing CharacterController to configure.</param>
        /// <param name="owner">Player root used to verify the component and pose.</param>
        /// <param name="settings">Body radius and height to set.</param>
        /// <param name="warning">Explains why the size could not be applied.</param>
        /// <returns>True when the new size was applied.</returns>
        public static bool TryConfigure(CharacterController controller, Transform owner, PlayerBodySettings settings, out string warning)
        {
            if (!TryValidate(controller, owner, settings, out warning))
                return false;

            ApplyValidated(controller, settings);
            return true;
        }

        /// <summary>Writes the checked radius, height, and center to the CharacterController.</summary>
        /// <param name="controller">Component accepted by the body check.</param>
        /// <param name="settings">Body size accepted by the same check.</param>
        internal static void ApplyValidated(CharacterController controller, PlayerBodySettings settings)
        {
            // Recompute the center from the new height to keep the root at the feet.
            controller.radius = settings.Radius;
            controller.height = settings.Height;
            controller.center = settings.Center;
        }

        #endregion

        #endregion
    }
}
