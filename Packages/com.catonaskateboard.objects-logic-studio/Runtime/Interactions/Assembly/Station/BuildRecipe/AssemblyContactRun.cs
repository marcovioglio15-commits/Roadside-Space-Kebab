using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Checks table contacts at intervals to decide when ingredients can go in.</summary>
    internal sealed class AssemblyContactRun
    {
        #region State

        private readonly ContactDetection detection = new ContactDetection();
        private readonly AssemblyRecipeProposal proposal = new AssemblyRecipeProposal();
        private ObjectAssemblyStation owner;
        private readonly HashSet<ObjectItem> contacts = new HashSet<ObjectItem>();
        private readonly Dictionary<ObjectItem, float> started = new Dictionary<ObjectItem, float>();
        private readonly List<ObjectItem> removed = new List<ObjectItem>();
        private readonly List<ObjectGrab> candidates = new List<ObjectGrab>();
        private readonly List<ObjectGrab> ready = new List<ObjectGrab>();
        private readonly List<Collider> extensions = new List<Collider>();
        private readonly List<AssemblyContactSurface> surfaces = new List<AssemblyContactSurface>();
        private readonly List<ObjectGrab> waiting = new List<ObjectGrab>();
        private readonly HashSet<ObjectItem> meshContacts = new HashSet<ObjectItem>();
        private readonly Dictionary<ObjectItem, AssemblyContactPlacement> placements = new Dictionary<ObjectItem, AssemblyContactPlacement>();
        private readonly Dictionary<Collider, Collider> proxyContacts = new Dictionary<Collider, Collider>();
        private readonly List<(Collider Piece, Collider Solid, float Until)> clearances = new List<(Collider, Collider, float)>();
        private static readonly System.Comparison<ObjectGrab> entityOrder = CompareEntities;
        private Collider[] meshBuffer = new Collider[64];
        private bool capturesAccidentals;
        private static double lastMeshSync = double.NegativeInfinity;
        private float nextQuery;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Starts a fresh contact check using this station's colliders.</summary>
        /// <param name="station">Table whose shapes detect ingredients.</param>
        internal void Bind(ObjectAssemblyStation station)
        {
            Reset();
            owner = station;
            detection.Bind(station.Item);
            capturesAccidentals = System.Array.Exists(station.Template.Settings.Ingredients,
                ingredient => ingredient.Kind == AssemblyIngredientKind.Accidental);
        }

        /// <summary>Clears elapsed contact time and releases waiting pieces when the table stops.</summary>
        internal void Reset()
        {
            owner?.Pending.Release();
            contacts.Clear();
            started.Clear();
            removed.Clear();
            candidates.Clear();
            ready.Clear();
            extensions.Clear();
            surfaces.Clear();
            waiting.Clear();
            meshContacts.Clear();
            placements.Clear();
            proxyContacts.Clear();
            RestoreProxyCollisions(0f, true);
            nextQuery = 0f;
        }

        #endregion

        #region Evaluation

        /// <summary>Checks contacts, then starts a recipe or adds a ready ingredient to the current product.</summary>
        /// <param name="station">Station checking its recipe and contact settings.</param>
        /// <param name="time">Current game time from the physics step.</param>
        internal void Tick(ObjectAssemblyStation station, float time)
        {
            // Pause keeps the timer. Locks and reservations clear it.
            if (!station.Available(InteractionChannels.Assembly) || station.Item.IsReserved)
            {
                Reset();
                return;
            }
            if (Time.timeScale <= 0f)
                return;
            RestoreProxyCollisions(time);
            AssemblyStationSettings settings = station.Settings;
            bool regular = settings.Trigger != AssemblyStationTrigger.InputAction && time >= nextQuery;
            if (!capturesAccidentals && !regular)
                return;
            waiting.Clear();
            AssemblyInteractionRegistry.CollectPending(station, waiting);
            ObjectAssemblyProduct product = station.CurrentProduct;
            surfaces.Clear();
            if (product != null)
                product.CollectContactSurfaces(surfaces);
            if (capturesAccidentals && TryCapture(station, product))
                return;
            if (!regular)
                return;
            nextQuery = time + settings.ContactQueryInterval;
            FindContacts(station, settings);
            removed.Clear();
            foreach (ObjectItem item in started.Keys)
                if (item == null || !contacts.Contains(item))
                    removed.Add(item);
            foreach (ObjectItem item in removed)
                started.Remove(item);
            // Each recipe checks its own flags and contact time, including on shared pieces.
            candidates.Clear();
            ready.Clear();
            foreach (ObjectItem item in contacts)
                if (item != null && !AssemblyInteractionRegistry.IsWithdrawn(station, item)
                    && item.TryGetComponent(out ObjectGrab ingredient))
                    candidates.Add(ingredient);
                else
                    started.Remove(item);
            // Keep qualifying pieces in contact order so the same piece wins every time.
            foreach (ObjectGrab ingredient in candidates)
            {
                ObjectItem item = ingredient.Item;
                if (!(station.CurrentProduct == null ? station.CanPreview(ingredient) : station.CanAccept(ingredient, false)))
                {
                    started.Remove(item);
                    continue;
                }
                if (!started.TryGetValue(item, out float began))
                {
                    began = time;
                    started.Add(item, began);
                }
                if (settings.Trigger != AssemblyStationTrigger.IngredientContact || time - began >= settings.ContactDuration)
                {
                    int index = 0;
                    while (index < ready.Count && !Precedes(ingredient, ready[index]))
                        index++;
                    ready.Insert(index, ingredient);
                }
            }
            if (ready.Count == 0)
                return;
            if (station.CurrentProduct != null)
            {
                // Add at most one ingredient per check when a product is already on the table.
                foreach (ObjectGrab ingredient in ready)
                    if (station.Execute(ingredient, false))
                    {
                        started.Remove(ingredient.Item);
                        break;
                    }
                return;
            }
            proposal.Build(station, ready);
            if (proposal.Ingredients.Count == 0)
                return;
            // Start the whole recipe together, or keep these pieces waiting on the magnets.
            if (station.ExecuteSequence(proposal.Ingredients))
                foreach (ObjectGrab ingredient in proposal.Ingredients)
                    started.Remove(ingredient.Item);
            else
                station.Pending.Show(station, proposal.Ingredients);
        }

        /// <summary>Finds ingredients touching the table or pieces already placed on it.</summary>
        /// <param name="station">Station holding the waiting stack or current product.</param>
        /// <param name="settings">Contact tolerance and trigger setting.</param>
        private void FindContacts(ObjectAssemblyStation station, AssemblyStationSettings settings)
        {
            extensions.Clear();
            meshContacts.Clear();
            if (surfaces.Count > 0 || waiting.Count > 0)
                SyncMeshTransforms();
            foreach (ObjectGrab ingredient in waiting)
                if (ingredient.Dock?.ContactSurface == null || !ingredient.Dock.ContactSurface.Collect(station, ref meshBuffer,
                    meshContacts, settings.ContactTolerance, settings.IncludeTriggers))
                    extensions.AddRange(ingredient.Colliders);
            foreach (AssemblyContactSurface surface in surfaces)
                surface.Collect(station, ref meshBuffer, meshContacts, settings.ContactTolerance, settings.IncludeTriggers, includeSolids: false);
            ObjectAssemblyProduct product = station.CurrentProduct;
            // The product's own collider can stop a piece above the station volume and the ingredient meshes.
            if (product?.Pickup?.Colliders != null)
                extensions.AddRange(product.Pickup.Colliders);

            detection.Query(station.Item, settings.ContactTolerance, settings.IncludeTriggers, contacts, extensions);
            contacts.UnionWith(meshContacts);
            station.Pending.Refresh(contacts);
            if (product != null)
                contacts.Remove(product.Item);
            foreach (ObjectGrab ingredient in waiting)
                contacts.Add(ingredient.Item);
        }

        /// <summary>Captures eligible contacts in entity order, using the visible mesh and the participant's solid colliders.</summary>
        /// <param name="station">Station that can commit the captured ingredient.</param>
        /// <param name="product">Current product, or null while ingredients wait for a recipe choice.</param>
        /// <returns>True when at least one piece was captured on this step.</returns>
        private bool TryCapture(ObjectAssemblyStation station, ObjectAssemblyProduct product)
        {
            if (product != null ? surfaces.Count == 0 : waiting.Count == 0)
                return false;
            SyncMeshTransforms();
            meshContacts.Clear();
            placements.Clear();
            proxyContacts.Clear();
            // A small gap accounts for the separation maintained by physics contacts.
            const float tolerance = 0.002f;
            foreach (AssemblyContactSurface surface in surfaces)
                surface.Collect(station, ref meshBuffer, meshContacts, tolerance, false, placements, proxyContacts);
            foreach (ObjectGrab ingredient in waiting)
                ingredient.Dock?.ContactSurface?.Collect(station, ref meshBuffer, meshContacts, tolerance, false, placements, proxyContacts);
            if (product != null)
                AssemblyContactSurface.CollectProductBlockers(station, product, ref meshBuffer, meshContacts, placements, proxyContacts);
            foreach (KeyValuePair<Collider, Collider> pair in proxyContacts)
                if (pair.Key.attachedRigidbody is { isKinematic: false, useGravity: true } body
                    && pair.Key.GetComponentInParent<ObjectItem>() is ObjectItem item
                    && !item.IsCarried && !item.IsReserved && !placements.ContainsKey(item))
                {
                    if (product != null)
                    {
                        foreach (Collider shape in product.Pickup.Colliders)
                            if (shape != null && shape.attachedRigidbody == pair.Value.attachedRigidbody)
                                ClearProxy(pair.Key, shape);
                    }
                    else
                        ClearProxy(pair.Key, pair.Value);
                    body.WakeUp();
                }
            ready.Clear();
            foreach (ObjectItem item in meshContacts)
                if ((product == null || item != product.Item) && !AssemblyInteractionRegistry.IsWithdrawn(station, item)
                    && item.TryGetComponent(out ObjectGrab ingredient) && ingredient.Dock == null
                    && AssemblyIngredientDock.Allows(station, ingredient)
                    && AssemblyIngredientSelection.Matches(station.Template.Settings, ingredient, accidental: true))
                    ready.Add(ingredient);
            ready.Sort(entityOrder);
            bool captured = false;
            for (int index = 0; index < ready.Count; index++)
            {
                ObjectGrab ingredient = ready[index];
                if (ingredient == null)
                    continue;
                bool planning = product == null;
                if (planning)
                    waiting.Add(ingredient);
                if (station.Capture(ingredient, waiting, placements[ingredient.Item]))
                {
                    captured = true;
                    ObjectAssemblyProduct current = station.CurrentProduct;
                    // Stop if an interaction signal removed or replaced the product during capture.
                    if (current == null || !planning && current != product)
                        break;
                    product = current;
                }
                else if (planning)
                    waiting.RemoveAt(waiting.Count - 1);
            }
            return captured;
        }

        /// <summary>Lets a loose piece fall through a coarse solid where no visible surface could be reached.</summary>
        /// <param name="piece">Incoming solid shape that reached only the collision proxy.</param>
        /// <param name="solid">Nearby solid on the same participating body.</param>
        private void ClearProxy(Collider piece, Collider solid)
        {
            if (!ContactDetection.Usable(solid, false) || piece == solid || Physics.GetIgnoreCollision(piece, solid))
                return;
            Bounds bounds = piece.bounds;
            bounds.Expand(Mathf.Max(0.02f, (piece.contactOffset + solid.contactOffset) * 2f));
            if (!bounds.Intersects(solid.bounds))
                return;
            Physics.IgnoreCollision(piece, solid, true);
            clearances.Add((piece, solid, Time.time + 0.3f));
        }

        /// <summary>Restores proxy collisions after the piece clears them or when the station stops.</summary>
        /// <param name="time">Current game time used to expire a clearance.</param>
        /// <param name="reset">Whether every pair must be restored now.</param>
        private void RestoreProxyCollisions(float time, bool reset = false)
        {
            for (int index = clearances.Count - 1; index >= 0; index--)
            {
                (Collider piece, Collider solid, float until) = clearances[index];
                if (piece != null && solid != null)
                {
                    // Give a resting body time to start falling before checking for separation.
                    if (!reset && time < until && (time < until - 0.2f || piece.bounds.Intersects(solid.bounds)))
                        continue;
                    Physics.IgnoreCollision(piece, solid, false);
                }
                clearances.RemoveAt(index);
            }
        }

        /// <summary>Orders simultaneous physical contacts by their stable entity IDs.</summary>
        /// <param name="first">First eligible contact.</param>
        /// <param name="second">Second eligible contact.</param>
        /// <returns>Comparison of the entity IDs.</returns>
        private static int CompareEntities(ObjectGrab first, ObjectGrab second) =>
            EntityId.ToULong(first.GetEntityId()).CompareTo(EntityId.ToULong(second.GetEntityId()));

        /// <summary>Updates broad-phase collider bounds once per physics step before querying the visible meshes.</summary>
        private static void SyncMeshTransforms()
        {
            if (Time.fixedTimeAsDouble == lastMeshSync)
                return;
            lastMeshSync = Time.fixedTimeAsDouble;
            Physics.SyncTransforms();
        }

        /// <summary>Orders ready pieces by contact time and then by entity ID.</summary>
        /// <param name="candidate">Piece to insert into the ready list.</param>
        /// <param name="selected">Piece at the position being tested.</param>
        /// <returns>True if the candidate should come first.</returns>
        private bool Precedes(ObjectGrab candidate, ObjectGrab selected)
        {
            return selected == null || started[candidate.Item] < started[selected.Item]
                || started[candidate.Item] == started[selected.Item]
                    && EntityId.ToULong(candidate.GetEntityId()) < EntityId.ToULong(selected.GetEntityId());
        }

        #endregion

        #endregion
    }
}
