using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Sets the label width while a group draws and restores it when the group ends.</summary>
    internal readonly struct ObjectStudioFieldLayout : IDisposable
    {
        #region State

        private readonly float labelWidth;

        #endregion

        #region Methods

        #region Layout

        /// <summary>Sizes the label column for the current tool or Inspector width.</summary>
        /// <param name="minimum">Requested label width when the window has room.</param>
        internal ObjectStudioFieldLayout(float minimum)
        {
            labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Min(minimum,
                Mathf.Max(100f, EditorGUIUtility.currentViewWidth - 135f));
        }

        /// <summary>Restores the previous label width when the group finishes drawing.</summary>
        public void Dispose()
        {
            EditorGUIUtility.labelWidth = labelWidth;
        }

        #endregion

        #endregion
    }
}
