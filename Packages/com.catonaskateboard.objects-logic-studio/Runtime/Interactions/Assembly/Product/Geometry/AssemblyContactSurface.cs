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
        private readonly Collider[] solidShapes;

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
            internal bool Visible => Renderer != null && Collider != null && Renderer.enabled && !Renderer.forceRenderingOff
                && Renderer.gameObject.activeInHierarchy && Mesh != null;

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
        /// <param name="physicalShapes">The ingredient's colliders or the product's copies of those colliders.</param>
        internal AssemblyContactSurface(Transform root, ICollection<Collider> physicalShapes)
        {
            ingredient = root;
            solidShapes = new Collider[physicalShapes.Count];
            physicalShapes.CopyTo(solidShapes, 0);
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer is SkinnedMeshRenderer)
                    meshes.Add(new Surface(renderer, null));
                else if (renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter))
                    meshes.Add(new Surface(renderer, filter));
        }

        /// <summary>Collects nearby items touching the visible mesh or its physical support.</summary>
        /// <param name="station">Station that owns the contact check.</param>
        /// <param name="buffer">Reusable overlap buffer.</param>
        /// <param name="destination">Set receiving items touching this ingredient.</param>
        /// <param name="tolerance">Maximum contact gap in metres.</param>
        /// <param name="triggers">Whether candidate trigger colliders can count.</param>
        /// <param name="placements">Optional offsets that put accidental ingredients on the actual mesh.</param>
        /// <param name="blocked">Optional solid-only contacts that must clear their coarse colliders.</param>
        /// <param name="includeSolids">Whether to test the physical shapes here. The station can query them with the product's own colliders.</param>
        /// <returns>True when there is a visible mesh to use for this ingredient.</returns>
        internal bool Collect(ObjectAssemblyStation station, ref Collider[] buffer, HashSet<ObjectItem> destination,
            float tolerance, bool triggers, Dictionary<ObjectItem, AssemblyContactPlacement> placements = null,
            Dictionary<Collider, Collider> blocked = null, bool includeSolids = true)
        {
            bool visible = false;
            foreach (Surface surface in meshes)
            {
                if (!surface.Visible)
                    continue;
                visible = true;
                CollectContacts(station, ref buffer, destination, tolerance, triggers, surface.Collider, surface, this, ingredient,
                    placements, null);
            }
            // Ordinary ingredients can begin magnet placement from a solid contact.
            // Accidental ingredients still need a position on the visible mesh.
            if (visible && includeSolids)
                foreach (Collider shape in solidShapes)
                    if (ContactDetection.Usable(shape, triggers))
                        CollectContacts(station, ref buffer, destination, tolerance, triggers, shape, null, this, ingredient, placements, blocked);
            return visible;
        }

        /// <summary>Finds accidental ingredients blocked by the product's own collision shell.</summary>
        /// <param name="station">Station checking the incoming pieces.</param>
        /// <param name="product">Product whose base colliders may stop a piece above its ingredients.</param>
        /// <param name="buffer">Reusable overlap results.</param>
        /// <param name="destination">Set holding pieces with real mesh contact.</param>
        /// <param name="placements">Real mesh contacts found so far.</param>
        /// <param name="blocked">Loose pieces that may need to fall past a product collider.</param>
        internal static void CollectProductBlockers(ObjectAssemblyStation station, ObjectAssemblyProduct product, ref Collider[] buffer,
            HashSet<ObjectItem> destination, Dictionary<ObjectItem, AssemblyContactPlacement> placements, Dictionary<Collider, Collider> blocked)
        {
            foreach (Collider shape in product.Pickup.RootColliders)
                if (ContactDetection.Usable(shape, false))
                    // Give falling pieces the same lead that physics gives a solid contact.
                    CollectContacts(station, ref buffer, destination, shape.contactOffset * 2f, false, shape, null, null,
                        product.transform, placements, blocked);
        }

        /// <summary>Finds candidate ingredients in bounds and verifies shape contact before adding them.</summary>
        /// <param name="station">Table whose own item is excluded.</param>
        /// <param name="buffer">Reusable overlap results.</param>
        /// <param name="destination">Items already found in contact with a participant.</param>
        /// <param name="tolerance">Maximum separation in metres.</param>
        /// <param name="triggers">Whether incoming triggers may count.</param>
        /// <param name="shape">Physical collider or temporary renderer collider to test.</param>
        /// <param name="surface">Renderer geometry to enable for this query, if used.</param>
        /// <param name="support">Ingredient meshes behind a proxy collider, if the collider belongs to an ingredient.</param>
        /// <param name="participant">Root whose own shapes should be excluded from incoming pieces.</param>
        /// <param name="placements">Optional nearest mesh contact for each accidental ingredient.</param>
        /// <param name="blocked">Pieces that touched a solid collider but found no visible surface.</param>
        private static void CollectContacts(ObjectAssemblyStation station, ref Collider[] buffer, HashSet<ObjectItem> destination,
            float tolerance, bool triggers, Collider shape, Surface surface, AssemblyContactSurface support, Transform participant,
            Dictionary<ObjectItem, AssemblyContactPlacement> placements, Dictionary<Collider, Collider> blocked)
        {
            Bounds bounds = surface != null ? surface.Renderer.bounds : shape.bounds;
            bounds.Expand(tolerance * 2f);
            int layer = surface != null ? surface.Renderer.gameObject.layer : shape.gameObject.layer;
            PhysicsScene scene = station.gameObject.scene.GetPhysicsScene();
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
                    if (other == shape || !ContactDetection.Usable(other, triggers) || other.transform.IsChildOf(participant)
                        || other is MeshCollider { convex: false } || Physics.GetIgnoreLayerCollision(layer, other.gameObject.layer)
                        || surface == null && Physics.GetIgnoreCollision(shape, other)
                        || other.GetComponentInParent<ObjectItem>() is not ObjectItem candidate || !candidate.isActiveAndEnabled
                        || candidate == station.Item || candidate.IsConsumed)
                        continue;
                    if (placements == null)
                    {
                        if (destination.Contains(candidate))
                            continue;
                    }
                    else if (placements.TryGetValue(candidate, out AssemblyContactPlacement previous) && previous.DistanceSquared == 0f
                        || !candidate.TryGetComponent(out ObjectGrab grab) || grab.Dock != null
                        || !AssemblyIngredientSelection.Matches(station.Template.Settings, grab, accidental: true))
                        continue;
                    if (surface != null && !shape.enabled)
                        // Enable the renderer collider only for the exact shape test.
                        surface.Enable(surface.Mesh);
                    if (!ContactDetection.Touches(other, shape, placements != null && surface != null ? 0.0005f : tolerance))
                        continue;
                    Vector3 offset = Vector3.zero;
                    if (blocked != null && (support == null || !support.TryPlaceOnMesh(other, shape, out offset)))
                    {
                        blocked[other] = shape;
                        continue;
                    }
                    if (placements != null && (!placements.TryGetValue(candidate, out AssemblyContactPlacement existing)
                        || offset.sqrMagnitude < existing.DistanceSquared))
                        placements[candidate] = new AssemblyContactPlacement(participant, candidate.transform, offset);
                    destination.Add(candidate);
                }
            }
            finally
            {
                if (surface != null && shape.enabled)
                    shape.enabled = false;
            }
        }

        /// <summary>Continues a contact blocked by a participant's solid collider toward its visible geometry.</summary>
        /// <param name="piece">Convex shape on the incoming ingredient.</param>
        /// <param name="solid">Participant's collider that stopped the incoming piece.</param>
        /// <param name="offset">Shortest translation that reaches a visible mesh along the contact normal.</param>
        /// <returns>True when an actual visible surface was reached within the search distance.</returns>
        private bool TryPlaceOnMesh(Collider piece, Collider solid, out Vector3 offset)
        {
            Bounds bounds = piece.bounds;
            Vector3 direction;
            if (Physics.ComputePenetration(piece, piece.transform.position, piece.transform.rotation,
                solid, solid.transform.position, solid.transform.rotation, out Vector3 outward, out _))
                direction = -outward;
            else
            {
                Vector3 point = solid is MeshCollider { convex: false } ? solid.bounds.center : solid.ClosestPoint(bounds.center);
                direction = (point - bounds.center).normalized;
            }
            offset = Vector3.zero;
            if (direction == Vector3.zero)
                return false;
            Vector3 axis = new Vector3(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z));
            float reach = Mathf.Min(0.12f, Vector3.Dot(solid.bounds.extents, axis) * 2f + 0.002f);
            bool found = false;
            foreach (Surface surface in meshes)
            {
                if (!surface.Visible)
                    continue;
                Bounds search = bounds;
                search.Encapsulate(bounds.min + direction * reach);
                search.Encapsulate(bounds.max + direction * reach);
                if (!search.Intersects(surface.Renderer.bounds))
                    continue;
                bool enabled = surface.Collider.enabled;
                if (!enabled)
                    surface.Enable(surface.Mesh);
                try
                {
                    if (ContactMeshProximity.TryApproach(piece, surface.Collider, direction, reach, out Vector3 candidate))
                    {
                        offset = candidate;
                        reach = candidate.magnitude;
                        found = true;
                    }
                }
                finally
                {
                    if (!enabled)
                        surface.Collider.enabled = false;
                }
                if (reach <= 0f)
                    break;
            }
            return found;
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
