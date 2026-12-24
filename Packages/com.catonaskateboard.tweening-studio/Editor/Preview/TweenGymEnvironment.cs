using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Edits the gym's visual source and remembers the project prefabs that can bind the current preset.</summary>
    internal sealed class TweenGymEnvironment
    {
        #region Fields

        private const string layerPreference = "CatOnASkateboard.TweeningStudio.ExcludedSceneLayers";
        private bool expanded = true;
        private Dictionary<string, bool> matchedPaths;
        private GameObject[] matches = Array.Empty<GameObject>();
        private bool usingMatch;

        #endregion

        #region Properties

        /// <summary>Layers hidden from the imported scene.</summary>
        internal int ExcludedLayers { get; private set; }

        #endregion

        #region Methods

        /// <summary>Loads the layer filter saved by the last gym session.</summary>
        internal void Restore() => ExcludedLayers = EditorPrefs.GetInt(layerPreference);

        /// <summary>Forces a new search after prefab assets change.</summary>
        internal void InvalidateMatches() => matchedPaths = null;

        /// <summary>Uses the chosen subject when it can bind the preset and finds a compatible prefab otherwise.</summary>
        /// <param name="context">Active 3D or 2D gym layout.</param>
        /// <param name="sceneTarget">Object selected in the source scene, when available.</param>
        /// <param name="preset">Preset currently being edited.</param>
        /// <param name="useSceneInstance">Whether to animate the scene copy instead of spawning a prefab.</param>
        /// <returns>Prefab shown as the animated subject in this preview.</returns>
        internal GameObject Resolve(TweenGymContext context, GameObject sceneTarget, TweenPreset preset, out bool useSceneInstance)
        {
            usingMatch = false;
            GameObject scenePrefab = sceneTarget != null ? PrefabUtility.GetCorrespondingObjectFromSource(sceneTarget) : null;
            GameObject selected = context.SubjectPrefab != null ? context.SubjectPrefab : scenePrefab;
            useSceneInstance = sceneTarget != null && selected == scenePrefab;
            Dictionary<string, bool> paths = TweenPreviewSubjects.Requirements(preset);
            if (paths.Count == 0)
                return selected;

            Transform root = useSceneInstance ? sceneTarget.transform : selected != null ? selected.transform : null;
            if (root == null)
            {
                TweenGymObject placement = Array.Find(context.Objects, entry => entry?.Prefab != null && entry.Slot == TweenPreset.Root);
                if (placement != null)
                    root = TweenPreset.ResolveHierarchy(placement.Prefab.transform, placement.Path ?? string.Empty);
            }
            if (TweenPreviewSubjects.Matches(root, paths))
                return selected;
            if (useSceneInstance && scenePrefab != null && TweenPreviewSubjects.Matches(scenePrefab.transform, paths))
            {
                useSceneInstance = false;
                return scenePrefab;
            }
            if (!HasMatchCache(paths))
            {
                matches = TweenPreviewSubjects.Find(paths);
                matchedPaths = paths;
            }
            if (matches.Length == 0)
                return selected;
            useSceneInstance = false;
            usingMatch = true;
            return matches[0];
        }

        /// <summary>Checks whether the existing search was for the same hierarchy and spaces.</summary>
        /// <param name="paths">Hierarchy bindings needed by the current preset.</param>
        /// <returns>True when the cached match list can be reused.</returns>
        private bool HasMatchCache(Dictionary<string, bool> paths)
        {
            if (matchedPaths == null || matchedPaths.Count != paths.Count)
                return false;
            foreach (KeyValuePair<string, bool> path in paths)
                if (!matchedPaths.TryGetValue(path.Key, out bool needsRect) || needsRect != path.Value)
                    return false;
            return true;
        }

        /// <summary>Draws the animated prefab and filters for the copied scene geometry.</summary>
        /// <param name="context">Active gym layout receiving an explicit prefab override.</param>
        /// <param name="sceneTarget">Object selected in the source scene, when available.</param>
        /// <param name="animatedPrefab">Prefab currently used as Root.</param>
        /// <param name="clearScene">Whether the user removed the imported scene environment.</param>
        /// <returns>True when the gym needs to rebuild its visual context.</returns>
        internal bool Draw(TweenGymContext context, GameObject sceneTarget, GameObject animatedPrefab, out bool clearScene)
        {
            clearScene = false;
            expanded = EditorGUILayout.Foldout(expanded, "Gym Context", true);
            if (!expanded)
                return false;
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
            EditorGUI.BeginChangeCheck();
            string tooltip = usingMatch
                ? "This prefab supplies the hierarchy required by the current preset. The gym keeps its chosen subject for compatible presets."
                : "Prefab used as Root. Clear the override to use the scene selection or the prefab found for this preset.";
            UnityEngine.Object subject = StudioFieldGUI.ObjectField(new GUIContent("Animated Prefab", tooltip),
                animatedPrefab, typeof(GameObject), false);
            bool changed = EditorGUI.EndChangeCheck() && (subject == null || subject is GameObject prefab && PrefabUtility.IsPartOfPrefabAsset(prefab))
                && SetSubject(context, subject as GameObject);
            if (usingMatch && matches.Length > 1)
                changed |= DrawMatches(context, animatedPrefab);
            if (sceneTarget == null)
                return changed;
            string sceneName = sceneTarget.scene.name;
            EditorGUILayout.LabelField(new GUIContent("Scene", "Source of the visual context in this gym."),
                new GUIContent(string.IsNullOrEmpty(sceneName) ? "Untitled Scene" : sceneName, sceneTarget.scene.path));
            int mask = TweenSceneLayerField.Draw(ExcludedLayers);
            if (mask != ExcludedLayers)
            {
                ExcludedLayers = mask;
                EditorPrefs.SetInt(layerPreference, mask);
                changed = true;
            }
            clearScene = StudioFields.Button("Clear Scene Context", "Remove the imported scene from the gym.");
            return changed;
        }

        /// <summary>Lets the user pick a preview prefab when several supply the same bindings.</summary>
        /// <param name="context">Active gym layout receiving the selected prefab.</param>
        /// <param name="animatedPrefab">Current automatic match.</param>
        /// <returns>True after assigning a prefab.</returns>
        private bool DrawMatches(TweenGymContext context, GameObject animatedPrefab)
        {
            GUIContent[] labels = new GUIContent[matches.Length];
            for (int index = 0; index < matches.Length; index++)
                labels[index] = new GUIContent(matches[index].name, AssetDatabase.GetAssetPath(matches[index]));
            int current = Array.IndexOf(matches, animatedPrefab);
            int choice = EditorGUILayout.Popup(new GUIContent("Compatible Prefabs", "Choose a different prefab matching the preset's hierarchy."),
                current, labels);
            return choice >= 0 && choice != current && SetSubject(context, matches[choice]);
        }

        /// <summary>Sets the explicit animated prefab for this gym with Undo.</summary>
        /// <param name="context">Active 3D or 2D gym layout.</param>
        /// <param name="prefab">Prefab override, or null to restore the default.</param>
        /// <returns>True when the override changed.</returns>
        private static bool SetSubject(TweenGymContext context, GameObject prefab)
        {
            if (context.SubjectPrefab == prefab)
                return false;
            Undo.RecordObject(context, "Change tween preview prefab");
            context.SubjectPrefab = prefab;
            return true;
        }

        #endregion
    }
}
