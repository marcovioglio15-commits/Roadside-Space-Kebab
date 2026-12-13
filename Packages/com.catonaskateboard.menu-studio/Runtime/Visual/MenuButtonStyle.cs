using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Sets how the buttons in one menu look, move and sound on focus or press.</summary>
    [Serializable]
    public sealed class MenuButtonStyle
    {
        #region Fields
        [Header("Availability")]
        [Tooltip("Apply this button style on top of the built-in Button states.")]
        public bool Enabled = true;
        [Header("Content")]
        [Tooltip("Use the label or the per-button state images.")]
        public MenuContentMode ContentMode = MenuContentMode.Text;
        [Tooltip("Image sets matched to buttons by their object names.")]
        public List<MenuImageContent> Images = new List<MenuImageContent>();
        [Header("Motion")]
        [Tooltip("Transform transitions, clips, both or no animation.")]
        public MenuMotionMode Motion = MenuMotionMode.Transform;
        [Tooltip("Animate the whole button or only its content.")]
        public MenuMotionTarget MotionTarget = MenuMotionTarget.WholeButton;
        [Tooltip("Seconds used to blend between button poses.")]
        [Range(0f, 2f)]
        public float TransitionSeconds = 0.12f;
        [Tooltip("Keep button motion running while the game is paused.")]
        public bool UnscaledTime = true;
        [Tooltip("Move from the resting pose to the hover pose and back while focused.")]
        public bool HoverPulse = false;
        [Tooltip("Duration of one complete hover pulse.")]
        [Range(0.01f, 3f)]
        public float PulseSeconds = 0.34f;
        [Tooltip("Number of pulses before returning to the resting pose when Loop Pulse is off.")]
        [Range(1, 12)]
        public int PulseCycles = 1;
        [Tooltip("Repeat hover pulses while selected.")]
        public bool LoopPulse = false;
        [Header("Appearance")]
        [Tooltip("Override the button background sprite in each state.")]
        public bool OverrideSprites = false;
        [Tooltip("Hide the button background when its state has no sprite. The button stays clickable.")]
        public bool AllowEmptySprites = false;
        [Tooltip("Apply per-state background tints.")]
        public bool OverrideGraphicColors = true;
        [Tooltip("Apply per-state label fonts, sizes, styles and colors.")]
        public bool OverrideText = true;
        [Header("States")]
        [Tooltip("Normal button appearance.")]
        public MenuVisualState Normal = new MenuVisualState();
        [Tooltip("Pointer hover and keyboard or gamepad focus.")]
        public MenuVisualState Hover = new MenuVisualState { Scale = new Vector3(1.04f, 1.04f, 1f), GraphicColor = new Color(0.18f, 0.35f, 0.45f), FontStyle = FontStyle.Bold, FontSize = 26 };
        [Tooltip("Pressed button appearance.")]
        public MenuVisualState Pressed = new MenuVisualState { Scale = new Vector3(0.97f, 0.97f, 1f), GraphicColor = new Color(0.15f, 0.6f, 0.65f) };
        [Tooltip("Look of a button the player cannot press.")]
        public MenuVisualState Disabled = new MenuVisualState { GraphicColor = new Color(0.1f, 0.12f, 0.15f, 0.45f), TextColor = new Color(1f, 1f, 1f, 0.45f) };
        [Header("Audio Signals")]
        [Tooltip("Optional event key for mouse hover or navigation selection. Empty uses Audio Studio's UI hover setting.")]
        public string HoverCue = "";
        [Tooltip("Optional event key for a confirmed action. Empty uses Audio Studio's UI confirmation setting.")]
        public string PressCue = "";
        #endregion
    }
}
