using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the hold needed to finish a ready recipe and the HUD shown during that hold.</summary>
    [Serializable]
    public sealed class AssemblyChargeSettings
    {
        #region Fields

        [Header("Prolonged Assembly")]
        [Tooltip("Button to hold while aiming at a ready recipe. The observer finds it in the player's actions.")]
        public InputActionReference Action;
        [Tooltip("Reach and aim rules checked for the whole hold.")]
        public TransferTargetSettings Target = new TransferTargetSettings();
        [Tooltip("Gameplay seconds the button must stay held. Losing aim or changing the recipe cancels the hold.")]
        [Range(0.1f, 10f)]
        public float Duration = 1.5f;
        [Tooltip("After reaching full charge, wait for button release. An early release cancels the attempt.")]
        public bool CompleteOnRelease;
        [Tooltip("Pick up the finished product if Grab uses the same press.")]
        public bool GrabOnComplete = true;

        [Header("Charge HUD")]
        [Tooltip("Show the charge ring on the observer's scene HUD.")]
        public bool ShowHud = true;
        [Tooltip("Icon at the center of the ring. Leave empty to show a check mark.")]
        public Sprite Icon;
        [Tooltip("Color of the center icon.")]
        public Color IconColor = Color.white;
        [Tooltip("Color of the moving progress arc.")]
        public Color RingColor = new Color(1f, 0.75f, 0.2f, 1f);
        [Tooltip("Color of the full circular track beneath the progress arc.")]
        public Color TrackColor = new Color(0f, 0f, 0f, 0.65f);
        [Tooltip("Diameter in pixels at the HUD reference resolution.")]
        [Range(24f, 192f)]
        public float Size = 64f;
        [Tooltip("Ring thickness as a fraction of its outer radius.")]
        [Range(0.02f, 0.4f)]
        public float Thickness = 0.12f;
        [Tooltip("Horizontal offset from the view center, in reference pixels.")]
        [Range(-600f, 600f)]
        public float OffsetX;
        [Tooltip("Vertical offset from the view center, in reference pixels.")]
        [Range(-400f, 400f)]
        public float OffsetY = -80f;
        [Tooltip("Empty the ring while charging instead of filling it.")]
        public bool Drain;
        [Tooltip("Advance the arc clockwise from the top of the circle.")]
        public bool Clockwise = true;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the hold action, duration, targeting and HUD settings before a recipe can charge.</summary>
        /// <param name="warning">First missing or invalid charge setting.</param>
        /// <returns>True if the action, target and enabled HUD settings are valid.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Prolonged Assembly requires a Button action and a positive finite duration.";
            if (Action == null || Action.action == null || Action.action.type != InputActionType.Button
                || !InteractionValues.Positive(Duration))
                return false;
            warning = "Configure prolonged assembly targeting.";
            if (Target == null || !Target.TryValidate(out warning))
                return false;
            warning = "Charge HUD needs a positive size, thickness between zero and one, finite offsets and colors.";
            if (ShowHud && (!InteractionValues.Positive(Size) || !float.IsFinite(Thickness) || Thickness <= 0f || Thickness >= 1f
                || !float.IsFinite(OffsetX) || !float.IsFinite(OffsetY) || !Finite(IconColor) || !Finite(RingColor) || !Finite(TrackColor)))
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks that the ring and icon can use the configured color.</summary>
        /// <param name="color">Configured UI tint.</param>
        /// <returns>True when each color channel is finite.</returns>
        private static bool Finite(Color color)
        {
            return float.IsFinite(color.r) && float.IsFinite(color.g) && float.IsFinite(color.b) && float.IsFinite(color.a);
        }

        #endregion

        #endregion
    }
}
