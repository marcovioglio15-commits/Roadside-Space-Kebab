using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>Applies all tracks for one target property together.</summary>
    internal sealed class TweenBinding
    {
        #region State

        private readonly Transform target;
        private readonly TweenChannel channel;
        private readonly TweenSpace space;
        private readonly TweenSplinePose pointPose;
        private readonly List<TweenTrack> tracks = new List<TweenTrack>();
        private TweenAxes axes;
        private Vector3 origin;
        private Quaternion orientation;

        #endregion

        #region Properties

        /// <summary>Number of parents to apply before this target.</summary>
        internal int Depth { get; }

        #endregion

        #region Methods

        /// <summary>Creates a group whose tracks share a target and property.</summary>
        /// <param name="target">Resolved scene or preview transform.</param>
        /// <param name="track">First track in the group.</param>
        internal TweenBinding(Transform target, TweenTrack track) : this(target, track.Channel, track.Space, null) { }

        /// <summary>Creates a group driven by one property of a spline's point overrides.</summary>
        /// <param name="target">Resolved transform.</param>
        /// <param name="channel">Local rotation or scale.</param>
        /// <param name="space">Coordinates of the property.</param>
        /// <param name="pointPose">Frozen point overrides.</param>
        internal TweenBinding(Transform target, TweenChannel channel, TweenSpace space, TweenSplinePose pointPose)
        {
            this.target = target;
            this.channel = channel;
            this.space = space;
            this.pointPose = pointPose;
            if (pointPose != null)
                axes = TweenAxes.XYZ;
            int depth = 0;
            for (Transform parent = target.parent; parent != null; parent = parent.parent)
                depth++;
            Depth = depth;
        }

        /// <summary>Adds a frozen copy of a non-overlapping track.</summary>
        /// <param name="source">Track that resolves to the same target and property.</param>
        /// <returns>False when the track conflicts in axes or space.</returns>
        internal bool Add(TweenTrack source)
        {
            TweenAxes enabled = source.EnabledAxes;
            if (source.Space != space || (axes & enabled) != 0)
                return false;
            axes |= enabled;
            tracks.Add(new TweenTrack
            {
                Axes = enabled,
                Channel = channel,
                Keys = source.HasSpline ? System.Array.Empty<TweenKey>() : (TweenKey[])source.Keys.Clone(),
                Spline = source.HasSpline ? source.Spline.Copy() : null,
                Relative = source.Relative,
                Rotation = source.Rotation,
                Space = space
            });
            return true;
        }

        /// <summary>Records the values used by relative playback and cancellation.</summary>
        internal void Capture()
        {
            if (target == null)
                return;
            orientation = space == TweenSpace.World ? target.rotation : target.localRotation;
            origin = Read();
            if (channel == TweenChannel.Position)
                foreach (TweenTrack track in tracks)
                    track.Spline?.CapturePosition(track.Relative ? Vector3.zero : origin);
        }

        /// <summary>Samples all tracks in their authored space and writes the driven axes once.</summary>
        /// <param name="time">Validated playback time in seconds.</param>
        internal void Apply(float time)
        {
            if (target == null)
                return;
            if (pointPose != null)
            {
                if (channel == TweenChannel.Rotation)
                    WriteRotation(pointPose.SampleRotation(time, orientation));
                else
                    Write(pointPose.SampleScale(time, origin));
                return;
            }
            if (channel == TweenChannel.Rotation && tracks[0].Rotation == TweenRotation.Quaternion)
            {
                TweenTrack track = tracks[0];
                Quaternion value = TweenSampler.SampleRotation(track, time);
                WriteRotation(track.Relative ? orientation * value : value);
                return;
            }

            Vector3 result = Read();
            foreach (TweenTrack track in tracks)
            {
                Vector3 value = TweenSampler.Sample(track, time);
                if (track.Relative)
                    value = channel == TweenChannel.Scale ? Vector3.Scale(origin, value) : origin + value;
                Merge(ref result, value, track.Axes);
            }
            if (TweenSampler.Finite(result))
                Write(result);
        }

        /// <summary>Restores captured axes without changing other properties on the target.</summary>
        internal void Restore()
        {
            if (target == null)
                return;
            if (channel == TweenChannel.Rotation && axes == TweenAxes.XYZ)
            {
                WriteRotation(orientation);
                return;
            }
            Vector3 result = Read();
            Merge(ref result, origin, axes);
            Write(result);
        }

        /// <summary>Reads the target property in the binding's coordinates.</summary>
        /// <returns>Current vector or Euler orientation.</returns>
        private Vector3 Read()
        {
            return channel switch
            {
                TweenChannel.Scale => target.localScale,
                TweenChannel.Rotation => space == TweenSpace.World ? target.eulerAngles : target.localEulerAngles,
                _ => space switch
                {
                    TweenSpace.World => target.position,
                    TweenSpace.Anchored => ((RectTransform)target).anchoredPosition3D,
                    _ => target.localPosition
                }
            };
        }

        /// <summary>Writes the resolved property in the binding's coordinates.</summary>
        /// <param name="value">Combined values from the property's tracks.</param>
        private void Write(Vector3 value)
        {
            switch (channel)
            {
                case TweenChannel.Scale:
                    target.localScale = value;
                    break;
                case TweenChannel.Rotation:
                    WriteRotation(Quaternion.Euler(value));
                    break;
                case TweenChannel.Position when space == TweenSpace.World:
                    target.position = value;
                    break;
                case TweenChannel.Position when space == TweenSpace.Anchored:
                    ((RectTransform)target).anchoredPosition3D = value;
                    break;
                default:
                    target.localPosition = value;
                    break;
            }
        }

        /// <summary>Writes an orientation without converting it through Euler angles.</summary>
        /// <param name="value">Orientation in the track's space.</param>
        private void WriteRotation(Quaternion value)
        {
            if (space == TweenSpace.World)
                target.rotation = value;
            else
                target.localRotation = value;
        }

        /// <summary>Copies only the axes controlled by a track.</summary>
        /// <param name="targetValue">Value updated in place.</param>
        /// <param name="value">Source of the driven axes.</param>
        /// <param name="mask">Axes to copy.</param>
        private static void Merge(ref Vector3 targetValue, Vector3 value, TweenAxes mask)
        {
            if ((mask & TweenAxes.X) != 0)
                targetValue.x = value.x;
            if ((mask & TweenAxes.Y) != 0)
                targetValue.y = value.y;
            if ((mask & TweenAxes.Z) != 0)
                targetValue.z = value.z;
        }

        #endregion
    }
}
