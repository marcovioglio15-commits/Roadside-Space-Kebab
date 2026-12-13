using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the catalog's orders, recipe variants, combos and draw pools.</summary>
    [CustomEditor(typeof(OrderCatalog))]
    internal sealed class OrderCatalogEditor : UnityEditor.Editor
    {
        #region Methods
        #region Drawing

        /// <summary>Opens the catalog window from an asset and draws the fields only for its draft.</summary>
        public override void OnInspectorGUI()
        {
            // The window owns the draft and applies changes to the saved catalog.
            if (EditorUtility.IsPersistent(target))
            {
                if (StudioButton.Draw(new GUIContent("Edit Order Catalog", "Open this catalog in its own editing window.")))
                    OrderCatalogWindow.Open((OrderCatalog)target);
                return;
            }
            serializedObject.Update();
            SerializedProperty style = serializedObject.FindProperty("TextStyle");
            style.isExpanded = StudioArrayGUI.Foldout(style,
                new GUIContent("Board Text Settings", "Default text style for orders and variants."));
            if (style.isExpanded)
                using (new StudioIndentScope())
                    OrderTextControls.Draw(style, false);
            DrawEntries(serializedObject.FindProperty("Entries"));
            DrawPools((OrderCatalog)target, serializedObject.FindProperty("Pools"));
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>Draws each base order with its price, draw limits and recipe choices.</summary>
        /// <param name="entries">Base orders in the catalog draft.</param>
        private static void DrawEntries(SerializedProperty entries)
        {
            entries.isExpanded = StudioArrayGUI.Foldout(entries,
                new GUIContent("Available Orders", entries.tooltip));
            if (!entries.isExpanded)
                return;
            using StudioIndentScope listIndent = new StudioIndentScope();
            for (int index = 0; index < entries.arraySize; index++)
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    SerializedProperty entry = entries.GetArrayElementAtIndex(index);
                    if (StudioArrayGUI.Header(entries, index, new GUIContent(entry.FindPropertyRelative("Name").stringValue, "Open this order's settings.")))
                        break;
                    if (!entry.isExpanded)
                        continue;
                    using StudioIndentScope indent = new StudioIndentScope();
                    HoverControls.Field(entry, "Name");
                    BoardText(entry, false);
                    HoverControls.Field(entry, "OverridePrice");
                    if (entry.FindPropertyRelative("OverridePrice").boolValue)
                        HoverControls.Field(entry, "Price");
                    if (OrderSections.Draw(entry, "Quantity & Draws", "Tickets per draw, chance and draw limits.",
                        "Quantity", "Weight", "MaximumDraws", "RandomRequiredDraws", "RequiredDrawRange", "MinimumDraws"))
                        using (new StudioIndentScope())
                        {
                            HoverControls.Field(entry, "Quantity");
                            HoverControls.Field(entry, "Weight");
                            DrawLimits(entry);
                        }
                    if (OrderSections.Draw(entry, "Accepted Objects", "Flags required by the main order.", "Flags", "RequireAllFlags"))
                        using (new StudioIndentScope())
                            Flags(entry, false);
                    if (OrderSections.Draw(entry, "Recipe Variants & Combos", "Recipes this order can use or combine.",
                        "UseRecipeModifiers", "IncludeBaseOrder", "Variants", "Combos"))
                        using (new StudioIndentScope())
                            Variants(entry);
                }
            StudioArrayGUI.Add(entries, "Add Available Order", () => new OrderEntry { Name = "Order " + entries.arraySize });
        }

        /// <summary>Draws the pool settings and lists the orders each pool can pick.</summary>
        /// <param name="catalog">Catalog draft used to build the list of names.</param>
        /// <param name="pools">Pool settings being edited.</param>
        private static void DrawPools(OrderCatalog catalog, SerializedProperty pools)
        {
            pools.isExpanded = StudioArrayGUI.Foldout(pools,
                new GUIContent("Draw Pools", "The draw picks a pool first, then an order from that pool."));
            if (!pools.isExpanded)
                return;
            string[] candidateNames = System.Linq.Enumerable.ToArray(catalog.CandidateNames());
            using StudioIndentScope indent = new StudioIndentScope();
            for (int index = 0; index < pools.arraySize; index++)
            {
                SerializedProperty pool = pools.GetArrayElementAtIndex(index);
                if (StudioArrayGUI.Header(pools, index, new GUIContent(pool.FindPropertyRelative("Name").stringValue,
                    "This pool's chance and the orders it can draw.")))
                    break;
                if (!pool.isExpanded)
                    continue;
                using EditorGUILayout.VerticalScope box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
                using StudioIndentScope poolIndent = new StudioIndentScope();
                HoverControls.Field(pool, "Name");
                HoverControls.Field(pool, "Weight", "Pool Weight");
                HoverControls.Field(pool, "Selection");
                SerializedProperty members = pool.FindPropertyRelative("Candidates");
                // The picker includes combo names as well as base orders and variants.
                for (int memberIndex = 0; memberIndex < members.arraySize; memberIndex++)
                {
                    SerializedProperty member = members.GetArrayElementAtIndex(memberIndex);
                    if (StudioArrayGUI.Header(members, memberIndex, new GUIContent("Candidate " + (memberIndex + 1),
                        member.FindPropertyRelative("Candidate").stringValue)))
                        break;
                    if (!member.isExpanded)
                        continue;
                    using StudioIndentScope memberIndent = new StudioIndentScope();
                    SerializedProperty candidate = member.FindPropertyRelative("Candidate");
                    int selected = System.Array.IndexOf(candidateNames, candidate.stringValue);
                    if (candidateNames.Length > 0)
                    {
                        int next = StudioFieldGUI.Popup(new GUIContent("Candidate", candidate.tooltip), selected, candidateNames);
                        if (next >= 0)
                            candidate.stringValue = candidateNames[next];
                    }
                    else
                        StudioFieldGUI.ReadOnly("Candidate", "Add an order or variant first.");
                    if (pool.FindPropertyRelative("Selection").enumValueIndex == (int)OrderSelection.WeightedRandom)
                        HoverControls.Field(member, "Weight", "Candidate Weight");
                }
                StudioArrayGUI.Add(members, "Add Pool Candidate", () => new OrderPoolEntry
                {
                    Candidate = candidateNames.Length > 0 ? candidateNames[0] : string.Empty
                });
            }
            StudioArrayGUI.Add(pools, "Add Draw Pool", () => new OrderPool { Name = "Pool " + (pools.arraySize + 1) });
        }

        /// <summary>Draws each enabled recipe variant and the rules for combining them.</summary>
        /// <param name="entry">Base order that owns the variants.</param>
        private static void Variants(SerializedProperty entry)
        {
            HoverControls.Field(entry, "UseRecipeModifiers");
            if (!entry.FindPropertyRelative("UseRecipeModifiers").boolValue)
                return;
            HoverControls.Field(entry, "IncludeBaseOrder");
            SerializedProperty variants = entry.FindPropertyRelative("Variants");
            using StudioIndentScope indent = new StudioIndentScope();
            for (int index = 0; index < variants.arraySize; index++)
            {
                SerializedProperty variant = variants.GetArrayElementAtIndex(index);
                if (StudioArrayGUI.Header(variants, index, new GUIContent(variant.FindPropertyRelative("Name").stringValue, "Open this variant's settings.")))
                    break;
                if (!variant.isExpanded)
                    continue;
                using StudioIndentScope variantIndent = new StudioIndentScope();
                HoverControls.Field(variant, "Name");
                BoardText(variant, true);
                if (OrderSections.Draw(variant, "Variant Draws", "Chance and optional limits for this variant.",
                    "Weight", "UseDrawLimits", "MaximumDraws", "RandomRequiredDraws", "RequiredDrawRange", "MinimumDraws", "UseQuantity", "Quantity"))
                    using (new StudioIndentScope())
                    {
                        HoverControls.Field(variant, "Weight");
                        HoverControls.Field(variant, "UseDrawLimits");
                        if (variant.FindPropertyRelative("UseDrawLimits").boolValue)
                        {
                            DrawLimits(variant);
                            HoverControls.Field(variant, "UseQuantity");
                            if (variant.FindPropertyRelative("UseQuantity").boolValue)
                                HoverControls.Field(variant, "Quantity");
                        }
                    }
                if (OrderSections.Draw(variant, "Variant Ingredients", "Ingredient and sauce flags the recipe needs or excludes.", "Flags", "RequireAllFlags", "ExcludedFlags"))
                    using (new StudioIndentScope())
                        Flags(variant, true);
            }
            StudioArrayGUI.Add(variants, "Add Recipe Variant", () => new OrderRecipeVariant());
            if (OrderSections.Draw(entry, "Variant Combinations", "Set how recipes can appear together on one ticket.", "Combos"))
                using (new StudioIndentScope())
                    Combos(entry.FindPropertyRelative("Combos"));
        }

        /// <summary>Draws the ticket text and its optional style override.</summary>
        /// <param name="entry">Order or variant containing board text.</param>
        /// <param name="variant">True to show the option to keep the base text.</param>
        private static void BoardText(SerializedProperty entry, bool variant)
        {
            if (!OrderSections.Draw(entry, "Board Text", "What this order or variant shows on the board.",
                variant ? new[] { "Text", "TextStyle", "AppendToBaseText" } : new[] { "Text", "TextStyle" }))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(entry, "Text");
            if (variant)
                HoverControls.Field(entry, "AppendToBaseText", "Append Base Text");
            OrderTextControls.Draw(entry.FindPropertyRelative("TextStyle"));
        }

        /// <summary>Draws required flags and shows excluded flags for variants.</summary>
        /// <param name="entry">Order or variant filters.</param>
        /// <param name="variant">True if the recipe can exclude ingredient flags.</param>
        private static void Flags(SerializedProperty entry, bool variant)
        {
            ObjectFlagSelector.Draw(entry.FindPropertyRelative("Flags"));
            if (entry.FindPropertyRelative("Flags").arraySize > 1)
                HoverControls.Field(entry, "RequireAllFlags");
            if (variant)
                ObjectFlagSelector.Draw(entry.FindPropertyRelative("ExcludedFlags"),
                    new GUIContent("Excluded Flags", "Reject a delivery with any of these flags."));
        }

        /// <summary>Shows combo size, chance and any fixed quantity or draw limits.</summary>
        /// <param name="combos">Combo settings for this base order.</param>
        private static void Combos(SerializedProperty combos)
        {
            HoverControls.Field(combos, "Enabled", "Allow Variant Combos");
            if (!combos.FindPropertyRelative("Enabled").boolValue)
                return;
            HoverControls.Field(combos, "MaximumVariants");
            HoverControls.Field(combos, "Weight", "Default Combo Weight");
            HoverControls.Field(combos, "QuantityPolicy");
            if (combos.FindPropertyRelative("QuantityPolicy").enumValueIndex == (int)OrderComboPolicy.Fixed)
                HoverControls.Field(combos, "Quantity");
            HoverControls.Field(combos, "DrawLimitsPolicy", "Shared Draw Limits");
            if (combos.FindPropertyRelative("DrawLimitsPolicy").enumValueIndex == (int)OrderComboPolicy.Fixed)
                DrawLimits(combos);
        }

        /// <summary>Draws the maximum and the chosen type of minimum, fixed or random.</summary>
        /// <param name="definition">Order, variant or combo with its own limits.</param>
        private static void DrawLimits(SerializedProperty definition)
        {
            HoverControls.Field(definition, "MaximumDraws");
            HoverControls.Field(definition, "RandomRequiredDraws", "Random Minimum");
            HoverControls.Field(definition, definition.FindPropertyRelative("RandomRequiredDraws").boolValue ? "RequiredDrawRange" : "MinimumDraws");
        }

        #endregion
        #endregion
    }
}
