using System;
using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Prices consumed items and pays the collector's earnings when its release conditions are met.</summary>
    internal sealed class ContactPriceRun
    {
        #region State

        private ContactPriceSettings settings;
        private ObjectInteraction[] sources = Array.Empty<ObjectInteraction>();
        private bool[] completed = Array.Empty<bool>();
        private decimal pending;
        private decimal receipt;
        private decimal basePrice;
        private int remaining;
        private bool collecting;
        private bool released;
        private int generation = -1;
        private bool closed;
        private bool inReceipt;
        private Transform emitter;
        private ObjectContactModifier collector;
        private Vector3 position;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Loads the collection settings and follows the selected completion sources.</summary>
        /// <param name="configuration">Checked collection settings.</param>
        /// <param name="owner">Modifier that owns the completion sources and receives payout notifications.</param>
        /// <param name="newSpawn">Whether this is a new visit that needs fresh earnings and completion state.</param>
        internal void Configure(ContactPriceSettings configuration, ObjectContactModifier owner, bool newSpawn)
        {
            // End old state on a new spawn. A new Play session already has a fresh total.
            ObjectInteraction.Signaled -= Observe;
            if (generation != CollectedPrice.Generation)
            {
                generation = CollectedPrice.Generation;
                pending = receipt = 0m;
                inReceipt = false;
                newSpawn = true;
            }
            if (newSpawn)
            {
                EndLifetime();
                sources = Array.Empty<ObjectInteraction>();
                released = closed = collecting = inReceipt = false;
                receipt = basePrice = 0m;
                remaining = 0;
            }
            settings = configuration;
            collector = owner;
            emitter = owner.transform;
            position = emitter.position;
            if (closed || settings is not { CollectPrice: true, DeferDisplay: true })
                return;
            if (sources.Length != settings.CompletionSources.Length)
            {
                sources = new ObjectInteraction[settings.CompletionSources.Length];
                completed = new bool[sources.Length];
            }
            // Keep progress for unchanged sources when the same object is enabled again.
            for (int index = 0; index < sources.Length; index++)
            {
                ObjectInteraction source = settings.CompletionSources[index].Resolve(owner.gameObject);
                if (sources[index] != source)
                    completed[index] = false;
                sources[index] = source;
            }
            ObjectInteraction.Signaled += Observe;
        }

        /// <summary>Ends the visit and settles pending earnings once the current receipt finishes.</summary>
        internal void EndLifetime()
        {
            // Leave the completion listener attached until any receipt already in progress finishes.
            closed = true;
            if (!inReceipt)
            {
                ObjectInteraction.Signaled -= Observe;
                Settle();
            }
        }

        #endregion

        #region Receipts

        /// <summary>Starts a receipt and reads the recipe price before consuming the item.</summary>
        /// <param name="victim">Item about to be consumed.</param>
        /// <param name="units">Portions proposed for this consumption.</param>
        internal void Begin(ObjectItem victim, int units)
        {
            // Record the proposed charge here. Commit adds earnings after the result is known.
            receipt = basePrice = 0m;
            inReceipt = true;
            remaining = units;
            collecting = settings is { CollectPrice: true } && units > 0 && victim != null;
            if (!collecting)
                return;
            if (victim.TryGetComponent(out ObjectAssemblyProduct product)
                && product.Settings is { PriceEnabled: true } recipe && CollectedPrice.Valid(recipe.Price))
                basePrice = CollectedPrice.Amount(recipe.Price);
            receipt = basePrice * units;
        }

        /// <summary>Keeps the receipt for a confirmed consumption or clears the amount if nothing was consumed.</summary>
        /// <param name="victim">Confirmed consumed item, or null when no item was consumed.</param>
        /// <param name="units">Successfully consumed units; zero cancels the proposed price.</param>
        internal void Confirm(ObjectItem victim, int units)
        {
            // Allow non-consuming completions to release a pending balance after their callbacks finish.
            if (!inReceipt)
                Begin(victim, units);
            if (units <= 0)
            {
                receipt = 0m;
                collecting = false;
                remaining = 0;
            }
        }

        /// <summary>Applies an order's price to one portion that filled its ticket.</summary>
        /// <param name="order">Catalog entry chosen by ticket fulfilment.</param>
        internal void Override(OrderEntry order)
        {
            // A matched ticket uses one portion even when it keeps the recipe price.
            if (!collecting || remaining <= 0)
                return;
            remaining--;
            if (order.OverridePrice && CollectedPrice.Valid(order.Price))
                receipt += CollectedPrice.Amount(order.Price) - basePrice;
        }

        /// <summary>Adds the final receipt after order listeners have applied their price overrides.</summary>
        internal void Commit()
        {
            if (emitter != null)
                position = emitter.position;
            // Clear the active receipt before any payout can notify other interactions.
            decimal amount = receipt;
            receipt = 0m;
            collecting = false;
            inReceipt = false;
            // Ignore collectors from a previous Play session.
            if (generation != CollectedPrice.Generation)
            {
                pending = 0m;
                return;
            }
            if (amount > 0m)
            {
                CollectedPrice.Collect(amount);
                pending += amount;
            }
            // If this receipt completed the release condition, publish it with the earlier balance.
            if (closed)
            {
                ObjectInteraction.Signaled -= Observe;
                Settle();
            }
            else if (pending > 0m && (settings is not { DeferDisplay: true } || released))
                Flush();
        }

        #endregion

        #region Payout

        /// <summary>Tracks the chosen completions and pays this collector when its Any or All rule passes.</summary>
        /// <param name="source">Exact local interaction publishing the event.</param>
        /// <param name="moment">Signal reported by the interaction.</param>
        private void Observe(ObjectInteraction source, InteractionMoment moment)
        {
            // Treat a completed release as final for this visit.
            if (closed && !inReceipt || released)
                return;
            bool matched = false;
            for (int index = 0; index < sources.Length; index++)
                if (sources[index] == source && settings.CompletionSources[index].Step.Matches(source, moment))
                {
                    completed[index] = true;
                    matched = true;
                }
            released = matched && (settings.CompletionMode == PriceCompletionMode.Any || Array.TrueForAll(completed, value => value));
            if (released && !inReceipt)
                Flush();
        }

        /// <summary>Pays the pending balance in one update.</summary>
        private void Flush()
        {
            // Clear pending first so a payout callback cannot pay the same balance again.
            decimal amount = pending;
            pending = 0m;
            Publish(amount);
        }

        /// <summary>Pays or discards the remaining balance when the visit ends.</summary>
        private void Settle()
        {
            // Empty the balance before any callback can end this visit again.
            decimal amount = pending;
            pending = 0m;
            if (amount <= 0m || generation != CollectedPrice.Generation)
                return;
            if (!released && settings is { DeferDisplay: true, OnDespawn: PendingPriceOnDespawn.Discard })
                CollectedPrice.Discard(amount);
            else
                Publish(amount);
        }

        /// <summary>Updates the HUD and plays the optional cash cue for a positive payout.</summary>
        /// <param name="amount">Amount to add to the visible total.</param>
        private void Publish(decimal amount)
        {
            if (amount <= 0m)
                return;
            CollectedPrice.Publish(amount);
            if (collector != null)
                collector.NotifyPriceCollected();
            if (settings.Sound)
                StudioAudio.PlayAt("sfx_cashcollect", emitter != null ? emitter.position : position);
        }

        #endregion

        #endregion
    }
}
