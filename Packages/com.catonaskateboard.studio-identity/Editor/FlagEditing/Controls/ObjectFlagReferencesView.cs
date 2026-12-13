using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Runs and displays the Validation and Assignments scans in Identity Flags.</summary>
    internal sealed class ObjectFlagReferencesView
    {
        #region State

        private readonly bool validation;
        private readonly ObjectFlagTree tree = new ObjectFlagTree();
        private readonly ObjectFlagAssignmentBatch batch;
        private ObjectFlagValidationPreset validationPreset;
        private ObjectFlagCatalogWindow settingsOwner;
        private ScriptableObject previousPreset;
        private ObjectFlagDraftSession session;
        private ObjectFlagScan scan;
        private UnityEngine.Object scannedAsset;
        private bool scannedFollow;
        private bool stale;
        private bool rebuild;
        private bool filterPending;
        private bool scanPending;
        private double searchDue;
        private double scanDue;
        private string status = string.Empty;

        #endregion
        #region Properties

        private ObjectFlagAssignmentSettings assignments => settingsOwner != null ? settingsOwner.AssignmentSettings : null;
        private bool Ready => validation ? validationPreset != null : assignments != null && settingsOwner != null;
        private string Search => validation ? validationPreset.Search : assignments.Search;
        private List<string> Expanded => validation ? validationPreset.Expanded : assignments.Expanded;

        #endregion
        #region Methods
        #region State

        /// <summary>Sets up a Validation view or an Assignments view with batch editing.</summary>
        /// <param name="isValidation">True for missing-reference cleanup. False for assignment editing.</param>
        internal ObjectFlagReferencesView(bool isValidation)
        {
            validation = isValidation;
            if (!validation)
                batch = new ObjectFlagAssignmentBatch();
        }

        /// <summary>Marks existing results for refresh after their source changes.</summary>
        internal void Invalidate()
        {
            stale = scan != null;
        }

        /// <summary>Schedules a rescan after Apply when results are already open.</summary>
        internal void Applied()
        {
            stale = scanPending = scan != null;
            scanDue = EditorApplication.timeSinceStartup + 0.12d;
        }

        /// <summary>Reruns the result filters after a draft edit or Undo.</summary>
        internal void DraftChanged()
        {
            filterPending = scan != null;
            searchDue = 0d;
        }

        /// <summary>Runs a queued scan or filters the current results after typing pauses.</summary>
        /// <returns>True when visible results changed.</returns>
        internal bool UpdateSearch()
        {
            if (session == null || session.Released || !Ready)
                return false;
            if (scanPending)
            {
                // Wait for imports or compilation before opening assets for the scan.
                if (EditorApplication.timeSinceStartup < scanDue || EditorApplication.isCompiling || EditorApplication.isUpdating)
                    return false;
                scanPending = false;
                Scan();
                return true;
            }
            if (!filterPending || scan == null || rebuild || EditorApplication.timeSinceStartup < searchDue)
                return false;
            Filter();
            filterPending = false;
            return true;
        }

        #endregion
        #region Drawing

        /// <summary>Shows the active tab's filters, scan controls, and results.</summary>
        /// <param name="draft">Shared flag draft.</param>
        /// <param name="owner">Catalog window that keeps assignment filters and open branches.</param>
        internal void Draw(ObjectFlagDraftSession draft, ObjectFlagCatalogWindow owner = null)
        {
            session = draft;
            if (validation)
                ObjectFlagPresetGUI.Draw(ref validationPreset);
            else
                settingsOwner = owner;
            if (!Ready)
            {
                GUILayout.FlexibleSpace();
                return;
            }
            if (validation && previousPreset != validationPreset)
            {
                // Results from another validation preset may use different rules.
                previousPreset = validationPreset;
                scan = null;
                status = string.Empty;
                scanPending = false;
            }
            bool filtersChanged = Fields("Search");
            if (!validation)
                filtersChanged |= Fields("FlagSearch", "HideUnassigned");
            if (filtersChanged)
            {
                // Wait briefly so typing does not refilter on every key.
                filterPending = true;
                searchDue = EditorApplication.timeSinceStartup + 0.12d;
            }
            if (!validation && Fields("TargetAsset"))
            {
                // A fresh project scan can serve a narrower scope without reading the files again.
                batch.ResetResults();
                if (scan != null && scannedAsset == null && !stale)
                    rebuild = true;
                else if (assignments.TargetAsset != null)
                    scanPending = true;
                else
                    scan = null;
            }
            if ((validation || assignments.TargetAsset == null) && Fields("IncludeScenes"))
                stale = scan != null;
            if ((validation || assignments.TargetAsset == null || assignments.FollowSharedAssets)
                && Fields("IncludePackages"))
                stale = scan != null;
            if (validation)
            {
                if (Fields("EmptyFlagSlots"))
                    stale = scan != null;
            }
            else if (Fields("FollowSharedAssets"))
            {
                if (scannedAsset != null && !scannedFollow && assignments.FollowSharedAssets)
                    scanPending = true;
                else
                    rebuild = scan != null;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent(scan == null ? "Scan" : "Refresh Scan", "Read flag fields from the selected assets."), GUILayout.Width(130f)))
                {
                    Scan();
                    GUIUtility.ExitGUI();
                }
                if (validation && scan != null)
                    using (new EditorGUI.DisabledScope(!scan.Complete || !tree.FilteredFields.Any()))
                        if (GUILayout.Button(new GUIContent("Clean Filtered Results", "Queue cleanup for all missing flags in the filtered results."), GUILayout.Width(170f)))
                            Clean(null);
                if (!validation && scan != null
                    && GUILayout.Button(new GUIContent("Expand All", "Open all branches in the assignment results."), GUILayout.Width(95f)))
                {
                    tree.ExpandAll(Expanded);
                    EditorUtility.SetDirty(settingsOwner);
                }
                EditorGUILayout.LabelField(stale ? "Sources may have changed. Refresh to update results." : status, EditorStyles.miniLabel);
            }
            if (scan == null)
            {
                GUILayout.FlexibleSpace();
                return;
            }
            if (rebuild)
            {
                tree.Build(scan, validation, !validation && assignments.FollowSharedAssets, Expanded, validation ? null : assignments.TargetAsset);
                Filter();
                rebuild = false;
                filterPending = false;
            }
            // Batch mode uses the same filtered fields as individual edits.
            if (batch != null)
            {
                batch.Active = EditorGUILayout.ToggleLeft(new GUIContent("Mass Editing", "Select fields to edit together. Shift selects a range. Ctrl or Command toggles a field."), batch.Active);
                if (batch.Active)
                    batch.Draw(tree, session, !stale && !filterPending && !scanPending);
            }
            if (tree.Draw(Expanded, session, DraftChanged, Clean, batch != null && batch.Active ? batch : null))
                EditorUtility.SetDirty(validation ? validationPreset : settingsOwner);
        }

        /// <summary>Draws the requested settings from the validation preset or assignment window.</summary>
        /// <param name="names">Settings shown for the current scope.</param>
        /// <returns>True when a displayed setting changed.</returns>
        private bool Fields(params string[] names)
        {
            if (validation)
                return ObjectFlagPresetGUI.Fields(validationPreset, names);
            using SerializedObject data = new SerializedObject(settingsOwner);
            SerializedProperty settings = data.FindProperty("assignmentSettings");
            foreach (string name in names)
                EditorGUILayout.PropertyField(settings.FindPropertyRelative(name));
            return data.ApplyModifiedProperties();
        }

        /// <summary>Filters the existing scan by path and flags, then drops hidden fields from the batch.</summary>
        private void Filter()
        {
            tree.Filter(Search, session, validation ? string.Empty : assignments.FlagSearch, !validation && assignments.HideUnassigned);
            batch?.Selection.Retain(tree.FilteredFields.Select(field => field.Key));
        }

        #endregion
        #region Scanning and Cleanup

        /// <summary>Reads assets in the chosen scope and queues the new results for display.</summary>
        private void Scan()
        {
            batch?.ResetResults();
            scannedAsset = validation ? null : assignments.TargetAsset;
            scannedFollow = !validation && assignments.FollowSharedAssets;
            scan = ObjectFlagProject.Scan(validation ? validationPreset.IncludeScenes : assignments.IncludeScenes,
                validation ? validationPreset.IncludePackages : assignments.IncludePackages,
                !validation || validationPreset.EmptyFlagSlots, scannedAsset, scannedFollow);
            status = validation ? scan.Fields.Sum(field => session.Missing(field)) + " missing flag reference(s)."
                : scan.Fields.Count + " flag selections.";
            if (!scan.Complete)
                status += scan.Cancelled ? " Scan cancelled; partial results." : " Some assets could not be read. See Console.";
            foreach (string error in scan.Errors)
                Debug.LogWarning(error);
            stale = false;
            rebuild = true;
        }

        /// <summary>Queues cleanup in the draft for one result or the whole filtered set.</summary>
        /// <param name="field">One selected field, or null for all filtered results.</param>
        private void Clean(ObjectFlagField field)
        {
            ObjectFlagField[] targets = field != null ? new[] { field } : tree.FilteredFields.ToArray();
            try
            {
                session.Clean(targets);
                status = targets.Length + " field(s) staged for cleanup.";
                DraftChanged();
            }
            catch (InvalidOperationException exception)
            {
                ObjectFlagOperations.Report(exception.Message, Array.Empty<string>());
            }
        }

        /// <summary>Saves the validation preset's navigation settings when the view closes.</summary>
        internal void SaveNavigation()
        {
            if (validationPreset != null)
                AssetDatabase.SaveAssetIfDirty(validationPreset);
        }

        #endregion
        #endregion
    }
}
