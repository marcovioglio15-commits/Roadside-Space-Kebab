using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.StudioInput.Editor
{
    /// <summary>Builds and caches the action pickers used by input presets in the editor.</summary>
    [InitializeOnLoad]
    public static class StudioInputActionMenu
    {
        #region Cache

        private static readonly Dictionary<string, Choices> menus = new Dictionary<string, Choices>();

        /// <summary>Pairs the menu labels with the references Unity imported from the action file.</summary>
        private sealed class Choices
        {
            public readonly List<InputActionReference> References = new List<InputActionReference> { null };
            public GUIContent[] Labels;
        }

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Invalidates menus after action imports, renames or deletions.</summary>
        static StudioInputActionMenu()
        {
            // Rebuild on the next draw after assets change.
            EditorApplication.projectChanged += menus.Clear;
        }

        #endregion

        #region Controls

        /// <summary>Shows matching actions by map and saves the reference only when a new choice is picked.</summary>
        /// <param name="serialized">Input preset or isolated draft being edited.</param>
        /// <param name="name">Serialized field containing an action reference.</param>
        /// <param name="key">Cache key shared by fields with the same filter.</param>
        /// <param name="compatible">Checks whether an action fits this field.</param>
        public static void Draw(SerializedObject serialized, string name, string key, Func<InputAction, bool> compatible)
        {
            // Match the saved action by ID, even when it uses a separate reference object.
            using SerializedProperty property = serialized.FindProperty(name);
            InputActionReference current = property.objectReferenceValue as InputActionReference;
            if (!menus.TryGetValue(key, out Choices choices))
                menus.Add(key, choices = Build(compatible));
            int selected = current == null ? 0 : -1;
            for (int index = 1; index < choices.References.Count; index++)
                if (SameAction(current, choices.References[index]))
                {
                    selected = index;
                    break;
                }

            // Show the saved value below the picker if it is missing or incompatible.
            GUIContent label = new GUIContent(property.displayName, property.tooltip);
            EditorGUI.BeginChangeCheck();
            int requested = StudioGUI.Popup(StudioFieldMenu.Value(property, label), selected, choices.Labels);
            if (EditorGUI.EndChangeCheck() && requested >= 0)
                property.objectReferenceValue = choices.References[requested];
            if (selected < 0)
                StudioGUI.ReadOnly("Current action", current != null && current.action != null
                    ? current.action.actionMap.name + "_" + current.action.name + " (incompatible)" : "Missing action");
        }

        /// <summary>Finds whether two references point to the same action.</summary>
        /// <param name="left">Current preset reference.</param>
        /// <param name="right">Imported action subasset.</param>
        /// <returns>True when both references resolve to the same action in the same asset.</returns>
        private static bool SameAction(InputActionReference left, InputActionReference right)
        {
            return left != null && right != null && left.asset == right.asset
                && left.action != null && right.action != null && left.action.id == right.action.id;
        }

        /// <summary>Scans the project for imported actions that fit the field.</summary>
        /// <param name="compatible">Checks the action type and controls needed by the field.</param>
        /// <returns>Matching references and labels to cache for future draws.</returns>
        private static Choices Build(Func<InputAction, bool> compatible)
        {
            // Keep the imported references so identical action names can still point to different assets.
            Choices choices = new Choices();
            foreach (string guid in AssetDatabase.FindAssets("t:InputActionAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is InputActionReference reference && (reference.hideFlags & HideFlags.HideInHierarchy) == 0
                        && reference.action != null && compatible(reference.action))
                        choices.References.Add(reference);
            }

            // Keep None first, then sort by map and action.
            choices.References.Sort(1, choices.References.Count - 1, Comparer<InputActionReference>.Create(Compare));
            choices.Labels = CreateLabels(choices.References);
            return choices;
        }

        /// <summary>Sorts actions by map and name, then by asset when labels match.</summary>
        /// <param name="left">First imported action reference.</param>
        /// <param name="right">Second imported action reference.</param>
        /// <returns>Negative if the first entry sorts earlier, positive if it sorts later, or zero if they tie.</returns>
        private static int Compare(InputActionReference left, InputActionReference right)
        {
            int order = StringComparer.Ordinal.Compare(MenuPath(left), MenuPath(right));
            if (order == 0)
                order = StringComparer.Ordinal.Compare(left.asset.name, right.asset.name);
            return order != 0 ? order : StringComparer.Ordinal.Compare(
                AssetDatabase.GetAssetPath(left.asset), AssetDatabase.GetAssetPath(right.asset));
        }

        /// <summary>Builds map submenus and adds the source asset name when labels would repeat.</summary>
        /// <param name="references">Sorted references with the unassigned entry at index zero.</param>
        /// <returns>Labels in the same order as the references.</returns>
        private static GUIContent[] CreateLabels(List<InputActionReference> references)
        {
            // Count duplicate map and action labels before adding source names.
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int index = 1; index < references.Count; index++)
            {
                string path = MenuPath(references[index]);
                counts.TryGetValue(path, out int count);
                counts[path] = count + 1;
            }

            GUIContent[] labels = new GUIContent[references.Count];
            labels[0] = new GUIContent("None", "Clear this role. Required actions must be assigned before Apply.");
            HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 1; index < references.Count; index++)
            {
                InputActionReference reference = references[index];
                string path = MenuPath(reference);
                if (counts[path] > 1)
                    path += " (" + reference.asset.name.Replace('/', '∕') + ")";
                string label = path;
                int copy = 1;
                while (!used.Add(label))
                    label = path + " " + ++copy;
                labels[index] = new GUIContent(label, reference.action.actionMap.name + "_" + reference.action.name
                    + " — " + reference.asset.name);
            }
            return labels;
        }

        /// <summary>Builds the path that places one action in its map submenu.</summary>
        /// <param name="reference">Imported action with a validated map.</param>
        /// <returns>A native menu path containing exactly one submenu level.</returns>
        private static string MenuPath(InputActionReference reference)
        {
            // Replace slashes inside names so only the map creates a submenu.
            return reference.action.actionMap.name.Replace('/', '∕') + "/" + reference.action.name.Replace('/', '∕');
        }

        #endregion

        #endregion
    }
}
