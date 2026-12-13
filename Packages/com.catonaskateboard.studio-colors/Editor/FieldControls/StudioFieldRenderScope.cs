using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Uses a custom field renderer for one part of an editor window.</summary>
    public sealed class StudioFieldRenderScope : IDisposable
    {
        #region State

        private static Func<SerializedProperty, GUIContent, bool> current;
        private readonly Func<SerializedProperty, GUIContent, bool> previous;

        #endregion

        #region Methods

        #region Lifetime

        /// <summary>Saves the old renderer and uses the new one until Dispose.</summary>
        /// <param name="renderer">Callback that returns true when it draws the field. Null uses the shared controls.</param>
        public StudioFieldRenderScope(Func<SerializedProperty, GUIContent, bool> renderer)
        {
            previous = current;
            current = renderer;
        }

        /// <summary>Restores the renderer used before this scope opened.</summary>
        public void Dispose()
        {
            current = previous;
        }

        /// <summary>Offers the field to the current custom renderer before the shared controls draw it.</summary>
        /// <param name="property">Serialized field being drawn.</param>
        /// <param name="label">Caption and tooltip.</param>
        /// <returns>True if the custom renderer drew the field.</returns>
        internal static bool Draw(SerializedProperty property, GUIContent label)
        {
            return current != null && current(property, label);
        }

        #endregion

        #endregion
    }
}
