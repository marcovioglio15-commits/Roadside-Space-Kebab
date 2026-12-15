using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Holds one item at a contact magnet and restores its physics on release.</summary>
    internal sealed class ContactMagnetLease
    {
        #region State

        internal readonly ObjectItem Item;
        internal readonly int Index;
        internal readonly ContactModificationRun Rule;
        private readonly Transform owner;
        private readonly Transform parent;
        private readonly Rigidbody body;
        private readonly CarryBodyState physics;
        private readonly ContactMagnetSettings settings;
        private readonly Vector3 position;
        private readonly Quaternion rotation;
        private readonly int spawn;
        private readonly Bounds shape;
        private readonly Vector3 scale;
        private readonly Vector3 offset;
        private readonly ContactMagnetPlacement placement;
        private readonly System.Collections.Generic.List<ContactMagnetLease> held;
        private Matrix4x4 frame;
        private Matrix4x4 parentFrame;
        private float elapsed;
        private bool ready;

        #endregion
        #region Properties

        /// <summary>Whether the item and owner still exist in the same spawn and hierarchy.</summary>
        internal bool Alive => Item != null && Item.isActiveAndEnabled && !Item.IsConsumed && Item.Spawn.Index == spawn
            && owner != null && Item.transform.parent == parent;
        /// <summary>Whether attraction reached the docking pose.</summary>
        internal bool Ready => ready;
        /// <summary>World target pose, including the offset for a shared slot.</summary>
        internal Pose TargetPose => new Pose(TargetPosition, TargetRotation);
        /// <summary>Local collision volume cached at acquisition.</summary>
        internal Bounds Shape => shape;
        /// <summary>Reserved final collision volume used by other docking operations.</summary>
        internal Bounds TargetBounds => ContactMagnetPlacement.TransformBounds(shape, Matrix4x4.TRS(TargetPosition, TargetRotation, scale));
        /// <summary>Current item bounds used to avoid overlaps while docking.</summary>
        internal Bounds CurrentBounds => ContactMagnetPlacement.TransformBounds(shape, Item.transform.localToWorldMatrix);
        /// <summary>Estimated seconds before this slot's current item finishes.</summary>
        internal float Remaining => (ready || settings.Instant ? 0f : Mathf.Max(0f, settings.Duration - elapsed)) + Rule.Remaining(Item);
        /// <summary>World target position as the magnet owner moves.</summary>
        private Vector3 TargetPosition => owner.TransformPoint(settings.Magnets[Index].Position + offset);
        /// <summary>Item orientation following the selected slot.</summary>
        private Quaternion TargetRotation => owner.rotation * Quaternion.Euler(settings.Magnets[Index].Rotation);

        #endregion
        #region Methods
        #region Motion

        /// <summary>Saves the item's physics and starts moving it toward the magnet.</summary>
        /// <param name="item">Accepted contact participant.</param>
        /// <param name="root">Owner defining the local slot pose.</param>
        /// <param name="configuration">Attraction timing and configured slots.</param>
        /// <param name="index">Claimed magnet slot.</param>
        /// <param name="rule">Modification that controls when the slot is released.</param>
        /// <param name="shape">Cached item-local collision volume.</param>
        /// <param name="offset">Owner-local offset keeping shared occupants separate.</param>
        /// <param name="placement">Search for poses clear of other docked items.</param>
        /// <param name="held">Other active docking operations.</param>
        internal ContactMagnetLease(ObjectItem item, Transform root, ContactMagnetSettings configuration, int index, ContactModificationRun rule, Bounds shape, Vector3 offset, ContactMagnetPlacement placement, System.Collections.Generic.List<ContactMagnetLease> held)
        {
            // Remember the spawn, parent and physics so release affects the right item.
            this.shape = shape;
            this.offset = offset;
            this.placement = placement;
            this.held = held;
            scale = item.transform.lossyScale;
            Rule = rule;
            Item = item;
            Index = index;
            owner = root;
            settings = configuration;
            parent = item.transform.parent;
            position = item.transform.position;
            rotation = item.transform.rotation;
            spawn = item.Spawn.Index;
            body = item.GetComponent<Rigidbody>();
            if (body != null)
            {
                physics = new CarryBodyState(body);
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
                body.useGravity = false;
            }
            Tick(0f);
        }

        /// <summary>Moves the item toward its magnet and follows the owner once settled.</summary>
        /// <param name="delta">Game time since the previous update.</param>
        internal void Tick(float delta)
        {
            // Skip a pose write when the item is settled and neither transform frame has moved.
            if (ready && frame == owner.localToWorldMatrix && parentFrame == (parent != null ? parent.localToWorldMatrix : Matrix4x4.identity))
                return;
            elapsed += delta;
            float progress = settings.Instant ? 1f : Mathf.Clamp01(elapsed / settings.Duration);
            float blend = Mathf.SmoothStep(0f, 1f, progress);
            Quaternion orientation = Quaternion.Slerp(rotation, TargetRotation, blend);
            // Mark the item ready only when it reaches the reserved position.
            if (!placement.TryPlace(shape, Vector3.Lerp(position, TargetPosition, blend), orientation, scale, held, this, out Vector3 placed))
                return;
            Item.transform.SetPositionAndRotation(placed, orientation);
            if (progress < 1f || (placed - TargetPosition).sqrMagnitude > 0.000001f)
                return;
            frame = owner.localToWorldMatrix;
            parentFrame = parent != null ? parent.localToWorldMatrix : Matrix4x4.identity;
            ready = true;
        }

        /// <summary>Restores saved physics when the magnet gives up the item.</summary>
        internal void Release()
        {
            // Skip destroyed bodies and items already reused for a different spawn.
            if (Item == null)
                return;
            if (body != null && Item.Spawn.Index == spawn)
                physics.Restore(body, false);
        }

        #endregion
        #endregion
    }
}
