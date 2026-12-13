using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores how a Hover label is selected, positioned and styled.</summary>
    [Serializable]
    public sealed class HoverConfiguration
    {
        #region Serialized Fields

        [Header("Hover")]
        [Tooltip("Aim checks, label position and show or hide animation.")]
        [SerializeField]
        private HoverSettings settings = new HoverSettings();

        [Tooltip("Text, font, layout and background for the HUD label.")]
        [SerializeField]
        private HoverStyle style = new HoverStyle();

        #endregion

        #region Properties

        /// <summary>Detection and motion settings shared by presets.</summary>
        public HoverSettings Settings => settings;
        /// <summary>Text and layout settings shared by presets.</summary>
        public HoverStyle Style => style;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the active detection and label settings before activation or Apply.</summary>
        /// <param name="warning">First missing or invalid setting.</param>
        /// <returns>True if Hover can use the configuration.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "The hover configuration needs detection and style data.";
            return settings != null && style != null && settings.TryValidate(out warning) && style.TryValidate(out warning);
        }

        #endregion

        #endregion
    }
}
