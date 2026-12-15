using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps one slice inactive while the carry group uses copies of its colliders.</summary>
    internal sealed class SliceCarryPart
    {
        #region State

        private readonly GameObject output;
        private readonly ObjectInteraction[] features;
        private readonly bool[] enabledFeatures;
        private readonly ObjectItem[] items;
        private readonly bool[] enabledItems;
        private readonly Collider[] colliders;
        private readonly bool[] enabledColliders;
        private readonly CarryBodyState original;
        private readonly GameObject geometry;
        private readonly Collider[] carryShapes;

        #endregion

        #region Properties

        /// <summary>Original Rigidbody to restore when the slice leaves the group.</summary>
        internal Rigidbody Body { get; }
        /// <summary>Original colliders restored on release.</summary>
        internal Collider[] Colliders => colliders;

        #endregion

        #region Methods

        #region Ownership

        /// <summary>Saves the slice's state and builds collider copies for the group to carry.</summary>
        /// <param name="created">Cut output already parented to the inactive carry group.</param>
        internal SliceCarryPart(GameObject created)
        {
            output = created;
            Body = created.GetComponent<Rigidbody>();
            original = new CarryBodyState(Body);
            features = created.GetComponentsInChildren<ObjectInteraction>(true);
            items = created.GetComponentsInChildren<ObjectItem>(true);
            colliders = created.GetComponentsInChildren<Collider>(true);
            enabledFeatures = new bool[features.Length];
            enabledItems = new bool[items.Length];
            enabledColliders = new bool[colliders.Length];
            // Disable the piece's interactions so only the group responds to input while held.
            for (int index = 0; index < features.Length; index++)
            {
                enabledFeatures[index] = features[index].enabled;
                features[index].enabled = false;
            }
            for (int index = 0; index < items.Length; index++)
            {
                enabledItems[index] = items[index].enabled;
                items[index].enabled = false;
            }
            // Copy shape and placement before disabling the piece's own colliders.
            geometry = AssemblyGeometry.Create(created.transform, colliders, new Dictionary<Collider, Collider>());
            carryShapes = geometry.GetComponentsInChildren<Collider>(true);
            for (int index = 0; index < colliders.Length; index++)
            {
                enabledColliders[index] = colliders[index].enabled;
                colliders[index].enabled = false;
            }
            Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            Body.isKinematic = true;
            Body.detectCollisions = false;
            Body.useGravity = false;
            Body.interpolation = RigidbodyInterpolation.None;
            geometry.SetActive(true);
        }

        /// <summary>Marks this slice as picked up once the group takes the carry slot.</summary>
        internal void RecordCarryTransfer()
        {
            // Use the cached cards so later impacts can play the slice's collision sound.
            foreach (ObjectInteraction feature in features)
                if (feature is ObjectGrab grab)
                    grab.RecordCarryTransfer();
        }

        /// <summary>Detaches the slice, restores its components and gives it the group's motion.</summary>
        /// <param name="velocity">Group linear velocity before separating the pieces.</param>
        /// <param name="spin">Group angular velocity before separating the pieces.</param>
        /// <param name="centre">World centre of mass of the group before separation.</param>
        /// <param name="profile">Drop or Throw settings, or null when the carry is cancelled.</param>
        internal void Release(Vector3 velocity, Vector3 spin, Vector3 centre, ReleaseSettings profile)
        {
            if (output == null)
                return;
            geometry.SetActive(false);
            output.transform.SetParent(null, true);
            original.Restore(Body, true);
            profile?.Apply(Body);
            // Restore the colliders and items before registering their interactions again.
            double releaseTime = profile != null ? Time.timeAsDouble : double.NegativeInfinity;
            for (int index = 0; index < colliders.Length; index++)
                if (colliders[index] != null)
                    colliders[index].enabled = enabledColliders[index];
            for (int index = 0; index < items.Length; index++)
                if (items[index] != null)
                {
                    items[index].LastPlayerReleaseTime = releaseTime;
                    items[index].enabled = enabledItems[index];
                }
            for (int index = 0; index < features.Length; index++)
                if (features[index] != null)
                    features[index].enabled = enabledFeatures[index];
            ObjectGravityGenerator.IncludeSpawn(output);
            // Spin adds travel based on how far this piece was from the group's centre.
            Body.linearVelocity = velocity + Vector3.Cross(spin, Body.worldCenterOfMass - centre);
            Body.angularVelocity = spin;
            Body.WakeUp();
        }

        /// <summary>Detaches the collider copies before the group rebuilds its carry shapes.</summary>
        internal void RemoveMirror()
        {
            // Destroy runs later in the frame. Detach now so the shape scan skips this branch.
            geometry.transform.SetParent(null, false);
            Object.Destroy(geometry);
        }

        /// <summary>Finds the deepest overlap between this slice and a piece already placed.</summary>
        /// <param name="other">Placed slice that stays where it is.</param>
        /// <param name="correction">World offset that separates the most overlapped collider pair.</param>
        /// <returns>True if the slices overlap.</returns>
        internal bool TrySeparation(SliceCarryPart other, out Vector3 correction)
        {
            correction = Vector3.zero;
            float deepest = 0f;
            // Test the group's active collider copies while the originals are disabled.
            for (int index = 0; index < carryShapes.Length; index++)
            {
                Collider shape = carryShapes[index];
                if (shape == null || !shape.enabled || !shape.gameObject.activeInHierarchy || shape.isTrigger)
                    continue;
                for (int previous = 0; previous < other.carryShapes.Length; previous++)
                {
                    Collider obstacle = other.carryShapes[previous];
                    if (obstacle == null || !obstacle.enabled || !obstacle.gameObject.activeInHierarchy || obstacle.isTrigger
                        || !Physics.ComputePenetration(shape, shape.transform.position, shape.transform.rotation,
                            obstacle, obstacle.transform.position, obstacle.transform.rotation, out Vector3 direction, out float distance)
                        || distance <= deepest)
                        continue;
                    deepest = distance;
                    correction = direction * (distance + 0.001f);
                }
            }
            return deepest > 0f;
        }

        /// <summary>Moves the slice and its collider copies together before the group is carried.</summary>
        /// <param name="correction">World offset that moves it away from another piece.</param>
        internal void Move(Vector3 correction)
        {
            output.transform.position += correction;
            geometry.transform.position += correction;
            // Keep the disabled body's pose aligned for release.
            Body.position = output.transform.position;
        }

        #endregion

        #endregion
    }
}
