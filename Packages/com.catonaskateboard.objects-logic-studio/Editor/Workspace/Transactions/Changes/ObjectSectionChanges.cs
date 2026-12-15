using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves one group of settings while keeping other pending edits.</summary>
    internal static class ObjectSectionChanges
    {
        #region Methods

        #region Transactions

        /// <summary>Checks selected edits against the current prefab and saves them through the workspace.</summary>
        /// <param name="proposal">Edited settings with the values they started from.</param>
        /// <param name="available">Main draft for this interaction.</param>
        /// <param name="paths">Fields this window can save.</param>
        /// <param name="warning">Message about the first conflict or save failure.</param>
        /// <param name="fillThreshold">Container threshold to save from a layout preview, if any.</param>
        /// <returns>True if the prefab has the requested values.</returns>
        internal static bool Apply(ObjectWorkspace proposal, ObjectWorkspace available, string[] paths, out string warning, int fillThreshold = -1)
        {
            ObjectWorkspace current = ScriptableObject.CreateInstance<ObjectWorkspace>();
            try
            {
                // Start from the prefab so other pending edits stay out of this save.
                Read(current, available);
                ObjectAuthoringSave.CheckSectionStage(current.Target.Resolve());
                using SerializedObject edits = new SerializedObject(proposal);
                using SerializedObject live = new SerializedObject(current);
                foreach (string path in paths)
                    Merge(edits.FindProperty(BaselinePath(path)), edits.FindProperty(path), live.FindProperty(path));
                if (fillThreshold >= 0)
                    ObjectFillLayoutSection.Merge(edits, live, fillThreshold);
                live.ApplyModifiedPropertiesWithoutUndo();
                if (!ObjectWorkspaceSession.Apply(current, out warning))
                    return false;
                // Both windows need the saved values for their next edit.
                CopyFields(current, available, paths, fillThreshold);
                if (proposal != available)
                    CopyFields(current, proposal, paths, fillThreshold);
                return true;
            }
            catch (Exception exception)
            {
                warning = exception.Message;
                return false;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(current);
            }
        }

        /// <summary>Merges edits from a group window into the latest workspace draft.</summary>
        /// <param name="opening">Draft when the window opened.</param>
        /// <param name="proposal">Values edited in the window.</param>
        /// <param name="result">Copy of the latest workspace draft that receives the edits.</param>
        /// <param name="paths">Fields this window can edit.</param>
        internal static void Combine(ObjectWorkspaceDraft opening, ObjectWorkspace proposal, ObjectWorkspace result, string[] paths)
        {
            ObjectWorkspace original = ScriptableObject.CreateInstance<ObjectWorkspace>();
            try
            {
                opening.Restore(original);
                using SerializedObject before = new SerializedObject(original);
                using SerializedObject edits = new SerializedObject(proposal);
                using SerializedObject combined = new SerializedObject(result);
                foreach (string path in paths)
                    Merge(before.FindProperty(path), edits.FindProperty(path), combined.FindProperty(path));
                combined.ApplyModifiedPropertiesWithoutUndo();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(original);
            }
        }

        /// <summary>Discards edits to the selected fields by reading them from the prefab.</summary>
        /// <param name="available">Workspace holding the interaction and its pending settings.</param>
        /// <param name="paths">Fields to discard.</param>
        internal static void Reload(ObjectWorkspace available, string[] paths)
        {
            ObjectWorkspace current = ScriptableObject.CreateInstance<ObjectWorkspace>();
            try
            {
                Read(current, available, requireWritable: false);
                CopyFields(current, available, paths);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(current);
            }
        }

        /// <summary>Compares a recovered interaction draft with the values it started from.</summary>
        /// <param name="workspace">Recovered interaction draft.</param>
        /// <returns>Paths to edited settings. Apply checks the fields within each block.</returns>
        internal static string[] Pending(ObjectWorkspace workspace)
        {
            List<string> paths = new List<string>();
            using SerializedObject data = new SerializedObject(workspace);
            // A recovered draft can contain edits from several settings windows.
            if (workspace.InteractionChanged)
            {
                AddChanged(data, "Draft", paths);
                AddChanged(data, "Binding", paths);
            }
            if (workspace.Single.HasChanges)
                AddChanged(data, "Single.Draft", paths);
            if (workspace.Extended.HasChanges)
                AddChanged(data, "Extended.Draft", paths);
            return paths.ToArray();
        }

        /// <summary>Checks whether the selected fields have unsaved edits.</summary>
        /// <param name="workspace">Window proposal with applied baselines.</param>
        /// <param name="paths">Fields in the current group.</param>
        /// <returns>True when at least one owned field differs from the applied value.</returns>
        internal static bool HasPending(ObjectWorkspace workspace, string[] paths)
        {
            using SerializedObject data = new SerializedObject(workspace);
            foreach (string path in paths)
            {
                using SerializedProperty edited = data.FindProperty(path);
                using SerializedProperty original = data.FindProperty(BaselinePath(path));
                if (edited != null && original != null && edited.contentHash != original.contentHash)
                    return true;
            }
            return false;
        }

        #endregion

        #region Serialization

        /// <summary>Reads the current component values into a separate draft.</summary>
        /// <param name="destination">Empty draft for the current values.</param>
        /// <param name="source">Draft that identifies the prefab and component.</param>
        /// <param name="requireWritable">Whether the caller will write the referenced prefab.</param>
        internal static void Read(ObjectWorkspace destination, ObjectWorkspace source, bool requireWritable = true)
        {
            ObjectInteraction feature = ObjectWorkspaceDrafts.Selected(source);
            if (feature == null)
                throw new InvalidOperationException("The original interaction is no longer available. Restore it or discard these changes.");
            int hoverIndex = feature is ObjectHover hover ? Array.IndexOf(feature.GetComponents<ObjectHover>(), hover) : 0;
            if (!ObjectWorkspaceSession.Select(destination, feature.gameObject, hoverIndex, out string warning, requireWritable))
                throw new InvalidOperationException(warning);
            destination.Category = source.Category;
            destination.DraftKey = source.DraftKey;
            destination.Navigation.SelectedId = source.Navigation.SelectedId;
            switch (feature)
            {
                case ObjectSingleInteraction single:
                    destination.Single.Select(single);
                    break;
                case ObjectExtendedInteraction extended:
                    destination.Extended.Select(extended);
                    break;
            }
        }

        /// <summary>Copies selected fields into a draft after saving, reloading or loading a preset.</summary>
        /// <param name="applied">Draft that supplies the values.</param>
        /// <param name="destination">Draft that receives the values.</param>
        /// <param name="paths">Fields to copy.</param>
        /// <param name="fillThreshold">A single container threshold to copy, if any.</param>
        /// <param name="updateBaseline">Whether to count the copied values as saved.</param>
        internal static void CopyFields(ObjectWorkspace applied, ObjectWorkspace destination, string[] paths, int fillThreshold = -1, bool updateBaseline = true)
        {
            using SerializedObject source = new SerializedObject(applied);
            using SerializedObject target = new SerializedObject(destination);
            foreach (string path in paths)
            {
                StudioPropertyValue value = new StudioPropertyValue(source.FindProperty(path));
                value.Apply(target.FindProperty(path));
                if (updateBaseline)
                    value.Apply(target.FindProperty(BaselinePath(path)));
            }
            if (fillThreshold >= 0)
                ObjectFillLayoutSection.Transfer(source, target, fillThreshold, updateBaseline);
            target.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Keeps edits to different fields and reports a conflict when two edits change the same value.</summary>
        /// <param name="original">Value when editing began.</param>
        /// <param name="edited">Value submitted by the window.</param>
        /// <param name="current">Latest value, updated when the edit can be kept.</param>
        internal static void Merge(SerializedProperty original, SerializedProperty edited, SerializedProperty current)
        {
            if (original == null || edited == null || current == null)
                throw new InvalidOperationException("A selected setting moved or was removed. Reload the section before applying.");
            if (edited.contentHash == original.contentHash || edited.contentHash == current.contentHash)
                return;
            if (current.contentHash == original.contentHash)
            {
                new StudioPropertyValue(edited).Apply(current);
                return;
            }
            // Treat an array as one field so a merge cannot reorder its entries.
            if (current.propertyType != SerializedPropertyType.Generic || current.isArray)
                throw new InvalidOperationException("This setting changed elsewhere: " + current.propertyPath + ". Reload its section before applying.");
            using SerializedProperty child = edited.Copy();
            using SerializedProperty end = edited.GetEndProperty();
            if (!child.Next(true))
                return;
            while (child.depth > edited.depth && !SerializedProperty.EqualContents(child, end))
            {
                Merge(original.FindPropertyRelative(child.name), child, current.FindPropertyRelative(child.name));
                if (!child.Next(false))
                    break;
            }
        }

        /// <summary>Lists the edited fields in a settings block for Pending Changes.</summary>
        /// <param name="data">Draft with its original values.</param>
        /// <param name="root">Path to the settings block.</param>
        /// <param name="paths">List that receives the edited field paths.</param>
        private static void AddChanged(SerializedObject data, string root, List<string> paths)
        {
            using SerializedProperty parent = data.FindProperty(root);
            using SerializedProperty child = parent.Copy();
            using SerializedProperty end = parent.GetEndProperty();
            if (!child.Next(true))
                return;
            while (child.depth > parent.depth && !SerializedProperty.EqualContents(child, end))
            {
                using SerializedProperty original = data.FindProperty(BaselinePath(child.propertyPath));
                if (original != null && child.contentHash != original.contentHash)
                    paths.Add(child.propertyPath);
                if (!child.Next(false))
                    break;
            }
        }

        /// <summary>Finds where the workspace stores the original value for an editable field.</summary>
        /// <param name="path">Full path to the editable field.</param>
        /// <returns>Full path to its original value.</returns>
        private static string BaselinePath(string path)
        {
            if (path.StartsWith("Binding.", StringComparison.Ordinal))
                return "Original" + path;
            return path.StartsWith("Draft.", StringComparison.Ordinal)
                ? "Baseline" + path.Substring("Draft".Length)
                : path.Replace(".Draft.", ".Baseline.");
        }

        #endregion

        #endregion
    }
}
