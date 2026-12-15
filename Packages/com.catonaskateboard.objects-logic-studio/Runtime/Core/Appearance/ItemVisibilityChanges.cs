using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the visibility of one renderer while keeping the object active.</summary>
    [Serializable]
    public sealed class ItemVisibilitySettings
    {
        #region Fields

        [Header("Renderer Visibility")]
        [Tooltip("Path to the renderer. Leave empty to use the item's root.")]
        public string Path = string.Empty;
        [Tooltip("Show the renderer during this step. Turn off to hide it.")]
        public bool Visible;

        #endregion
    }

    /// <summary>Applies renderer visibility and puts it back when a step is undone.</summary>
    internal sealed class ItemVisibilityChanges
    {
        #region State

        private readonly Renderer[] renderers;
        private readonly bool[] original;
        private readonly ItemVisibilitySettings[] settings;

        #endregion
        #region Methods
        #region Binding

        /// <summary>Saves the current visibility of each renderer before the step.</summary>
        /// <param name="targets">Renderers to show or hide.</param>
        /// <param name="configuration">New visibility for each renderer.</param>
        private ItemVisibilityChanges(Renderer[] targets, ItemVisibilitySettings[] configuration)
        {
            renderers = targets;
            settings = configuration;
            original = new bool[targets.Length];
            for (int index = 0; index < targets.Length; index++)
                original[index] = targets[index].enabled;
        }

        /// <summary>Checks that each renderer path is set and used once.</summary>
        /// <param name="configuration">Visibility changes to validate.</param>
        /// <param name="warning">Explains why the list is invalid.</param>
        /// <returns>True when the list is complete and its paths are unique.</returns>
        internal static bool TryValidate(ItemVisibilitySettings[] configuration, out string warning)
        {
            warning = "Visibility changes need a complete list with unique renderer paths.";
            if (configuration == null)
                return false;
            HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (ItemVisibilitySettings entry in configuration)
                if (entry == null || entry.Path == null || !paths.Add(entry.Path))
                    return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Finds the renderers and saves their current state before the step.</summary>
        /// <param name="item">Item whose renderers will change.</param>
        /// <param name="configuration">Visibility changes to prepare.</param>
        /// <param name="changes">Prepared change, ready to apply.</param>
        /// <param name="warning">Explains invalid settings or a missing renderer.</param>
        /// <returns>True when all requested renderers were found.</returns>
        internal static bool TryPrepare(ObjectItem item, ItemVisibilitySettings[] configuration,
            out ItemVisibilityChanges changes, out string warning)
        {
            changes = null;
            if (!TryValidate(configuration, out warning))
                return false;
            // Gather every renderer before taking the snapshot.
            Renderer[] targets = new Renderer[configuration.Length];
            for (int index = 0; index < targets.Length; index++)
                if (!ItemAppearanceBindings.TryRenderer(item, configuration[index].Path, out targets[index], out warning))
                    return false;
            changes = new ItemVisibilityChanges(targets, configuration);
            return true;
        }

        #endregion
        #region Application

        /// <summary>Switches renderers while keeping colliders and interactions active.</summary>
        /// <param name="restore">Restore the old visibility when true. Use the step setting otherwise.</param>
        internal void Apply(bool restore)
        {
            // Skip renderers removed since the step began.
            for (int index = 0; index < renderers.Length; index++)
                if (renderers[index] != null)
                    renderers[index].enabled = restore ? original[index] : settings[index].Visible;
        }

        #endregion
        #endregion
    }
}
