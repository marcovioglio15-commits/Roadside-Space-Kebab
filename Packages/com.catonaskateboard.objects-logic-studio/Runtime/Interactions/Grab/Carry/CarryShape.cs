using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Saves a collider's shape so Grab can test a carry pose before moving the body.</summary>
    internal readonly struct CarryShape
    {
        #region Fields

        internal readonly Collider Collider;
        private readonly Vector3 position;
        private readonly Quaternion rotation;
        private readonly Vector3 center;
        private readonly Vector3 extents;
        private readonly Vector3 segment;
        private readonly float radius;
        private readonly float inset;

        #endregion

        #region Properties

        /// <summary>True if the collider can block movement in the current scene.</summary>
        internal bool Active => Collider != null && Collider.enabled && !Collider.isTrigger && Collider.gameObject.activeInHierarchy;

        /// <summary>Upper limit on how far the shape extends from the body origin.</summary>
        internal float Reach => position.magnitude + center.magnitude + extents.magnitude;

        #endregion

        #region Methods

        #region Geometry

        /// <summary>Saves the shape and child offset when pickup begins.</summary>
        /// <param name="collider">Solid collider owned by the carried body.</param>
        /// <param name="body">Rigidbody that will move during carry.</param>
        internal CarryShape(Collider collider, Rigidbody body)
        {
            // Store offsets in body space and dimensions in world metres.
            Collider = collider;
            Quaternion toBody = Quaternion.Inverse(body.rotation);
            position = toBody * (collider.transform.position - body.position);
            rotation = toBody * collider.transform.rotation;
            Vector3 scale = collider.transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            Vector3 localCenter = Vector3.zero;
            extents = segment = Vector3.zero;
            radius = 0f;
            switch (collider)
            {
                case BoxCollider box:
                    localCenter = box.center;
                    extents = Vector3.Scale(box.size * 0.5f, scale);
                    break;
                case SphereCollider sphere:
                    localCenter = sphere.center;
                    radius = sphere.radius * Mathf.Max(scale.x, scale.y, scale.z);
                    extents = Vector3.one * radius;
                    break;
                case CapsuleCollider capsule:
                    localCenter = capsule.center;
                    radius = capsule.radius * Mathf.Max(scale[(capsule.direction + 1) % 3], scale[(capsule.direction + 2) % 3]);
                    segment = (capsule.direction switch { 0 => Vector3.right, 1 => Vector3.up, _ => Vector3.forward })
                        * Mathf.Max(0f, capsule.height * scale[capsule.direction] * 0.5f - radius);
                    extents = Vector3.one * radius + segment;
                    break;
                case MeshCollider { sharedMesh: not null } mesh:
                    // Use the convex mesh's bounding box for casts along the carry path.
                    localCenter = mesh.sharedMesh.bounds.center;
                    extents = Vector3.Scale(mesh.sharedMesh.bounds.extents, scale);
                    break;
            }
            center = Quaternion.Inverse(collider.transform.rotation)
                * (collider.transform.TransformPoint(localCenter) - collider.transform.position);
            // Shrink the cast slightly so resting contact does not look like a starting overlap.
            inset = Mathf.Min(0.001f, Mathf.Min(extents.x, extents.y, extents.z) * 0.01f);
        }

        /// <summary>Casts from a proposed pose to find obstacles on the carry path.</summary>
        /// <param name="pose">Body pose where the cast starts.</param>
        /// <param name="direction">Unit direction of travel.</param>
        /// <param name="distance">Distance to cast, including clearance.</param>
        /// <param name="hits">Array that receives cast hits.</param>
        /// <returns>Number written to the array. A full array may have missed hits.</returns>
        internal int Cast(Pose pose, Vector3 direction, float distance, RaycastHit[] hits)
        {
            // Cast the inset shape. The caller adds the missing clearance along the hit normal.
            Quaternion orientation = pose.rotation * rotation;
            Vector3 origin = pose.position + pose.rotation * position + orientation * center;
            return Collider switch
            {
                SphereCollider => Physics.SphereCastNonAlloc(origin, radius - inset, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore),
                CapsuleCollider => Physics.CapsuleCastNonAlloc(origin + orientation * segment, origin - orientation * segment,
                    radius - inset, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore),
                _ => Physics.BoxCastNonAlloc(origin, extents - Vector3.one * inset, direction, hits, orientation, distance, ~0, QueryTriggerInteraction.Ignore)
            };
        }

        /// <summary>Finds how much clearance the inset cast removed along a hit normal.</summary>
        /// <param name="pose">Body pose used by the cast.</param>
        /// <param name="normal">Surface normal reported by the cast.</param>
        /// <returns>Distance to add back along the contact normal.</returns>
        internal float Inset(Pose pose, Vector3 normal)
        {
            // A box loses clearance along all three axes. Round casts lose only radius.
            if (Collider is SphereCollider or CapsuleCollider)
                return inset;
            Vector3 local = Quaternion.Inverse(pose.rotation * rotation) * normal;
            return inset * (Mathf.Abs(local.x) + Mathf.Abs(local.y) + Mathf.Abs(local.z));
        }

        /// <summary>Finds nearby colliders before the more precise overlap test.</summary>
        /// <param name="pose">Body pose to check.</param>
        /// <param name="overlaps">Array that receives nearby colliders.</param>
        /// <returns>Number of colliders written to the array.</returns>
        internal int Overlap(Pose pose, Collider[] overlaps)
        {
            // One sphere covers the shape at any rotation.
            return Physics.OverlapSphereNonAlloc(pose.position + pose.rotation * (position + rotation * center),
                extents.magnitude + 0.002f, overlaps, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Checks an exact overlap to reject a carry pose or move it clear.</summary>
        /// <param name="pose">Body pose to check.</param>
        /// <param name="other">Obstacle to test against.</param>
        /// <param name="direction">Direction to move the body out of the obstacle.</param>
        /// <param name="distance">Distance in metres to separate the colliders.</param>
        /// <returns>True if the colliders overlap.</returns>
        internal bool Penetrates(Pose pose, Collider other, out Vector3 direction, out float distance)
        {
            // Test the proposed pose without moving the Rigidbody.
            return Physics.ComputePenetration(Collider, pose.position + pose.rotation * position, pose.rotation * rotation,
                other, other.transform.position, other.transform.rotation, out direction, out distance);
        }

        #endregion

        #endregion
    }
}
