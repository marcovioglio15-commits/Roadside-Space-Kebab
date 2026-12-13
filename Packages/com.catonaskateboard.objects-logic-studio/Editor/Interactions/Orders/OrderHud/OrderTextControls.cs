using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the text style used by catalogs, orders and variants on the board.</summary>
    internal static class OrderTextControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows the text settings when the catalog style or local override is on.</summary>
        /// <param name="style">Catalog, order or variant style in the draft.</param>
        /// <param name="localOverride">True for an order or variant that can override the catalog.</param>
        internal static void Draw(SerializedProperty style, bool localOverride = true)
        {
            HoverControls.Field(style, "Enabled", localOverride ? "Override Board Text" : "Customize Board Text");
            if (!style.FindPropertyRelative("Enabled").boolValue)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            if (OrderSections.Draw(style, "Font & Size", "Font, weight and text size.",
                "Font", "Material", "Style", "Weight", "AutoSize", "MinimumSize", "MaximumSize", "Size"))
                using (new StudioIndentScope())
                {
                    SurfaceInteractionControls.Fields(style, "Font", "Material", "Style", "Weight", "AutoSize");
                    if (style.FindPropertyRelative("AutoSize").boolValue)
                        SurfaceInteractionControls.Fields(style, "MinimumSize", "MaximumSize");
                    else
                        HoverControls.Field(style, "Size");
                }
            if (OrderSections.Draw(style, "Paragraph Layout", "Alignment, wrapping and text overflow.", "Alignment", "Wrapping", "Overflow", "RichText"))
                using (new StudioIndentScope())
                    SurfaceInteractionControls.Fields(style, "Alignment", "Wrapping", "Overflow", "RichText");
            if (OrderSections.Draw(style, "Spacing & Margins", "Space within and around each text row.",
                "CharacterSpacing", "WordSpacing", "LineSpacing", "ParagraphSpacing", "Indent", "SpaceBefore", "SpaceAfter", "Margins"))
                using (new StudioIndentScope())
                {
                    SurfaceInteractionControls.Fields(style, "CharacterSpacing", "WordSpacing", "LineSpacing", "ParagraphSpacing", "Indent", "SpaceBefore", "SpaceAfter");
                    Margins(style.FindPropertyRelative("Margins"));
                }
            if (OrderSections.Draw(style, "Color & Gradient", "Text color and optional colors for each corner.",
                "Color", "UseGradient", "TopLeft", "TopRight", "BottomLeft", "BottomRight"))
                using (new StudioIndentScope())
                {
                    SurfaceInteractionControls.Fields(style, "Color", "UseGradient");
                    if (style.FindPropertyRelative("UseGradient").boolValue)
                        SurfaceInteractionControls.Fields(style, "TopLeft", "TopRight", "BottomLeft", "BottomRight");
                }
        }

        /// <summary>Draws a slider for each side of the text row.</summary>
        /// <param name="margins">TextMeshPro margins in left, top, right and bottom order.</param>
        private static void Margins(SerializedProperty margins)
        {
            Vector4 value = margins.vector4Value;
            EditorGUI.BeginChangeCheck();
            value.x = StudioFieldGUI.Slider(new GUIContent("Left Margin", margins.tooltip), value.x, 0f, 10f);
            value.y = StudioFieldGUI.Slider(new GUIContent("Top Margin", margins.tooltip), value.y, 0f, 10f);
            value.z = StudioFieldGUI.Slider(new GUIContent("Right Margin", margins.tooltip), value.z, 0f, 10f);
            value.w = StudioFieldGUI.Slider(new GUIContent("Bottom Margin", margins.tooltip), value.w, 0f, 10f);
            if (EditorGUI.EndChangeCheck())
                margins.vector4Value = value;
        }

        #endregion
        #endregion
    }
}
