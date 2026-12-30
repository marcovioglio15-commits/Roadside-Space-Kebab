using CatOnASkateboard.StudioIdentity;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores an attached ingredient's flags and component state so it can become a separate item again.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class ObjectAssemblyPart : MonoBehaviour
    {
        #region State

        private ObjectAssemblyProduct product;
        private ObjectInteraction[] features;
        private bool[] enabledFeatures;
        private Collider[] colliders;
        private bool[] enabledColliders;
        private ObjectItem[] items;
        private bool[] enabledItems;
        private Rigidbody body;
        private CarryBodyState original;
        private GameObject geometry;
        private Vector3 originalScale;
        private string originalName;
        private bool attached;
        private bool physicsSuppressed;
        private ItemAppearanceChanges appearance;
        private ItemAppearanceChanges completedAppearance;
        private bool completed;
        private AssemblyPartVisibility visibility;
        private AssemblyPartMotion motion;
        private AssemblyContactPlacement contactPlacement;
        private readonly Dictionary<Collider, Collider> shapes = new Dictionary<Collider, Collider>();
        private ObjectFlag[] ingredientFlags = System.Array.Empty<ObjectFlag>();

        #endregion

        #region Properties

        /// <summary>Product currently owning the ingredient, or null after detachment.</summary>
        public ObjectAssemblyProduct Product => attached ? product : null;
        /// <summary>Recipe flag recorded at insertion, independent of later product flag changes.</summary>
        public ObjectFlag IngredientFlag { get; private set; }
        /// <summary>Flags recorded at insertion, including the recipe flags of a nested product.</summary>
        internal IReadOnlyList<ObjectFlag> IngredientFlags => ingredientFlags;
        /// <summary>Ingredient units read from Grab when the item entered the recipe.</summary>
        public int Units { get; private set; }
        /// <summary>Occupied slot in the product's recipe layout.</summary>
        public int MagnetIndex { get; private set; }
        /// <summary>Mass contributed to the assembled body's total.</summary>
        public float Mass { get; private set; }
        /// <summary>Original pickup binding available while ingredient interactions are suspended.</summary>
        internal ObjectGrab Grab { get; private set; }
        /// <summary>Whether the finished recipe can omit this ingredient.</summary>
        internal bool IsOptional { get; private set; }
        /// <summary>Whether this part joined at its point of contact instead of occupying a placement slot.</summary>
        internal bool IsAccidental { get; private set; }
        /// <summary>Query geometry kept with the displayed ingredient while it participates.</summary>
        internal AssemblyContactSurface ContactSurface { get; private set; }
        /// <summary>Whether this is the ingredient the player can pick up from the incomplete product.</summary>
        internal bool CanRetrieve => product != null && product.RetrievalPart == this && isActiveAndEnabled
            && product.Available(InteractionChannels.Assembly) && !product.Item.IsReserved && !product.Item.IsCarried
            && Grab != null && !Grab.IsLocked && Grab.ToolAllowed;

        #endregion

        #region Methods

        #region Ownership

        /// <summary>Moves an accepted ingredient into a magnet and gives its collision shapes to the product.</summary>
        /// <param name="owner">Validated product accepting the ingredient.</param>
        /// <param name="grab">Accepted ingredient with its original Grab and body.</param>
        /// <param name="index">Empty compatible magnet selected by the recipe.</param>
        /// <param name="changes">Validated ingredient appearance applied before creating collision proxies.</param>
        /// <param name="flag">Single recipe category chosen for this ingredient.</param>
        /// <param name="placement">Pose on the supporting ingredient, if the part joined by contact.</param>
        internal void Attach(ObjectAssemblyProduct owner, ObjectGrab grab, int index, ItemAppearanceChanges changes, ObjectFlag flag,
            AssemblyContactPlacement placement)
        {
            // End carry and docking first so detachment can restore the item's usual physics.
            grab.Cancel();
            grab.Dock?.Release();
            grab.ScoopSupply?.Withdraw(grab.Item);
            if (grab.TryGetComponent(out ObjectAssemblyProduct ingredient))
                ingredient.ReleaseTable();
            appearance = changes;
            appearance.Commit();
            product = owner;
            Grab = grab;
            IngredientFlag = flag;
            AssemblyIngredient row = AssemblyIngredientSelection.FindRow(owner.Settings, flag);
            IsOptional = row.Kind != AssemblyIngredientKind.Required;
            IsAccidental = row.Kind == AssemblyIngredientKind.Accidental;
            // Save all recipe flags for delivery checks. One selected flag counts toward the current row.
            HashSet<ObjectFlag> flags = new HashSet<ObjectFlag>(grab.Item.Identity.ActiveFlags);
            grab.Item.CollectRecipeFlags(flags);
            ingredientFlags = new ObjectFlag[flags.Count];
            flags.CopyTo(ingredientFlags);
            Units = grab.Units;
            MagnetIndex = index;
            body = grab.Body;
            ObjectGravityGenerator.Forget(body);
            original = new CarryBodyState(body);
            Mass = body.mass;
            originalScale = transform.localScale;
            originalName = gameObject.name;
            features = GetComponentsInChildren<ObjectInteraction>(true);
            items = GetComponentsInChildren<ObjectItem>(true);
            colliders = GetComponentsInChildren<Collider>(true);
            enabledFeatures = new bool[features.Length];
            enabledItems = new bool[items.Length];
            enabledColliders = new bool[colliders.Length];
            for (int entry = 0; entry < features.Length; entry++)
            {
                enabledFeatures[entry] = features[entry].enabled;
                features[entry].enabled = false;
            }
            for (int entry = 0; entry < items.Length; entry++)
            {
                enabledItems[entry] = items[entry].enabled;
                items[entry].enabled = false;
            }

            // Keep the ingredient visible and place it on the magnet or at its mesh contact.
            AssemblyMagnet magnet = index >= 0 ? owner.Settings.Magnets[index] : null;
            if (magnet?.CompletedAppearance.HasChanges == true)
                ItemAppearanceChanges.TryPrepare(grab.Item, magnet.CompletedAppearance, out completedAppearance, out _);
            Pose incoming = new Pose(transform.position, transform.rotation);
            Vector3 incomingScale = (owner.transform.worldToLocalMatrix * transform.localToWorldMatrix).lossyScale;
            transform.SetParent(owner.transform, IsAccidental);
            if (!IsAccidental)
            {
                gameObject.name = magnet.Name;
                transform.SetLocalPositionAndRotation(magnet.Position, Quaternion.Euler(magnet.Rotation));
                transform.localScale = Vector3.Scale(originalScale, magnet.Scale);
            }
            else if (placement.Support != null)
            {
                contactPlacement = placement;
                placement.Place(transform);
            }
            // Accidental ingredients keep their mesh for contact checks without blocking new pieces.
            if (!IsAccidental)
                geometry = AssemblyGeometry.Create(transform, colliders, shapes);
            for (int entry = 0; entry < colliders.Length; entry++)
            {
                enabledColliders[entry] = colliders[entry].enabled;
                colliders[entry].enabled = false;
            }
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.useGravity = false;
            body.detectCollisions = false;
            body.interpolation = RigidbodyInterpolation.None;
            physicsSuppressed = false;
            attached = true;
            RefreshPhysics();
            ContactSurface = new AssemblyContactSurface(transform, shapes.Values);
            if (!IsAccidental && owner.Table != null && owner.Table.Settings.AnimatePlacement)
                motion = new AssemblyPartMotion(transform, geometry.transform, incoming, incomingScale, owner.Table.Settings.PlacementDuration);
        }

        /// <summary>Moves this part to its magnet or follows its supporting ingredient until it settles.</summary>
        private void LateUpdate()
        {
            if (motion != null && (!attached || product == null || geometry == null || motion.Tick()))
                motion = null;
            Transform support = contactPlacement.Support;
            if (support == null || !attached)
                return;
            if (!support.TryGetComponent(out ObjectAssemblyPart part) || part.Product != product)
            {
                contactPlacement = default;
                return;
            }
            contactPlacement.Place(transform);
            if (part.motion == null && part.contactPlacement.Support == null)
                contactPlacement = default;
        }

        /// <summary>Restores standalone behavior when an external operation removes this ingredient from its product.</summary>
        private void OnTransformParentChanged()
        {
            if (attached && product != null && transform.parent != product.transform)
                Detach();
        }

        /// <summary>Restores this ingredient before its original Grab captures standalone physics.</summary>
        /// <returns>True when the ingredient detached without bypassing a product or tool restriction.</returns>
        internal bool ReleaseForPickup()
        {
            // Changing the parent triggers Detach before Grab starts.
            if (!CanRetrieve)
                return false;
            transform.SetParent(null, true);
            return !attached;
        }

        /// <summary>Turns off the collision copy while the ingredient object is disabled.</summary>
        private void OnDisable()
        {
            if (geometry != null)
                geometry.SetActive(false);
        }

        /// <summary>Restores existing proxy geometry after the ingredient becomes visible again.</summary>
        private void OnEnable()
        {
            RefreshPhysics();
        }

        /// <summary>Turns collision copies off when the finished product takes over with its own colliders.</summary>
        /// <param name="suppressed">Whether the owning recipe is complete.</param>
        internal void SetPhysicsSuppressed(bool suppressed)
        {
            // The original body stays suspended in both cases.
            if (physicsSuppressed != suppressed)
            {
                physicsSuppressed = suppressed;
                foreach (Collider shape in shapes.Values)
                    if (shape != null)
                        shape.enabled = !suppressed;
            }
            RefreshPhysics();
        }

        /// <summary>Keeps collision copies active only while this ingredient belongs to an active, unfinished product.</summary>
        private void RefreshPhysics()
        {
            if (geometry != null)
                geometry.SetActive(attached && !physicsSuppressed && isActiveAndEnabled && product != null && product.enabled);
        }

        /// <summary>Finds the product-owned counterpart of an original ingredient collider.</summary>
        /// <param name="source">Original shape available on the ingredient.</param>
        /// <returns>Collider copy, or null with no attached copy for this source.</returns>
        internal Collider Proxy(Collider source)
        {
            // Mesh effects can use the copy while the original collider stays disabled.
            return attached && source != null && shapes.TryGetValue(source, out Collider proxy) ? proxy : null;
        }

        /// <summary>Switches between the ingredient's placed look and its finalized look.</summary>
        /// <param name="value">Whether the recipe is finalized.</param>
        internal void SetCompletedAppearance(bool value)
        {
            if (completedAppearance == null || completed == value)
                return;
            completed = value;
            if (value)
                completedAppearance.Commit();
            else
                completedAppearance.Restore();
        }

        /// <summary>Suppresses ingredient geometry when its product displays a replacement mesh.</summary>
        /// <param name="hidden">Whether completion currently replaces this ingredient's visuals.</param>
        internal void SetGeometryHidden(bool hidden)
        {
            // Find the renderers the first time this ingredient needs hiding.
            if (hidden)
                visibility ??= new AssemblyPartVisibility(transform);
            visibility?.SetHidden(hidden);
        }

        /// <summary>Updates the surviving product when an ingredient is explicitly destroyed.</summary>
        private void OnDestroy()
        {
            SetGeometryHidden(false);
            if (!attached)
                return;
            attached = false;
            RemoveGeometry();
            if (product != null)
                product.Remove(this);
        }

        /// <summary>Removes the collision copy and restores the ingredient's name, look, body and interactions.</summary>
        private void Detach()
        {
            // Remove the collision copy before turning the original shapes back on.
            motion = null;
            contactPlacement = default;
            attached = false;
            RemoveGeometry();
            product.Remove(this);
            product = null;
            SetGeometryHidden(false);
            SetCompletedAppearance(false);
            completedAppearance = null;
            appearance.Restore();
            appearance = null;
            transform.localScale = originalScale;
            gameObject.name = originalName;
            if (body != null)
                original.Restore(body, false);
            for (int entry = 0; entry < colliders.Length; entry++)
                if (colliders[entry] != null)
                    colliders[entry].enabled = enabledColliders[entry];
            for (int entry = 0; entry < items.Length; entry++)
                if (items[entry] != null)
                    items[entry].enabled = enabledItems[entry];
            for (int entry = 0; entry < features.Length; entry++)
                if (features[entry] != null)
                    features[entry].enabled = enabledFeatures[entry];
        }

        /// <summary>Disables and destroys the collision objects made for this ingredient.</summary>
        private void RemoveGeometry()
        {
            ContactSurface?.Release();
            ContactSurface = null;
            shapes.Clear();
            // Disable the shapes now because Destroy runs at the end of the frame.
            if (geometry == null)
                return;
            geometry.SetActive(false);
            Destroy(geometry);
            geometry = null;
        }

        #endregion

        #endregion
    }
}
