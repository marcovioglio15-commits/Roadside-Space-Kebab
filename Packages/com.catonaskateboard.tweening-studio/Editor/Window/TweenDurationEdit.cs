using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Changes animation length without changing the pose at each normalized sample.</summary>
    internal static class TweenDurationEdit
    {
        #region Methods

        /// <summary>Checks that resizing can keep every key and wait distinct.</summary>
        /// <param name="preset">Current draft.</param>
        /// <param name="duration">Proposed length in seconds.</param>
        /// <param name="warning">Reason the resize cannot be used.</param>
        /// <returns>True when the track timings fit.</returns>
        internal static bool CanResize(TweenPreset preset, float duration, out string warning)
        {
            warning = "Use a finite duration of zero or more.";
            if (!float.IsFinite(duration) || duration < 0f)
                return false;
            if (preset.Duration > 0f && preset.Tracks != null)
            {
                double factor = (double)duration / preset.Duration;
                warning = "This duration cannot hold the existing keys and waits.";
                foreach (TweenTrack track in preset.Tracks)
                {
                    if (track == null)
                        continue;
                    float previous = -1f;
                    if (track.HasSpline)
                    {
                        if (track.Spline.Timing == null)
                            return false;
                        foreach (TweenTimingKey key in track.Spline.Timing)
                        {
                            float arrival = (float)(key.Time * factor);
                            if (arrival <= previous)
                                return false;
                            previous = arrival + (float)(key.Wait * factor);
                        }
                        foreach (TweenSplinePoint point in track.Spline.Points)
                            if (point.PoseSteps != null)
                                foreach (TweenPoseStep step in point.PoseSteps)
                                {
                                    float movement = (float)(step.Duration * factor);
                                    float wait = (float)(step.Wait * factor);
                                    if (step.Duration > 0f && movement == 0f || step.Wait > 0f && wait == 0f)
                                        return false;
                                    previous += movement + wait;
                                }
                        if (previous > duration && !Mathf.Approximately(previous, duration))
                            return false;
                    }
                    else if (track.Keys != null)
                        foreach (TweenKey key in track.Keys)
                        {
                            float arrival = (float)(key.Time * factor);
                            if (arrival <= previous || arrival > duration || factor > 0d
                                && (!Finite(Velocity(key.InTangent, factor)) || !Finite(Velocity(key.OutTangent, factor))))
                                return false;
                            previous = arrival;
                        }
                }
            }
            warning = string.Empty;
            return true;
        }

        /// <summary>Rescales validated key times and compensates legacy velocity tangents.</summary>
        /// <param name="preset">Draft to resize.</param>
        /// <param name="duration">New length in seconds.</param>
        internal static void Resize(TweenPreset preset, float duration)
        {
            if (preset.Duration > 0f && preset.Tracks != null)
            {
                double factor = (double)duration / preset.Duration;
                foreach (TweenTrack track in preset.Tracks)
                {
                    if (track?.HasSpline == true)
                    {
                        for (int index = 0; index < track.Spline.Timing.Length; index++)
                        {
                            ref TweenTimingKey key = ref track.Spline.Timing[index];
                            key.Time = (float)(key.Time * factor);
                            key.Wait = (float)(key.Wait * factor);
                        }
                        foreach (TweenSplinePoint point in track.Spline.Points)
                            if (point.PoseSteps != null)
                                for (int index = 0; index < point.PoseSteps.Length; index++)
                                {
                                    ref TweenPoseStep step = ref point.PoseSteps[index];
                                    step.Duration = (float)(step.Duration * factor);
                                    step.Wait = (float)(step.Wait * factor);
                                }
                    }
                    else if (track?.Keys != null)
                        for (int index = 0; index < track.Keys.Length; index++)
                        {
                            ref TweenKey key = ref track.Keys[index];
                            key.Time = (float)(key.Time * factor);
                            key.InTangent = factor == 0d ? Vector3.zero : Velocity(key.InTangent, factor);
                            key.OutTangent = factor == 0d ? Vector3.zero : Velocity(key.OutTangent, factor);
                        }
                }
            }
            preset.Duration = duration;
        }

        /// <summary>Finds the latest arrival, wait or pose step across the preset.</summary>
        /// <param name="preset">Draft that owns the tracks.</param>
        /// <returns>Minimum duration that contains all tracks.</returns>
        internal static float LatestEnd(TweenPreset preset)
        {
            float end = 0f;
            foreach (TweenTrack track in preset.Tracks)
            {
                if (track?.HasSpline == true)
                    end = Mathf.Max(end, track.Spline.EndTime);
                else if (track?.Keys is { Length: > 0 } keys)
                    end = Mathf.Max(end, keys[keys.Length - 1].Time);
            }
            return end;
        }

        /// <summary>Converts a tangent to units per second of the resized animation.</summary>
        /// <param name="value">Old velocity.</param>
        /// <param name="factor">New seconds per old second.</param>
        /// <returns>Velocity in the resized clip.</returns>
        private static Vector3 Velocity(Vector3 value, double factor) =>
            new Vector3((float)(value.x / factor), (float)(value.y / factor), (float)(value.z / factor));

        /// <summary>Checks for a sampleable tangent.</summary>
        /// <param name="value">Vector to check.</param>
        /// <returns>True when all coordinates are finite.</returns>
        private static bool Finite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);

        #endregion
    }
}
