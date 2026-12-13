using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets a prefab or preset pick a transform, renderer or mesh by its relative path.</summary>
    internal static class HierarchyPathMenu
    {
        #region State

        private static readonly Dictionary<string, GameObject> sources = new Dictionary<string, GameObject>();

        #endregion

        #region Methods

        #region Source

        /// <summary>Gets the object used to list matching paths, or shows a sample prefab picker.</summary>
        /// <param name="property">Settings whose paths share one hierarchy source.</param>
        /// <param name="explicitSource">True when the paths belong to a different object, such as a contact item.</param>
        /// <param name="suggested">Sample prefab already supplied by the caller, if any.</param>
        /// <returns>Prefab object used for path choices, or null if no sample is picked.</returns>
        internal static GameObject Source(SerializedProperty property, bool explicitSource = false, GameObject suggested = null)
        {
            if (suggested != null)
                return suggested;
            if (!explicitSource)
                switch (property.serializedObject.targetObject)
                {
                    case ObjectWorkspace workspace:
                        return workspace.Target.Resolve();
                    case Component component:
                        return component.GetComponentInParent<ObjectItem>(true) is ObjectItem item ? item.gameObject : component.gameObject;
                }
            // Samples belong to this editor field. The preset saves only the chosen paths.
            string key = EntityId.ToULong(property.serializedObject.targetObject.GetEntityId()) + ":" + property.propertyPath;
            sources.TryGetValue(key, out GameObject source);
            source = (GameObject)StudioGUI.ObjectField(new GUIContent("Hierarchy Source",
                "Pick a sample prefab to list its paths. The preset saves the chosen path."), source, typeof(GameObject), false);
            sources[key] = source;
            return source;
        }

        #endregion

        #region Menu

        /// <summary>Shows the saved path, reports missing targets and opens the picker.</summary>
        /// <param name="property">Relative path saved in the draft.</param>
        /// <param name="source">Existing hierarchy supplying component choices.</param>
        /// <param name="mesh">True to require a mesh component.</param>
        /// <param name="all">Whether an empty route means all renderers.</param>
        /// <param name="transforms">True to show all transforms.</param>
        internal static void Draw(SerializedProperty property, GameObject source, bool mesh, bool all = false, bool transforms = false)
        {
            string label = string.IsNullOrEmpty(property.stringValue) ? all ? "All Renderers" : "Root" : property.stringValue;
            if (property.stringValue == ".")
                label = "Root";
            // All Renderers uses an empty path to select the whole hierarchy.
            if (source != null && (!all || !string.IsNullOrEmpty(property.stringValue)))
            {
                Transform target = string.IsNullOrEmpty(property.stringValue) || property.stringValue == "."
                    ? source.transform : source.transform.Find(property.stringValue);
                if (target == null)
                    label += " (missing)";
                else if (!transforms && (mesh ? target.GetComponent<MeshFilter>() == null && target.GetComponent<SkinnedMeshRenderer>() == null
                    : target.GetComponent<Renderer>() == null))
                    label += mesh ? " (no mesh component)" : " (no renderer)";
            }
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent(transforms ? "Transform" : mesh ? "Mesh Target" : "Renderer Target", property.tooltip));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            StudioFieldMenu.Context(rect, property);
            using StudioFieldColors colors = new StudioFieldColors(rect, StudioFieldColors.Key(property));
            rect = field.ValueRect(rect);
            using (new EditorGUI.DisabledScope(source == null))
                if (GUI.Button(rect, new GUIContent(label, source == null ? "Choose a hierarchy source first." : property.tooltip), EditorStyles.popup))
                    Show(property, source, mesh, all, transforms);
        }

        /// <summary>Builds the path choices from the current hierarchy when the picker opens.</summary>
        /// <param name="property">Draft field that receives the chosen path.</param>
        /// <param name="source">Existing prefab hierarchy.</param>
        /// <param name="mesh">True to require a mesh component.</param>
        /// <param name="all">True to offer an All Renderers choice.</param>
        /// <param name="transforms">True to show all transforms.</param>
        private static void Show(SerializedProperty property, GameObject source, bool mesh, bool all, bool transforms)
        {
            GenericMenu menu = new GenericMenu();
            string selected = property.stringValue;
            Transform[] branches = source.GetComponentsInChildren<Transform>(true);
            Dictionary<string, int> occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
            // Count paths so ambiguous names can appear as disabled choices.
            foreach (Transform branch in branches)
            {
                string path = AnimationUtility.CalculateTransformPath(branch, source.transform);
                occurrences.TryGetValue(path, out int count);
                occurrences[path] = count + 1;
            }
            if (all)
                menu.AddItem(new GUIContent("All Renderers"), selected.Length == 0, StudioFieldMenu.DelayedEdit(property, current => current.stringValue = string.Empty));
            foreach (Transform branch in branches)
            {
                if (!transforms && (mesh ? branch.GetComponent<MeshFilter>() == null && branch.GetComponent<SkinnedMeshRenderer>() == null
                    : branch.GetComponent<Renderer>() == null))
                    continue;
                string path = AnimationUtility.CalculateTransformPath(branch, source.transform);
                GUIContent label = new GUIContent(path.Length == 0 ? "Root" : "Hierarchy/" + path);
                if (occurrences[path] > 1 || path.Length > 0 && source.transform.Find(path) != branch)
                {
                    menu.AddDisabledItem(new GUIContent(label.text + " (ambiguous name)"));
                    continue;
                }
                string route = all && path.Length == 0 ? "." : path;
                menu.AddItem(label, selected == route, StudioFieldMenu.DelayedEdit(property, current => current.stringValue = route));
            }
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No compatible components"));
            menu.ShowAsContext();
        }

        #endregion

        #endregion
    }
}
