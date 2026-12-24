using System;
using System.Collections.Generic;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Groups the geometry and pose keys that share an instant in the preview.</summary>
    internal sealed class TweenEditorPoint
    {
        #region Fields

        private readonly List<(int Track, int Key)> poseKeys = new List<(int, int)>();

        #endregion

        #region Properties

        /// <summary>Location of the position point, or minus one for a pose-only instant.</summary>
        internal float Location { get; }
        /// <summary>Time in seconds from the start of playback.</summary>
        internal float Time { get; }
        /// <summary>Whether this pin owns position or a spline arrival.</summary>
        internal bool HasPosition => Location >= 0f;
        /// <summary>Indices of the original rotation and scale keys shown at this point.</summary>
        internal IReadOnlyList<(int Track, int Key)> PoseKeys => poseKeys;

        #endregion

        #region Methods

        /// <summary>Creates a pin for an existing position or pose instant.</summary>
        /// <param name="location">Spline coordinate, or minus one when there is no position key here.</param>
        /// <param name="time">Playback time in seconds.</param>
        private TweenEditorPoint(float location, float time)
        {
            Location = location;
            Time = time;
        }

        /// <summary>Builds a chronological view of the selected target without rewriting its curves.</summary>
        /// <param name="preset">Draft containing all channels.</param>
        /// <param name="track">Selected track representing the target.</param>
        /// <param name="path">Position spline displayed for that target, if present.</param>
        /// <returns>Points numbered in forward playback order.</returns>
        internal static TweenEditorPoint[] Collect(TweenPreset preset, TweenTrack track, TweenSpline path)
        {
            if (track == null)
                return Array.Empty<TweenEditorPoint>();
            Dictionary<float, TweenEditorPoint> byTime = new Dictionary<float, TweenEditorPoint>();
            List<TweenEditorPoint> points = new List<TweenEditorPoint>();
            if (path?.Timing is { Length: > 0 })
                foreach (float location in TweenSplineEditing.PinLocations(path))
                {
                    TweenEditorPoint point = new TweenEditorPoint(location, TweenSplineEditing.ArrivalAt(path, location));
                    points.Add(point);
                    byTime.TryAdd(point.Time, point);
                }

            TweenSpline overrides = preset.PoseSpline(track.Slot);
            for (int channel = 0; channel < preset.Tracks.Length; channel++)
            {
                TweenTrack source = preset.Tracks[channel];
                if (source == null || source.Slot != track.Slot || source.Keys is not { Length: > 0 }
                    || source.Channel == TweenChannel.Position
                    || source.Channel == TweenChannel.Rotation && overrides?.HasRotationOverrides == true
                    || source.Channel == TweenChannel.Scale && overrides?.HasScaleOverrides == true)
                    continue;
                for (int key = 0; key < source.Keys.Length; key++)
                {
                    float time = source.Keys[key].Time;
                    if (!float.IsFinite(time) || time < 0f)
                        continue;
                    if (!byTime.TryGetValue(time, out TweenEditorPoint point))
                    {
                        point = new TweenEditorPoint(-1f, time);
                        byTime.Add(time, point);
                        points.Add(point);
                    }
                    point.poseKeys.Add((channel, key));
                }
            }
            points.Sort((left, right) =>
            {
                int order = left.Time.CompareTo(right.Time);
                return order == 0 ? left.Location.CompareTo(right.Location) : order;
            });
            return points.ToArray();
        }

        /// <summary>Checks that a shared time can move every key without crossing a neighbor.</summary>
        /// <param name="preset">Draft containing the original key arrays.</param>
        /// <param name="time">New time in seconds.</param>
        /// <returns>True when all keys retain strictly increasing times.</returns>
        internal bool CanRetime(TweenPreset preset, float time)
        {
            if (!float.IsFinite(time) || time < 0f)
                return false;
            foreach ((int track, int index) in poseKeys)
            {
                TweenKey[] keys = preset.Tracks[track].Keys;
                if (index > 0 && time <= keys[index - 1].Time || index + 1 < keys.Length && time >= keys[index + 1].Time)
                    return false;
            }
            return true;
        }

        /// <summary>Changes the time of the attached keys after validation, preserving their curve settings.</summary>
        /// <param name="preset">Draft receiving the edit.</param>
        /// <param name="time">Validated playback time in seconds.</param>
        internal void Retime(TweenPreset preset, float time)
        {
            foreach ((int track, int index) in poseKeys)
                preset.Tracks[track].Keys[index].Time = time;
        }

        #endregion
    }
}
