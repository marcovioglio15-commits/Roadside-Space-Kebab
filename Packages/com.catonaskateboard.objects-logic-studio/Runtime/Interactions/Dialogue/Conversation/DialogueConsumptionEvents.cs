using System.Collections.Generic;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Caches which consumption triggers match the latest receipts, contacts and orders.</summary>
    internal sealed class DialogueConsumptionEvents
    {
        #region State

        private readonly HashSet<DialogueTriggerPreset> matches = new HashSet<DialogueTriggerPreset>();
        private int receiptRevision = -1;
        private int sauceRevision = -1;
        private int contactRevision = -1;
        private int orderRevision = -1;

        #endregion

        #region Methods

        #region Matching

        /// <summary>Forces a refresh after a settings change or after returning from storage.</summary>
        internal void Reset()
        {
            receiptRevision = sauceRevision = contactRevision = orderRevision = -1;
        }

        /// <summary>Checks whether the trigger matches the current receipt or contact state.</summary>
        /// <param name="trigger">Consumption trigger to check.</param>
        /// <returns>True when the current state satisfies the trigger's filter.</returns>
        internal bool Contains(DialogueTriggerPreset trigger) => matches.Contains(trigger);

        /// <summary>Updates the matching triggers when their source state changes.</summary>
        /// <param name="tree">Active tree that may use consumption triggers.</param>
        /// <param name="item">Item that records receipts and sauce hits.</param>
        /// <param name="contact">Optional contact rule that records rejected attempts.</param>
        /// <param name="orders">Optional Available Orders card used by receipt filters.</param>
        internal void Refresh(DialogueTree tree, ObjectItem item, ObjectContactModifier contact, ObjectAvailableOrders orders)
        {
            if (receiptRevision == item.ConsumptionRevision && sauceRevision == item.SauceRevision
                && contactRevision == (contact != null ? contact.ContactRevision : -1)
                && orderRevision == (orders != null ? orders.Revision : -1))
                return;
            receiptRevision = item.ConsumptionRevision;
            sauceRevision = item.SauceRevision;
            contactRevision = contact != null ? contact.ContactRevision : -1;
            orderRevision = orders != null ? orders.Revision : -1;
            matches.Clear();
            foreach (DialogueNode block in tree.Nodes)
            {
                if (block.End)
                    continue;
                foreach (DialogueRow row in block.Entries)
                    if (row.Trigger.Type == DialogueTrigger.Consumption)
                    {
                        DialogueConsumptionFilter filter = row.Trigger.Consumption;
                        bool received = filter.AwaitsContact ? contact != null && contact.AwaitingContact
                            : filter.UsesFlagReceipts(orders) ? item.HasDialogueConsumption : item.HasConsumption;
                        if (received && filter.Matches(item, orders))
                            matches.Add(row.Trigger);
                    }
            }
        }

        #endregion

        #endregion
    }
}
