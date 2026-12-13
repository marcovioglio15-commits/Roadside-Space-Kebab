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
            if (Time.timeScale <= 0f || time < nextQuery)
                return;
            AssemblyStationSettings settings = station.Settings;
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
            candidates.Clear();
            AssemblyInteractionRegistry.CollectPending(station, candidates);

            // Test originals for waiting pieces and the product's carry shapes after assembly.
            foreach (ObjectGrab ingredient in candidates)
                extensions.AddRange(ingredient.Colliders);
            ObjectAssemblyProduct product = station.CurrentProduct;
            if (product != null && product.Pickup?.Colliders != null)
                extensions.AddRange(product.Pickup.Colliders);

            detection.Query(station.Item, settings.ContactTolerance, settings.IncludeTriggers, contacts, extensions);
            station.Pending.Refresh(contacts);
            if (product != null)
                contacts.Remove(product.Item);
            foreach (ObjectGrab ingredient in candidates)
                contacts.Add(ingredient.Item);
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
