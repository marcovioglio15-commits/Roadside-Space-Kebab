using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shows scoop stock as floating items and releases or consumes them when taken.</summary>
    internal sealed class ScoopDisplay
    {
        #region Types

        /// <summary>Stores an item, its original physics and its floating motion settings.</summary>
        private readonly struct Portion
        {
            internal readonly ObjectItem Item;
            internal readonly Rigidbody Body;
            internal readonly CarryBodyState Original;
            internal readonly Vector3 Phase;
            internal readonly float Speed;
            internal readonly Collider[] Colliders;

            /// <summary>Saves the portion's physics and gives it its own motion phase.</summary>
            /// <param name="item">Item to attach to the magnet.</param>
            /// <param name="body">Rigidbody on the portion root, if present.</param>
            internal Portion(ObjectItem item, Rigidbody body)
            {
                Item = item;
                Body = body;
                Original = body != null ? new CarryBodyState(body) : default;
                Colliders = item.GetComponentsInChildren<Collider>(true);
                Phase = new Vector3(Random.value, Random.value, Random.value) * (Mathf.PI * 2f);
                Speed = Random.Range(0.78f, 1.22f);
            }
        }

        #endregion

        #region State

        private readonly ObjectDispenser owner;
        private readonly ScoopDisplaySettings settings;
        private readonly Portion[] portions;
        private readonly Quaternion rotation;
        private readonly GameObject restockPrefab;
        private readonly ObjectIdentity restockIdentity;
        private GameObject currentPrefab;
        private bool usingRestockPrefab;
        private readonly Vector3[] lastPositions;
        private readonly List<int> batch = new List<int>();
        private readonly HashSet<Collider> supplyColliders = new HashSet<Collider>();
        private Collider[] combinedTargets;
        private bool active = true;
        private int count;
        private ScoopDisplayAnchor anchor;
        private (Matrix4x4 Frame, Quaternion Rotation)? loweredFrame;

        #endregion

        #region Properties

        /// <summary>Number of portions on the display magnets.</summary>
        internal int Count => count;
        /// <summary>Number of portions scooped or withdrawn since this supply cycle began.</summary>
        internal int WithdrawnCount { get; private set; }
        /// <summary>Colliders counted as part of the dispenser when aiming at its supply.</summary>
        internal ISet<Collider> SupplyColliders => supplyColliders;
        /// <summary>World frame used by floating portions and the scoop animation.</summary>
        internal Pose SupplyPose => new Pose(Frame.MultiplyPoint3x4(Vector3.zero), FrameRotation);
        /// <summary>Matrix of the dispenser or its held lowered pose.</summary>
        private Matrix4x4 Frame => loweredFrame?.Frame ?? owner.transform.localToWorldMatrix;
        /// <summary>Rotation of the dispenser or its held lowered pose.</summary>
        private Quaternion FrameRotation => loweredFrame?.Rotation ?? owner.transform.rotation;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Starts a supply cycle and creates the first portions.</summary>
        /// <param name="owner">Dispenser that owns the display.</param>
        /// <param name="anchor">Optional contact slot captured when the stock was loaded.</param>
        internal ScoopDisplay(ObjectDispenser owner, ScoopDisplayAnchor anchor)
        {
            this.owner = owner;
            settings = owner.Settings.ScoopDisplay;
            this.anchor = settings.Placement == ScoopMagnetMode.ContactMagnet ? anchor : default;
            portions = new Portion[owner.Settings.Unlimited ? settings.VisibleCount : owner.Settings.Stock];
            lastPositions = new Vector3[portions.Length];
            rotation = owner.Settings.Prefab.transform.rotation;
            restockPrefab = settings.RestockPrefab != null ? settings.RestockPrefab : owner.Settings.Prefab;
            if (settings.RestockForNewContainer)
                restockIdentity = restockPrefab.GetComponent<ObjectIdentity>();
            // Spawn separate root objects so each portion can be targeted or carried on its own.
            Restock(initialSupply: true);
        }

        /// <summary>Moves the floating stock and removes items taken or moved by other interactions.</summary>
        internal void Tick()
        {
            if (count == 0)
                return;
            float time = Time.time * settings.Speed * (Mathf.PI * 2f);
            Matrix4x4 frame = Frame;
            Pose origin = owner.ScoopOrigin;
            Quaternion orientation = FrameRotation * origin.rotation * rotation;
            for (int index = 0; index < portions.Length; index++)
            {
                Portion portion = portions[index];
                if (ReferenceEquals(portion.Item, null))
                    continue;
                // Give up a slot when its item is gone or no longer under the display's control.
                if (portion.Item == null || !portion.Item.isActiveAndEnabled || portion.Item.IsConsumed || portion.Item.IsCarried
                    || portion.Body != null && !portion.Body.isKinematic
                    || (portion.Item.transform.position - lastPositions[index]).sqrMagnitude > 0.0004f)
                {
                    Remove(index, true);
                    continue;
                }
                // Give each portion sideways drift and a separate vertical bob.
                float localTime = time * portion.Speed;
                float orbit = localTime + portion.Phase.x;
                float bob = (Mathf.Sin(localTime * 1.32f + portion.Phase.y) + 1f) * 0.5f;
                if (settings.BobCrestPower > 1f)
                    bob = Mathf.Pow(bob, settings.BobCrestPower);
                Vector3 drift = Vector3.Scale(settings.Drift, new Vector3(
                    0.72f * Mathf.Sin(orbit) + 0.28f * Mathf.Sin(localTime * 0.58f + portion.Phase.z),
                    bob * 2f - 1f,
                    0.72f * Mathf.Cos(orbit) + 0.28f * Mathf.Sin(localTime * 0.86f + portion.Phase.y)));
                lastPositions[index] = frame.MultiplyPoint3x4(origin.position + origin.rotation * (Offset(index) + drift));
                portion.Item.transform.SetPositionAndRotation(lastPositions[index], orientation);
            }
        }

        /// <summary>Keeps the floating magnets at the lowered pose when the dispenser starts its return.</summary>
        internal void HoldLoweredFrame()
        {
            loweredFrame = (owner.transform.localToWorldMatrix, owner.transform.rotation);
        }

        /// <summary>Checks the readiness flags of every portion still displayed.</summary>
        /// <param name="flags">Any one of these flags completes a portion.</param>
        /// <returns>True when all displayed portions match. An empty display passes.</returns>
        internal bool AllReady(ObjectFlag[] flags)
        {
            foreach (Portion portion in portions)
                if (portion.Item != null && !portion.Item.Identity.Matches(flags))
                    return false;
            return true;
        }

        /// <summary>Ends the display and removes the portions still on its magnets.</summary>
        internal void Stop()
        {
            active = false;
            anchor.Source?.SupplyOccupancy(this, anchor.Index, false);
            // Release slot ownership before hiding and destroying each displayed item.
            for (int index = 0; index < portions.Length; index++)
                if (portions[index].Item != null)
                {
                    ObjectItem item = portions[index].Item;
                    Remove(index);
                    item.gameObject.SetActive(false);
                    Object.Destroy(item.gameObject);
                }
        }

        #endregion

        #region Stock

        /// <summary>Gets the aim targets for the dispenser and its stock, rebuilding them when stock changes.</summary>
        /// <returns>Dispenser colliders and current portion colliders.</returns>
        internal Collider[] Targets()
        {
            if (combinedTargets == null)
            {
                Collider[] baseTargets = owner.Colliders;
                combinedTargets = new Collider[baseTargets.Length + supplyColliders.Count];
                baseTargets.CopyTo(combinedTargets, 0);
                supplyColliders.CopyTo(combinedTargets, baseTargets.Length);
            }
            return combinedTargets;
        }

        /// <summary>Prevents the scooping container from colliding with displayed portions.</summary>
        /// <param name="pairs">Temporary collision exclusions for the scoop.</param>
        /// <param name="colliders">Colliders on the container.</param>
        internal void Ignore(CarryCollisions pairs, Collider[] colliders)
        {
            foreach (Portion portion in portions)
                if (portion.Item != null)
                    pairs.Add(colliders, portion.Colliders);
        }

        /// <summary>Ignores the dispenser and nearby stock while Grab lifts one portion.</summary>
        /// <param name="pairs">Temporary collision exclusions owned by Grab.</param>
        /// <param name="colliders">Colliders on the withdrawn portion.</param>
        internal void IgnorePickup(CarryCollisions pairs, Collider[] colliders)
        {
            pairs.Ignore(colliders, owner.transform);
            Ignore(pairs, colliders);
        }

        /// <summary>Finds the first displayed portion the container can accept.</summary>
        /// <param name="receiver">Container whose ingredient filter must match.</param>
        /// <param name="available">Skip items already reserved when true.</param>
        /// <returns>The first matching item, or null when none fit.</returns>
        internal ObjectItem Find(ObjectContainer receiver, bool available)
        {
            // Cooking and other modifications can change flags while an item stays on its magnet.
            foreach (Portion portion in portions)
                if (portion.Item != null && (!available || !portion.Item.IsReserved) && Matches(portion.Item, receiver))
                    return portion.Item;
            return null;
        }

        /// <summary>Checks whether an empty container can refill the display for its next scoop.</summary>
        /// <param name="receiver">Container attempting to scoop from the empty display.</param>
        /// <returns>True when the empty display has a restock prefab the container accepts.</returns>
        internal bool CanRestock(ObjectContainer receiver)
        {
            return active && count == 0 && receiver.FillCount == 0 && restockIdentity != null
                && restockIdentity.Matches(receiver.Settings.AllowedFlags, receiver.Settings.Match);
        }

        /// <summary>Fills the display from its original or restock prefab.</summary>
        /// <param name="initialSupply">Use the original prefab and clear the count for a new supply cycle.</param>
        internal void Restock(bool initialSupply = false)
        {
            // Choose the prefab and reset the pose only when opening a new supply cycle.
            if (initialSupply)
                loweredFrame = null;
            currentPrefab = initialSupply ? owner.Settings.Prefab : restockPrefab;
            usingRestockPrefab = !initialSupply && settings.RestockPrefab != null;
            if (initialSupply)
                WithdrawnCount = 0;
            for (int index = 0; index < portions.Length; index++)
                Spawn(index);
        }

        /// <summary>Frees a portion's slot and restores its body before Grab takes it.</summary>
        /// <param name="item">Original selected by the player.</param>
        internal void Withdraw(ObjectItem item)
        {
            int index = IndexOf(item);
            if (index >= 0)
                Remove(index, true);
        }

        /// <summary>Returns a former portion to a free magnet when it touches the dispenser again.</summary>
        /// <param name="grab">Grab component on the returning portion.</param>
        /// <param name="contact">Collider touched by the returned item.</param>
        /// <param name="entered">True for a new contact. A continuing contact requires a new release.</param>
        internal void Return(ObjectGrab grab, Collider contact, bool entered = false)
        {
            // Allow returns to empty stock while the dispenser is active and unlocked.
            if (!active || owner == null || !owner.isActiveAndEnabled || owner.IsLocked || count >= portions.Length
                || grab.IsHeld || grab.Item.IsReserved || grab.Item.IsConsumed || grab.Item.IsFloatingSupply
                || !entered && grab.ReleaseRevision == grab.ScoopReleaseRevision || !contact.transform.IsChildOf(owner.transform))
                return;
            // A returning object keeps its current identity and appearance.
            for (int index = 0; index < portions.Length; index++)
                if (ReferenceEquals(portions[index].Item, null))
                {
                    Attach(index, grab.Item);
                    return;
                }
        }

        /// <summary>Fills the container with compatible portions and applies the next stock level.</summary>
        /// <param name="output">First portion reserved for the scoop animation.</param>
        /// <param name="receiver">Container receiving the portions.</param>
        /// <param name="limit">Maximum portions to transfer in this scoop.</param>
        /// <returns>Number of portions counted in the container.</returns>
        internal int Take(ObjectItem output, ObjectContainer receiver, int limit)
        {
            int first = IndexOf(output);
            if (!active || first < 0 || limit <= 0 || !output.IsOwnedBy(receiver) || !Matches(output, receiver))
                return 0;

            // Pick the reserved item and any other compatible portions free to take.
            batch.Clear();
            batch.Add(first);
            for (int index = 0; index < portions.Length && batch.Count < limit; index++)
                if (index != first && portions[index].Item is ObjectItem item && item != null && !item.IsReserved && Matches(item, receiver))
                    batch.Add(index);

            // Check whether the next stock level can be reached without removing reserved items.
            int target = count - batch.Count;
            foreach (int step in settings.Steps)
                if (step < count)
                {
                    target = Mathf.Min(target, step);
                    break;
                }
            int removable = batch.Count;
            for (int index = 0; index < portions.Length && removable < count - target; index++)
                if (!batch.Contains(index) && portions[index].Item is ObjectItem item && item != null && !item.IsReserved)
                    removable++;
            if (removable < count - target)
                return 0;

            // Count only the scooped batch in the container, then remove any extra display stock.
            foreach (int index in batch)
            {
                receiver.RecordScoopPortion(portions[index].Item.gameObject);
                Consume(index);
            }
            for (int index = portions.Length - 1; count > target && index >= 0; index--)
                if (portions[index].Item is ObjectItem item && item != null && !item.IsReserved)
                    Consume(index);
            if (active && owner.Settings.Unlimited && settings.Steps.Length == 0)
                foreach (int index in batch)
                    if (ReferenceEquals(portions[index].Item, null))
                        Spawn(index);
            WithdrawnCount += batch.Count;
            return batch.Count;
        }

        /// <summary>Checks that a portion is still available and matches the container's filter.</summary>
        /// <param name="item">Portion currently on a magnet.</param>
        /// <param name="receiver">Container that will receive the portion.</param>
        /// <returns>True while the original is still usable and compatible.</returns>
        private static bool Matches(ObjectItem item, ObjectContainer receiver)
        {
            // Contact effects may change the flags between scoop start and the fill keyframe.
            return item.isActiveAndEnabled && !item.IsConsumed && !item.IsCarried
                && item.Identity.Matches(receiver.Settings.AllowedFlags, receiver.Settings.Match);
        }

        #endregion

        #region Magnets

        /// <summary>Moves the display's contact anchor and updates its occupied slot.</summary>
        /// <param name="value">Contact anchor captured from the loading item.</param>
        internal void SetAnchor(ScoopDisplayAnchor value)
        {
            // Free the old contact slot before marking the new one occupied.
            anchor.Source?.SupplyOccupancy(this, anchor.Index, false);
            anchor = value;
            if (active && count > 0)
                anchor.Source?.SupplyOccupancy(this, anchor.Index, true);
        }

        /// <summary>Gets the portion's local offset from the dispenser or contact slot.</summary>
        /// <param name="index">Portion being positioned.</param>
        /// <returns>Offset relative to the selected supply frame.</returns>
        private Vector3 Offset(int index)
        {
            return settings.Placement == ScoopMagnetMode.ContactMagnet && portions.Length == 1 ? Vector3.zero : settings.Magnets[index];
        }

        /// <summary>Frees the magnet, then consumes and destroys its portion.</summary>
        /// <param name="index">Occupied magnet being cleared.</param>
        private void Consume(int index)
        {
            // Restore body and ownership state before notifying other interactions of consumption.
            ObjectItem item = portions[index].Item;
            Remove(index);
            item.ConsumeSelf();
            Object.Destroy(item.gameObject);
        }

        /// <summary>Spawns a new portion at the chosen magnet and copies the loading ingredient data.</summary>
        /// <param name="index">Vacant magnet index.</param>
        private void Spawn(int index)
        {
            Pose origin = owner.ScoopOrigin;
            GameObject portion = Object.Instantiate(currentPrefab,
                Frame.MultiplyPoint3x4(origin.position + origin.rotation * Offset(index)), FrameRotation * origin.rotation * rotation);
            // Keep the new root in the dispenser's scene.
            if (portion.scene != owner.gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(portion, owner.gameObject.scene);
            if (usingRestockPrefab)
                portion.transform.localScale *= settings.RestockScale;
            // Record the loading ingredient for recipes while keeping the portion's own identity flags.
            ObjectItem item = portion.GetComponent<ObjectItem>();
            if (anchor.Ingredients != null)
                item.ApplyIngredient(anchor.Ingredients);
            Attach(index, item);
        }

        /// <summary>Puts a portion on a magnet and takes control of its pose.</summary>
        /// <param name="index">Vacant magnet index.</param>
        /// <param name="item">Active original entering the display.</param>
        private void Attach(int index, ObjectItem item)
        {
            // End gravity effects before saving the Rigidbody state to restore later.
            item.TryGetComponent(out Rigidbody body);
            if (body != null)
                ObjectGravityGenerator.Forget(body);
            Portion portion = new Portion(item, body);
            portions[index] = portion;
            // Include the portion in aim targets and mark the contact slot occupied.
            foreach (Collider collider in portion.Colliders)
                supplyColliders.Add(collider);
            combinedTargets = null;
            count++;
            anchor.Source?.SupplyOccupancy(this, anchor.Index, true);
            item.IsFloatingSupply = true;
            Pose origin = owner.ScoopOrigin;
            lastPositions[index] = Frame.MultiplyPoint3x4(origin.position + origin.rotation * Offset(index));
            item.transform.SetPositionAndRotation(lastPositions[index], FrameRotation * origin.rotation * rotation);
            if (body != null)
            {
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
                body.useGravity = false;
            }
            if (item.TryGetComponent(out ObjectGrab grab))
            {
                grab.ScoopSupply = this;
                grab.ScoopReleaseRevision = grab.ReleaseRevision;
            }
        }

        /// <summary>Frees one magnet and restores the portion's physics.</summary>
        /// <param name="index">Occupied magnet index.</param>
        /// <param name="departed">Whether an original left independently of a scoop or teardown.</param>
        private void Remove(int index, bool departed = false)
        {
            Portion portion = portions[index];
            portions[index] = default;
            foreach (Collider collider in portion.Colliders)
                supplyColliders.Remove(collider);
            combinedTargets = null;
            count--;
            if (count == 0)
                anchor.Source?.SupplyOccupancy(this, anchor.Index, false);
            if (departed)
                WithdrawnCount++;
            if (portion.Item != null)
                portion.Item.IsFloatingSupply = false;
            if (portion.Body != null)
                portion.Original.Restore(portion.Body, false);
            if (departed && count == 0)
                owner.NotifyScoopEmpty();
        }

        /// <summary>Finds the magnet holding this item instance.</summary>
        /// <param name="item">Original instance to locate.</param>
        /// <returns>Occupied slot index, or minus one when detached.</returns>
        private int IndexOf(ObjectItem item)
        {
            if (item != null)
                for (int index = 0; index < portions.Length; index++)
                    if (portions[index].Item == item)
                        return index;
            return -1;
        }

        #endregion

        #endregion
    }
}
