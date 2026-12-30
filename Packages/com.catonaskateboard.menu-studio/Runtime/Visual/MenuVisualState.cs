using System;
using CatOnASkateboard.TweeningStudio;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Stores the look and pose for a resting, focused, pressed or disabled button.</summary>
    [Serializable]
    public sealed class MenuVisualState
    {
        #region Fields
        [Header("Transform")]
        [Tooltip("Optional Tween Preset for this state. Bind Root to the existing button or its content.")]
        public TweenPreset Tween;
        [Tooltip("Scale multiplier applied to the resting pose.")]
        public Vector3 Scale = Vector3.one;
        [Tooltip("Local position offset from the resting pose.")]
        public Vector3 Offset = Vector3.zero;
        [Tooltip("Rotation in degrees added to the resting pose.")]
        public Vector3 Rotation = Vector3.zero;
        [Header("Clip")]
        [Tooltip("Clip to play on the selected button or content root.")]
        public AnimationClip Clip = null;
        [Header("Graphics")]
        [Tooltip("Optional background sprite for this state.")]
        public Sprite Sprite = null;
        [Tooltip("Background graphic tint.")]
        public Color GraphicColor = new Color(0.09f, 0.15f, 0.21f);
        [Header("Text")]
        [Tooltip("Font for this state. Leave empty to use the label's original font.")]
        public Font Font = null;
        [Tooltip("Label size in reference pixels.")]
        [Range(8, 96)]
        public int FontSize = 24;
        [Tooltip("Label style for this state.")]
        public FontStyle FontStyle = FontStyle.Normal;
        [Tooltip("Label color.")]
        public Color TextColor = Color.white;
        #endregion
    }
}
