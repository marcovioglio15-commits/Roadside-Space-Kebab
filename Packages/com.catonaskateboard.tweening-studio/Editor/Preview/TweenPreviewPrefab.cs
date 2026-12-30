using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Copies a prefab's visual hierarchy without instantiating its gameplay components.</summary>
    internal static class TweenPreviewPrefab
    {
        #region Methods

        /// <summary>Creates an isolated preview object using built-in renderers and UI graphics.</summary>
        /// <param name="source">Prefab asset or an object from a studio gym.</param>
        /// <returns>Visual proxy with independent transforms and shared render assets.</returns>
        internal static GameObject Copy(GameObject source) => Copy(source, null, out _);

        /// <summary>Copies visual components and locates the counterpart of a selected scene transform.</summary>
        /// <param name="source">Root of the visual hierarchy.</param>
        /// <param name="selection">Selected transform in the source scene.</param>
        /// <param name="selectedCopy">Counterpart in this copy, when the selection belongs to it.</param>
        /// <param name="excludedLayers">Layers whose scene context is hidden.</param>
        /// <returns>Visual proxy with independent transforms and shared render assets.</returns>
        internal static GameObject Copy(GameObject source, Transform selection, out Transform selectedCopy, int excludedLayers = 0)
        {
            Dictionary<Transform, Transform> map = new Dictionary<Transform, Transform>();
            Transform root = CopyHierarchy(source.transform, null, map);
            foreach (KeyValuePair<Transform, Transform> entry in map)
                CopyVisuals(entry.Key, entry.Value, map, (excludedLayers & (1 << entry.Key.gameObject.layer)) == 0
                    || selection != null && entry.Key.IsChildOf(selection));
            selectedCopy = selection != null && map.TryGetValue(selection, out Transform found) ? found : null;
            root.gameObject.SetActive(selection == null || source.activeSelf);
            return root.gameObject;
        }

        /// <summary>Builds target transforms before any renderer is copied.</summary>
        /// <param name="source">Source transform for this branch.</param>
        /// <param name="parent">Copied parent in the preview hierarchy.</param>
        /// <param name="map">Maps source transforms to their independent copies.</param>
        /// <returns>Copied transform for this branch.</returns>
        private static Transform CopyHierarchy(Transform source, Transform parent, Dictionary<Transform, Transform> map)
        {
            GameObject target = source is RectTransform ? new GameObject(source.name, typeof(RectTransform)) : new GameObject(source.name);
            target.hideFlags = HideFlags.HideAndDontSave;
            target.SetActive(false);
            Transform transform = target.transform;
            transform.SetParent(parent, false);
            if (source is RectTransform from && transform is RectTransform to)
            {
                to.anchorMin = from.anchorMin;
                to.anchorMax = from.anchorMax;
                to.pivot = from.pivot;
                to.sizeDelta = from.sizeDelta;
                to.anchoredPosition3D = from.anchoredPosition3D;
            }
            transform.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            transform.localScale = source.localScale;
            map.Add(source, transform);
            foreach (Transform child in source)
                CopyHierarchy(child, transform, map);
            if (parent != null)
                target.SetActive(source.gameObject.activeSelf);
            return transform;
        }

        /// <summary>Copies render settings and remaps references to bones inside the cloned prefab.</summary>
        /// <param name="from">Transform that supplies visual components.</param>
        /// <param name="to">Preview transform receiving the components.</param>
        /// <param name="map">Available preview bone and hierarchy mappings.</param>
        /// <param name="visible">Whether to include the renderers attached directly to this object.</param>
        private static void CopyVisuals(Transform from, Transform to, Dictionary<Transform, Transform> map, bool visible)
        {
            foreach (Component component in from.GetComponents<Component>())
            {
                if (component == null)
                    continue;
                System.Type type = component.GetType();
                if (!visible && type != typeof(Canvas) && type != typeof(RectMask2D) && type != typeof(SortingGroup))
                    continue;
                if (type != typeof(MeshRenderer) && type != typeof(MeshFilter) && type != typeof(SpriteRenderer)
                    && type != typeof(SkinnedMeshRenderer) && type != typeof(Canvas) && type != typeof(Image)
                    && type != typeof(RawImage) && type != typeof(Text) && type != typeof(RectMask2D)
                    && type != typeof(SortingGroup) && type != typeof(Terrain) && type != typeof(LineRenderer))
                    continue;

                Component clone = to.gameObject.AddComponent(type);
                EditorUtility.CopySerialized(component, clone);
                if (clone is Canvas canvas)
                {
                    canvas.renderMode = RenderMode.WorldSpace;
                    canvas.worldCamera = null;
                }
                if (clone is SkinnedMeshRenderer skin && component is SkinnedMeshRenderer original)
                {
                    Transform[] bones = original.bones;
                    for (int index = 0; index < bones.Length; index++)
                        bones[index] = bones[index] != null && map.TryGetValue(bones[index], out Transform bone) ? bone : null;
                    skin.bones = bones;
                    skin.rootBone = original.rootBone != null && map.TryGetValue(original.rootBone, out Transform root) ? root : null;
                }
            }
        }

        #endregion
    }
}
