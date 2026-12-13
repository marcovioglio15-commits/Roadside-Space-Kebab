using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Picks a customer's orders, queues them on the board and checks each delivery.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Available Orders")]
    public sealed class ObjectAvailableOrders : ObjectExtendedInteraction
    {
        #region Fields

        [Header("Order Requests")]
        [Tooltip("Choose the catalog, board and reveal condition for this customer's orders.")]
        [SerializeField]
        private OrderSettings settings = new OrderSettings();
        private readonly OrderTimerSession timer = new OrderTimerSession();
        private OrderTicket[] tickets = Array.Empty<OrderTicket>();
        private bool registered;
        private bool ready;
        private bool presentationHeld;
        private bool drawn;
        private bool presentationCompleted;
        private bool orderSoundPlayed;
        private ObjectContactModifier contact;
        private int generation = -1;
        private int consumptionRevision = -1;
        private bool consumedPendingOrder;

        #endregion
        #region Properties

        /// <summary>Settings for choosing and showing orders.</summary>
        public OrderSettings Settings => settings;
        /// <summary>Spawn number for this prefab during the current Play session. Starts at one.</summary>
        public int SpawnIndex { get; private set; }
        /// <summary>Catalog picked for this spawn after applying any spawn-number override.</summary>
        public OrderCatalog ActiveCatalog { get; private set; }
        /// <summary>Tells dialogue when a draw, delivery or removal changes the tickets.</summary>
        public int Revision { get; private set; }
        /// <summary>True if the latest delivery had units that fit no open ticket.</summary>
        public bool UnexpectedConsumption { get; private set; }
        /// <summary>True if the customer drew tickets and every one was filled.</summary>
        public bool AllCompleted { get; private set; }
        /// <summary>Identifies the Available Orders card in the interaction stack.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.AvailableOrders;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Starts order setup when the customer becomes active outside staging.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Initialize();
        }

        /// <summary>Listens for the board and delivery signals, then draws and reveals orders when ready.</summary>
        internal void Initialize()
        {
            // Clear tickets from a previous Play session when the scene stays loaded.
            if (generation != OrderQueue.Generation)
            {
                Release();
                presentationHeld = false;
                generation = OrderQueue.Generation;
            }
            // Reconnect once even if both startup and OnEnable run.
            ObjectInteraction.Signaled -= Observe;
            ObjectInteraction.Signaled += Observe;
            OrderQueue.BoardAvailable -= Draw;
            OrderQueue.BoardAvailable += Draw;
            if (registered)
                return;
            PrepareSpawn(ObjectSpawnHistory.Source, ObjectSpawnHistory.Occurrence);
            if (!presentationHeld)
            {
                ready = TryValidate(out string warning);
                if (!ready)
                    Debug.LogWarning(warning, this);
            }
            contact = GetComponent<ObjectContactModifier>();
            Draw();
            Publish();
        }

        /// <summary>Retries the reveal after a lock or another temporary restriction clears.</summary>
        private void Update()
        {
            if (!registered && ready)
                Publish();
        }

        /// <summary>Lets the first visible ticket start the customer's timer.</summary>
        internal void NotifyDisplayed()
        {
            timer.Begin(this);
        }

        /// <summary>Lets one ticket play the customer's order sound.</summary>
        /// <returns>True on the first request from any of this customer's tickets.</returns>
        internal bool TryAnnounceOrder()
        {
            if (orderSoundPlayed)
                return false;
            orderSoundPlayed = true;
            return true;
        }

        /// <summary>Queues the drawn tickets once the reveal condition and availability allow it.</summary>
        private void Publish()
        {
            // Walk paths can keep the board available while suspending the other cards.
            if (registered || !ready || settings.WaitForCompletion && !presentationCompleted
                || !presentationHeld && !Available(InteractionChannels.Passive))
                return;
            if (!drawn || tickets.Length == 0)
                return;
            registered = true;
            foreach (OrderTicket ticket in tickets)
                OrderQueue.Add(ticket);
            Signal(InteractionMoment.Started);
        }

        /// <summary>Draws the ticket list once the chosen board reports its slot count.</summary>
        private void Draw()
        {
            if (drawn || !ready || !OrderQueue.TryCapacity(settings.Board, out int capacity))
                return;
            tickets = OrderDraw.Select(this, capacity);
            drawn = true;
            OrderQueue.BoardAvailable -= Draw;
            Revision++;
            Publish();
        }

        /// <summary>Picks the spawn's catalog before the customer can draw tickets.</summary>
        /// <param name="source">Source prefab, or null for a scene object enabled directly.</param>
        /// <param name="occurrence">Spawn number already reserved, or zero to choose it here.</param>
        internal void PrepareSpawn(GameObject source, int occurrence)
        {
            if (generation != OrderQueue.Generation)
            {
                Release();
                generation = OrderQueue.Generation;
            }
            if (SpawnIndex > 0)
                return;
            ObjectItem item = GetComponent<ObjectItem>();
            item.PrepareSpawn(source, occurrence);
            SpawnIndex = item.Spawn.Index;
            ActiveCatalog = settings?.ResolveCatalog(SpawnIndex);
        }

        /// <summary>Keeps board state when Day Flow suspends this customer's other interactions.</summary>
        /// <param name="hold">True to keep the orders through Walk In or Walk Out.</param>
        internal void HoldPresentation(bool hold)
        {
            // Walk In can suspend the visitor before OnEnable has set up the orders.
            if (hold && generation != OrderQueue.Generation)
            {
                Release();
                generation = OrderQueue.Generation;
                ready = false;
            }
            if (hold && !ready)
                ready = TryValidate(out _);
            presentationHeld = hold;
        }

        /// <summary>Releases the board when the customer is disabled outside a visit path.</summary>
        private void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            if (!presentationHeld)
                Release();
        }

        /// <summary>Removes orders when the customer is destroyed, even during a path.</summary>
        private void OnDestroy()
        {
            Release();
        }

        /// <summary>Clears the customer's board, timer, spawn and delivery state.</summary>
        private void Release()
        {
            timer.Release();
            ObjectInteraction.Signaled -= Observe;
            OrderQueue.BoardAvailable -= Draw;
            if (registered)
                OrderQueue.Remove(this);
            registered = false;
            drawn = false;
            presentationCompleted = false;
            orderSoundPlayed = false;
            UnexpectedConsumption = false;
            AllCompleted = false;
            consumptionRevision = -1;
            consumedPendingOrder = false;
            Revision++;
            tickets = Array.Empty<OrderTicket>();
            SpawnIndex = 0;
            ActiveCatalog = null;
        }

        #endregion
        #region Completion

        /// <summary>Handles the board reveal signal or matches a delivery receipt to open tickets.</summary>
        /// <param name="source">Card that published the signal.</param>
        /// <param name="moment">Type of signal published by the card.</param>
        private void Observe(ObjectInteraction source, InteractionMoment moment)
        {
            if (!ready || source == null)
                return;
            // Remember the reveal condition if the board has yet to load.
            if (settings.WaitForCompletion && source == settings.CompletionSource && settings.CompletionStep.Matches(source, moment))
            {
                presentationCompleted = true;
                Publish();
            }
            // One consumed unit can fill one open ticket.
            if (!drawn || source != contact || moment != InteractionMoment.Completed || contact.ConsumedUnits <= 0)
                return;
            bool changed = false;
            bool complete = true;
            int remaining = contact.ConsumedUnits;
            // Match combos with more recipe requirements before variants or base orders.
            int specificity = 0;
            foreach (OrderTicket ticket in tickets)
                specificity = Mathf.Max(specificity, ticket.Candidate.Specificity);
            for (int pass = specificity; pass >= 0 && remaining > 0; pass--)
                foreach (OrderTicket ticket in tickets)
                {
                    if (remaining <= 0)
                        break;
                    if (ticket.Completed || ticket.Candidate.Specificity != pass || !contact.ConsumedMatches(ticket.Candidate))
                        continue;
                    ticket.Completed = true;
                    ticket.Incorrect = false;
                    contact.OverrideConsumedPrice(ticket.Candidate.Entry);
                    changed = true;
                    remaining--;
                }
            foreach (OrderTicket ticket in tickets)
                complete &= ticket.Completed;
            UnexpectedConsumption = remaining > 0;
            AllCompleted = tickets.Length > 0 && complete;
            // Stop the clock when the order set is complete or the receipt has extra units.
            if (UnexpectedConsumption || changed && complete)
                timer.Complete();
            // Keep the result with this receipt so dialogue can check it later.
            consumedPendingOrder = changed;
            consumptionRevision = Item.ConsumptionRevision;
            Revision++;
            if (changed && complete)
                Signal(InteractionMoment.Completed);

            // Mark wrong deliveries before refreshing each ticket's feedback.
            if (UnexpectedConsumption)
                MarkIncorrectDelivery(contact);
            foreach (OrderTicket ticket in tickets)
                if (ticket.Board != null)
                    ticket.Board.RefreshFeedback(ticket);
        }

        /// <summary>Marks a wrong delivery on the closest matching open ticket.</summary>
        /// <param name="contact">Consuming interaction with the delivery receipt.</param>
        private void MarkIncorrectDelivery(ObjectContactModifier contact)
        {
            OrderTicket closest = null;
            int mostShared = 0;
            bool closestHasIdentity = false;
            foreach (OrderTicket ticket in tickets)
            {
                if (ticket.Completed)
                    continue;
                bool sameDish = contact.ConsumedMatches(ticket.Entry.Flags, ticket.Entry.RequireAllFlags);
                if (closestHasIdentity && !sameDish)
                    continue;
                // Prefer a matching dish, then more shared ingredients. Earlier tickets win ties.
                int shared = contact.ConsumedIngredientOverlap(ticket.Candidate);
                if (sameDish == closestHasIdentity && shared <= mostShared)
                    continue;
                mostShared = shared;
                closestHasIdentity = sameDish;
                closest = ticket;
            }
            // Clear previous marks from other open tickets unless the whole board should be marked.
            bool markAll = closest == null && settings.MarkAllWithoutIngredientMatch;
            foreach (OrderTicket ticket in tickets)
                if (!ticket.Completed)
                    ticket.Incorrect = markAll || ticket == closest;
        }

        /// <summary>Gives dialogue the order match result for the latest receipt.</summary>
        /// <param name="pending">True if the receipt filled at least one ticket that was open.</param>
        /// <returns>True if the result still belongs to the current receipt.</returns>
        internal bool TryLatestDelivery(out bool pending)
        {
            pending = consumedPendingOrder;
            return drawn && Item != null && Item.HasConsumption && consumptionRevision == Item.ConsumptionRevision;
        }

        /// <summary>Reports whether a named order was drawn and whether all matching tickets are filled.</summary>
        /// <param name="order">Exact catalog name selected by a dialogue filter.</param>
        /// <param name="completed">True if every ticket with this name is filled.</param>
        /// <returns>True if the customer drew this order at least once.</returns>
        public bool TryProgress(string order, out bool completed)
        {
            bool active = false;
            completed = true;
            foreach (OrderTicket ticket in tickets)
                if (ticket.Name == order)
                {
                    active = true;
                    completed &= ticket.Completed;
                }
            return active;
        }

        /// <summary>Checks the catalog, board ID and delivery card before drawing.</summary>
        /// <param name="warning">First missing delivery card or invalid order setting.</param>
        /// <returns>True if the order settings can be used once the board appears.</returns>
        public override bool TryValidate(out string warning)
        {
            warning = "Order settings are missing.";
            return settings != null && settings.TryValidate(gameObject, out warning);
        }

        #endregion
        #endregion
    }
}
