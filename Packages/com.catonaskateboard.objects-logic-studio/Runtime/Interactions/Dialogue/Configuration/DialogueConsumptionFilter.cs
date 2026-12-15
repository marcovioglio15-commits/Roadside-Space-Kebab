using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses which delivery or order state can start a dialogue line.</summary>
    public enum DialogueOrderResult { Completed, UnexpectedDelivery, NotPendingOrder, PendingOrder, AwaitingOrders }

    /// <summary>Counts deliveries or sauce that match one Project Flags group.</summary>
    [Serializable]
    public sealed class DialogueConsumedGroup
    {
        #region Fields

        [Header("Group and Quantity")]
        [Tooltip("Count a receipt if any of its flags belongs to this group.")]
        public string Group = string.Empty;
        [Tooltip("Units required. A new sauce applied directly counts as one.")]
        [Range(1, 128)]
        public int Count = 1;

        #endregion
    }

    /// <summary>Lets a dialogue check deliveries, sauce, or the customer's orders.</summary>
    [Serializable]
    public sealed class DialogueConsumptionFilter
    {
        #region Fields

        [Header("Consumption Filter")]
        [Tooltip("Check this condition before the dialogue can start.")]
        public bool Enabled;
        [Tooltip("Count units from deliveries and sauce that match these flags. Each receipt counts once per row.")]
        public ItemFlagRequirement[] RequiredFlags = Array.Empty<ItemFlagRequirement>();
        [Tooltip("Count deliveries and sauce by the flags' current groups.")]
        public DialogueConsumedGroup[] RequiredGroups = Array.Empty<DialogueConsumedGroup>();
        [Tooltip("Orders checked by Unexpected Delivery. It checks only orders drawn for this customer.")]
        public string[] Orders = Array.Empty<string>();
        [Tooltip("Require all selected rows or orders. Turn off to accept any one.")]
        public bool RequireAll = true;
        [Tooltip("Choose the result that starts this line. Completed checks all drawn orders, or flag totals on an object without orders.")]
        public DialogueOrderResult Result;

        #endregion
        #region Properties

        /// <summary>Number of flag and group rows.</summary>
        private int FlagRowCount => (RequiredFlags?.Length ?? 0) + (RequiredGroups?.Length ?? 0);
        /// <summary>Whether to check the latest delivery against the open tickets.</summary>
        public bool UsesPendingDelivery => Result is DialogueOrderResult.NotPendingOrder or DialogueOrderResult.PendingOrder;
        /// <summary>Whether a refused delivery can start this line while the customer waits to order.</summary>
        internal bool AwaitsContact => Enabled && Result == DialogueOrderResult.AwaitingOrders;
        /// <summary>Whether to wait until the entire order is served.</summary>
        internal bool UsesOrderCompletion => Enabled && Result == DialogueOrderResult.Completed;

        #endregion
        #region Methods
        #region Eligibility

        /// <summary>Checks if this filter reads receipts by flag rather than from tickets.</summary>
        /// <param name="orders">Available Orders on the same item, if present.</param>
        /// <returns>True if the filter can read direct sauce receipts.</returns>
        internal bool UsesFlagReceipts(ObjectAvailableOrders orders)
        {
            return Enabled && orders == null && Result is DialogueOrderResult.Completed or DialogueOrderResult.UnexpectedDelivery;
        }

        /// <summary>Checks the receipt or ticket state selected in Result.</summary>
        /// <param name="item">Item receiving the deliveries or sauce.</param>
        /// <param name="orders">Tickets drawn for this customer, if present.</param>
        /// <returns>True if the condition passes or is turned off.</returns>
        internal bool Matches(ObjectItem item, ObjectAvailableOrders orders)
        {
            if (!Enabled)
                return true;
            if (Result == DialogueOrderResult.AwaitingOrders)
                return item != null && item.TryGetComponent(out ObjectContactModifier contact) && contact.AwaitingContact;
            // Read whether the delivery matched a ticket that was open at the time.
            if (UsesPendingDelivery)
                return orders != null && orders.TryLatestDelivery(out bool pending) && pending == (Result == DialogueOrderResult.PendingOrder);
            if (orders != null && Result == DialogueOrderResult.Completed)
                return orders.AllCompleted;
            if (orders == null)
                return MatchesFlags(item);
            bool active = false;
            foreach (string name in Orders)
            {
                // Only check orders this customer drew.
                if (!orders.TryProgress(name, out bool complete))
                    continue;
                active = true;
                bool match = Result == DialogueOrderResult.UnexpectedDelivery ? orders.UnexpectedConsumption : complete;
                if (match != RequireAll)
                    return !RequireAll;
            }
            return active && RequireAll;
        }

        /// <summary>Checks the required units for each flag or group row.</summary>
        /// <param name="item">Item with delivery and sauce receipts.</param>
        /// <returns>True if the required rows have enough units.</returns>
        private bool MatchesFlags(ObjectItem item)
        {
            foreach (ItemFlagRequirement requirement in RequiredFlags ?? Array.Empty<ItemFlagRequirement>())
                if ((item.CountDialogueConsumption(requirement.Flags) >= requirement.Count) != RequireAll)
                    return !RequireAll;
            foreach (DialogueConsumedGroup requirement in RequiredGroups ?? Array.Empty<DialogueConsumedGroup>())
                if ((item.CountDialogueConsumption(null, requirement.Group) >= requirement.Count) != RequireAll)
                    return !RequireAll;
            return RequireAll && FlagRowCount > 0;
        }

        #endregion
        #region Validation

        /// <summary>Checks the fields used by the selected result.</summary>
        /// <param name="catalog">Available Orders settings on the item, if present.</param>
        /// <param name="warning">First missing or invalid field.</param>
        /// <param name="unbound">Allow order names in a preset without a target yet.</param>
        /// <returns>True if the filter can be applied.</returns>
        public bool TryValidate(OrderSettings catalog, out string warning, bool unbound = true)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            if (Result == DialogueOrderResult.AwaitingOrders)
                return true;
            if (UsesPendingDelivery)
            {
                if (catalog != null || unbound)
                    return true;
                warning = "Pending Order and Not Pending Order require Available Orders on this object.";
                return false;
            }
            // Order completion is global; flag receipts remain available on objects without orders.
            if (Result == DialogueOrderResult.Completed && (catalog != null || unbound && FlagRowCount == 0))
                return true;
            if (catalog != null || unbound && Orders != null && Orders.Length > 0)
            {
                warning = "Select at least one available order and a supported consumption result.";
                if (Orders == null || Orders.Length == 0 || Result is not (DialogueOrderResult.Completed or DialogueOrderResult.UnexpectedDelivery))
                    return false;
                foreach (string name in Orders)
                    if (string.IsNullOrWhiteSpace(name) || catalog != null && !catalog.ContainsOrder(name))
                    {
                        warning = "An order selected by the dialogue is missing from Available Orders: " + name;
                        return false;
                    }
            }
            else
            {
                // Empty selections cannot pass a flag-based filter.
                warning = "Add a consumed flag or group, or disable this filter.";
                if (FlagRowCount == 0)
                    return false;
                foreach (ItemFlagRequirement requirement in RequiredFlags ?? Array.Empty<ItemFlagRequirement>())
                    if (requirement == null || !requirement.TryValidate(out warning))
                        return false;
                warning = "Choose a group and a positive whole-number quantity.";
                foreach (DialogueConsumedGroup requirement in RequiredGroups ?? Array.Empty<DialogueConsumedGroup>())
                    if (requirement == null || string.IsNullOrWhiteSpace(requirement.Group) || requirement.Count <= 0)
                        return false;
            }
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
