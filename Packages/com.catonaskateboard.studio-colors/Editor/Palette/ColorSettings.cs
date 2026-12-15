using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Saves folder colors and tool styles for this Unity project.</summary>
    [FilePath("ProjectSettings/StudioColors.asset", FilePathAttribute.Location.ProjectFolder)]
    public sealed class ColorSettings : ScriptableSingleton<ColorSettings>
    {
        #region Fields
        [Header("Folder Rules")]
        [Tooltip("Folder GUIDs retain their colors after moves and renames.")]
        [SerializeField]
        private List<FolderRule> folders = new List<FolderRule>();
        [Header("Tool Rules")]
        [Tooltip("Colors looked up by the keys registered by editor controls.")]
        [SerializeField]
        private List<ElementRule> elements = new List<ElementRule>();
        public static event Action Changed;
        #endregion

        #region Properties
        public IReadOnlyList<FolderRule> Folders => folders;
        public IReadOnlyList<ElementRule> Elements => elements;
        #endregion

        #region Methods
        #region Persistence
        /// <summary>Saves the project settings and repaints the affected editor views.</summary>
        public void Commit()
        {
            Save(true);
            Changed?.Invoke();
            EditorApplication.RepaintProjectWindow();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
        #endregion

        #region Folders
        /// <summary>Checks the folder and then its parents for the closest rule that applies.</summary>
        /// <param name="path">Unity asset folder path.</param>
        /// <returns>Effective rule or null when this folder uses Unity's colors.</returns>
        public FolderRule ResolveFolder(string path)
        {
            // A disabled rule stops the search if it applies to this folder.
            string current = path;
            while (!string.IsNullOrEmpty(current))
            {
                string guid = AssetDatabase.AssetPathToGUID(current);
                FolderRule rule = folders.Find(candidate => candidate.Guid == guid);
                if (rule != null && (current == path || rule.Inherit))
                    return rule.Enabled ? rule : null;
                int separator = current.LastIndexOf('/');
                current = separator < 0 ? string.Empty : current.Substring(0, separator);
            }
            return null;
        }

        /// <summary>Replaces this folder's rule and saves it with Undo.</summary>
        /// <param name="path">Existing Assets or Packages folder.</param>
        /// <param name="color">Requested tint.</param>
        /// <param name="mode">Icon, text or both.</param>
        /// <param name="inherit">Allow descendants to inherit this rule.</param>
        /// <param name="enabled">True to use the selected color. False to block inherited color here.</param>
        public void SetFolder(string path, Color color, FolderColorMode mode, bool inherit, bool enabled = true)
        {
            if (!AssetDatabase.IsValidFolder(path))
                return;
            string guid = AssetDatabase.AssetPathToGUID(path);
            Undo.RecordObject(this, "Set folder color");
            folders.RemoveAll(rule => rule.Guid == guid);
            folders.Add(new FolderRule { Guid = guid, Color = color, Mode = mode, Inherit = inherit, Enabled = enabled });
            Commit();
        }

        /// <summary>Removes an override so the folder can inherit its parent's rule again.</summary>
        /// <param name="guid">Stable folder identity.</param>
        public void RemoveFolder(string guid)
        {
            Undo.RecordObject(this, "Reset folder color");
            folders.RemoveAll(rule => rule.Guid == guid);
            Commit();
        }
        #endregion

        #region Elements
        /// <summary>Looks up the saved colors for an editor control key.</summary>
        /// <param name="key">Stable tool and element key.</param>
        /// <returns>Configured rule or null.</returns>
        public ElementRule FindElement(string key)
        {
            return elements.Find(rule => rule.Key == key);
        }

        /// <summary>Replaces the saved text and background overrides for one key.</summary>
        /// <param name="rule">Complete replacement appearance.</param>
        public void SetElement(ElementRule rule)
        {
            Undo.RecordObject(this, "Set tool colors");
            elements.RemoveAll(entry => entry.Key == rule.Key);
            elements.Add(rule);
            Commit();
        }

        /// <summary>Restores the original style of one registered control.</summary>
        /// <param name="key">Stable control key.</param>
        public void RemoveElement(string key)
        {
            Undo.RecordObject(this, "Reset tool colors");
            elements.RemoveAll(entry => entry.Key == key);
            Commit();
        }
        #endregion
        #endregion
    }

    /// <summary>Chooses whether a folder rule colors the icon, label or both.</summary>
    public enum FolderColorMode { Icon, Text, IconAndText }

    /// <summary>Stores the color and options for one folder rule.</summary>
    [Serializable]
    public sealed class FolderRule
    {
        #region Fields
        [Tooltip("Folder ID used to keep the rule after a rename or move.")]
        public string Guid;
        [Tooltip("Tint used by the Project window.")]
        public Color Color;
        [Tooltip("Surfaces receiving the tint.")]
        public FolderColorMode Mode;
        [Tooltip("Use this rule in child folders when no closer rule applies.")]
        public bool Inherit = true;
        [Tooltip("Use the configured color. Clear this to block inherited color wherever this rule applies.")]
        public bool Enabled = true;
        #endregion
    }

    /// <summary>Stores optional colors for one registered editor element.</summary>
    [Serializable]
    public sealed class ElementRule
    {
        #region Fields
        [Tooltip("Stable key supplied by the owning tool.")]
        public string Key;
        [Tooltip("Override label and button text.")]
        public bool OverrideText;
        [Tooltip("Text color used when Text Override is on.")]
        public Color Text = Color.white;
        [Tooltip("Override the element background.")]
        public bool OverrideBackground;
        [Tooltip("Background color used when Background Override is on.")]
        public Color Background = new Color(0.18f, 0.24f, 0.3f);
        #endregion
    }
}
