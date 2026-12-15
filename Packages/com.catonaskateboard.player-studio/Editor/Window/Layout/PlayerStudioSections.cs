using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Remembers which module sections are closed.</summary>
    [Serializable]
    internal sealed class PlayerStudioSections
    {
        #region Serialized State

        [Header("Sections")]
        [Tooltip("Saved keys for closed sections. Moving a tab keeps its foldouts.")]
        [SerializeField]
        private List<string> closed = new List<string>();

        #endregion

        #region Methods

        /// <summary>Shows a section foldout without marking the preset draft as edited.</summary>
        /// <param name="key">Stable module and section identifier.</param>
        /// <param name="title">Heading shown for this group of fields.</param>
        /// <returns>True when the section is open.</returns>
        internal bool Draw(string key, string title)
        {
            // Restore the GUI change flag so folding does not trigger a preset edit.
            bool wasChanged = GUI.changed;
            bool open = EditorGUILayout.Foldout(!closed.Contains(key), title, true, EditorStyles.foldoutHeader);
            GUI.changed = wasChanged;
            if (open)
                closed.Remove(key);
            else if (!closed.Contains(key))
                closed.Add(key);
            return open;
        }

        #endregion
    }
}
