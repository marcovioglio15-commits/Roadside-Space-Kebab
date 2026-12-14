using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps the active dialogue block, page and trigger history for one object.</summary>
    internal sealed class DialogueSession
    {
        #region Types

        /// <summary>Stores the source block and page to restart when an interruption ends.</summary>
        internal readonly struct PageProgress
        {
            internal readonly DialogueNode Block;
            private readonly DialogueRow row;
            private readonly DialogueTriggerPreset activation;
            private readonly string activationId;
            private readonly int page;
            private readonly bool waitForReturnTrigger;
            private readonly bool projectileStarted;
            private readonly bool ignoreExitRange;

            /// <summary>Captures the part of the conversation replaced by an interruption.</summary>
            /// <param name="session">Current source block and its page, if open.</param>
            internal PageProgress(DialogueSession session)
            {
                Block = session.Block;
                row = session.Row;
                activation = session.ActivationTrigger;
                activationId = session.ActivationId;
                page = session.Page;
                waitForReturnTrigger = session.WaitForReturnTrigger;
                projectileStarted = session.ProjectileStarted;
                ignoreExitRange = session.IgnoreExitRange;
            }

            /// <summary>Restores the same page at the beginning while keeping the trigger history.</summary>
            /// <param name="session">Session completing an interruption.</param>
            internal void Restore(DialogueSession session)
            {
                session.Block = Block;
                session.Row = row;
                session.ActivationTrigger = activation;
                session.ActivationId = activationId;
                session.Page = page;
                session.PageTime = 0f;
                session.WaitForReturnTrigger = waitForReturnTrigger;
                session.ProjectileStarted = projectileStarted;
                session.IgnoreExitRange = ignoreExitRange;
                session.EnterInterruptions = session.ArrivalInterruptions = false;
            }
        }

        #endregion

        #region State

        private readonly Dictionary<string, DialogueNode> nodes = new Dictionary<string, DialogueNode>();
        private readonly Dictionary<string, int> cursors = new Dictionary<string, int>();
        internal readonly HashSet<string> ProximityUsed = new HashSet<string>();
        internal readonly DialogueInterruptionRun Interruptions = new DialogueInterruptionRun();
        internal readonly DialogueTree Tree;
        internal DialogueNode Block;
        internal DialogueRow Row;
        internal DialogueNode Route;
        internal DialogueRow RouteRow;
        internal DialogueTriggerPreset ActivationTrigger;
        internal string ActivationId;
        internal int Page;
        internal float PageTime;
        internal bool WaitForReturnTrigger;
        internal bool EnterInterruptions;
        internal bool ArrivalInterruptions;
        internal bool ProjectileStarted;
        internal bool IgnoreExitRange;
        private int consumptionRevision;
        private int sauceRevision;
        private int contactRevision;
        private int ejectionRevision;
        private int completedOrderRevision = -1;
        internal bool Started;

        #endregion

        #region Properties

        /// <summary>Whether the conversation reached its End block.</summary>
        internal bool Completed => Block.End;
        /// <summary>Block to check for the next request. A finished tree can start over.</summary>
        internal DialogueNode RequestBlock => Route ?? (Completed ? nodes[Tree.Start] : Block);
        /// <summary>Page to show from the selected row.</summary>
        internal DialogueLine Line => Row?.Entry.Lines[Page];

        #endregion

        #region Methods

        #region Progress

        /// <summary>Indexes the selected tree and notes which events already happened at setup.</summary>
        /// <param name="tree">Validated sheet selected for this spawn.</param>
        /// <param name="item">Item that records deliveries, sauce hits and self launches.</param>
        /// <param name="contact">Optional contact rule that records attempts blocked by its release gate.</param>
        internal DialogueSession(DialogueTree tree, ObjectItem item, ObjectContactModifier contact)
        {
            Tree = tree;
            foreach (DialogueNode node in tree.Nodes)
                nodes.Add(node.Id, node);
            Block = nodes[tree.Start];
            EnterInterruptions = true;
            consumptionRevision = item.ConsumptionRevision;
            sauceRevision = item.SauceRevision;
            ejectionRevision = item.EjectionRevision;
            contactRevision = contact != null ? contact.ContactRevision : -1;
        }

        /// <summary>Checks for a new event of the kind this row needs.</summary>
        /// <param name="filter">Consumption condition on the candidate entry or route.</param>
        /// <param name="item">Item that records deliveries and sauce hits.</param>
        /// <param name="contact">Optional contact rule that records blocked attempts.</param>
        /// <param name="orders">Optional Available Orders card.</param>
        /// <param name="replay">True when coming back into range allows this condition to replay.</param>
        /// <returns>True if the event is new or this condition can replay.</returns>
        internal bool HasConsumption(DialogueConsumptionFilter filter, ObjectItem item, ObjectContactModifier contact,
            ObjectAvailableOrders orders, bool replay)
        {
            // A delivery response can use the last receipt before the all-orders response uses it.
            if (filter.AwaitsContact)
                return contact != null && contactRevision != contact.ContactRevision;
            if (filter.UsesOrderCompletion && orders != null)
                return completedOrderRevision != orders.Revision || replay;
            return consumptionRevision != item.ConsumptionRevision || filter.UsesFlagReceipts(orders) && sauceRevision != item.SauceRevision || replay;
        }

        /// <summary>Checks for a self-launch the graph has yet to use.</summary>
        /// <param name="item">Owner reporting successful self-launches.</param>
        /// <returns>True when a new physical launch is pending.</returns>
        internal bool HasEjection(ObjectItem item)
        {
            return ejectionRevision != item.EjectionRevision;
        }

        /// <summary>Marks the route and selected row's events as handled.</summary>
        /// <param name="item">Item that recorded the events.</param>
        /// <param name="contact">Optional contact rule that recorded blocked attempts.</param>
        /// <param name="orders">Optional Available Orders card.</param>
        /// <param name="resumeTrigger">Fresh event used to resume a saved page when required.</param>
        internal void AcceptEvents(ObjectItem item, ObjectContactModifier contact, ObjectAvailableOrders orders, DialogueTriggerPreset resumeTrigger = null)
        {
            if (resumeTrigger != null)
            {
                AcceptTrigger(resumeTrigger, item, contact, orders);
                if (resumeTrigger.Type == DialogueTrigger.Proximity)
                    ProximityUsed.Add(Row.Id);
                return;
            }
            // The route and the text it opens may use different triggers.
            AcceptTrigger(ActivationTrigger, item, contact, orders);
            if (Row.Trigger != ActivationTrigger)
                AcceptTrigger(Row.Trigger, item, contact, orders);
        }

        /// <summary>Marks one trigger's event as handled so it does not open the same row again.</summary>
        /// <param name="trigger">Activation route or selected text row.</param>
        /// <param name="item">Item that recorded the events.</param>
        /// <param name="contact">Optional contact rule that recorded blocked attempts.</param>
        /// <param name="orders">Optional Available Orders card.</param>
        private void AcceptTrigger(DialogueTriggerPreset trigger, ObjectItem item, ObjectContactModifier contact, ObjectAvailableOrders orders)
        {
            // A launch uses its own version. Leave delivery and sauce events pending for later rows.
            switch (trigger.Type)
            {
                case DialogueTrigger.Ejection:
                    ejectionRevision = item.EjectionRevision;
                    return;
                case DialogueTrigger.Consumption:
                    break;
                default:
                    return;
            }
            DialogueConsumptionFilter filter = trigger.Consumption;
            if (filter.AwaitsContact)
                contactRevision = contact != null ? contact.ContactRevision : -1;
            else
            {
                consumptionRevision = item.ConsumptionRevision;
                if (filter.UsesFlagReceipts(orders))
                    sauceRevision = item.SauceRevision;
                if (filter.UsesOrderCompletion && orders != null)
                    completedOrderRevision = orders.Revision;
            }
        }

        /// <summary>Lets a restarted conversation check the recorded deliveries again.</summary>
        internal void ResetConsumption()
        {
            // Resuming an interrupted page keeps the existing event history.
            consumptionRevision = sauceRevision = contactRevision = completedOrderRevision = -1;
        }

        /// <summary>Picks a matching row. The sequence advances only when the row opens.</summary>
        /// <param name="eligible">Matching row indices in the request block.</param>
        /// <param name="target">Interruption block that can replace the request block.</param>
        /// <returns>Selected row index, or minus one when none match.</returns>
        internal int Choose(List<int> eligible, DialogueNode target = null)
        {
            if (eligible.Count == 0)
                return -1;
            DialogueNode block = target ?? RequestBlock;
            switch (block.Selection)
            {
                case DialogueSelection.Random:
                    return eligible[Random.Range(0, eligible.Count)];
                case DialogueSelection.WeightedRandom:
                    double total = 0d;
                    foreach (int index in eligible)
                        total += block.Entries[index].Weight;
                    double draw = Random.value * total;
                    foreach (int index in eligible)
                    {
                        draw -= block.Entries[index].Weight;
                        if (draw < 0d)
                            return index;
                    }
                    return eligible[eligible.Count - 1];
                case DialogueSelection.Sequence:
                    cursors.TryGetValue(block.Id, out int next);
                    for (int offset = 0; offset < block.Entries.Length; offset++)
                    {
                        int candidate = (next + offset) % block.Entries.Length;
                        if (eligible.Contains(candidate))
                            return candidate;
                    }
                    return -1;
                default:
                    return eligible[0];
            }
        }

        /// <summary>Opens the row at page one and remembers where to start the next sequence search.</summary>
        /// <param name="index">Selected row in the request block.</param>
        /// <param name="target">Interruption that will replace the active block, when present.</param>
        internal void Begin(int index, DialogueNode target = null)
        {
            DialogueNode request = target ?? RequestBlock;
            DialogueRow activation = target == null ? RouteRow ?? request.Entries[index] : target.Entries[index];
            if (Completed)
                Restart(true);
            EnterInterruptions |= request != Block || !Started;
            ArrivalInterruptions &= target == null && request == Block;
            Block = request;
            Row = Block.Entries[index];
            ActivationTrigger = activation.Trigger;
            ActivationId = activation.Id;
            Route = null;
            RouteRow = null;
            Page = 0;
            PageTime = 0f;
            WaitForReturnTrigger = false;
            cursors[Block.Id] = (index + 1) % Block.Entries.Length;
        }

        /// <summary>Advances the page and resets its display time.</summary>
        /// <returns>True if the row has no more pages.</returns>
        internal bool Advance()
        {
            PageTime = 0f;
            return Row != null && ++Page >= Row.Entry.Lines.Length;
        }

        /// <summary>Follows the completed row or returns from an interruption.</summary>
        /// <returns>True if the return block should open on the same advance press.</returns>
        internal bool Follow()
        {
            bool interruption = Block.Type == DialogueBlockType.Interruption;
            bool immediate = interruption && Row.OpenReturnImmediately;
            DialogueNode destination = string.IsNullOrEmpty(Row.Next) ? null : nodes[Row.Next];
            if (interruption && Interruptions.Resume(this, destination))
            {
                // A waiting block resumes waiting. Only a saved page can reopen without a trigger.
                WaitForReturnTrigger |= !immediate && Row != null;
                return Row != null && !WaitForReturnTrigger;
            }
            Block = destination ?? nodes[Tree.Start];
            if (interruption)
                Interruptions.Redirect(Block);
            ClearPage();
            EnterInterruptions = true;
            return immediate && !Block.End && Block.Type != DialogueBlockType.Routing;
        }

        /// <summary>Returns to Start and keeps each block's place in its row sequence.</summary>
        /// <param name="newRequest">Whether a completed tree is starting a separate request.</param>
        internal void Restart(bool newRequest)
        {
            Block = nodes[Tree.Start];
            Route = null;
            RouteRow = null;
            ClearPage();
            EnterInterruptions = true;
            ProximityUsed.Clear();
            Interruptions.Clear();
            if (newRequest)
                Started = false;
        }

        /// <summary>Clears the current row when moving to a new block.</summary>
        private void ClearPage()
        {
            ActivationTrigger = null;
            ActivationId = string.Empty;
            Row = null;
            Page = 0;
            PageTime = 0f;
            WaitForReturnTrigger = ArrivalInterruptions = ProjectileStarted = IgnoreExitRange = false;
        }

        /// <summary>Looks up the block for a branch destination that passed validation.</summary>
        /// <param name="id">Destination block ID from the dialogue sheet.</param>
        /// <returns>Block with that ID.</returns>
        internal DialogueNode Find(string id)
        {
            return nodes[id];
        }

        #endregion

        #endregion
    }
}
