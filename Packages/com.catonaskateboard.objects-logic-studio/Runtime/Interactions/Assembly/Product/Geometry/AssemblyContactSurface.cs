using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps query shapes aligned with the visible mesh of a participating ingredient.</summary>
    internal sealed class AssemblyContactSurface
    {
        #region State

        private readonly List<Surface> meshes = new List<Surface>();
        private readonly Transform ingredient;

        #endregion

        #region Types

        /// <summary>Keeps one renderer's query collider and any mesh snapshot it needs.</summary>
        private sealed class Surface
        {
            #region State

            private readonly MeshFilter filter;
            private readonly SkinnedMeshRenderer skin;
            private Mesh baked;
            private Mesh bakedSource;
            private double bakedAt = double.NaN;

            #endregion

            #region Properties

            internal Renderer Renderer { get; }
            internal MeshCollider Collider { get; }
            internal Mesh Mesh => filter != null ? filter.sharedMesh : skin != null ? skin.sharedMesh : null;

            #endregion

            #region Methods

            /// <summary>Binds a query collider to a static or skinned renderer.</summary>
            /// <param name="renderer">Visible surface supplying the source mesh.</param>
            /// <param name="filter">Mesh filter for a static surface. Skinned surfaces supply their own mesh.</param>
            internal Surface(Renderer renderer, MeshFilter filter)
            {
                Renderer = renderer;
                this.filter = filter;
                skin = renderer as SkinnedMeshRenderer;
                GameObject query = new GameObject("Assembly Contact Mesh");
                query.transform.SetParent(renderer.transform, false);
                Collider = query.AddComponent<MeshCollider>();
                Collider.enabled = false;
                Collider.excludeLayers = ~0;
                Collider.layerOverridePriority = int.MaxValue;
            }

            /// <summary>Updates the collision mesh and enables it for the narrow-phase query.</summary>
            /// <param name="source">Current mesh asset used by the renderer.</param>
            internal void Enable(Mesh source)
            {
                if (skin == null)
                {
                    if (Collider.sharedMesh != source)
                        Collider.sharedMesh = source;
                }
                else if (bakedSource != source || bakedAt != Time.fixedTimeAsDouble)
                {
                    // A skinned surface only needs a snapshot when a collider is close enough to test.
                    if (baked == null)
                        baked = new Mesh { name = "Assembly Contact Snapshot" };
                    Collider.sharedMesh = null;
                    skin.BakeMesh(baked);
                    Collider.sharedMesh = baked;
                    bakedSource = source;
                    bakedAt = Time.fixedTimeAsDouble;
                }
                Collider.enabled = true;
            }

            /// <summary>Releases the query object and any skinned mesh snapshot.</summary>
            internal void Release()
            {
                if (Collider != null)
                    Object.Destroy(Collider.gameObject);
                if (baked != null)
                    Object.Destroy(baked);
            }

            #endregion
        }

        #endregion

        #region Methods

        /// <summary>Creates query-only surfaces for the ingredient's mesh renderers.</summary>
        /// <param name="root">Ingredient whose visible mesh participates in the recipe.</param>
        internal AssemblyContactSurface(Transform root)
        {
            ingredient = root;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer is SkinnedMeshRenderer)
                    meshes.Add(new Surface(renderer, null));
                else if (renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter))
                    meshes.Add(new Surface(renderer, filter));
        }

        /// <summary>Collects nearby items whose usable colliders contact the visible ingredient mesh.</summary>
        /// <param name="station">Station that owns the contact check.</param>
        /// <param name="buffer">Reusable overlap buffer.</param>
        /// <param name="destination">Set receiving items touching this ingredient.</param>
        /// <param name="tolerance">Maximum contact gap in metres.</param>
        /// <param name="triggers">Whether candidate trigger colliders can count.</param>
        /// <returns>True when there is a visible mesh to use for this ingredient.</returns>
        internal bool Collect(ObjectAssemblyStation station, ref Collider[] buffer, HashSet<ObjectItem> destination,
            float tolerance, bool triggers)
        {
            bool visible = false;
            PhysicsScene scene = station.gameObject.scene.GetPhysicsScene();
            foreach (Surface surface in meshes)
            {
                Renderer renderer = surface.Renderer;
                MeshCollider shape = surface.Collider;
                Mesh mesh = surface.Mesh;
                if (renderer == null || shape == null || !renderer.enabled || renderer.forceRenderingOff
                    || !renderer.gameObject.activeInHierarchy || mesh == null)
                    continue;
                visible = true;
                Bounds bounds = renderer.bounds;
                bounds.Expand(tolerance * 2f);
                // Collect regular colliders while the query shape is disabled.
                int count;
                while (true)
                {
                    count = scene.OverlapBox(bounds.center, bounds.extents, buffer, Quaternion.identity, ~0,
                        triggers ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
                    if (count < buffer.Length)
                        break;
                    System.Array.Resize(ref buffer, buffer.Length * 2);
                }
                try
                {
                    for (int index = 0; index < count; index++)
                    {
                        Collider other = buffer[index];
                        if (!ContactDetection.Usable(other, triggers) || other.transform.IsChildOf(ingredient)
                            || other is MeshCollider { convex: false }
                            || Physics.GetIgnoreLayerCollision(renderer.gameObject.layer, other.gameObject.layer)
                            || other.GetComponentInParent<ObjectItem>() is not ObjectItem candidate || !candidate.isActiveAndEnabled
                            || candidate == station.Item || candidate.IsConsumed || destination.Contains(candidate))
                            continue;
                        if (!shape.enabled)
                            // Unity 6000.6 requires enabled colliders for ComputePenetration.
                            surface.Enable(mesh);
                        if (ContactMeshProximity.Touches(other, shape, tolerance))
                            destination.Add(candidate);
                    }
                }
                finally
                {
                    if (shape.enabled)
                        shape.enabled = false;
                }
            }
            return visible;
        }

        /// <summary>Discards the query surfaces when the ingredient leaves the recipe.</summary>
        internal void Release()
        {
            foreach (Surface surface in meshes)
                surface.Release();
            meshes.Clear();
        }

        #endregion
    }
}
