using CatOnASkateboard.StudioIdentity;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Tracks ingredients, updates the assembled body and opens interactions when the recipe is ready or finalized.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-12000)]
    [RequireComponent(typeof(Rigidbody))]
    [AddComponentMenu("Objects Logic Studio/Assembly Product")]
    public sealed class ObjectAssemblyProduct : ObjectExtendedInteraction
    {
        #region Serialized Fields

        [Header("Assembly Product")]
        [Tooltip("Recipe rows, magnet positions and rules for when the product's interactions open.")]
        [SerializeField]
        private AssemblyProductSettings settings = new AssemblyProductSettings();

        #endregion

        #region State

        private readonly Dictionary<ObjectFlag, int> counts = new Dictionary<ObjectFlag, int>();
        private readonly List<ObjectAssemblyPart> parts = new List<ObjectAssemblyPart>();
        private readonly AssemblyIngredientSelection selection = new AssemblyIngredientSelection();
        private readonly AssemblyCompletedLook completedLook = new AssemblyCompletedLook();
        private static readonly ItemAppearanceSettings unchangedAppearance = new ItemAppearanceSettings();
        private bool recipeValidated;
        private ObjectInteraction[] features;
        private bool[] occupied;
        private Rigidbody body;
        private float baseMass;
        private bool initialized;
        private int initializationSession = -1;
        private static int session;
        private bool destroying;
        private bool revising;
        private bool pendingStart;
        private bool pendingCompletion;
        private string lastWarning;
        private int placedIngredients;
        /// <summary>Handles the empty-hand command that finishes a ready recipe.</summary>
        internal AssemblyPickup Pickup { get; private set; }

        #endregion

        #region Properties

        /// <summary>Recipe and local placement configuration shared by instances of this prefab.</summary>
        public AssemblyProductSettings Settings => settings;
        /// <summary>Prefab the station used to create this product.</summary>
        public GameObject SourcePrefab { get; internal set; }
        /// <summary>Station that currently holds the product, or null once it is released.</summary>
        internal ObjectAssemblyStation Table { get; set; }
        /// <summary>Number of objects attached to magnets.</summary>
        public int IngredientCount => parts.Count;
        /// <summary>Version used to cancel a hold or strike when the ingredients change.</summary>
        internal uint IngredientRevision { get; private set; }
        /// <summary>Newest recoverable ingredient, with optional rows removed before required rows.</summary>
        internal ObjectAssemblyPart RetrievalPart { get; private set; }
        /// <summary>Whether the station-held stack can be dismantled with its current settings and locks.</summary>
        internal bool CanDismantle => Pickup != null && parts.Count > 0 && Table != null && Table.CurrentProduct == this
            && Available(InteractionChannels.Assembly) && !Item.IsReserved && (settings.Dismantle.AllowUnfinished || Pickup.Waiting);
        /// <summary>Sum of the units each attached ingredient supplied.</summary>
        public long IngredientUnits { get; private set; }
        /// <summary>Whether the assembled product finished its required confirmation.</summary>
        public bool IsComplete => IsFinalized;
        /// <summary>Whether the attached ingredients meet the counts and numbered slots needed to begin finalization.</summary>
        internal bool RecipeReady { get; private set; }
        /// <summary>Whether the station can try another recipe using this unfinished product's ingredients.</summary>
        internal bool CanRevise => !IsFinalized && Table != null && parts.Count > 0
            && Available(InteractionChannels.Assembly) && Item != null && !Item.IsReserved && !Item.IsCarried;
        /// <summary>Whether the finished look, colliders and interaction rules are applied.</summary>
        public bool IsFinalized { get; private set; }
        /// <summary>Counts by the recipe flag chosen at each insertion.</summary>
        public IReadOnlyDictionary<ObjectFlag, int> IngredientCounts => counts;
        /// <summary>Identifies product configuration in the assembly category.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.AssemblyProduct;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Starts a new recipe session so reused scene components read their settings again.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            session++;
        }

        /// <summary>Initializes locks before any other product feature becomes active.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            // Pooling keeps the ingredients. Reapply their locks and pickup binding on enable.
            Initialize();
            if (initialized)
                RefreshLocks();
            Pickup?.Register();
        }

        /// <summary>Publishes pending events for a product that started in the scene.</summary>
        private void Start()
        {
            // A spawned product's station normally publishes just after activation.
            PublishPending();
        }

        /// <summary>Unregisters pickup and releases any dock when the product is disabled.</summary>
        private void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Pickup?.Unregister();
            if (TryGetComponent(out ObjectGrab grab))
                grab.Dock?.Release();
        }

        /// <summary>Reapplies locks and pickup bindings to scene products when Play starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            foreach (ObjectAssemblyProduct product in FindObjectsByType<ObjectAssemblyProduct>())
                if (product.isActiveAndEnabled)
                {
                    product.Initialize();
                    if (product.initialized)
                        product.RefreshLocks();
                    product.Pickup?.Register();
                }
        }

        /// <summary>Releases renderer hiding and assembly locks while the product is being destroyed.</summary>
        private void OnDestroy()
        {
            // Ignore later removal callbacks from this product's attached parts.
            destroying = true;
            foreach (ObjectAssemblyPart part in parts)
                if (part != null)
                    part.SetGeometryHidden(false);
            if (features == null)
                return;
            foreach (ObjectInteraction feature in features)
                if (feature != null)
                    feature.SetLocked(this, false);
        }

        /// <summary>Validates the product and caches its own interactions before adding ingredients.</summary>
        internal void Initialize()
        {
            RefreshSession();
            if (initialized)
                return;
            features = GetComponentsInChildren<ObjectInteraction>(true);
            if (!TryValidate(out string warning) || !completedLook.Bind(Item, settings, out warning))
            {
                foreach (ObjectInteraction feature in features)
                    if (feature != this && feature is not ObjectInteractionUnlock)
                        feature.SetLocked(this, true);
                if (lastWarning != warning)
                    Debug.LogWarning(warning, this);
                lastWarning = warning;
                return;
            }
            initialized = true;
            Pickup ??= new AssemblyPickup(this);
            Pickup.RefreshGeometry();
            body = GetComponent<Rigidbody>();
            baseMass = body.mass;
            occupied = new bool[settings.Magnets.Length];
            RefreshLocks();
        }

        /// <summary>Clears the previous Play session's counts, references and completed look once.</summary>
        private void RefreshSession()
        {
            if (initializationSession == session)
                return;
            initializationSession = session;
            if (TryGetComponent(out ObjectGrab grab))
                grab.Dock?.Release();
            foreach (ObjectAssemblyPart part in parts)
                if (part != null)
                    part.SetGeometryHidden(false);
            completedLook.Restore();
            IsFinalized = false;
            if (Pickup != null)
                Pickup.Confirmed = false;
            initialized = destroying = revising = pendingStart = pendingCompletion = RecipeReady = false;
            recipeValidated = false;
            counts.Clear();
            IngredientUnits = 0;
            placedIngredients = 0;
            parts.Clear();
            Table = null;
            SourcePrefab = null;
            lastWarning = string.Empty;
        }

        #endregion

        #region Validation

        /// <summary>Checks the root body and recipe before the product can accept ingredients.</summary>
        /// <param name="warning">Receives a missing body, invalid recipe or impossible unlock requirement.</param>
        /// <returns>True when this prefab can own assembled ingredients.</returns>
        public override bool TryValidate(out string warning)
        {
            Rigidbody owner = GetComponent<Rigidbody>();
            warning = "Assembly Product needs one non-static Rigidbody root without nested live bodies or joints.";
            return !gameObject.isStatic && owner != null && !ObjectGrab.HasNestedBody(gameObject, owner)
                && GetComponentsInChildren<Joint>(true).Length == 0
                && (transform.parent == null || transform.parent.GetComponentInParent<Rigidbody>(true) == null)
                && AssemblyValidation.TryValidate(gameObject, settings, out warning);
        }

        /// <summary>Checks whether the proposed ingredient can fit in a free magnet.</summary>
        /// <param name="grab">Currently held object proposed as an ingredient.</param>
        /// <param name="magnet">Receives the compatible empty slot index.</param>
        /// <param name="requireHeld">Whether the ingredient must occupy the player's carry slot.</param>
        /// <returns>True when the complete transfer is eligible.</returns>
        internal bool CanAccept(ObjectGrab grab, out int magnet, bool requireHeld = true)
        {
            return TrySelectIngredient(grab, out magnet, out _, requireHeld);
        }

        /// <summary>Picks the slot and the one recipe flag to count for the incoming ingredient.</summary>
        /// <param name="grab">Incoming physical ingredient.</param>
        /// <param name="magnet">Receives the compatible slot.</param>
        /// <param name="flag">Receives the single category counted by this recipe.</param>
        /// <param name="requireHeld">Whether the ingredient must be carried.</param>
        /// <returns>True when a compatible insertion is available.</returns>
        private bool TrySelectIngredient(ObjectGrab grab, out int magnet, out ObjectFlag flag, bool requireHeld)
        {
            magnet = -1;
            flag = null;
            return CanReceive(grab, requireHeld) && selection.TrySelect(settings, counts, initialized ? occupied : null,
                placedIngredients + 1, grab, out magnet, out flag);
        }

        /// <summary>Checks that the product and ingredient are free for transfer before looking for a magnet.</summary>
        /// <param name="grab">Incoming ingredient.</param>
        /// <param name="requireHeld">Whether insertion requires the player's carry slot.</param>
        /// <param name="previous">Unfinished product supplying suspended ingredients for a recipe revision.</param>
        /// <returns>True when recipe selection can proceed without bypassing an existing transaction.</returns>
        private bool CanReceive(ObjectGrab grab, bool requireHeld, ObjectAssemblyProduct previous = null)
        {
            RefreshSession();
            return enabled && !IsLocked && ToolAllowed && Item != null && !Item.IsConsumed && !Item.IsReserved && !Item.IsCarried
                && !Item.IsBlocked(InteractionChannels.Assembly) && AssemblyIngredientValidation.Allows(this, grab, requireHeld, previous)
                && ValidateRecipe();
        }

        /// <summary>Checks whether a loose ingredient can wait as a candidate for an empty recipe.</summary>
        /// <param name="grab">Contact candidate for an empty recipe.</param>
        /// <param name="previous">Unfinished product supplying available ingredients, or null for independent candidates.</param>
        /// <returns>True when ownership and recipe membership allow the candidate to wait.</returns>
        internal bool CanConsider(ObjectGrab grab, ObjectAssemblyProduct previous = null)
        {
            return CanReceive(grab, false, previous) && parts.Count == 0 && AssemblyIngredientSelection.Matches(settings, grab);
        }

        /// <summary>Tests a proposed sequence of ingredients before the station chooses a recipe.</summary>
        /// <param name="ingredients">Ordered physical ingredients proposed for an empty recipe.</param>
        /// <param name="complete">Receives whether the proposal finishes this recipe.</param>
        /// <param name="previous">Unfinished product whose available ingredients participate in this proposal.</param>
        /// <param name="enforceOrder">Disable only to keep competing recipes pending until their earlier ingredients arrive.</param>
        /// <param name="contact">New Accidental ingredient that already touched a participant, if any.</param>
        /// <param name="captured">Previously captured ingredients being restored during a revision.</param>
        /// <returns>True when all objects fit compatible magnets without overlapping ownership.</returns>
        internal bool CanAcceptSequence(IReadOnlyList<ObjectGrab> ingredients, out bool complete, ObjectAssemblyProduct previous = null,
            bool enforceOrder = true, ObjectGrab contact = null, ISet<ObjectGrab> captured = null)
        {
            complete = false;
            if (ingredients.Count == 0 || contact != null && ingredients[0] == contact)
                return false;
            selection.Begin(settings);
            int insertion = 1;
            for (int index = 0; index < ingredients.Count; index++)
            {
                ObjectGrab ingredient = ingredients[index];
                bool accidental = ingredient == contact || captured?.Contains(ingredient) == true
                    || previous != null && previous.OwnsAccidental(ingredient);
                if (accidental ? !CanReceive(ingredient, false, previous) : !CanConsider(ingredient, previous))
                    return false;
                // A parent and its attached child cannot count as two separate ingredients.
                for (int earlier = 0; earlier < index; earlier++)
                    if (ingredient.transform.IsChildOf(ingredients[earlier].transform)
                        || ingredients[earlier].transform.IsChildOf(ingredient.transform))
                        return false;
                if (!selection.Append(settings, ingredient, insertion, out _, out _, enforceOrder, accidental))
                    return false;
                if (!accidental)
                    insertion++;
            }
            complete = insertion > 1 && selection.Completes(settings);
            return true;
        }

        /// <summary>Checks whether the ingredient must keep its contact pose during a recipe revision.</summary>
        /// <param name="ingredient">Part offered by the previous recipe.</param>
        /// <returns>True for an Accidental ingredient attached to this product.</returns>
        internal bool OwnsAccidental(ObjectGrab ingredient) => ingredient != null
            && ingredient.TryGetComponent(out ObjectAssemblyPart part) && part.Product == this && part.IsAccidental;

        /// <summary>Validates the fixed recipe once before runtime contact polling begins.</summary>
        /// <returns>True when the current session has a usable recipe and product root.</returns>
        private bool ValidateRecipe()
        {
            // Remember a valid layout. A failed check can be retried after a setup change.
            if (!Application.isPlaying)
                return TryValidate(out _);
            return recipeValidated || (recipeValidated = TryValidate(out _));
        }

        #endregion

        #region Assembly

        /// <summary>Releases the dock and station when the product begins to leave.</summary>
        internal void ReleaseTable()
        {
            if (TryGetComponent(out ObjectGrab grab))
                grab.Dock?.Release();
            if (Table != null)
                Table.Release(this);
            Table = null;
        }

        /// <summary>Releases the product from the station and wakes its rigidbody for ejection.</summary>
        internal void ReleaseForEjection()
        {
            if (!initialized || !isActiveAndEnabled || !Item.isActiveAndEnabled || Item.IsConsumed || Item.IsReserved || Item.IsCarried
                || Table == null)
                return;
            ReleaseTable();
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.WakeUp();
        }

        /// <summary>Checks an ingredient, prepares its appearance and attaches it to the chosen magnet.</summary>
        /// <param name="grab">Ingredient proposed by pickup or a contact rule.</param>
        /// <param name="requireHeld">Whether insertion comes from the player carry slot.</param>
        /// <returns>True when the ingredient became part of this product.</returns>
        internal bool Accept(ObjectGrab grab, bool requireHeld = true)
        {
            if (!TrySelectIngredient(grab, out int magnet, out ObjectFlag flag, requireHeld))
                return false;
            Initialize();
            if (!initialized || !AssemblyIngredientDock.TryPrepareAppearance(grab, settings.Magnets[magnet].Appearance,
                out ItemAppearanceChanges appearance))
                return false;
            AttachIngredient(grab, magnet, flag, appearance);
            return true;
        }

        /// <summary>Captures an eligible piece in its contact pose while the product is still on the table.</summary>
        /// <param name="grab">Ingredient proven to touch one of the visible participants.</param>
        /// <param name="placement">Exact pose on the supporting ingredient.</param>
        /// <returns>True when the ingredient became part of the recipe.</returns>
        internal bool Capture(ObjectGrab grab, AssemblyContactPlacement placement)
        {
            if (IsFinalized || parts.Count == 0 || !CanReceive(grab, false)
                || !AssemblyIngredientSelection.TrySelectAccidental(settings, counts, grab, out int magnet, out ObjectFlag flag)
                || !AssemblyIngredientDock.TryPrepareAppearance(grab, AppearanceFor(magnet), out ItemAppearanceChanges appearance))
                return false;
            AttachIngredient(grab, magnet, flag, appearance, placement);
            return true;
        }

        /// <summary>Returns the placement or appearance-only magnet's temporary look.</summary>
        /// <param name="magnet">Selected magnet, or minus one when the ingredient keeps its look.</param>
        /// <returns>Settings used to prepare a reversible appearance change.</returns>
        private ItemAppearanceSettings AppearanceFor(int magnet) => magnet >= 0 ? settings.Magnets[magnet].Appearance : unchangedAppearance;

        /// <summary>Attaches the chosen sequence while the new product is inactive.</summary>
        /// <param name="ingredients">Ordered ingredients that distinguish this recipe from its alternatives.</param>
        /// <param name="contact">New Accidental ingredient that already touched a participant, if any.</param>
        /// <param name="captured">Previously captured ingredients being transferred or restored.</param>
        /// <param name="placement">Pose for the new accidental ingredient after all bindings pass validation.</param>
        /// <returns>True if every ingredient was prepared and attached.</returns>
        internal bool AcceptSequence(IReadOnlyList<ObjectGrab> ingredients, ObjectGrab contact = null,
            ISet<ObjectGrab> captured = null, AssemblyContactPlacement placement = default)
        {
            // Prepare each insertion first so a failed binding leaves all the ingredients free.
            if (gameObject.activeInHierarchy || !CanAcceptSequence(ingredients, out _, contact: contact, captured: captured))
                return false;
            Initialize();
            if (!initialized)
                return false;
            (int Magnet, ObjectFlag Flag, ItemAppearanceChanges Appearance)[] prepared
                = new (int, ObjectFlag, ItemAppearanceChanges)[ingredients.Count];
            selection.Begin(settings);
            int insertion = 1;
            for (int index = 0; index < ingredients.Count; index++)
            {
                ObjectGrab ingredient = ingredients[index];
                bool accidental = ingredient == contact || captured?.Contains(ingredient) == true;
                if (!selection.Append(settings, ingredient, insertion, out int magnet, out ObjectFlag flag, accidental: accidental)
                    || !AssemblyIngredientDock.TryPrepareAppearance(ingredient, AppearanceFor(magnet),
                        out ItemAppearanceChanges appearance))
                    return false;
                prepared[index] = (magnet, flag, appearance);
                if (!accidental)
                    insertion++;
            }
            // Attach the sequence before activation so listeners see the entire composition.
            for (int index = 0; index < ingredients.Count; index++)
                AttachIngredient(ingredients[index], prepared[index].Magnet, prepared[index].Flag, prepared[index].Appearance,
                    ingredients[index] == contact ? placement : default);
            return true;
        }

        /// <summary>Attaches a validated ingredient and refreshes the product's physical and interaction state.</summary>
        /// <param name="grab">Ingredient whose transfer has passed validation.</param>
        /// <param name="magnet">Reserved recipe slot.</param>
        /// <param name="flag">Single recipe category counted for this insertion.</param>
        /// <param name="appearance">Mesh and material changes prepared for this ingredient.</param>
        /// <param name="placement">Pose for an accidental ingredient relative to its support.</param>
        private void AttachIngredient(ObjectGrab grab, int magnet, ObjectFlag flag, ItemAppearanceChanges appearance, AssemblyContactPlacement placement = default)
        {
            bool first = parts.Count == 0;
            ObjectAssemblyPart part = grab.GetComponent<ObjectAssemblyPart>();
            if (part == null)
                part = grab.gameObject.AddComponent<ObjectAssemblyPart>();
            part.Attach(this, grab, magnet, appearance, flag, placement);
            parts.Add(part);
            IngredientRevision++;
            foreach (ObjectInteraction feature in features)
                if (feature is ObjectOutline outline)
                    outline.AddPart(part);
            if (!part.IsAccidental)
            {
                occupied[magnet] = true;
                placedIngredients++;
            }
            counts.TryGetValue(part.IngredientFlag, out int count);
            counts[part.IngredientFlag] = count + part.Units;
            IngredientUnits += part.Units;
            RefreshLocks();
            RefreshGeometry();
            pendingStart |= first;
            if (gameObject.activeInHierarchy)
                PublishPending();
        }

        /// <summary>Sends any pending start and completion signals for the current composition.</summary>
        internal void PublishPending()
        {
            // Clear each pending flag before a listener can start another interaction.
            if (pendingStart)
            {
                pendingStart = false;
                Signal(InteractionMoment.Started);
            }
            if (pendingCompletion)
            {
                pendingCompletion = false;
                Signal(InteractionMoment.Completed);
                if (Table != null)
                    Table.Complete(this);
            }
            ObjectGravityGenerator.IncludeSpawn(gameObject);
        }

        /// <summary>Updates quantity, mass and locks after an ingredient is detached or destroyed externally.</summary>
        /// <param name="part">Previously attached ingredient leaving this product.</param>
        internal void Remove(ObjectAssemblyPart part)
        {
            if (destroying || !parts.Remove(part))
                return;
            IngredientRevision++;
            if (!part.IsAccidental)
            {
                occupied[part.MagnetIndex] = false;
                placedIngredients--;
            }
            counts[part.IngredientFlag] -= part.Units;
            IngredientUnits -= part.Units;
            foreach (ObjectInteraction feature in features)
                if (feature is ObjectOutline outline)
                    outline.RemovePart(part);
            if (revising)
                return;
            RefreshLocks();
            RefreshGeometry();
            // Remove the empty product and free the station after the last ingredient leaves.
            if (parts.Count == 0 && Application.isPlaying)
            {
                ReleaseTable();
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
        }

        /// <summary>Reads the number of units assigned to one recipe flag.</summary>
        /// <param name="flag">Ingredient flag captured at insertion.</param>
        /// <returns>The logical units supplied by attached ingredients bearing that recipe flag.</returns>
        public int Count(ObjectFlag flag)
        {
            return flag != null && counts.TryGetValue(flag, out int count) ? count : 0;
        }

        /// <summary>Adds the flags captured from each ingredient that is still attached.</summary>
        /// <param name="destination">Set used for recipe and delivery checks.</param>
        internal void CollectIngredientFlags(HashSet<ObjectFlag> destination)
        {
            foreach (ObjectAssemblyPart part in parts)
                if (part != null && part.Product == this)
                    foreach (ObjectFlag flag in part.IngredientFlags)
                        if (flag != null)
                            destination.Add(flag);
        }

        /// <summary>Updates body mass and geometry caches only when the composition changes.</summary>
        private void RefreshGeometry()
        {
            // Ingredient mass remains part of the root body after its temporary collision shapes are retired.
            float mass = baseMass;
            foreach (ObjectAssemblyPart part in parts)
                mass += part.Mass;
            body.mass = mass;
            body.ResetCenterOfMass();
            body.ResetInertiaTensor();
            foreach (ObjectInteraction feature in features)
                switch (feature)
                {
                    case ObjectHover hover when hover.isActiveAndEnabled:
                        hover.Refresh();
                        break;
                    case ObjectContactModifier contact when contact.isActiveAndEnabled:
                        contact.RefreshGeometry();
                        break;
                    case ObjectElasticDeformation elastic:
                        elastic.RefreshGeometry();
                        break;
                    case ObjectDirtTrail dirt:
                        dirt.RefreshGeometry();
                        break;
                    case ObjectSpraySauce spray:
                        spray.RefreshGeometry();
                        break;
                    case ObjectGrab grab when grab.isActiveAndEnabled:
                        grab.RefreshCarryGeometry();
                        break;
                }
            SingleInteractionRegistry.Invalidate();
            Pickup?.RefreshGeometry();
        }

        /// <summary>Confirms completion and updates the body and locks before any pickup starts.</summary>
        internal void ConfirmPickup()
        {
            Pickup.Confirmed = true;
            RefreshLocks();
            RefreshGeometry();
        }

        /// <summary>Updates readiness, final appearance, ingredient colliders and the product's interaction locks.</summary>
        private void RefreshLocks()
        {
            if (features == null)
                return;
            RecipeReady = AssemblyIngredientSelection.Completes(settings, counts, occupied, placedIngredients > 0);
            if (!RecipeReady)
            {
                Pickup.Confirmed = false;
                pendingCompletion = false;
            }
            // A ready recipe can charge. Its finished look and interactions wait for confirmation.
            bool finalized = RecipeReady && Pickup.Confirmed;
            pendingCompletion |= finalized && !IsFinalized;
            IsFinalized = finalized;
            bool hideIngredients = completedLook.Refresh(this, out bool addedRenderers);
            // Before readiness, offer the newest optional ingredient first. Otherwise offer the newest part.
            RetrievalPart = null;
            foreach (ObjectAssemblyPart part in parts)
            {
                if (!RecipeReady && (RetrievalPart == null || part.IsOptional || !RetrievalPart.IsOptional))
                    RetrievalPart = part;
                part.SetCompletedAppearance(IsFinalized);
                part.SetGeometryHidden(hideIngredients);
                part.SetPhysicsSuppressed(IsFinalized);
            }
            foreach (ObjectInteraction feature in features)
            {
                if (feature == null || feature == this || feature is ObjectInteractionUnlock)
                    continue;
                if (addedRenderers && feature is ObjectOutline outline && outline.isActiveAndEnabled)
                    outline.Refresh();
                bool available = IsFinalized;
                foreach (AssemblyInteractionRule rule in settings.InteractionRules)
                    if (rule.Target == feature)
                    {
                        available = rule.RequireComplete ? IsFinalized : IngredientUnits >= rule.MinimumIngredients;
                        foreach (ItemFlagRequirement requirement in rule.Ingredients)
                            available &= AssemblyCapacity.Count(counts, requirement.Flags) >= requirement.Count;
                        break;
                    }
                // Early-use rules can open other interactions. Grab waits for finalization.
                feature.SetLocked(this, !available || feature is ObjectGrab && !IsFinalized);
            }
        }

        #endregion

        #region Dismantling

        /// <summary>Restores every ingredient, blocks immediate reinsertion and removes the product.</summary>
        /// <param name="ingredients">Reusable list for the detached ingredients.</param>
        /// <returns>True when the product was dismantled.</returns>
        internal bool Dismantle(List<ObjectGrab> ingredients)
        {
            if (!CanDismantle)
                return false;

            // Block reinsertion before reactivation restores the ingredients' normal interactions.
            CollectIngredients(ingredients);
            AssemblyDismantleMotion.BlockReinsertion(ingredients);
            ReleaseIngredientsForRevision();
            ReleaseTable();
            Destroy(gameObject);
            return true;
        }

        #endregion

        #region Recipe Revision

        /// <summary>Collects the attached ingredients in their original insertion order.</summary>
        /// <param name="destination">Reusable list cleared and populated with this product's suspended original Grabs.</param>
        internal void CollectIngredients(List<ObjectGrab> destination)
        {
            destination.Clear();
            foreach (ObjectAssemblyPart part in parts)
                if (part != null)
                    destination.Add(part.Grab);
        }

        /// <summary>Collects contact meshes for the station while the product is still being assembled.</summary>
        /// <param name="destination">List receiving the visible ingredient surface groups.</param>
        internal void CollectContactSurfaces(List<AssemblyContactSurface> destination)
        {
            if (!IsFinalized)
                foreach (ObjectAssemblyPart part in parts)
                    if (part != null && part.isActiveAndEnabled && part.ContactSurface != null)
                        destination.Add(part.ContactSurface);
        }

        /// <summary>Detaches all ingredients and keeps the empty product available in case a revision fails.</summary>
        internal void ReleaseIngredientsForRevision()
        {
            gameObject.SetActive(false);
            revising = true;
            // Let each parent change restore its part, then refresh the product once at the end.
            while (parts.Count > 0)
                parts[parts.Count - 1].transform.SetParent(null, true);
            revising = false;
            pendingStart = pendingCompletion = false;
            RefreshLocks();
            RefreshGeometry();
        }

        /// <summary>Puts the original ingredients back when a recipe revision fails and resumes the previous product.</summary>
        /// <param name="ingredients">Original ordered ingredient roots, excluding the newly offered object.</param>
        /// <param name="captured">Original ingredients that must keep their contact poses.</param>
        /// <returns>True when the previous recipe regained every ingredient and became active again.</returns>
        internal bool RestoreIngredientsAfterRevision(IReadOnlyList<ObjectGrab> ingredients, ISet<ObjectGrab> captured)
        {
            if (!AcceptSequence(ingredients, captured: captured))
                return false;
            // The restored composition already sent its events before the failed revision.
            pendingStart = pendingCompletion = false;
            gameObject.SetActive(true);
            return true;
        }

        #endregion

        #endregion
    }
}
