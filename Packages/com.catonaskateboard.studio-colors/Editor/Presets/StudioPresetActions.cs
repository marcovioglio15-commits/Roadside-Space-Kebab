using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Lets optional editor packages add import, export and review actions to preset windows.</summary>
    public static class StudioPresetActions
    {
        #region Fields

        public static event Action<StudioPresetContext, bool> ExchangeRequested;
        public static event Action<ScriptableObject, UnityEngine.Object, UnityEngine.Object, List<string>> ProposalReview;
        private static readonly Dictionary<Type, Func<UnityEngine.Object, string>> referenceLabels = new Dictionary<Type, Func<UnityEngine.Object, string>>();
        private static readonly GUIContent importLabel = new GUIContent("Import from Excel", "Read spreadsheet values into the open draft.");
        private static readonly GUIContent exportLabel = new GUIContent("Export to Excel", "Write the current draft values to a spreadsheet.");

        #endregion
        #region Methods
        #region Actions

        /// <summary>Asks registered reviewers what the proposed change would affect.</summary>
        /// <param name="source">Saved preset for this draft.</param>
        /// <param name="before">Values before the edit.</param>
        /// <param name="after">Values proposed by the edit.</param>
        /// <param name="warnings">List that receives reviewer messages.</param>
        public static void Review(ScriptableObject source, UnityEngine.Object before, UnityEngine.Object after, List<string> warnings)
        {
            ProposalReview?.Invoke(source, before, after, warnings);
        }

        /// <summary>Shows Excel buttons under the preset selector when an exchange tool is available.</summary>
        /// <param name="source">Selected persistent preset.</param>
        /// <param name="create">Builds the exact editing context after a button click.</param>
        public static void Draw(ScriptableObject source, Func<StudioPresetContext> create)
        {
            if (ExchangeRequested == null)
                return;
            using EditorGUI.DisabledScope disabled = new EditorGUI.DisabledScope(source == null || !EditorUtility.IsPersistent(source)
                || EditorApplication.isPlayingOrWillChangePlaymode);
            using StudioButton.RowScope row = new StudioButton.RowScope();
            if (StudioButton.Draw(importLabel, expandWidth: true))
                ExchangeRequested.Invoke(create(), false);
            if (StudioButton.Draw(exportLabel, expandWidth: true))
                ExchangeRequested.Invoke(create(), true);
        }

        /// <summary>Registers the display name to use when importing or exporting an asset reference.</summary>
        /// <param name="label">Reads the same label displayed by the tool's asset selector.</param>
        /// <typeparam name="T">Referenced asset type.</typeparam>
        public static void RegisterReferenceLabel<T>(Func<T, string> label) where T : UnityEngine.Object
        {
            referenceLabels[typeof(T)] = asset => label((T)asset);
        }

        /// <summary>Gets the tool label for an asset or uses its object name if no label is registered.</summary>
        /// <param name="asset">Referenced project asset.</param>
        /// <returns>The tool label or asset name.</returns>
        public static string ReferenceLabel(UnityEngine.Object asset)
        {
            return asset == null ? string.Empty : referenceLabels.TryGetValue(asset.GetType(), out Func<UnityEngine.Object, string> label)
                ? label(asset) : asset.name;
        }

        #endregion
        #endregion
    }
}
