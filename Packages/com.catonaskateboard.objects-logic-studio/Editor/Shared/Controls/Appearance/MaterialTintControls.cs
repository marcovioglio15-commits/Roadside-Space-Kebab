using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the material tint settings shared by contact and sauce effects.</summary>
    internal static class MaterialTintControls
    {
        #region Methods
        #region Controls
        /// <summary>Shows the tint color, shader property and target renderer when Tint is on.</summary>
        /// <param name="effects">Effect settings containing the tint fields.</param>
        /// <param name="other">True to use a separate sample for the item receiving the effect.</param>
        /// <param name="source">Prefab already provided by the caller, if any.</param>
        /// <param name="selectSource">True to draw a sample picker when needed.</param>
        internal static void Draw(SerializedProperty effects, bool other, GameObject source = null, bool selectSource = true)
        {
            HoverControls.Field(effects, "Tint");
            if (!effects.FindPropertyRelative("Tint").boolValue)
                return;
            if (selectSource)
                source = HierarchyPathMenu.Source(effects, other, source);
            HoverControls.Field(effects, "Multiplier");
            HoverControls.Field(effects, "ColorProperty");
            HierarchyPathMenu.Draw(effects.FindPropertyRelative("RendererPath"), source, false, true);
            HoverControls.Field(effects, "MaterialSlot");
        }
        #endregion
        #endregion
    }
}
