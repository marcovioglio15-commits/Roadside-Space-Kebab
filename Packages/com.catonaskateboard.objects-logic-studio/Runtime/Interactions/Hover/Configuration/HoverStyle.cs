using System;
using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the text and layout applied to the existing HUD label.</summary>
    [Serializable]
    public sealed class HoverStyle
    {
        #region Serialized Fields

        [Header("Text")]
        [Tooltip("Text to show when no interaction text rule matches.")]
        [SerializeField]
        [TextArea]
        private string content = "Inspect";

        [Tooltip("Font for this label. Leave empty to use the HUD's font.")]
        [SerializeField]
        private Font font = null;

        [Tooltip("Font size in pixels at a 1080-pixel viewport height.")]
        [SerializeField]
        private int fontSize = 24;

        [Tooltip("Normal, bold or italic style for the selected font.")]
        [SerializeField]
        private FontStyle fontStyle = FontStyle.Normal;

        [Tooltip("Text colour. Alpha controls how transparent it is.")]
        [SerializeField]
        private Color textColor = Color.white;

        [Tooltip("Where to align the text inside the label.")]
        [SerializeField]
        private TextAnchor alignment = TextAnchor.MiddleCenter;

        [Tooltip("Allow text tags such as bold or colour.")]
        [SerializeField]
        private bool richText = true;

        [Tooltip("Wrap long lines or let them extend past the label.")]
        [SerializeField]
        private HorizontalWrapMode horizontalOverflow = HorizontalWrapMode.Wrap;

        [Tooltip("Clip extra lines or let them extend past the label.")]
        [SerializeField]
        private VerticalWrapMode verticalOverflow = VerticalWrapMode.Overflow;

        [Header("Layout")]
        [Tooltip("Label width and height in pixels at a 1080-pixel viewport height.")]
        [SerializeField]
        private Vector2 size = new Vector2(280f, 64f);

        [Tooltip("Change the text box width and height. Negative values leave more room at the edges.")]
        [SerializeField]
        private Vector2 textSizeOffset = new Vector2(-24f, -12f);

        [Tooltip("Move the text within the label. Pixels are relative to a 1080-pixel viewport.")]
        [SerializeField]
        private Vector2 textOffset = Vector2.zero;

        [Header("Background")]
        [Tooltip("Show the background behind the text.")]
        [SerializeField]
        private bool showBackground = true;

        [Tooltip("Background colour. Alpha controls how transparent it is.")]
        [SerializeField]
        private Color backgroundColor = new Color(0.04f, 0.06f, 0.08f, 0.88f);

        [Tooltip("Sprite behind the text. Leave empty for a solid rectangle.")]
        [SerializeField]
        private Sprite backgroundSprite = null;

        [Tooltip("Simple stretches the sprite. Sliced keeps its border width.")]
        [SerializeField]
        private Image.Type backgroundType = Image.Type.Simple;

        #endregion

        #region Properties

        /// <summary>Default text used when no local label rule matches.</summary>
        internal string Content => content;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks text dimensions, offsets and any enabled background.</summary>
        /// <param name="warning">First style setting that needs a correction.</param>
        /// <returns>True if the HUD label can use this style.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (fontSize <= 0 || !InteractionValues.Finite(size) || size.x <= 0f || size.y <= 0f
                || !InteractionValues.Finite(textOffset) || !InteractionValues.Finite(textSizeOffset)
                || size.x + textSizeOffset.x <= 0f || size.y + textSizeOffset.y <= 0f)
                warning = "Use positive font and label sizes, finite offsets and a text inset smaller than the label.";
            else if (!Finite(textColor) || showBackground && !Finite(backgroundColor))
                warning = "Text and enabled background colors must contain finite values.";
            else if (showBackground && backgroundSprite != null
                && backgroundType != Image.Type.Simple && backgroundType != Image.Type.Sliced)
                warning = "Choose Simple or Sliced for the hover background sprite.";
            return warning.Length == 0;
        }

        /// <summary>Checks colour channels before writing them to a graphic.</summary>
        /// <param name="value">Text or background colour to check.</param>
        /// <returns>True if red, green, blue and alpha are finite.</returns>
        private static bool Finite(Color value)
        {
            return float.IsFinite(value.r) && float.IsFinite(value.g) && float.IsFinite(value.b) && float.IsFinite(value.a);
        }

        #endregion

        #region Label Style

        /// <summary>Updates the HUD's existing text, layout and background.</summary>
        /// <param name="label">Shared HUD label whose references were already checked.</param>
        public void Apply(HoverLabel label)
        {
            Text text = label.Text;
            text.text = content;
            text.font = font != null ? font : label.DefaultFont;
            text.fontSize = fontSize;
            text.fontStyle = fontStyle;
            text.color = textColor;
            text.alignment = alignment;
            text.supportRichText = richText;
            text.horizontalOverflow = horizontalOverflow;
            text.verticalOverflow = verticalOverflow;
            label.Panel.sizeDelta = size;
            text.rectTransform.sizeDelta = textSizeOffset;
            text.rectTransform.anchoredPosition = textOffset;
            // Some HUD labels only have text and a panel.
            if (label.Background == null)
                return;
            label.Background.enabled = showBackground;
            if (!showBackground)
                return;
            label.Background.color = backgroundColor;
            label.Background.sprite = backgroundSprite;
            label.Background.type = backgroundSprite != null ? backgroundType : Image.Type.Simple;
        }

        #endregion

        #endregion
    }
}
