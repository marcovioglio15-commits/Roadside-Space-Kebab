using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Draws Studio Colors rules in the Project window's tree, list and grid.</summary>
    [InitializeOnLoad]
    internal static class FolderColors
    {
        #region Fields
        private static readonly Dictionary<string, FolderPresentation> cache = new Dictionary<string, FolderPresentation>();
        private static readonly HashSet<string> selection = new HashSet<string>();
        private static GUIStyle rowStyle;
        private static GUIStyle listStyle;
        private static GUIStyle gridStyle;
        private static bool darkSkin;
        #endregion

        #region Methods
        #region Lifecycle
        /// <summary>Connects drawing, selection and cache refresh to the editor.</summary>
        static FolderColors()
        {
            EditorApplication.projectWindowItemOnGUI += Draw;
            EditorApplication.projectChanged += Invalidate;
            ColorSettings.Changed += Invalidate;
            Undo.undoRedoPerformed += HandleUndo;
            Selection.selectionChanged += RefreshSelection;
            RefreshSelection();
        }

        /// <summary>Writes restored color rules to disk after Unity Undo or Redo.</summary>
        private static void HandleUndo()
        {
            ColorSettings.instance.Commit();
        }

        /// <summary>Invalidates colors after rules or asset paths change.</summary>
        private static void Invalidate()
        {
            // A moved folder can inherit a different rule from its new parent.
            cache.Clear();
            EditorApplication.RepaintProjectWindow();
        }

        /// <summary>Remembers selected assets so drawing can leave their labels to Unity.</summary>
        private static void RefreshSelection()
        {
            selection.Clear();
            foreach (string guid in Selection.assetGUIDs)
                selection.Add(guid);
            EditorApplication.RepaintProjectWindow();
        }

        /// <summary>Looks up and caches a folder's color rule, display name and icon.</summary>
        /// <param name="guid">Identity received from the Project window callback.</param>
        /// <returns>Cached folder appearance, or null when no color applies.</returns>
        private static FolderPresentation Resolve(string guid)
        {
            // Cache uncolored items too, so repaint does not repeat the lookup.
            if (cache.TryGetValue(guid, out FolderPresentation folder))
                return folder;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            FolderRule rule = AssetDatabase.IsValidFolder(path) ? ColorSettings.instance.ResolveFolder(path) : null;
            if (rule != null)
            {
                // Use the package display name at the package root.
                PackageInfo package = path.StartsWith("Packages/", System.StringComparison.Ordinal)
                    && path.IndexOf('/', 9) < 0 ? PackageInfo.FindForAssetPath(path) : null;
                folder = new FolderPresentation(rule,
                    package != null && !string.IsNullOrEmpty(package.displayName) ? package.displayName : Path.GetFileName(path),
                    AssetDatabase.GetCachedIcon(path), path == "Assets");
            }
            cache[guid] = folder;
            return folder;
        }
        #endregion

        #region Drawing
        /// <summary>Draws the configured tint over the native folder icon or unselected label.</summary>
        /// <param name="guid">Asset identity supplied by Unity.</param>
        /// <param name="rect">Visible row or grid item bounds.</param>
        private static void Draw(string guid, Rect rect)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(guid))
                return;
            FolderPresentation folder = Resolve(guid);
            if (folder == null)
                return;
            PrepareStyles();

            bool grid = rect.height > 22f;
            // Distinguish list rows from tree rows by the left margin Unity gives them.
            bool list = !grid && rect.x < 16f;
            float size = grid ? Mathf.Min(rect.width, rect.height - gridStyle.fixedHeight) : 16f;
            Rect icon = new Rect(grid ? rect.center.x - size * 0.5f : rect.x, rect.y, size, size);
            if (list)
                icon.x += listStyle.margin.left;
            if (folder.Rule.Mode != FolderColorMode.Text && folder.Icon != null)
            {
                Color previous = GUI.color;
                GUI.color = folder.Rule.Color * previous;
                GUI.DrawTexture(icon, folder.Icon, ScaleMode.ScaleToFit);
                GUI.color = previous;
            }

            // Leave selected labels to Unity so their highlight and rename caret stay visible.
            if (folder.Rule.Mode == FolderColorMode.Icon || selection.Contains(guid))
                return;
            // Tree rows already include the indentation for their nesting level.
            GUIStyle style = grid ? gridStyle : list ? listStyle : rowStyle;
            Rect label = grid ? new Rect(rect.x, rect.yMax - style.fixedHeight + 1f, rect.width, style.fixedHeight)
                : new Rect(icon.x, rect.y, rect.xMax - icon.x, rect.height);
            if (!grid && !list)
                label.xMin += 18f;
            style.normal.textColor = folder.Rule.Color;
            style.fontStyle = folder.Root && !grid && !list ? FontStyle.Bold : FontStyle.Normal;
            style.Draw(label, folder.Label, false, false, false, false);
        }

        /// <summary>Copies Unity's folder label styles on first use or when the editor skin changes.</summary>
        private static void PrepareStyles()
        {
            if (rowStyle != null && darkSkin == EditorGUIUtility.isProSkin)
                return;
            darkSkin = EditorGUIUtility.isProSkin;
            rowStyle = new GUIStyle("TV Line");
            listStyle = new GUIStyle("OL ResultLabel");
            listStyle.padding.left = 18;
            gridStyle = new GUIStyle("ProjectBrowserGridLabel")
            {
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Ellipsis
            };
        }
        #endregion
        #endregion
    }

    /// <summary>Stores the values needed to draw one colored folder.</summary>
    internal sealed class FolderPresentation
    {
        #region Properties

        internal FolderRule Rule { get; }
        internal GUIContent Label { get; }
        internal Texture Icon { get; }
        internal bool Root { get; }

        #endregion

        #region Methods

        #region Construction

        /// <summary>Captures asset metadata when the folder first enters the drawing cache.</summary>
        /// <param name="rule">Effective folder tint, including inherited rules.</param>
        /// <param name="label">Folder name or package display name shown by Unity.</param>
        /// <param name="icon">Unity's cached folder icon.</param>
        /// <param name="root">Whether this is the bold Assets root in the folder tree.</param>
        internal FolderPresentation(FolderRule rule, string label, Texture icon, bool root)
        {
            Rule = rule;
            Label = new GUIContent(label);
            Icon = icon;
            Root = root;
        }

        #endregion

        #endregion
    }
}
