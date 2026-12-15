using UnityEditor;
using UnityEngine;

namespace RoadsideSpaceKebab.Editor
{
    /// <summary>Adds tooltips to project shader properties in the material Inspector.</summary>
    public sealed class RoadsideHintDrawer : MaterialPropertyDrawer
    {
        #region Fields
        private static readonly System.Collections.Generic.Dictionary<string, GUIContent> hints =
            new System.Collections.Generic.Dictionary<string, GUIContent>
            {
                { "_MainText", new GUIContent(string.Empty, "Source texture for the Color Picker material.") },
                { "_Base_Color", new GUIContent(string.Empty, "Base texture for the character.") },
                { "_Alpha_Mask", new GUIContent(string.Empty, "Controls which areas of the character are visible. Spray reads it when the material sets SprayMask.") },
                { "_Fog_Tiling_And_Offset_Speed_1", new GUIContent(string.Empty, "First fog layer. X and Y set texture tiling. Z and W set scroll speed.") },
                { "_Fog_Tiling_And_Offset_Speed_2", new GUIContent(string.Empty, "Second fog layer. X and Y set texture tiling. Z and W set scroll speed.") },
                { "_Fog_Tiling_And_Offset_Speed_3", new GUIContent(string.Empty, "Third fog layer. X and Y set texture tiling. Z and W set scroll speed.") },
                { "_Color", new GUIContent(string.Empty, "Tint for all three fog layers.") },
                { "_FogTexture", new GUIContent(string.Empty, "Pattern sampled by all three fog layers.") },
                { "_Luminosity_Intensity", new GUIContent(string.Empty, "Brightness of the fog.") },
                { "_Fog_Power", new GUIContent(string.Empty, "Contrast between dense fog and clear areas.") },
                { "_Depth_Fade_Distance", new GUIContent(string.Empty, "Distance over which fog fades near geometry.") },
            };

        #endregion
        #region Methods
        #region Material Inspector

        /// <summary>Uses the standard material field height so texture previews fit.</summary>
        /// <param name="property">Property drawn by Unity.</param>
        /// <param name="label">Display name of the property.</param>
        /// <param name="editor">Inspector drawing the material.</param>
        /// <returns>Default field height in editor points.</returns>
        public override float GetPropertyHeight(MaterialProperty property, string label, MaterialEditor editor)
        {
            return MaterialEditor.GetDefaultPropertyHeight(property);
        }

        /// <summary>Draws the standard field and adds a tooltip over the label.</summary>
        /// <param name="position">Rectangle allocated to the property.</param>
        /// <param name="property">Material property to draw.</param>
        /// <param name="label">Display name drawn by Unity.</param>
        /// <param name="editor">Inspector that owns the field.</param>
        public override void OnGUI(Rect position, MaterialProperty property, string label, MaterialEditor editor)
        {
            editor.DefaultShaderProperty(position, property, label);

            // Put the tooltip in the label area so the usual field keeps handling edits.
            if (Event.current.type == EventType.Repaint && hints.TryGetValue(property.name, out GUIContent hint))
            {
                position.width = Mathf.Min(position.width, EditorGUIUtility.labelWidth);
                position.height = EditorGUIUtility.singleLineHeight;
                GUI.Label(position, hint, GUIStyle.none);
            }
        }

        #endregion
        #endregion
    }
}
