using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses equal chance or weighted chance within order draw limits.</summary>
    public enum OrderSelection { UniformRandom, WeightedRandom }

    /// <summary>Sets which orders a customer draws, where they show and when the timer starts.</summary>
    [Serializable]
    public sealed class OrderSettings
    {
        #region Fields

        [Header("Orders")]
        [Tooltip("ID of the scene board that displays this customer's orders.")]
        public string Board = "Orders";
        [Tooltip("Ticket count to draw at spawn, up to the board's slot count.")]
        [Range(1, 32)]
        public int DrawCount = 1;
        [Tooltip("Pick the ticket count once per spawn. Required draws reserve their slots first.")]
        public bool RandomDrawUnits;
        [Tooltip("Smallest and largest total ticket counts, including both ends. Zero is allowed if no tickets are required.")]
        public Vector2Int DrawUnitRange = new Vector2Int(1, 3);
        [Tooltip("How to choose orders when the catalog has no custom pools.")]
        public OrderSelection Selection;
        [Tooltip("Default catalog of orders. Each draw adds the entry's Quantity in tickets.")]
        public OrderCatalog Catalog;
        [Header("Spawn Catalogs")]
        [Tooltip("Use a different catalog at selected spawn counts. The count continues across scene changes in this session.")]
        public bool UseSpawnCatalogs;
        [Tooltip("Rules for each spawn number. Exact wins over the latest matching From rule.")]
        public OrderSpawnCatalog[] SpawnCatalogs = Array.Empty<OrderSpawnCatalog>();
        [Header("Order Board")]
        [Tooltip("Mark all pending orders wrong when the delivery matches no dish or requested ingredient.")]
        public bool MarkAllWithoutIngredientMatch = true;
        [Tooltip("Draw orders at spawn and wait for another card before showing them.")]
        public bool WaitForCompletion;
        [Tooltip("Card on this object that reveals the orders when it completes.")]
        public ObjectInteraction CompletionSource;
        [Tooltip("Optional dialogue step that reveals the orders before the whole card finishes.")]
        public DialogueStepReference CompletionStep = new DialogueStepReference();

        [Header("Order Timer")]
        [Tooltip("Start timing when the first ticket appears. Stop when the order is filled, a delivery has unmatched units, or Day Flow ends the visit.")]
        public bool UseTimer = true;
        [Tooltip("Text shown before the elapsed time.")]
        public string TimerLabel = "Order";
        [Tooltip("Show tenths of a second on the timer.")]
        public bool TimerTenths;
        [Tooltip("Show the final time until the customer leaves or another timer starts.")]
        public bool KeepTimerResult;

        /// <summary>Base orders in the default catalog.</summary>
        public OrderEntry[] Entries => Catalog != null ? Catalog.Entries : Array.Empty<OrderEntry>();

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks the draft's orders and the local card that receives delivery.</summary>
        /// <param name="owner">Customer object that owns Available Orders.</param>
        /// <param name="warning">First missing delivery card or invalid order setting.</param>
        /// <returns>True if the customer can draw orders and accept deliveries.</returns>
        public bool TryValidate(GameObject owner, out string warning)
        {
            warning = "Available Orders needs exactly one local, enabled Modify By Contact with permanent Consume Other.";
            if (owner == null)
                return false;
            ObjectContactModifier[] contacts = owner.GetComponents<ObjectContactModifier>();
            return contacts.Length == 1 && Eligible(contacts[0], owner) && TryValidate(out warning)
                && ValidateCompletion(owner, out warning);
        }

        /// <summary>Checks the local card or dialogue step that reveals the board.</summary>
        /// <param name="owner">Customer whose orders will appear.</param>
        /// <param name="warning">First missing or invalid reveal condition.</param>
        /// <returns>True if the board can reveal at once or wait for the chosen card.</returns>
        public bool ValidateCompletion(GameObject owner, out string warning)
        {
            warning = string.Empty;
            if (!WaitForCompletion)
                return true;
            // Only a separate card on this customer can reveal its orders.
            if (CompletionSource == null || CompletionSource.gameObject != owner
                || !CompletionSource.enabled || CompletionSource is ObjectAvailableOrders or ObjectInteractionUnlock)
            {
                warning = "Choose an enabled reveal card on this object, other than Available Orders or Unlock Interactions.";
                return false;
            }
            warning = "Configure the optional dialogue step for the reveal.";
            return CompletionStep != null && CompletionStep.TryValidate(CompletionSource, out warning);
        }

        /// <summary>Checks the catalogs, selection mode and ticket count shared by drafts and presets.</summary>
        /// <param name="warning">First invalid catalog or draw setting.</param>
        /// <returns>True if the configured catalogs can draw within the requested count.</returns>
        public bool TryValidate(out string warning)
        {
            // The board's own slot limit is checked when the customer spawns.
            warning = "Choose an order catalog, a board ID and a positive draw count.";
            if (Catalog == null || string.IsNullOrWhiteSpace(Board)
                || (RandomDrawUnits ? DrawUnitRange.x < 0 || DrawUnitRange.y < DrawUnitRange.x || DrawUnitRange.y == int.MaxValue : DrawCount <= 0 || DrawCount == int.MaxValue))
                return false;
            // The default selection mode is used only when a catalog has no pools.
            bool usesFallbackSelection = false;
            foreach (OrderCatalog catalog in Catalogs())
                usesFallbackSelection |= catalog.Pools == null || catalog.Pools.Length == 0;
            warning = "Choose a supported order selection mode for catalogs without custom pools.";
            if (usesFallbackSelection && Selection is not (OrderSelection.UniformRandom or OrderSelection.WeightedRandom))
                return false;
            if (UseSpawnCatalogs)
            {
                // Exact and From can share a spawn number. Each mode can use that number once.
                HashSet<(OrderSpawnMatch, int)> rules = new HashSet<(OrderSpawnMatch, int)>();
                warning = "Add valid spawn catalog rules with positive spawn numbers and no duplicate mode/number pairs.";
                if (SpawnCatalogs == null || SpawnCatalogs.Length == 0)
                    return false;
                foreach (OrderSpawnCatalog rule in SpawnCatalogs)
                    if (rule == null || rule.Spawn <= 0 || rule.Catalog == null
                        || rule.Match is not (OrderSpawnMatch.Exact or OrderSpawnMatch.From) || !rules.Add((rule.Match, rule.Spawn)))
                        return false;
            }
            // Test required draws for every catalog the customer can use.
            foreach (OrderCatalog catalog in Catalogs())
            {
                if (!catalog.TryValidate(out warning))
                    return false;
                long required = 0;
                List<OrderDrawPool> pools = catalog.CreateDrawPools(Selection);
                foreach (OrderDrawGroup group in OrderDrawGroup.Create(catalog, pools, false))
                {
                    required += (long)group.Required * group.Quantity;
                    warning = "Required order group has no selectable candidate: " + group.Name;
                    if (group.Required > 0 && group.Candidates.Count == 0)
                        return false;
                }
                warning = "Required draws in catalog '" + catalog.name + "' can exceed the maximum Draw Units. Increase the budget or reduce required draws.";
                if (required > (RandomDrawUnits ? DrawUnitRange.y : DrawCount))
                    return false;
            }
            warning = string.Empty;
            return true;
        }

        /// <summary>Picks the catalog for this spawn regardless of the override list order.</summary>
        /// <param name="spawn">Spawn number for this prefab, starting at one.</param>
        /// <returns>Exact match, latest matching From catalog or the default catalog.</returns>
        public OrderCatalog ResolveCatalog(int spawn)
        {
            OrderCatalog selected = Catalog;
            int threshold = 0;
            if (UseSpawnCatalogs && SpawnCatalogs != null)
                foreach (OrderSpawnCatalog rule in SpawnCatalogs)
                    if (rule != null && rule.Spawn <= spawn)
                    {
                        if (rule.Match == OrderSpawnMatch.Exact && rule.Spawn == spawn)
                            return rule.Catalog;
                        if (rule.Match == OrderSpawnMatch.From && rule.Spawn > threshold)
                        {
                            selected = rule.Catalog;
                            threshold = rule.Spawn;
                        }
                    }
            return selected;
        }

        /// <summary>Lists the catalogs to check when validating orders or building a dialogue picker.</summary>
        /// <returns>Default catalog and any assigned catalogs from active overrides.</returns>
        internal IEnumerable<OrderCatalog> Catalogs()
        {
            if (Catalog != null)
                yield return Catalog;
            if (UseSpawnCatalogs && SpawnCatalogs != null)
                foreach (OrderSpawnCatalog rule in SpawnCatalogs)
                    if (rule?.Catalog != null)
                        yield return rule.Catalog;
        }

        /// <summary>Collects order names for dialogue from every catalog the customer can use.</summary>
        /// <returns>Each name once, in catalog order.</returns>
        public IEnumerable<string> OrderNames()
        {
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            foreach (OrderCatalog catalog in Catalogs())
                foreach (string name in catalog.OrderNames())
                    if (names.Add(name))
                        yield return name;
        }

        /// <summary>Checks whether a dialogue filter names an order the customer can draw.</summary>
        /// <param name="name">Exact order or recipe-variant key.</param>
        /// <returns>True if a configured catalog contains the name.</returns>
        public bool ContainsOrder(string name)
        {
            foreach (OrderCatalog catalog in Catalogs())
                if (catalog.ContainsOrder(name))
                    return true;
            return false;
        }

        /// <summary>Checks whether a contact card can consume a delivered item for this customer.</summary>
        /// <param name="source">Contact Modification card to check.</param>
        /// <param name="owner">Customer object receiving the order.</param>
        /// <returns>True if the card is local, enabled and configured to Consume Other.</returns>
        public static bool Eligible(ObjectContactModifier source, GameObject owner)
        {
            return source != null && source.gameObject == owner && source.enabled && source.Settings != null
                && source.Settings.ConsumesOther;
        }

        #endregion
        #endregion
    }
}
