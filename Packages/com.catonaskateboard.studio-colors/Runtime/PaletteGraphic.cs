using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.StudioColors
{
    /// <summary>Applies a palette color to a Unity UI graphic when it becomes active.</summary>
    [DisallowMultipleComponent]
    public sealed class PaletteGraphic : MonoBehaviour
    {
        #region Fields
        [Header("Color Binding")]
        [Tooltip("Palette to look up when this graphic opens.")]
        [SerializeField]
        private ColorPalette palette = null;
        [Tooltip("Existing Image, Text or TMP graphic to color.")]
        [SerializeField]
        private Graphic target = null;
        [Tooltip("Exact key of the color to apply.")]
        [SerializeField]
        private string key = string.Empty;
        #endregion

        #region Methods
        #region Lifecycle
        /// <summary>Applies the palette color each time this object is enabled.</summary>
        private void OnEnable()
        {
            Apply();
        }

        /// <summary>Looks up the current key again after a palette or theme change.</summary>
        public void Apply()
        {
            if (palette != null && target != null && palette.TryGet(key, out Color color))
                target.color = color;
        }
        #endregion
        #endregion
    }
}
