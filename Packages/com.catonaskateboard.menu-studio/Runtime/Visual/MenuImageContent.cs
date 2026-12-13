using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Sets the content sprites and tints for a button found by name.</summary>
    [Serializable]
    public sealed class MenuImageContent
    {
        #region Fields
        [Header("Identity")]
        [Tooltip("Button object name in the scene, such as Play or Resume.")]
        public string ButtonId = "";
        [Tooltip("Keep the source image proportions.")]
        public bool PreserveAspect = true;
        [Header("State Images")]
        [Tooltip("Image shown at rest.")]
        public Sprite Normal = null;
        [Tooltip("Image used on focus. Leave empty to use Normal.")]
        public Sprite Hover = null;
        [Tooltip("Image used while pressed. Leave empty to use Normal.")]
        public Sprite Pressed = null;
        [Tooltip("Image used when the button is disabled. Leave empty to use Normal.")]
        public Sprite Disabled = null;
        [Header("State Tints")]
        [Tooltip("Normal image tint.")]
        public Color NormalColor = Color.white;
        [Tooltip("Focused image tint.")]
        public Color HoverColor = Color.white;
        [Tooltip("Pressed image tint.")]
        public Color PressedColor = Color.white;
        [Tooltip("Disabled image tint.")]
        public Color DisabledColor = new Color(1f, 1f, 1f, 0.45f);
        #endregion
    }
}
