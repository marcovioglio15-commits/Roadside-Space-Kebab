using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows orbit centers and their axes in the layout preview and Scene view.</summary>
    internal static class GravityOrbitGizmos
    {
        #region Methods

        #region Drawing

        /// <summary>Draws the orbit plane marker and an arrow along its positive axis.</summary>
        /// <param name="position">Center position.</param>
        /// <param name="rotation">Rotation whose positive Y axis defines the orbit.</param>
        /// <param name="selected">Whether this is the center highlighted for editing.</param>
        internal static void Draw(Vector3 position, Quaternion rotation, bool selected)
        {
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.25f, 0.9f, 0.75f, selected ? 0.9f : 0.45f));
            // Size the marker on screen. Its circle marks the plane, while each body determines its own radius.
            Handles.DrawWireDisc(position, rotation * Vector3.up, HandleUtility.GetHandleSize(position) * 0.14f);
            StudioOutletHandles.Marker(position, rotation * Quaternion.Euler(-90f, 0f, 0f), selected);
        }

        #endregion

        #endregion
    }
}

