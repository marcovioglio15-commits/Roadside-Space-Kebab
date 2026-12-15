using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Supplies flag names to Excel Exchange and checks order references during import previews.</summary>
    [InitializeOnLoad]
    internal static class ObjectExcelReferences
    {
        #region Methods

        /// <summary>Registers flag labels and the order catalog review when the editor loads this assembly.</summary>
        static ObjectExcelReferences()
        {
            StudioPresetActions.RegisterReferenceLabel<ObjectFlag>(flag => flag.DisplayName);
            StudioPresetActions.ProposalReview += ReviewOrders;
        }

        /// <summary>Lists dialogue triggers and open-scene boards that use a name removed by the import.</summary>
        /// <param name="source">Saved asset being imported into.</param>
        /// <param name="before">Copy of the catalog before import.</param>
        /// <param name="after">Proposed catalog after import.</param>
        /// <param name="warnings">List that receives reference warnings for the preview.</param>
        private static void ReviewOrders(ScriptableObject source, UnityEngine.Object before, UnityEngine.Object after, List<string> warnings)
        {
            if (source is not OrderCatalog || before is not OrderCatalog previous || after is not OrderCatalog proposed)
                return;
            HashSet<string> removed = new HashSet<string>(previous.CandidateNames(), StringComparer.Ordinal);
            removed.ExceptWith(proposed.CandidateNames());
            if (removed.Count == 0)
                return;
            warnings.Add("Removed order keys: " + string.Join(", ", removed) + ". Review dialogue filters and Matching Orders slots.");
            // Look for references only if the preview removes an existing name.
            foreach (string guid in AssetDatabase.FindAssets("t:DialogueTriggerPreset"))
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                    if (asset is DialogueTriggerPreset trigger && trigger.Consumption?.Orders != null
                        && Array.Exists(trigger.Consumption.Orders, removed.Contains))
                        warnings.Add("Dialogue trigger '" + trigger.name + "' contains a removed order key.");
            // Queue boards do not bind their slots by order name.
            foreach (OrderBoard board in UnityEngine.Object.FindObjectsByType<OrderBoard>(FindObjectsInactive.Include))
            {
                using SerializedObject data = new SerializedObject(board);
                if (data.FindProperty("mode").enumValueIndex != (int)OrderBoardMode.MatchingOrders)
                    continue;
                SerializedProperty names = data.FindProperty("orderNames");
                for (int index = 0; index < names.arraySize; index++)
                    if (removed.Contains(names.GetArrayElementAtIndex(index).stringValue))
                    {
                        warnings.Add("Order Board '" + board.name + "' contains a removed order key.");
                        break;
                    }
            }
        }

        #endregion
    }
}
