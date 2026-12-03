using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shares the visible receiver filter between cursor aiming, liquid impacts and surface marks.</summary>
    internal static class SpraySurfaceReceiver
    {
        #region State

        private const int cacheCapacity = 512;
        private const float contactMargin = 0.012f;
        private static readonly Dictionary<Collider, MeshRenderer[]> visuals = new Dictionary<Collider, MeshRenderer[]>();
        private static readonly List<MeshRenderer> candidates = new List<MeshRenderer>();
        internal static readonly Predicate<RaycastHit> HitFilter = Accepts;

        #endregion
        #region Methods
        #region Resolution

        /// <summary>Filters the cursor ray to surfaces a sauce sample can actually strike.</summary>
        /// <param name="hit">Candidate ray contact.</param>
        /// <returns>True when the contact belongs to an active mesh renderer.</returns>
        private static bool Accepts(RaycastHit hit)
        {
            return TryResolve(hit.collider, hit.point, out _);
        }

        /// <summary>Finds the visible mesh belonging to an exact collider contact.</summary>
        /// <param name="collider">Solid collider returned by physics.</param>
        /// <param name="point">World contact position.</param>
        /// <param name="renderer">Receives the renderer associated with this surface.</param>
        /// <returns>True when a linked and active mesh covers the contact.</returns>
        internal static bool TryResolve(Collider collider, Vector3 point, out MeshRenderer renderer)
        {
            renderer = null;
            if (collider == null || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy)
                return false;

            // Prefer a renderer on the collision object before inspecting nested visual children.
            if (!visuals.TryGetValue(collider, out MeshRenderer[] linked))
            {
                if (visuals.Count >= cacheCapacity)
                    visuals.Clear();
                linked = FindVisuals(collider);
                visuals.Add(collider, linked);
            }
            float nearest = contactMargin * contactMargin;
            foreach (MeshRenderer candidate in linked)
            {
                if (!IsActive(candidate) || !candidate.transform.IsChildOf(collider.transform))
                    continue;
                float distance = candidate.bounds.SqrDistance(point);
                if (distance > nearest)
                    continue;
                nearest = distance;
                renderer = candidate;
                if (nearest <= 0f)
                    break;
            }
            return renderer != null;
        }

        /// <summary>Checks renderer state without relying on whether any camera currently sees it.</summary>
        /// <param name="renderer">Renderer supplying the receiving surface.</param>
        /// <returns>True when the receiver has a mesh and participates in rendering.</returns>
        internal static bool IsActive(MeshRenderer renderer)
        {
            return IsVisible(renderer) && renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null;
        }

        /// <summary>Checks scene visibility without repeating a mesh lookup per rendered mark.</summary>
        /// <param name="renderer">Renderer supplying the receiving surface.</param>
        /// <returns>True when the renderer is active and allowed to draw.</returns>
        internal static bool IsVisible(MeshRenderer renderer)
        {
            return renderer != null && renderer.enabled && !renderer.forceRenderingOff && renderer.gameObject.activeInHierarchy;
        }

        /// <summary>Caches the renderers belonging to the collider and skips separately colliding branches.</summary>
        /// <param name="collider">Collider whose visual representation is being resolved.</param>
        /// <returns>Linked mesh renderers, including inactive renderers that may later be enabled.</returns>
        private static MeshRenderer[] FindVisuals(Collider collider)
        {
            if (collider.TryGetComponent(out MeshRenderer direct))
                return new[] { direct };

            // Limit ownership to this branch so an invisible shell cannot borrow a nearby sibling's mesh.
            collider.GetComponentsInChildren(true, candidates);
            Rigidbody body = collider.attachedRigidbody;
            for (int index = candidates.Count - 1; index >= 0; index--)
                if (candidates[index].GetComponentInParent<Rigidbody>(true) != body || OwnsSolid(collider.transform, candidates[index].transform))
                    candidates.RemoveAt(index);
            MeshRenderer[] result = candidates.Count > 0 ? candidates.ToArray() : Array.Empty<MeshRenderer>();
            candidates.Clear();
            return result;
        }

        /// <summary>Checks whether a child mesh already has its own receiving surface inside the volume.</summary>
        /// <param name="root">Collider root whose linked mesh is being resolved.</param>
        /// <param name="branch">Child where the renderer is located.</param>
        /// <returns>True when a separate collider owns the child surface.</returns>
        private static bool OwnsSolid(Transform root, Transform branch)
        {
            for (Transform current = branch; current != root; current = current.parent)
                if (current.TryGetComponent(out Collider nested) && !nested.isTrigger)
                    return true;
            return false;
        }

        /// <summary>Clears receiver identities when Play Mode retains domain state.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            visuals.Clear();
            candidates.Clear();
        }

        #endregion
        #endregion
    }
}

