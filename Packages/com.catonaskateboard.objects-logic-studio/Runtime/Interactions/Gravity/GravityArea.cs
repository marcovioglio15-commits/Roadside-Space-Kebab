using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses a sphere or rotated box for a gravity field.</summary>
    public enum GravityAreaShape { Sphere, Box }

    /// <summary>Sets where a gravity field can accept or release bodies.</summary>
    [Serializable]
    public sealed class GravityArea
    {
        #region Fields

        [Header("Effect Area")]
        [Tooltip("Limit the field to this area.")]
        public bool Enabled;
        [Tooltip("Shape used to check the body's center of mass or player position.")]
        public GravityAreaShape Shape;
        [Tooltip("Area center relative to the generator.")]
        public Vector3 Offset;
        [Tooltip("Sphere radius in world metres, independent of source scale.")]
        [Range(0.1f, 50f)]
        public float Radius = 5f;
        [Tooltip("Box dimensions in world metres, independent of source scale.")]
        public Vector3 Size = Vector3.one * 10f;
        [Tooltip("Box rotation in degrees relative to the source.")]
        public Vector3 Rotation;
        [Tooltip("Look for bodies and players that enter while the field is active.")]
        public bool TrackEntries = true;
        [Tooltip("Time between checks for new bodies in the area, in scaled seconds.")]
        [Range(0.02f, 1f)]
        public float QueryInterval = 0.2f;
        [Tooltip("Release bodies that leave this field. Other fields can keep them suspended.")]
        public bool RestoreOutside = true;

        #endregion
        #region Methods
        #region Geometry

        /// <summary>Finds nearby colliders to test for entry into the field.</summary>
        /// <param name="owner">Effect transform defining the area's offset and orientation.</param>
        /// <param name="hits">Buffer that receives the overlapping colliders.</param>
        /// <returns>Number of overlaps written. A full buffer can mean that more colliders were found.</returns>
        internal int Overlap(Transform owner, Collider[] hits)
        {
            // Transform the center and rotation, then use the saved radius or size in world units.
            Vector3 center = owner.TransformPoint(Offset);
            return Shape == GravityAreaShape.Sphere
                ? Physics.OverlapSphereNonAlloc(center, Radius, hits, ~0, QueryTriggerInteraction.Collide)
                : Physics.OverlapBoxNonAlloc(center, Size * 0.5f, hits, owner.rotation * Quaternion.Euler(Rotation), ~0, QueryTriggerInteraction.Collide);
        }

        /// <summary>Checks the exact body or player point against the field area.</summary>
        /// <param name="owner">Source defining the region's pose.</param>
        /// <param name="point">Body center of mass or player position.</param>
        /// <returns>True for a disabled area or a point within its inclusive boundary.</returns>
        internal bool Contains(Transform owner, Vector3 point)
        {
            if (!Enabled)
                return true;
            Vector3 delta = point - owner.TransformPoint(Offset);
            if (Shape == GravityAreaShape.Sphere)
                return delta.sqrMagnitude <= Radius * Radius;
            // Turn the offset into box space before comparing each axis with the half-size.
            Vector3 local = Quaternion.Inverse(owner.rotation * Quaternion.Euler(Rotation)) * delta;
            return Mathf.Abs(local.x) <= Size.x * 0.5f && Mathf.Abs(local.y) <= Size.y * 0.5f && Mathf.Abs(local.z) <= Size.z * 0.5f;
        }

        /// <summary>Checks the selected shape and the timing used for entry scans.</summary>
        /// <param name="warning">Explains an invalid area setting.</param>
        /// <returns>True when the area is disabled or its enabled settings can be used.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Gravity area needs finite offsets/rotation, positive dimensions and a positive entry query interval.";
            if (Enabled && (!InteractionValues.Finite(Offset)
                || Shape is not (GravityAreaShape.Sphere or GravityAreaShape.Box)
                || (Shape == GravityAreaShape.Sphere ? !InteractionValues.Positive(Radius)
                    : !InteractionValues.Finite(Rotation) || !InteractionValues.Finite(Size) || Size.x <= 0f || Size.y <= 0f || Size.z <= 0f)
                || TrackEntries && !InteractionValues.Positive(QueryInterval)))
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
