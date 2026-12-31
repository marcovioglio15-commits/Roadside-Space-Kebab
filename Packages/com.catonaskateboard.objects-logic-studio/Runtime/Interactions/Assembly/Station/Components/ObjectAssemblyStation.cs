using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Builds or continues one recipe when an ingredient touches the table or the player inserts it.</summary>
    [AddComponentMenu("Objects Logic Studio/Assembly Table")]
    public sealed class ObjectAssemblyStation : ObjectExtendedInteraction
    {
        #region Serialized Fields

        [Header("Assembly Table")]
        [Tooltip("Recipe prefab, insertion trigger and output pose for this table.")]
        [SerializeField]
        private AssemblyStationSettings settings = new AssemblyStationSettings();
        [Tooltip("Button from the player's Input Actions asset for inserting or returning a held object.")]
        [SerializeField]
        private InputActionReference action;
        [Tooltip("Inactive child set up by the tool so the product can receive ingredients before it starts.")]
        [SerializeField]
        private Transform staging;

        #endregion

        #region State

        private readonly AssemblyRecipeProposal inputProposal = new AssemblyRecipeProposal();
        private readonly List<ObjectGrab> proposed = new List<ObjectGrab>();
        private ObjectAssemblyProduct current;
        private AssemblyContactRun contact;
        private bool contactReady;
        private string lastWarning;
        private AssemblyRecipeContinuation continuation;

        #endregion

        #region Properties

        /// <summary>Saved recipe and table settings.</summary>
        public AssemblyStationSettings Settings => settings;
        /// <summary>Product component on the recipe prefab, used to test ingredients before spawning.</summary>
        internal ObjectAssemblyProduct Template => settings?.ProductPrefab != null ? settings.ProductPrefab.GetComponent<ObjectAssemblyProduct>() : null;
        /// <summary>Ingredients waiting on magnets until a recipe is chosen.</summary>
        internal AssemblyPendingIngredients Pending { get; } = new AssemblyPendingIngredients();
        /// <summary>True when the empty table can consider a new recipe.</summary>
        internal bool CanPlan => CanPlanFor(null);
        /// <summary>Player command used to insert a carried ingredient.</summary>
        public InputActionReference Action => action;
        /// <summary>World point where a new or returned product sits.</summary>
        public Vector3 OutputPosition => transform.TransformPoint(settings.OutputPosition);
        /// <summary>Scale a new product gets from its prefab and the staging child.</summary>
        internal Vector3 OutputScale => (staging.localToWorldMatrix * settings.ProductPrefab.transform.localToWorldMatrix).lossyScale;
        /// <summary>Active product still owned by the table, until pickup or consumption.</summary>
        public ObjectAssemblyProduct CurrentProduct => current != null && current.isActiveAndEnabled
            && !current.Item.IsCarried && !current.Item.IsConsumed ? current : null;
        /// <summary>Identifies the table card in Object Assemble.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.AssemblyStation;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Registers the table and sets up contact checks when enabled.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            // The observer binds table actions after finding the player.
            AssemblyInteractionRegistry.Register(this);
            InitializeContact();
        }

        /// <summary>Clears contact state for an enable or a new Play session.</summary>
        internal void InitializeContact()
        {
            // Clear waiting pieces and elapsed contact time before using these settings again.
            contact?.Reset();
            Pending.Release();
            contactReady = false;
            if (settings != null)
            {
                contactReady = TryValidate(out string warning);
                if (!contactReady && lastWarning != warning)
                    Debug.LogWarning($"Assembly Station '{InteractionName}' on '{name}': {warning}", this);
                lastWarning = contactReady ? string.Empty : warning;
                if (contactReady)
                {
                    contact ??= new AssemblyContactRun();
                    contact.Bind(this);
                }
            }
        }

        /// <summary>Unregisters input and releases ingredients still waiting on magnets.</summary>
        private void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            // A product already on the table keeps its ingredients when the card is disabled.
            AssemblyInteractionRegistry.Unregister(this);
            contact?.Reset();
            Pending.Release();
            contactReady = false;
            lastWarning = string.Empty;
        }

        #endregion

        #region Contact

        /// <summary>Runs the contact check at physics intervals for a contact-driven table.</summary>
        private void FixedUpdate()
        {
            if (contactReady)
                contact.Tick(this, Time.time);
        }

        #endregion

        #region Validation

        /// <summary>Checks the saved recipe, trigger and staging child before the table runs.</summary>
        /// <param name="warning">First missing dependency or invalid setting.</param>
        /// <returns>True if the table can start assembly.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, action, out warning);
        }

        /// <summary>Checks the draft settings against the table's current input and hierarchy.</summary>
        /// <param name="configuration">Recipe and table settings to validate.</param>
        /// <param name="command">Button action to validate in Input Action mode.</param>
        /// <param name="warning">First setting or dependency to fix.</param>
        /// <returns>True if the draft can run on this table.</returns>
        public bool TryValidate(AssemblyStationSettings configuration, InputActionReference command, out string warning)
        {
            warning = "Configure the table settings first.";
            if (configuration == null || !configuration.TryValidate(out warning))
                return false;
            warning = "Choose a Button action from the player's Input Actions asset.";
            if (configuration.Trigger == AssemblyStationTrigger.InputAction
                && (command == null || command.action == null || command.action.type != InputActionType.Button))
                return false;
            if (configuration.Trigger != AssemblyStationTrigger.InputAction)
            {
                // Contact checks need a usable shape owned by this table.
                warning = "Contact assembly requires an Object Item and an enabled primitive or convex collider.";
                ObjectItem item = GetComponent<ObjectItem>();
                if (item == null)
                    return false;
                bool hasShape = false;
                foreach (Collider shape in GetComponentsInChildren<Collider>(true))
                    if (shape.GetComponentInParent<ObjectItem>(true) == item
                        && ContactDetection.Configured(shape, configuration.IncludeTriggers, transform))
                    {
                        hasShape = true;
                        break;
                    }
                if (!hasShape)
                    return false;
            }
            warning = "Rebuild the table's inactive staging child in Object Assemble.";
            if (staging == null || staging == transform || !staging.IsChildOf(transform) || staging.gameObject.activeSelf)
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion

        #region Assembly

        /// <summary>Checks whether the table can plan this recipe or replace an existing product.</summary>
        /// <param name="previous">Product allowed to make way for a replacement, if any.</param>
        /// <returns>True if the empty station can use the table.</returns>
        internal bool CanPlanFor(ObjectAssemblyProduct previous)
        {
            // Contact recipes share a surface. Separate buttons can choose separate recipes.
            return CurrentProduct == null && Available(InteractionChannels.Assembly) && Item != null && !Item.IsReserved
                && Template != null && (settings.Trigger == AssemblyStationTrigger.InputAction ? TryValidate(out _) : contactReady)
                && !AssemblyInteractionRegistry.HasOtherProduct(this, previous);
        }

        /// <summary>Clears the table when its own product leaves.</summary>
        /// <param name="product">Product leaving the table.</param>
        internal void Release(ObjectAssemblyProduct product)
        {
            if (current == product)
                current = null;
        }

        /// <summary>Checks whether the table can use the offered ingredient or take back a product.</summary>
        /// <param name="held">Object offered by the player or found in contact.</param>
        /// <param name="requireHeld">True for a button insertion from the player's hand.</param>
        /// <returns>True if the item can be inserted or returned.</returns>
        internal bool CanAccept(ObjectGrab held, bool requireHeld = true)
        {
            // Locks, reservations and an ingredient awaiting a new release block insertion.
            if (!Available(InteractionChannels.Assembly) || Item == null || Item.IsReserved || Template == null
                || held == null || held.RequiresAssemblyRelease || !held.isActiveAndEnabled
                || requireHeld && !held.IsHeld || !requireHeld && !AssemblyIngredientDock.Allows(this, held))
                return false;
            current = CurrentProduct;
            if (current == null && !CanPlan)
                return false;
            if (CanReturn(held, requireHeld, out _))
                return true;
            if (current != null)
                return current.CanAccept(held, out _, requireHeld)
                    || (continuation ??= new AssemblyRecipeContinuation()).Find(this, held, requireHeld) != null;
            if (!requireHeld)
                return Template.CanAccept(held, out _, false);
            // Include pieces already placed before testing the held item against shared recipes.
            proposed.Clear();
            AssemblyInteractionRegistry.CollectPending(this, proposed);
            if (!proposed.Contains(held))
                proposed.Add(held);
            inputProposal.Build(this, proposed, true);
            for (int index = 0; index < inputProposal.Ingredients.Count; index++)
                if (inputProposal.Ingredients[index] == held)
                    return true;
            return false;
        }

        /// <summary>Checks if a completed product must wait for another piece before contact can start a recipe.</summary>
        /// <param name="ingredient">Object the table might use as its first ingredient.</param>
        /// <returns>True if the product asks to wait on an empty table.</returns>
        internal bool WaitsForIngredient(ObjectGrab ingredient)
        {
            return CurrentProduct == null && ingredient != null && ingredient.TryGetComponent(out ObjectAssemblyProduct product)
                && product.IsComplete && product.Settings.WaitForNextIngredient;
        }

        /// <summary>Checks whether this table can hold an ingredient while comparing recipes.</summary>
        /// <param name="ingredient">Loose piece or piece already waiting on this table.</param>
        /// <returns>True if the table and recipe can still use the ingredient.</returns>
        internal bool CanPreview(ObjectGrab ingredient)
        {
            return CanPlan
                && AssemblyIngredientDock.Allows(this, ingredient) && Template.CanConsider(ingredient);
        }

        /// <summary>Checks whether the proposed ingredients let this recipe start now.</summary>
        /// <param name="ingredients">Starting ingredients in insertion order.</param>
        /// <param name="requireHeld">True if the player offered the last ingredient with a button.</param>
        /// <param name="contactIngredient">New Accidental ingredient that already touched a participant, if any.</param>
        /// <returns>True if the sequence fits and this recipe wins the table.</returns>
        internal bool CanStart(IReadOnlyList<ObjectGrab> ingredients, bool requireHeld = false, ObjectGrab contactIngredient = null)
        {
            // A product that asks to wait for another piece can be placed alone by a button.
            if (ingredients.Count == 0 || !CanPlan || !AssemblyInteractionRegistry.IncludesPending(this, ingredients)
                || !requireHeld && ingredients.Count == 1 && WaitsForIngredient(ingredients[0]))
                return false;
            foreach (ObjectGrab ingredient in ingredients)
                if (!requireHeld && !AssemblyIngredientDock.Allows(this, ingredient))
                    return false;
            return Template.CanAcceptSequence(ingredients, out bool complete, contact: contactIngredient)
                && !AssemblyInteractionRegistry.IsAmbiguous(this, ingredients, complete, contactIngredient);
        }

        /// <summary>Inserts the offered object, returns it to the table or places it on a waiting magnet.</summary>
        /// <param name="held">Ingredient supplied by the player or by physical contact.</param>
        /// <param name="requireHeld">True for a button insertion from the player's hand.</param>
        /// <returns>True if the item was placed or transferred.</returns>
        internal bool Execute(ObjectGrab held, bool requireHeld = true)
        {
            if (!CanAccept(held, requireHeld))
                return false;
            // Button placement can clear the suspension restriction. Put it back if placement fails.
            bool requiredPlacement = held.RequiresAssemblyPlacement;
            if (requireHeld)
                held.RequiresAssemblyPlacement = false;
            bool placed = PlaceIngredient(held, requireHeld);
            if (!placed)
                held.RequiresAssemblyPlacement = requiredPlacement;
            return placed;
        }

        /// <summary>Makes the placement after the table accepts the offered object.</summary>
        /// <param name="held">Eligible ingredient or returning product.</param>
        /// <param name="requireHeld">True for a button insertion from the player's hand.</param>
        /// <returns>True if the object reached the product or waiting stack.</returns>
        private bool PlaceIngredient(ObjectGrab held, bool requireHeld)
        {
            // Return a product from the same prefab before trying it as an ingredient.
            if (CanReturn(held, requireHeld, out ObjectAssemblyProduct returning))
            {
                held.Cancel();
                current = returning;
                Place(current);
                ObjectGravityGenerator.IncludeSpawn(returning.gameObject);
                return true;
            }
            if (current != null)
                return current.CanAccept(held, out _, requireHeld) ? Commit(held, requireHeld, null)
                    : continuation.Execute(this, held, requireHeld);
            if (!requireHeld)
            {
                proposed.Clear();
                proposed.Add(held);
                return ExecuteSequence(proposed);
            }
            if (CanStart(inputProposal.Ingredients, true))
                return Commit(null, false, inputProposal.Ingredients);
            // Keep the ingredient on a magnet. Send the start signal once a recipe takes it.
            held.Cancel();
            if (held.TryGetComponent(out ObjectAssemblyProduct product))
                product.ReleaseTable();
            Pending.Show(this, inputProposal.Ingredients);
            return true;
        }

        /// <summary>Starts the winning recipe with all the ready contacts.</summary>
        /// <param name="ingredients">Ordered contacts, including pieces waiting on shared magnets.</param>
        /// <returns>True if the product accepted the whole sequence.</returns>
        internal bool ExecuteSequence(IReadOnlyList<ObjectGrab> ingredients)
        {
            // Check again because another recipe can take pieces during the same frame.
            return CanStart(ingredients) && Commit(null, false, ingredients);
        }

        /// <summary>Commits an Accidental ingredient found against the visible parts of this recipe.</summary>
        /// <param name="ingredient">Loose item in physical contact.</param>
        /// <param name="pending">Waiting participants in the order they were placed, followed by the new ingredient.</param>
        /// <param name="placement">Exact pose on the supporting ingredient.</param>
        /// <returns>True when the contact added an ingredient to the recipe.</returns>
        internal bool Capture(ObjectGrab ingredient, IReadOnlyList<ObjectGrab> pending, AssemblyContactPlacement placement)
        {
            if (ingredient.Dock != null || !AssemblyIngredientDock.Allows(this, ingredient)
                || !Available(InteractionChannels.Assembly) || Item.IsReserved)
                return false;
            if (CurrentProduct == null)
                return CanStart(pending, contactIngredient: ingredient) && Commit(ingredient, false, pending, placement);
            ObjectAssemblyProduct product = CurrentProduct;
            if (!product.Capture(ingredient, placement))
                return false;
            if (CurrentProduct == product)
                Signal(InteractionMoment.Started);
            return true;
        }

        /// <summary>Applies an insertion and enables a new product once it owns the starting pieces.</summary>
        /// <param name="ingredient">Piece for the current product, or null when starting a sequence.</param>
        /// <param name="requireHeld">True if the single ingredient must still be in hand.</param>
        /// <param name="sequence">Starting ingredients, or null when adding to an existing product.</param>
        /// <param name="placement">Contact pose to apply to the accidental ingredient after validation.</param>
        /// <returns>True if the product accepted the insertion.</returns>
        private bool Commit(ObjectGrab ingredient, bool requireHeld, IReadOnlyList<ObjectGrab> sequence, AssemblyContactPlacement placement = default)
        {
            // Keep a new instance inactive until it can accept every starting piece.
            bool spawned = current == null;
            if (spawned)
                current = PrepareProduct();
            // Keep a local reference because activation listeners can remove the product from the table.
            ObjectAssemblyProduct product = current;
            if (!(sequence != null ? product.AcceptSequence(sequence, ingredient, placement: placement) : product.Accept(ingredient, requireHeld)))
            {
                if (spawned)
                {
                    Destroy(product.gameObject);
                    current = null;
                }
                return false;
            }
            ActivateProduct(product);
            return true;
        }

        /// <summary>Spawns an inactive recipe prefab and positions it at the table output.</summary>
        /// <returns>Product ready to receive its starting ingredients.</returns>
        internal ObjectAssemblyProduct PrepareProduct()
        {
            // Spawn under the inactive child, then detach with the same world pose.
            GameObject instance = ObjectSpawnHistory.Create(settings.ProductPrefab, staging, false);
            instance.SetActive(false);
            instance.transform.SetParent(null, true);
            ObjectAssemblyProduct product = instance.GetComponent<ObjectAssemblyProduct>();
            product.Initialize();
            product.SourcePrefab = settings.ProductPrefab;
            Place(product);
            return product;
        }

        /// <summary>Enables the accepted product, clears waiting magnets and announces the insertion.</summary>
        /// <param name="product">Product that accepted the ingredients.</param>
        internal void ActivateProduct(ObjectAssemblyProduct product)
        {
            current = product;
            Pending.Release();
            if (!product.gameObject.activeSelf)
                product.gameObject.SetActive(true);
            product.PublishPending();
            Signal(InteractionMoment.Started);
        }

        /// <summary>Signals completion once the current product finishes finalization.</summary>
        /// <param name="product">Product reporting that it is ready.</param>
        internal void Complete(ObjectAssemblyProduct product)
        {
            if (current == product && product.IsFinalized)
                Signal(InteractionMoment.Completed);
        }

        /// <summary>Checks whether a button press can put this recipe's product back on the table.</summary>
        /// <param name="held">Object offered by the player.</param>
        /// <param name="requireHeld">True for a button insertion, which can return a product.</param>
        /// <param name="product">Matching product component when found.</param>
        /// <returns>True if this recipe can take the existing product back.</returns>
        private bool CanReturn(ObjectGrab held, bool requireHeld, out ObjectAssemblyProduct product)
        {
            // Products from other recipes may still qualify as ingredients through their flags.
            product = null;
            return requireHeld && current == null && settings.AcceptReturnedProduct && held.TryGetComponent(out product)
                && product.isActiveAndEnabled && product.SourcePrefab == settings.ProductPrefab && !product.Item.IsConsumed
                && !product.Item.IsReserved && !product.Item.IsBlocked(InteractionChannels.Assembly);
        }

        /// <summary>Places the product at the output and lets the table hold its body in place.</summary>
        /// <param name="product">New or returned product.</param>
        private void Place(ObjectAssemblyProduct product)
        {
            // Release other physics control before keeping the product still at the table.
            product.Table = this;
            Rigidbody body = product.GetComponent<Rigidbody>();
            ObjectGravityGenerator.Forget(body);
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            product.transform.SetPositionAndRotation(OutputPosition, transform.rotation * Quaternion.Euler(settings.OutputRotation));
            body.position = product.transform.position;
            body.rotation = product.transform.rotation;
        }

        #endregion

        #endregion
    }
}
