using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the input, scatter, and camera motion for dismantling a recipe.</summary>
    [Serializable]
    public sealed class AssemblyDismantleSettings
    {
        #region Fields

        [Header("Dismantling")]
        [Tooltip("Button that dismantles the recipe on its station. Leave empty to disable.")]
        public InputActionReference Action;
        [Tooltip("Allow dismantling before the recipe is ready, including while ingredients wait for a recipe choice.")]
        public bool AllowUnfinished = true;
        [Tooltip("Hold the button to dismantle. Turn off to use a press.")]
        public bool Hold;
        [Tooltip("Seconds to hold while aiming at the same recipe.")]
        [Range(0.1f, 5f)]
        public float Duration = 0.6f;
        [Tooltip("Upward speed in metres per second as the ingredients separate.")]
        [Range(0.1f, 4f)]
        public float Lift = 1.4f;
        [Tooltip("Outward speed in metres per second as the ingredients separate.")]
        [Range(0f, 3f)]
        public float Spread = 0.65f;

        [Header("Camera")]
        [Tooltip("Move the camera over the dish and scatter the ingredients at the strike.")]
        public bool CameraImpact;
        [Tooltip("Total time for the flight, strike and return, in seconds.")]
        [Range(0.25f, 2f)]
        public float CameraDuration = 0.92f;
        [Tooltip("Height added to the flight arc, in metres.")]
        [Range(0.1f, 1.5f)]
        public float CameraArcHeight = 0.78f;
        [Tooltip("Minimum camera height above the dish at the strike, in metres.")]
        [Range(0.08f, 0.6f)]
        public float CameraClearance = 0.19f;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the button and the settings used to dismantle the recipe.</summary>
        /// <param name="assembly">Button used for prolonged assembly.</param>
        /// <param name="warning">First setting that needs a fix.</param>
        /// <returns>True if dismantling is disabled or the settings are valid.</returns>
        internal bool TryValidate(InputActionReference assembly, out string warning)
        {
            warning = string.Empty;
            if (Action == null)
                return true;
            if (Action.action == null || Action.action.type != InputActionType.Button || Action.action.id == assembly.action.id)
                warning = "Choose a dismantle Button distinct from the assembly Button.";
            else if (Hold && !InteractionValues.Positive(Duration) || !InteractionValues.Positive(Lift)
                || !float.IsFinite(Spread) || Spread < 0f)
                warning = "Dismantling requires valid hold and launch values.";
            else if (CameraImpact && (!InteractionValues.Positive(CameraDuration) || !InteractionValues.Positive(CameraArcHeight)
                || !InteractionValues.Positive(CameraClearance)))
                warning = "Choose positive, finite values for camera duration, arc height and clearance.";
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}
