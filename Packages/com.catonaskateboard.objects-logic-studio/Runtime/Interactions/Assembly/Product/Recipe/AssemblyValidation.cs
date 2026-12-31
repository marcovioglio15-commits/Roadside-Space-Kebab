using System;
using CatOnASkateboard.StudioIdentity;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Checks that a recipe can finish and that its magnets and interactions can be used on the product.</summary>
    public static class AssemblyValidation
    {
        #region Methods

        #region Recipe

        /// <summary>Validates an entire product recipe before ingredients can be accepted.</summary>
        /// <param name="owner">Product root containing its existing interactions.</param>
        /// <param name="settings">Recipe and magnet layout to check.</param>
        /// <param name="warning">Receives an invalid quantity, impossible layout or missing interaction.</param>
        /// <returns>True when the recipe has compatible physical slots and attainable unit requirements.</returns>
        public static bool TryValidate(GameObject owner, AssemblyProductSettings settings, out string warning)
        {
            warning = "Select an existing product object.";
            return owner != null && Validate(settings, owner, out warning);
        }

        /// <summary>Checks a preset before it is assigned to a product.</summary>
        /// <param name="settings">Recipe whose local interaction targets will be assigned afterward.</param>
        /// <param name="warning">Receives invalid recipe, magnet or threshold data.</param>
        /// <returns>True when destination-independent settings are valid.</returns>
        public static bool TryValidate(AssemblyProductSettings settings, out string warning)
        {
            return Validate(settings, null, out warning);
        }

        /// <summary>Checks recipe data first, then any targets on the assigned product.</summary>
        /// <param name="settings">Recipe to validate without modifying its values.</param>
        /// <param name="owner">Destination product, or null to defer local binding checks.</param>
        /// <param name="warning">Gets the first warning about the settings.</param>
        /// <returns>True when recipe data and any supplied destination are valid.</returns>
        private static bool Validate(AssemblyProductSettings settings, GameObject owner, out string warning)
        {
            warning = "Configure at least one ingredient and enough compatible magnets.";
            if (settings == null || settings.Ingredients == null || settings.Ingredients.Length == 0
                || settings.Magnets == null || settings.Magnets.Length == 0 || settings.InteractionRules == null)
                return false;
            warning = "Recipe Price must be finite and between zero and ten thousand.";
            if (settings.PriceEnabled && !CollectedPrice.Valid(settings.Price))
                return false;
            // Dismantle needs a different action from assembly charge.
            warning = "Configure the assembly hold and dismantle settings.";
            if (settings.Charge == null || !settings.Charge.TryValidate(out warning)
                || settings.Dismantle == null || !settings.Dismantle.TryValidate(settings.Charge.Action, out warning))
                return false;
            // Once complete, the product needs its own grab body and colliders.
            if (owner != null && owner.TryGetComponent(out ObjectGrab _) && !ObjectGrab.ValidateBody(owner, out warning))
            {
                warning = "Product Physics: " + warning;
                return false;
            }
            Dictionary<ObjectFlag, int> quantities = new Dictionary<ObjectFlag, int>();
            long total = 0;
            long placementUnits = 0;
            foreach (AssemblyIngredient ingredient in settings.Ingredients)
            {
                warning = "Choose Required, Optional or Accidental for every ingredient.";
                if (ingredient == null || ingredient.Kind is < AssemblyIngredientKind.Required or > AssemblyIngredientKind.Accidental)
                    return false;
                if (!ingredient.TryValidate(out warning))
                    return false;
                foreach (ObjectFlag flag in ingredient.Flags)
                    if (!quantities.TryAdd(flag, ingredient.Count))
                    {
                        warning = "Use each flag in only one recipe row; alternatives on a row share its quantity.";
                        return false;
                    }
                total += ingredient.Count;
                if (ingredient.Kind != AssemblyIngredientKind.Accidental)
                    placementUnits += ingredient.Count;
            }
            if (placementUnits == 0)
            {
                warning = "Add a Required or Optional ingredient so the recipe can start before Accidental ingredients join.";
                return false;
            }
            // A magnet name will be used for an attached child, so check against existing children too.
            HashSet<string> names = new HashSet<string>();
            HashSet<int> orders = new HashSet<int>();
            if (owner != null)
                foreach (Transform child in owner.transform)
                    if (!child.TryGetComponent<AssemblyFinishedVisual>(out _)
                        && (!child.TryGetComponent(out ObjectAssemblyPart part) || part.Product == null || part.Product.gameObject != owner))
                        names.Add(child.name);
            foreach (AssemblyMagnet magnet in settings.Magnets)
            {
                if (magnet == null || string.IsNullOrWhiteSpace(magnet.Name) || magnet.Name.Contains('/') || !names.Add(magnet.Name))
                {
                    warning = "Give every magnet a unique name without slashes, distinct from the product's existing children.";
                    return false;
                }
                if (!ValidMagnet(magnet))
                {
                    warning = "Magnet positions and rotations must be finite, with positive finite scale on each axis.";
                    return false;
                }
                if (magnet.Order < 0 || magnet.Order > settings.Magnets.Length || magnet.Order > placementUnits
                    || magnet.Order > 0 && !orders.Add(magnet.Order))
                {
                    warning = "Magnet order must be zero or a unique insertion number within the slot and ingredient capacity.";
                    return false;
                }
                if (magnet.Appearance == null || !magnet.Appearance.TryValidate(out warning)
                    || magnet.CompletedAppearance == null || !magnet.CompletedAppearance.TryValidate(out warning))
                    return false;
                if (!magnet.AnyIngredient)
                {
                    if (!ObjectFlagRules.TryValidate(magnet.Flags, false, out warning))
                        return false;
                    foreach (ObjectFlag flag in magnet.Flags)
                        if (!quantities.ContainsKey(flag))
                        {
                            warning = "Choose recipe flags for each restricted magnet.";
                            return false;
                        }
                }
            }
            if (!new AssemblyCapacity().CanFit(settings, null))
            {
                warning = "Add compatible magnets or quantity capacity for all mandatory ingredients and numbered slots.";
                return false;
            }
            return ValidateFinishedProducts(owner, settings, out warning) && ValidateRules(owner, settings, quantities, total, out warning);
        }

        /// <summary>Checks the finished products, including the single optional fallback entry.</summary>
        /// <param name="owner">Product prefab, when one is available.</param>
        /// <param name="settings">Recipe with the list of finished products.</param>
        /// <param name="warning">First incomplete look, invalid flag or missing appearance binding.</param>
        /// <returns>True when all finished products can be applied.</returns>
        internal static bool ValidateFinishedProducts(GameObject owner, AssemblyProductSettings settings, out string warning)
        {
            warning = "Configure the Finished Products list.";
            if (settings.FinishedProducts == null)
                return false;
            ObjectItem item = owner != null ? owner.GetComponent<ObjectItem>() : null;
            bool foundDefault = false;
            for (int index = 0; index < settings.FinishedProducts.Length; index++)
            {
                AssemblyAppearanceVariant variant = settings.FinishedProducts[index];
                warning = "Set the flags and appearance lists for this entry.";
                if (variant == null || variant.Appearance == null || variant.MeshParts == null
                    || !ObjectFlagRules.TryValidate(variant.Flags, true, out warning)
                    || !variant.Appearance.TryValidate(out warning) || owner != null && !variant.Appearance.TryValidateBindings(item, out warning))
                {
                    warning = $"Finished Product {index + 1}. {warning}";
                    return false;
                }
                for (int part = 0; part < variant.MeshParts.Length; part++)
                {
                    AssemblyFinishedMesh mesh = variant.MeshParts[part];
                    warning = "Assign the mesh part.";
                    if (mesh != null && mesh.TryValidate(out warning))
                        continue;
                    warning = $"Finished Product {index + 1}, Mesh Part {part + 1}. {warning}";
                    return false;
                }
                if (variant.Flags.Length == 0)
                {
                    if (foundDefault)
                    {
                        warning = $"Finished Product {index + 1}. Only one entry can have no flags.";
                        return false;
                    }
                    foundDefault = true;
                }
                else if (!variant.Appearance.HasChanges && !variant.HasMesh)
                {
                    warning = $"Finished Product {index + 1}. Add at least one appearance change for this flag selection.";
                    return false;
                }
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #region Availability

        /// <summary>Checks that each interaction rule has its own target and can be met by the recipe.</summary>
        /// <param name="owner">Root of the assembled product.</param>
        /// <param name="settings">Recipe and per-feature ingredient requirements.</param>
        /// <param name="quantities">Maximum recipe quantity for each distinct flag.</param>
        /// <param name="total">Maximum allowed ingredient count.</param>
        /// <param name="warning">Receives a missing target or impossible threshold.</param>
        /// <returns>True when every rule has a unique existing target and attainable requirements.</returns>
        private static bool ValidateRules(GameObject owner, AssemblyProductSettings settings, Dictionary<ObjectFlag, int> quantities,
            long total, out string warning)
        {
            warning = string.Empty;
            HashSet<ObjectInteraction> targets = new HashSet<ObjectInteraction>();
            foreach (AssemblyInteractionRule rule in settings.InteractionRules)
            {
                if (rule == null || owner != null && (rule.Target == null || !rule.Target.transform.IsChildOf(owner.transform)
                    || rule.Target is ObjectInteractionUnlock or ObjectAssemblyProduct || !targets.Add(rule.Target)))
                    warning = "Select each existing product interaction only once; unlock rules cannot be ingredient targets.";
                else if (!rule.RequireComplete && (rule.MinimumIngredients <= 0 || rule.MinimumIngredients > total) || rule.Ingredients == null)
                    warning = "Choose a positive minimum ingredient count that fits this recipe.";
                else
                    foreach (ItemFlagRequirement requirement in rule.Ingredients)
                    {
                        if (requirement == null || !requirement.TryValidate(out warning))
                            return false;
                        foreach (ObjectFlag flag in requirement.Flags)
                            if (!quantities.ContainsKey(flag))
                            {
                                warning = "Product interaction conditions must use recipe flags.";
                                return false;
                            }
                        long capacity = 0;
                        foreach (AssemblyIngredient ingredient in settings.Ingredients)
                            foreach (ObjectFlag flag in requirement.Flags)
                                if (System.Array.IndexOf(ingredient.Flags, flag) >= 0)
                                {
                                    capacity += ingredient.Count;
                                    break;
                                }
                        if (requirement.Count > capacity)
                        {
                            warning = "The required quantity exceeds the matching recipe capacity.";
                            return false;
                        }
                    }
                if (warning.Length > 0)
                    return false;
            }
            return true;
        }

        /// <summary>Checks a magnet's position, rotation and scale for placement or preview.</summary>
        /// <param name="magnet">Placement slot proposed by the tool.</param>
        /// <returns>True for finite position and rotation with positive finite scale.</returns>
        public static bool ValidMagnet(AssemblyMagnet magnet)
        {
            return magnet != null && InteractionValues.Finite(magnet.Position) && InteractionValues.Finite(magnet.Rotation)
                && InteractionValues.Positive(magnet.Scale.x) && InteractionValues.Positive(magnet.Scale.y)
                && InteractionValues.Positive(magnet.Scale.z);
        }

        #endregion

        #endregion
    }
}
