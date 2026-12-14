using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits a color saved on a dialogue graph item.</summary>
    internal sealed class DialogueGraphColors : EditorWindow
    {
        #region State

        private Action<Color> apply;
        private Color color;

        #endregion

        #region Methods

        #region Color Editing

        /// <summary>Adds color actions to a block or arrow context menu.</summary>
        /// <param name="menu">Menu opened at the clicked graph item.</param>
        /// <param name="prefix">Path used when several arrows share the clicked point.</param>
        /// <param name="color">Current custom or default color.</param>
        /// <param name="custom">Whether the item uses a custom color.</param>
        /// <param name="change">Callback that saves a custom color or restores the default.</param>
        internal static void AddMenu(GenericMenu menu, string prefix, Color color, bool custom, Action<Color?> change)
        {
            menu.AddItem(new GUIContent(prefix + "Color/Custom…"), custom, () => Open(color, value => change(value)));
            menu.AddItem(new GUIContent(prefix + "Color/Copy Color"), false, () => DialogueGraphClipboard.Color = color);
            if (DialogueGraphClipboard.Color is Color copied)
                menu.AddItem(new GUIContent(prefix + "Color/Paste Color"), false, () => change(copied));
            else
                menu.AddDisabledItem(new GUIContent(prefix + "Color/Paste Color"));
            if (custom)
                menu.AddItem(new GUIContent(prefix + "Color/Default"), false, () => change(null));
            else
                menu.AddDisabledItem(new GUIContent(prefix + "Color/Default"), true);
        }

        /// <summary>Opens a utility window so Unity's color picker can receive focus.</summary>
        /// <param name="value">Current graph color.</param>
        /// <param name="apply">Callback that commits the color when Apply is pressed.</param>
        private static void Open(Color value, Action<Color> apply)
        {
            DialogueGraphColors window = CreateInstance<DialogueGraphColors>();
            window.titleContent = new GUIContent("Graph Color");
            window.color = value;
            window.apply = apply;
            window.minSize = window.maxSize = new Vector2(280f, 62f);
            window.ShowUtility();
        }

        /// <summary>Draws the color picker and commits the chosen value.</summary>
        private void OnGUI()
        {
            color = EditorGUILayout.ColorField(new GUIContent("Color", "Color saved on this graph item."), color, true, false, false);
            if (GUILayout.Button(new GUIContent("Apply", "Save this color on the graph draft.")))
            {
                apply?.Invoke(color);
                Close();
            }
        }

        #endregion

        #endregion
    }
}
