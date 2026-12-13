using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds and saves one Actual Item Fill layout by its count, even if the steps move.</summary>
    internal static class ObjectFillLayoutSection
    {
        #region State

        private const string Steps = "Single.Draft.Container.FillSteps";
        private const string Baseline = "Single.Baseline.Container.FillSteps";
        private const string Magnets = "ItemFill.Magnets";

        #endregion

        #region Methods

        #region Transactions

        /// <summary>Merges changes to one fill layout with the latest container settings.</summary>
        /// <param name="proposal">Preview draft and the settings it started from.</param>
        /// <param name="current">Current container settings receiving the merge.</param>
        /// <param name="threshold">Count that identifies the step being edited.</param>
        internal static void Merge(SerializedObject proposal, SerializedObject current, int threshold)
        {
            using SerializedProperty steps = current.FindProperty(Steps);
            using SerializedProperty original = Find(proposal.FindProperty(Baseline), threshold);
            using SerializedProperty edit = Find(proposal.FindProperty(Steps), threshold);
            if (edit == null)
                throw new InvalidOperationException("The selected fill step is missing from this layout. Reopen the step.");
            using SerializedProperty live = Find(steps, threshold);
            // Add a new step only if it is still missing from the current settings.
            if (original == null && live == null)
            {
                Insert(steps, edit);
                return;
            }
            if (original == null || live == null)
            {
                if (live != null && live.contentHash == edit.contentHash)
                    return;
                throw new InvalidOperationException("This fill step was added or removed elsewhere. Reload the container step.");
            }
            using SerializedProperty mode = live.FindPropertyRelative("Mode");
            ObjectSectionChanges.Merge(original.FindPropertyRelative("Mode"), edit.FindPropertyRelative("Mode"), mode);
            ObjectSectionChanges.Merge(original.FindPropertyRelative(Magnets), edit.FindPropertyRelative(Magnets), live.FindPropertyRelative(Magnets));
            if (original.FindPropertyRelative("Mode").enumValueIndex != (int)InventoryFillMode.ActualItemFill)
                ObjectSectionChanges.Merge(original.FindPropertyRelative("ItemFill.VisualPrefab"), edit.FindPropertyRelative("ItemFill.VisualPrefab"),
                    live.FindPropertyRelative("ItemFill.VisualPrefab"));
        }

        /// <summary>Copies the saved layout back to the open draft after Apply.</summary>
        /// <param name="applied">Settings with the saved layout.</param>
        /// <param name="destination">Draft that receives the new layout.</param>
        /// <param name="threshold">Count that identifies the step.</param>
        /// <param name="updateBaseline">True to refresh the draft's saved starting point too.</param>
        internal static void Transfer(SerializedObject applied, SerializedObject destination, int threshold, bool updateBaseline)
        {
            using SerializedProperty step = Find(applied.FindProperty(Steps), threshold);
            if (step == null)
                return;
            Transfer(step, destination.FindProperty(Steps), threshold);
            if (updateBaseline)
                Transfer(step, destination.FindProperty(Baseline), threshold);
        }

        /// <summary>Copies magnet positions and sets up Actual Item Fill if the target has another mode.</summary>
        /// <param name="source">Saved step with the new layout.</param>
        /// <param name="steps">List receiving the updated step.</param>
        /// <param name="threshold">Count that identifies the step.</param>
        private static void Transfer(SerializedProperty source, SerializedProperty steps, int threshold)
        {
            using SerializedProperty target = Find(steps, threshold);
            if (target == null)
            {
                Insert(steps, source);
                return;
            }
            using SerializedProperty mode = target.FindPropertyRelative("Mode");
            if (mode.enumValueIndex != (int)InventoryFillMode.ActualItemFill)
            {
                mode.enumValueIndex = (int)InventoryFillMode.ActualItemFill;
                Copy(source, target, "ItemFill.VisualPrefab");
            }
            Copy(source, target, Magnets);
        }

        #endregion

        #region Step Fields

        /// <summary>Finds a fill step by count so reordering does not change the target.</summary>
        /// <param name="steps">Container's list of fill steps.</param>
        /// <param name="threshold">Count to look for.</param>
        /// <returns>Property for the matching step, or null if it is missing.</returns>
        private static SerializedProperty Find(SerializedProperty steps, int threshold)
        {
            for (int index = 0; index < steps.arraySize; index++)
            {
                using SerializedProperty candidate = steps.GetArrayElementAtIndex(index);
                if (candidate.FindPropertyRelative("Count").intValue == threshold)
                    return candidate.Copy();
            }
            return null;
        }

        /// <summary>Adds the whole new step at the end of the list.</summary>
        /// <param name="steps">List receiving the new step.</param>
        /// <param name="step">Settings to copy into the new entry.</param>
        private static void Insert(SerializedProperty steps, SerializedProperty step)
        {
            int index = steps.arraySize;
            steps.arraySize++;
            new StudioPropertyValue(step).Apply(steps.GetArrayElementAtIndex(index));
        }

        /// <summary>Copies one field so other edits on this step can stay in the draft.</summary>
        /// <param name="source">Saved step.</param>
        /// <param name="target">Step receiving the value.</param>
        /// <param name="path">Serialized field path within the step.</param>
        private static void Copy(SerializedProperty source, SerializedProperty target, string path)
        {
            new StudioPropertyValue(source.FindPropertyRelative(path)).Apply(target.FindPropertyRelative(path));
        }

        #endregion

        #endregion
    }
}
