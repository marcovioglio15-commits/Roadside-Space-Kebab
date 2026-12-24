using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Reference pose used to convert between scene handles and stored track values.</summary>
    internal readonly struct TweenPreviewPose
    {
        #region Fields

        private readonly Vector3 world;
        private readonly Vector3 local;
        private readonly Vector3 anchored;
        private readonly Quaternion worldRotation;
        private readonly Quaternion localRotation;
        private readonly Vector3 scale;
        private readonly Vector3 meshCenter;

        #endregion

        #region Properties

        /// <summary>Whether the renderer has a center distinct from the Transform pivot.</summary>
        internal bool HasMeshCenter => meshCenter.sqrMagnitude > 0.00000001f;

        #endregion

        #region Methods

        /// <summary>Reads position, orientation and scale before the tween applies a key.</summary>
        /// <param name="target">Preview object bound to the track.</param>
        internal TweenPreviewPose(Transform target)
        {
            world = target.position;
            local = target.localPosition;
            anchored = target is RectTransform rect ? rect.anchoredPosition3D : local;
            worldRotation = target.rotation;
            localRotation = target.localRotation;
            scale = target.localScale;
            Renderer renderer = target.GetComponent<Renderer>();
            meshCenter = renderer != null ? renderer.localBounds.center : Vector3.zero;
        }

        /// <summary>Finds the world-space basis of the position channels.</summary>
        /// <param name="track">Position track defining its coordinates.</param>
        /// <param name="target">Bound preview transform.</param>
        /// <returns>Parent frame for local and anchored tracks, or the world frame.</returns>
        internal static Matrix4x4 PositionBasis(TweenTrack track, Transform target) =>
            track.Space != TweenSpace.World && target.parent != null ? target.parent.localToWorldMatrix : Matrix4x4.identity;

        /// <summary>Gets the display offset from pivot to renderer center at the current preview pose.</summary>
        /// <param name="target">Preview transform with the sampled rotation and scale.</param>
        /// <param name="useMeshCenter">Whether to align the spline to the renderer.</param>
        /// <returns>World-space offset used only by the editor.</returns>
        internal Vector3 DisplayOffset(Transform target, bool useMeshCenter) => useMeshCenter ? target.TransformVector(meshCenter) : Vector3.zero;

        /// <summary>Reads the starting value in a track's space.</summary>
        /// <param name="track">Channel that needs a reference value.</param>
        /// <returns>Vector in authored coordinates.</returns>
        internal Vector3 Reference(TweenTrack track)
        {
            return track.Channel switch
            {
                TweenChannel.Scale => scale,
                TweenChannel.Rotation => Orientation(track).eulerAngles,
                _ => track.Space == TweenSpace.World ? world : track.Space == TweenSpace.Anchored ? anchored : local
            };
        }

        /// <summary>Returns the starting orientation in the rotation track's space.</summary>
        /// <param name="track">Rotation track.</param>
        /// <returns>Initial world or local rotation.</returns>
        internal Quaternion Orientation(TweenTrack track) => track.Space == TweenSpace.World ? worldRotation : localRotation;

        /// <summary>Projects a stored position value to a point in the gym.</summary>
        /// <param name="track">Position track.</param>
        /// <param name="target">Currently bound preview transform.</param>
        /// <param name="value">Position in track space, or an offset for relative tracks.</param>
        /// <param name="displayOffset">World offset from the pivot to the selected display origin.</param>
        /// <returns>Position in the preview scene.</returns>
        internal Vector3 ToWorld(TweenTrack track, Transform target, Vector3 value, Vector3 displayOffset)
        {
            Vector3 reference = Reference(track);
            if (track.Relative)
                value += reference;
            TweenAxes axes = track.EnabledAxes;
            if ((axes & TweenAxes.X) == 0)
                value.x = reference.x;
            if ((axes & TweenAxes.Y) == 0)
                value.y = reference.y;
            if ((axes & TweenAxes.Z) == 0)
                value.z = reference.z;
            if (track.Space == TweenSpace.World)
                return value + displayOffset;
            if (track.Space == TweenSpace.Anchored)
                value += local - anchored;
            return PositionBasis(track, target).MultiplyPoint3x4(value) + displayOffset;
        }

        /// <summary>Converts a scene handle position to the track's stored coordinates.</summary>
        /// <param name="track">Position track.</param>
        /// <param name="target">Preview transform bound to it.</param>
        /// <param name="point">Position in the gym.</param>
        /// <param name="displayOffset">World offset from the pivot to the selected display origin.</param>
        /// <returns>Position or offset to place in the key.</returns>
        internal Vector3 FromWorld(TweenTrack track, Transform target, Vector3 point, Vector3 displayOffset)
        {
            point -= displayOffset;
            Vector3 value = track.Space == TweenSpace.World || target.parent == null ? point : target.parent.InverseTransformPoint(point);
            if (track.Space == TweenSpace.Anchored)
                value -= local - anchored;
            return track.Relative ? value - Reference(track) : value;
        }

        #endregion
    }
}
