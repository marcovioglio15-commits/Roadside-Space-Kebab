using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Lists all flag assets for editor pickers and handles flag creation.</summary>
    [InitializeOnLoad]
    public static class ObjectFlagCatalog
    {
        #region State

        private const string folder = "Assets/ScriptableObjects/Object Flags";
        private static ObjectFlag[] flags = Array.Empty<ObjectFlag>();
        private static bool dirty = true;

        #endregion

        #region Properties

        /// <summary>Project flags in name order, refreshed when the list is marked dirty.</summary>
        public static IReadOnlyList<ObjectFlag> Flags
        {
            get
            {
                Refresh();
                return flags;
            }
        }

        #endregion

        #region Methods

        #region Cache

        /// <summary>Marks the flag list for refresh after project changes, Undo, or Redo.</summary>
        static ObjectFlagCatalog()
        {
            EditorApplication.projectChanged += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
        }

        /// <summary>Marks the cache for reload the next time a picker or tool reads it.</summary>
        public static void Invalidate()
        {
            dirty = true;
        }

        /// <summary>Rebuilds the flag list from assets and subassets when the cache is dirty.</summary>
        private static void Refresh()
        {
            if (!dirty)
                return;
            dirty = false;
            List<ObjectFlag> found = new List<ObjectFlag>();
            HashSet<string> paths = new HashSet<string>();
            // Read each asset path once; a file can hold several flags.
            foreach (string guid in AssetDatabase.FindAssets("t:ObjectFlag"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (paths.Add(path))
                    foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                        if (asset is ObjectFlag flag)
                            found.Add(flag);
            }
            found.Sort((first, second) => StringComparer.OrdinalIgnoreCase.Compare(first.DisplayName, second.DisplayName));
            flags = found.ToArray();
        }

        /// <summary>Looks up a flag by display name when checking for duplicates or importing tags.</summary>
        /// <param name="name">Requested display name.</param>
        /// <returns>The first match ignoring letter case, or null if absent.</returns>
        public static ObjectFlag Find(string name)
        {
            // The editor looks up names. Gameplay uses the flag assets themselves.
            foreach (ObjectFlag flag in Flags)
                if (string.Equals(flag.DisplayName, name, StringComparison.OrdinalIgnoreCase))
                    return flag;
            return null;
        }

        #endregion

        #region Creation

        /// <summary>Saves a flag when a standalone picker requests a new one.</summary>
        /// <param name="name">Display name entered in the creation form.</param>
        /// <param name="group">Optional selector group.</param>
        /// <param name="description">Short selection tooltip.</param>
        /// <returns>The new flag asset.</returns>
        public static ObjectFlag Create(string name, string group, string description)
        {
            // Check the name before writing a file or creating a folder.
            if (string.IsNullOrWhiteSpace(name) || Find(name.Trim()) != null)
                throw new InvalidOperationException("Choose a nonempty flag name that is not already in the catalog.");
            ObjectFlag flag = ScriptableObject.CreateInstance<ObjectFlag>();
            flag.DisplayName = name.Trim();
            flag.Group = group ?? string.Empty;
            flag.Description = description ?? string.Empty;
            AssetDatabase.CreateAsset(flag, NewAssetPath(name));
            Undo.RegisterCreatedObjectUndo(flag, "Create object flag");
            AssetDatabase.SaveAssetIfDirty(flag);
            Invalidate();
            return flag;
        }

        /// <summary>Builds a unique filename for a flag being saved.</summary>
        /// <param name="name">Flag display name.</param>
        /// <returns>A unique project path for the new definition.</returns>
        internal static string NewAssetPath(string name)
        {
            EnsureFolder(folder);
            string fileName = name.Trim();
            // Keep the display name but replace characters the filesystem rejects.
            foreach (char invalid in Path.GetInvalidFileNameChars())
                fileName = fileName.Replace(invalid, '_');
            return AssetDatabase.GenerateUniqueAssetPath(folder + "/" + fileName + ".asset");
        }

        /// <summary>Creates the folders needed to save a flag.</summary>
        /// <param name="path">Project-relative folder path.</param>
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = path.Substring(0, path.LastIndexOf('/'));
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(parent.Length + 1));
        }

        /// <summary>Copies Unity tag names into new flag assets when no flag has that name.</summary>
        /// <returns>The number of newly created definitions.</returns>
        public static int ImportProjectTags()
        {
            int created = 0;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create flags from Unity Tags");
            // Group the imported assets so they can be undone together.
            foreach (string name in UnityEditorInternal.InternalEditorUtility.tags)
                if (Find(name) == null)
                {
                    Create(name, "Imported", "Object identity flag imported from " + name + ".");
                    created++;
                }
            Undo.CollapseUndoOperations(group);
            return created;
        }

        #endregion

        #endregion
    }
}
