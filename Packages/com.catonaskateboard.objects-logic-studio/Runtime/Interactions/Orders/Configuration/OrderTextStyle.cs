using System;
using TMPro;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the font, layout and colours for catalog or order text on the board.</summary>
    [Serializable]
    public sealed class OrderTextStyle
    {
        #region Fields

        [Header("Board Text")]
        [Tooltip("Use this style. With it off, orders inherit the catalog style and the catalog inherits the board style.")]
        public bool Enabled;
        [Tooltip("Font asset for the paragraph. Leave empty to keep the board's font.")]
        public TMP_FontAsset Font;
        [Tooltip("Optional material for the font's outline, shadow or face.")]
        public Material Material;
        [Tooltip("Paragraph colour and opacity.")]
        public Color Color = Color.white;
        [Tooltip("Font styles such as bold, italic and underline.")]
        public FontStyles Style;
        [Tooltip("Font weight, if supported by the selected font.")]
        public FontWeight Weight = FontWeight.Regular;
        [Tooltip("Font size in TextMesh Pro points when Auto Size is off.")]
        [Range(0.1f, 120f)]
        public float Size = 3f;
        [Tooltip("Fit the text in the paragraph box using the minimum and maximum sizes.")]
        public bool AutoSize;
        [Tooltip("Smallest font size Auto Size can use.")]
        [Range(0.1f, 120f)]
        public float MinimumSize = 1f;
        [Tooltip("Largest font size Auto Size can use.")]
        [Range(0.1f, 120f)]
        public float MaximumSize = 3f;
        [Tooltip("Where to place the text within the paragraph box.")]
        public TextAlignmentOptions Alignment = TextAlignmentOptions.TopLeft;
        [Tooltip("How long text wraps across lines.")]
        public TextWrappingModes Wrapping = TextWrappingModes.Normal;
        [Tooltip("What to do when text still exceeds the box after wrapping and sizing.")]
        public TextOverflowModes Overflow = TextOverflowModes.Overflow;
        [Tooltip("Allow TextMesh Pro tags such as bold or colour.")]
        public bool RichText = true;
        [Header("Spacing")]
        [Tooltip("Extra space between characters, in font units.")]
        [Range(-20f, 40f)]
        public float CharacterSpacing;
        [Tooltip("Extra space between words, in font units.")]
        [Range(-20f, 40f)]
        public float WordSpacing;
        [Tooltip("Extra space between lines, in font units.")]
        [Range(-20f, 100f)]
        public float LineSpacing;
        [Tooltip("Extra space after a paragraph break within this text box, in font units.")]
        [Range(0f, 100f)]
        public float ParagraphSpacing;
        [Tooltip("Left indent in the board slot's local units.")]
        [Range(0f, 10f)]
        public float Indent;
        [Tooltip("Gap above this paragraph in the board's local units.")]
        [Range(0f, 5f)]
        public float SpaceBefore;
        [Tooltip("Gap below this paragraph in the board's local units.")]
        [Range(0f, 5f)]
        public float SpaceAfter;
        [Tooltip("Left, top, right and bottom margins inside the text box.")]
        public Vector4 Margins;
        [Header("Vertex Gradient")]
        [Tooltip("Blend four corner colours across each letter and multiply them by the text colour.")]
        public bool UseGradient;
        [Tooltip("Colour at the top-left corner of each letter.")]
        public Color TopLeft = Color.white;
        [Tooltip("Colour at the top-right corner of each letter.")]
        public Color TopRight = Color.white;
        [Tooltip("Colour at the bottom-left corner of each letter.")]
        public Color BottomLeft = Color.white;
        [Tooltip("Colour at the bottom-right corner of each letter.")]
        public Color BottomRight = Color.white;

        #endregion
        #region Methods
        #region Text Style

        /// <summary>Picks a style for each paragraph, including separate styles inside a combo.</summary>
        /// <param name="local">Order or variant style, if present.</param>
        /// <param name="shared">Catalog style used when the local style is off.</param>
        /// <returns>Enabled local or catalog style, or null to keep the board's style.</returns>
        internal static OrderTextStyle Resolve(OrderTextStyle local, OrderTextStyle shared)
        {
            return local is { Enabled: true } ? local : shared is { Enabled: true } ? shared : null;
        }

        /// <summary>Styles an existing board paragraph when this override is enabled.</summary>
        /// <param name="text">Board text component already reset to its starting style.</param>
        internal void Apply(TMP_Text text)
        {
            if (!Enabled)
                return;
            if (Font != null)
                text.font = Font;
            if (Material != null)
                text.fontSharedMaterial = Material;
            // Text settings use the shared font and material assets selected above.
            text.color = Color;
            text.fontStyle = Style;
            text.fontWeight = Weight;
            text.fontSize = Size;
            text.enableAutoSizing = AutoSize;
            text.fontSizeMin = MinimumSize;
            text.fontSizeMax = MaximumSize;
            text.alignment = Alignment;
            text.textWrappingMode = Wrapping;
            text.overflowMode = Overflow;
            text.richText = RichText;
            text.characterSpacing = CharacterSpacing;
            text.wordSpacing = WordSpacing;
            text.lineSpacing = LineSpacing;
            text.paragraphSpacing = ParagraphSpacing;
            text.margin = Margins;
            text.enableVertexGradient = UseGradient;
            text.colorGradient = new VertexGradient(TopLeft, TopRight, BottomLeft, BottomRight);
        }

        /// <summary>Saves the empty board's text settings before it draws an order.</summary>
        /// <param name="text">Paragraph supplying the board defaults.</param>
        /// <returns>Style to restore when the board is cleared or reused.</returns>
        internal static OrderTextStyle Capture(TMP_Text text)
        {
            return new OrderTextStyle
            {
                Enabled = true, Font = text.font, Material = BaselineMaterial(text), Color = text.color,
                Style = text.fontStyle, Weight = text.fontWeight, Size = text.fontSize, AutoSize = text.enableAutoSizing,
                MinimumSize = text.fontSizeMin, MaximumSize = text.fontSizeMax, Alignment = text.alignment,
                Wrapping = text.textWrappingMode, Overflow = text.overflowMode, RichText = text.richText,
                CharacterSpacing = text.characterSpacing, WordSpacing = text.wordSpacing,
                LineSpacing = text.lineSpacing, ParagraphSpacing = text.paragraphSpacing, Margins = text.margin,
                UseGradient = text.enableVertexGradient, TopLeft = text.colorGradient.topLeft,
                TopRight = text.colorGradient.topRight, BottomLeft = text.colorGradient.bottomLeft,
                BottomRight = text.colorGradient.bottomRight
            };
        }

        /// <summary>Gets the starting material that matches the paragraph's font.</summary>
        /// <param name="text">Board paragraph whose material may still use an old font.</param>
        /// <returns>Saved material if it matches the font, or the font's default material.</returns>
        private static Material BaselineMaterial(TMP_Text text)
        {
            // TextMesh Pro can still have an old material before an inactive slot first opens.
            Material material = text.fontSharedMaterial;
            return text.font != null && (material == null || material.mainTexture != text.font.atlasTexture)
                ? text.font.material : material;
        }

        #endregion
        #region Validation

        /// <summary>Checks font sizes, spacing and material for an enabled style.</summary>
        /// <param name="warning">First text setting that needs a correction.</param>
        /// <returns>True if the style is off or usable by one board paragraph.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            if (!InteractionValues.Positive(Size) || AutoSize && (!InteractionValues.Positive(MinimumSize)
                || !InteractionValues.Positive(MaximumSize) || MaximumSize < MinimumSize)
                || !float.IsFinite(CharacterSpacing) || !float.IsFinite(WordSpacing) || !float.IsFinite(LineSpacing)
                || !SpawnFlowPlan.Duration(ParagraphSpacing) || !SpawnFlowPlan.Duration(Indent)
                || !SpawnFlowPlan.Duration(SpaceBefore) || !SpawnFlowPlan.Duration(SpaceAfter)
                || !float.IsFinite(Margins.x) || !float.IsFinite(Margins.y) || !float.IsFinite(Margins.z) || !float.IsFinite(Margins.w))
                warning = "Use finite text spacing, positive font sizes and ordered automatic size limits.";
            else if (Material != null && Font != null && Material.mainTexture != Font.atlasTexture)
                warning = "Choose a material preset using the selected font's atlas texture.";
            else if (Overflow == TextOverflowModes.Linked)
                warning = "Choose an overflow mode other than Linked for a board paragraph.";
            return warning.Length == 0;
        }

        #endregion
        #endregion
    }
}
