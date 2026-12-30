using System;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>Reusable animation data. Each caller supplies the target transforms.</summary>
    [CreateAssetMenu(fileName = "Tween", menuName = "Tweening Studio/Tween Preset")]
    public sealed class TweenPreset : ScriptableObject
    {
        #region Fields

        public const int CurrentSchema = 1;
        public const string Root = "Root";
        private const string hierarchyPrefix = "@Hierarchy/";

        [Header("Playback")]
        [Tooltip("Version of the saved track and key format.")]
        [SerializeField]
        [HideInInspector]
        private int schema = CurrentSchema;
        [Tooltip("Playback time in seconds. Zero samples a single pose.")]
        [Range(0f, 120f)]
        public float Duration = 1f;
        [Tooltip("What happens when playback reaches an endpoint.")]
        public TweenLoop Loop;
        [Tooltip("Time source used when the host advances playback.")]
        public TweenClock Clock;
        [Tooltip("Frame rate available to consumers that snap samples to a frame.")]
        [Range(1, 120)]
        public int FramesPerSecond = 30;
        [Tooltip("Property tracks and their target slots.")]
        public TweenTrack[] Tracks = Array.Empty<TweenTrack>();

        #endregion

        #region Methods

        /// <summary>Creates a binding for the root or one of its descendants.</summary>
        /// <param name="path">Relative path chosen from the hierarchy.</param>
        /// <returns>Slot name stored in the preset.</returns>
        public static string HierarchySlot(string path) => string.IsNullOrEmpty(path) ? Root : hierarchyPrefix + path;

        /// <summary>Gets the default relative path for a slot authored using the hierarchy picker.</summary>
        /// <param name="slot">Saved slot identifier.</param>
        /// <returns>Relative path, or null when the consumer supplies a named binding.</returns>
        public static string HierarchyPath(string slot) => slot == Root ? string.Empty
            : slot != null && slot.StartsWith(hierarchyPrefix, StringComparison.Ordinal) ? slot.Substring(hierarchyPrefix.Length) : null;

        /// <summary>Resolves an authored path without guessing between identically named siblings.</summary>
        /// <param name="root">Consumer's hierarchy root.</param>
        /// <param name="path">Relative path or an empty path for Root.</param>
        /// <returns>Unique target, or null when the path is invalid or ambiguous.</returns>
        public static Transform ResolveHierarchy(Transform root, string path)
        {
            if (root == null || path == null)
                return null;
            if (path.Length == 0)
                return root;
            Transform current = root;
            foreach (string part in path.Split('/'))
            {
                Transform next = null;
                foreach (Transform child in current)
                    if (child.name == part)
                    {
                        if (next != null)
                            return null;
                        next = child;
                    }
                if (next == null)
                    return null;
                current = next;
            }
            return current;
        }

        /// <summary>Finds the spline that owns local pose overrides for a target.</summary>
        /// <param name="slot">Saved target identifier.</param>
        /// <returns>The spline with overrides, or null when the target uses its existing pose channels.</returns>
        public TweenSpline PoseSpline(string slot)
        {
            foreach (TweenTrack track in Tracks)
                if (track is { HasSpline: true } && track.Slot == slot
                    && (track.Spline.HasRotationOverrides || track.Spline.HasScaleOverrides))
                    return track.Spline;
            return null;
        }

        /// <summary>Checks every key and binding declaration before save or playback.</summary>
        /// <param name="warning">First setting that needs a correction.</param>
        /// <returns>True when the preset can be sampled.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "The tween uses an unsupported schema or playback mode.";
            if (schema != CurrentSchema || Loop is < TweenLoop.Once or > TweenLoop.PingPong
                || Clock is < TweenClock.Scaled or > TweenClock.Manual)
                return false;
            warning = "Use a finite non-negative Duration, a Frame Rate from 1 to 120 and at least one track.";
            if (!float.IsFinite(Duration) || Duration < 0f || FramesPerSecond is < 1 or > 120 || Tracks == null || Tracks.Length == 0)
                return false;
            for (int index = 0; index < Tracks.Length; index++)
            {
                TweenTrack track = Tracks[index];
                warning = $"Track {index + 1} needs a slot, a supported channel and space, and at least one key.";
                if (track == null || string.IsNullOrWhiteSpace(track.Slot)
                    || !track.HasSpline && (track.Keys == null || track.Keys.Length == 0)
                    || track.Channel is < TweenChannel.Position or > TweenChannel.Scale || track.Space is < TweenSpace.Local or > TweenSpace.Anchored
                    || track.Rotation is < TweenRotation.Quaternion or > TweenRotation.Euler
                    || track.Channel == TweenChannel.Scale && track.Space != TweenSpace.Local
                    || track.Space == TweenSpace.Anchored && track.Channel != TweenChannel.Position)
                    return false;
                TweenAxes axes = track.EnabledAxes;
                if (axes == 0 || (axes & ~TweenAxes.XYZ) != 0
                    || track.Channel == TweenChannel.Rotation && track.Rotation == TweenRotation.Quaternion && axes != TweenAxes.XYZ)
                {
                    warning = $"Track {index + 1} needs active X, Y or Z axes. Quaternion rotation needs XYZ.";
                    return false;
                }
                for (int other = 0; other < index; other++)
                {
                    TweenTrack previous = Tracks[other];
                    if (previous.Slot != track.Slot || previous.Channel != track.Channel)
                        continue;
                    if ((previous.EnabledAxes & axes) != 0 || previous.Space != track.Space)
                    {
                        warning = $"Track {index + 1} conflicts with another {track.Channel} track on {track.Slot}.";
                        return false;
                    }
                }
                if (track.HasSpline)
                {
                    warning = $"Track {index + 1} needs ordered arrivals, valid waits and finite spline point values.";
                    if (!track.Spline.IsValid(Duration))
                        return false;
                    warning = $"Track {index + 1} needs valid stationary pose steps within Animation Duration.";
                    if (!track.Spline.PoseStepsValid(Duration))
                        return false;
                    if (track.PoseOnly && track.Spline.Points.Length != 1)
                    {
                        warning = $"Track {index + 1} needs a single spline point when Animate Position is off.";
                        return false;
                    }
                    if ((track.Spline.HasRotationOverrides || track.Spline.HasScaleOverrides) && PoseSpline(track.Slot) != track.Spline)
                    {
                        warning = $"Use one spline with pose overrides for {track.Slot}.";
                        return false;
                    }
                    continue;
                }
                if (track.PoseOnly)
                    return false;
                float time = -1f;
                for (int keyIndex = 0; keyIndex < track.Keys.Length; keyIndex++)
                {
                    TweenKey key = track.Keys[keyIndex];
                    warning = $"Track {index + 1}, key {keyIndex + 1} needs a unique time in order within Duration and finite values and tangents.";
                    if (!float.IsFinite(key.Time) || key.Time < 0f || key.Time <= time || key.Time > Duration
                        || key.Interpolation is < TweenInterpolation.Step or > TweenInterpolation.Cubic
                        || !TweenSampler.Finite(key.Value) || !TweenSampler.Finite(key.InTangent) || !TweenSampler.Finite(key.OutTangent))
                        return false;
                    time = key.Time;
                }
            }
            warning = string.Empty;
            return true;
        }

        #endregion
    }
}
