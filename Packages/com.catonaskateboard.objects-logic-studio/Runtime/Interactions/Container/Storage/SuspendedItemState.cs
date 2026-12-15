using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Saves and restores item state while it is stored or moved by a spawn animation.</summary>
    internal sealed class SuspendedItemState
    {
        #region State

        private readonly ObjectInteraction[] interactions;
        private readonly bool preserveOrders;
        private readonly bool[] interactionStates;
        private readonly int[][] unlockProgress;
        private readonly bool[] applied;
        private readonly bool[] appliedLocks;
        private readonly ObjectDialogue.StoredProgress?[] dialogueProgress;
        private readonly ObjectItem[] items;
        private readonly bool[] itemStates;
        private readonly Rigidbody[] bodies;
        private readonly CarryBodyState[] bodyStates;
        private readonly Collider[] colliders;
        private readonly bool[] colliderStates;

        #endregion

        #region Properties

        /// <summary>Root whose items, interactions and physics are paused.</summary>
        internal GameObject Root { get; }

        #endregion

        #region Methods

        #region Snapshot

        /// <summary>Records which components are active, along with physics and interaction progress.</summary>
        /// <param name="root">Item root, including any assembled ingredient hierarchy.</param>
        /// <param name="preserveOrders">Keep order-board slots assigned while a spawn path temporarily hides the root.</param>
        internal SuspendedItemState(GameObject root, bool preserveOrders = false)
        {
            // Save the component lists and their original states once when suspension starts.
            Root = root;
            this.preserveOrders = preserveOrders;
            interactions = root.GetComponentsInChildren<ObjectInteraction>(true);
            items = root.GetComponentsInChildren<ObjectItem>(true);
            bodies = root.GetComponentsInChildren<Rigidbody>(true);
            colliders = root.GetComponentsInChildren<Collider>(true);
            interactionStates = new bool[interactions.Length];
            unlockProgress = new int[interactions.Length][];
            applied = new bool[interactions.Length];
            appliedLocks = new bool[interactions.Length];
            dialogueProgress = new ObjectDialogue.StoredProgress?[interactions.Length];
            itemStates = new bool[items.Length];
            bodyStates = new CarryBodyState[bodies.Length];
            colliderStates = new bool[colliders.Length];
            // Save progress that an interaction might reset when it is disabled.
            for (int index = 0; index < interactions.Length; index++)
            {
                interactionStates[index] = interactions[index].enabled;
                if (interactions[index] is ObjectDialogue dialogue)
                    dialogueProgress[index] = dialogue.CaptureStoredProgress();
                if (interactions[index] is ObjectInteractionUnlock rule)
                {
                    unlockProgress[index] = rule.CaptureStoredProgress();
                    applied[index] = rule.IsApplied;
                    appliedLocks[index] = rule.HasAppliedLock;
                }
            }
            for (int index = 0; index < items.Length; index++)
                itemStates[index] = items[index].enabled;
            for (int index = 0; index < bodies.Length; index++)
                bodyStates[index] = new CarryBodyState(bodies[index]);
            for (int index = 0; index < colliders.Length; index++)
                colliderStates[index] = colliders[index].enabled;
        }

        #endregion

        #region Transfer

        /// <summary>Pauses item logic and physics before storage or a spawn animation moves the root.</summary>
        internal void Suspend()
        {
            foreach (ObjectItem item in items)
                if (item != null)
                    item.Spawn.Hold(true);
            // Keep order slots during brief spawn visibility changes when requested.
            if (preserveOrders)
                foreach (ObjectInteraction interaction in interactions)
                    if (interaction is ObjectAvailableOrders order)
                        order.HoldPresentation(true);
            // Pause interactions and physics even if the root is shown again while suspended.
            Root.SetActive(false);
            foreach (ObjectInteraction interaction in interactions)
                if (interaction != null && (!preserveOrders || interaction is not ObjectAvailableOrders))
                    interaction.enabled = false;
            foreach (ObjectItem item in items)
                if (item != null)
                    item.enabled = false;
            foreach (Collider collider in colliders)
                if (collider != null)
                    collider.enabled = false;
            foreach (Rigidbody body in bodies)
                if (body != null)
                {
                    body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                    body.isKinematic = true;
                    body.detectCollisions = false;
                    body.useGravity = false;
                    body.interpolation = RigidbodyInterpolation.None;
                }
        }

        /// <summary>Shows a suspended object on its spawn path and releases the hold on order slots.</summary>
        internal void Reveal()
        {
            // A later disable can now free the order-board slots as usual.
            Root.SetActive(true);
            if (preserveOrders)
                foreach (ObjectInteraction interaction in interactions)
                    if (interaction is ObjectAvailableOrders order)
                        order.HoldPresentation(false);
        }

        /// <summary>Restores the object's physics, component states and saved dialogue or unlock progress.</summary>
        internal void Restore()
        {
            foreach (ObjectItem item in items)
                if (item != null)
                    item.Spawn.Hold(true);
            // Restore while inactive so activation callbacks see all the original component settings.
            if (preserveOrders)
                foreach (ObjectInteraction interaction in interactions)
                    if (interaction is ObjectAvailableOrders order)
                        order.HoldPresentation(true);
            Root.SetActive(false);
            for (int index = 0; index < bodies.Length; index++)
                if (bodies[index] != null)
                    bodyStates[index].Restore(bodies[index], false);
            for (int index = 0; index < colliders.Length; index++)
                if (colliders[index] != null)
                    colliders[index].enabled = colliderStates[index];
            for (int index = 0; index < items.Length; index++)
                if (items[index] != null)
                    items[index].enabled = itemStates[index];
            for (int index = 0; index < interactions.Length; index++)
                if (interactions[index] != null)
                    interactions[index].enabled = interactionStates[index];
            Root.SetActive(true);
            foreach (ObjectItem item in items)
                if (item != null)
                    item.Spawn.Hold(false);
            // Restore progress after activation so startup cannot reset the saved values.
            for (int index = 0; index < interactions.Length; index++)
                switch (interactions[index])
                {
                    case ObjectAvailableOrders order when preserveOrders:
                        order.HoldPresentation(false);
                        break;
                    case ObjectInteractionUnlock rule:
                        rule.RestoreStoredProgress(unlockProgress[index], applied[index], appliedLocks[index]);
                        break;
                    case ObjectDialogue dialogue when dialogueProgress[index].HasValue:
                        dialogue.RestoreStoredProgress(dialogueProgress[index].Value);
                        break;
                }
        }

        #endregion

        #endregion
    }
}
