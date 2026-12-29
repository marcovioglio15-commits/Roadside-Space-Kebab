using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Holds the pose and shared visuals of one ingredient waiting for a recipe.</summary>
    internal sealed class AssemblyIngredientDock
    {
        #region State

        private static ulong sequence;
        private Rigidbody body;
        private ulong placed;
        private bool optional;
        private CarryBodyState originalBody;
        private Transform parent;
        private Vector3 originalScale;
        private Vector3 snappedScale;
        private Pose pose;
        private Pose start;
        private Pose target;
        private Vector3 targetScale;
        private float started;
        private float duration;
        private bool settled;
        private ItemAppearanceChanges appearance;
        private bool hidesItemFill;

        #endregion

        #region Properties

        /// <summary>Station where the ingredient is waiting.</summary>
        internal ObjectAssemblyStation Station { get; private set; }
        /// <summary>Ingredient kept available to the table even when its magnet is out of contact range.</summary>
        internal ObjectGrab Ingredient { get; private set; }
        /// <summary>Original main mesh branch, which the preview can hide.</summary>
        internal Transform PrimaryMesh { get; private set; }
        /// <summary>Query geometry that uses the ingredient's current preview mesh.</summary>
        internal AssemblyContactSurface ContactSurface { get; private set; }

        #endregion

        #region Methods

        #region Eligibility

        /// <summary>Checks whether this table can consider the ingredient for contact insertion.</summary>
        /// <param name="station">Station checking the contact.</param>
        /// <param name="ingredient">Object the station wants to insert.</param>
        /// <returns>True if the ingredient is free or already waiting on the same table.</returns>
        internal static bool Allows(ObjectAssemblyStation station, ObjectGrab ingredient)
        {
            // Recipes on the same table share the placement. Other tables must wait.
            return ingredient != null && !ingredient.RequiresAssemblyPlacement
                && (!station.Settings.IgnoreCarriedIngredients || !ingredient.IsHeld)
                && (ingredient.Dock == null || ingredient.Dock.Station != null
                    && ingredient.Dock.Station.gameObject == station.gameObject)
                && (!ingredient.IsHeld || ingredient.Dock == null
                    && (!ingredient.TryGetComponent(out ObjectAssemblyProduct product) || !product.Settings.WaitForNextIngredient));
        }

        /// <summary>Lets go if the item moved or can no longer wait on this magnet.</summary>
        /// <param name="station">Station checking the placement again.</param>
        /// <returns>Item that left the magnet, or null if none was released.</returns>
        internal ObjectItem Refresh(ObjectAssemblyStation station)
        {
            // Treat a move by another interaction as a removal from the magnet.
            if (Ingredient == null)
            {
                Release();
                return null;
            }
            if (station != null && Ingredient.Dock == this && body != null && body.isKinematic
                && Ingredient.transform.parent == parent && AtPose() && station.CanPreview(Ingredient))
                return null;
            ObjectItem withdrawn = Ingredient.Item;
            Release();
            return withdrawn;
        }

        /// <summary>Checks that physics, transform and scale still match the pose this magnet set.</summary>
        /// <returns>True if no other operation moved the ingredient.</returns>
        private bool AtPose()
        {
            // Leave room for rounding when Unity converts between transform and body poses.
            return (Ingredient.transform.position - pose.position).sqrMagnitude < 0.000001f
                && (body.position - pose.position).sqrMagnitude < 0.000001f
                && Quaternion.Angle(Ingredient.transform.rotation, pose.rotation) < 0.01f
                && Quaternion.Angle(body.rotation, pose.rotation) < 0.01f
                && (Ingredient.transform.localScale - snappedScale).sqrMagnitude < 0.000001f;
        }

        /// <summary>Prefers optional ingredients for removal, then the most recently placed.</summary>
        /// <param name="other">Other magnet being considered for pickup.</param>
        /// <returns>True if the player should pick up this ingredient first.</returns>
        internal bool RetrievesBefore(AssemblyIngredientDock other)
        {
            return optional != other.optional ? optional : placed > other.placed;
        }

        #endregion

        #region Placement

        /// <summary>Places a waiting ingredient using the station's pose and timing settings.</summary>
        /// <param name="station">Station with the planned magnet position.</param>
        /// <param name="ingredient">Loose object that can wait on this table.</param>
        /// <param name="index">Magnet index in the proposed recipe.</param>
        /// <param name="optionalIngredient">True if the recipe row is optional and can be retrieved first.</param>
        internal void Snap(ObjectAssemblyStation station, ObjectGrab ingredient, int index, bool optionalIngredient)
        {
            // Only a loose piece can take a waiting magnet. It keeps its other cards.
            if (Ingredient != null || ingredient.Dock != null || ingredient.IsHeld || !station.CanPreview(ingredient))
                return;
            AssemblyMagnet magnet = station.Template.Settings.Magnets[index];
            Station = station;
            Ingredient = ingredient;
            placed = ++sequence;
            optional = optionalIngredient;
            PrimaryMesh = ItemAppearanceBindings.PrimaryMesh(ingredient.Item);
            ingredient.Dock = this;
            body = ingredient.Body;
            ObjectGravityGenerator.Forget(body);
            originalBody = new CarryBodyState(body);
            parent = ingredient.transform.parent;
            originalScale = ingredient.transform.localScale;
            // Convert the recipe magnet into world pose and the ingredient's parent scale.
            Quaternion rotation = station.transform.rotation * Quaternion.Euler(station.Settings.OutputRotation);
            Matrix4x4 output = Matrix4x4.TRS(station.OutputPosition, rotation, station.OutputScale);
            Matrix4x4 local = Matrix4x4.TRS(magnet.Position, Quaternion.Euler(magnet.Rotation), Vector3.Scale(originalScale, magnet.Scale));
            Matrix4x4 world = output * local;
            snappedScale = (parent != null ? parent.worldToLocalMatrix * world : world).lossyScale;
            pose = new Pose(output.MultiplyPoint3x4(magnet.Position), rotation * Quaternion.Euler(magnet.Rotation));
            target = pose;
            targetScale = snappedScale;
            start = new Pose(ingredient.transform.position, ingredient.transform.rotation);
            duration = station.Settings.AnimatePlacement ? station.Settings.PlacementDuration : 0f;
            started = Time.time;
            settled = false;
            pose = start;
            snappedScale = originalScale;
            // Hold the body with kinematic motion and keep its colliders available for the next contact.
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            // Start the move from the visible pose, which can lag behind the last physics step.
            body.position = start.position;
            body.rotation = start.rotation;
            ingredient.transform.SetPositionAndRotation(start.position, start.rotation);
            ContactSurface = new AssemblyContactSurface(ingredient.transform, ingredient.Colliders);
            Tick();
        }

        /// <summary>Moves the ingredient toward the magnet while it still follows this placement.</summary>
        internal void Tick()
        {
            if (settled || Ingredient == null || body == null || !body.isKinematic || !AtPose())
                return;
            float amount = duration > 0f ? Mathf.SmoothStep(0f, 1f, (Time.time - started) / duration) : 1f;
            pose = new Pose(Vector3.Lerp(start.position, target.position, amount), Quaternion.Slerp(start.rotation, target.rotation, amount));
            snappedScale = Vector3.Lerp(originalScale, targetScale, amount);
            Ingredient.transform.SetPositionAndRotation(pose.position, pose.rotation);
            Ingredient.transform.localScale = snappedScale;
            body.position = pose.position;
            body.rotation = pose.rotation;
            settled = amount >= 1f;
        }

        /// <summary>Restores the ingredient's visuals and body settings when it leaves the magnet.</summary>
        internal void Release()
        {
            ContactSurface?.Release();
            ContactSurface = null;
            appearance?.Restore();
            appearance = null;
            SetItemFillSuppressed(false);
            hidesItemFill = false;
            // Clear the ingredient's magnet link before restoring scale and body state.
            if (Ingredient != null && Ingredient.Dock == this)
                Ingredient.Dock = null;
            if (Ingredient != null)
            {
                if ((Ingredient.transform.localScale - snappedScale).sqrMagnitude < 0.000001f)
                    Ingredient.transform.localScale = originalScale;
                // Keep physics as it is if another interaction already moved the body or picked it up.
                if (body != null && body.isKinematic && !Ingredient.IsHeld)
                    originalBody.Restore(body, false);
            }
            Ingredient = null;
            Station = null;
            body = null;
            parent = null;
            PrimaryMesh = null;
        }

        #endregion

        #region Appearance

        /// <summary>Shows the original visuals while the table checks another recipe or prepares insertion.</summary>
        internal void SuspendAppearance()
        {
            appearance?.Restore();
        }

        /// <summary>Restores the shared recipe preview after checking the original visuals.</summary>
        internal void ResumeAppearance()
        {
            appearance?.Commit();
            SetItemFillSuppressed(hidesItemFill);
        }

        /// <summary>Prepares matching visual changes while the ingredient shows its original mesh.</summary>
        /// <param name="settings">Appearance shared by the remaining recipes, which may have no changes.</param>
        internal void PrepareAppearance(ItemAppearanceSettings settings)
        {
            appearance = null;
            if (settings.HasChanges)
                ItemAppearanceChanges.TryPrepare(Ingredient.Item, settings, out appearance, out _);
            hidesItemFill = appearance != null && settings.Meshes.Length > 0;
        }

        /// <summary>Hides container display pieces when a shared mesh change takes their place.</summary>
        /// <param name="suppressed">True to hide the container's display pieces.</param>
        private void SetItemFillSuppressed(bool suppressed)
        {
            if (Ingredient == null || Ingredient.CarryContainers == null)
                return;
            foreach (ObjectContainer container in Ingredient.CarryContainers)
                if (container != null)
                    container.SetItemFillSuppressed(suppressed);
        }

        /// <summary>Prepares the chosen recipe's changes from the original mesh and puts the preview back.</summary>
        /// <param name="ingredient">Ingredient about to join the recipe.</param>
        /// <param name="settings">Visual changes set by the selected recipe.</param>
        /// <param name="changes">Prepared changes with the ingredient's original visual state.</param>
        /// <returns>True if all target meshes and renderers were found.</returns>
        internal static bool TryPrepareAppearance(ObjectGrab ingredient, ItemAppearanceSettings settings, out ItemAppearanceChanges changes)
        {
            ingredient.Dock?.SuspendAppearance();
            try
            {
                return ItemAppearanceChanges.TryPrepare(ingredient.Item, settings, out changes, out _);
            }
            finally
            {
                ingredient.Dock?.ResumeAppearance();
            }
        }

        #endregion

        #endregion
    }
}
