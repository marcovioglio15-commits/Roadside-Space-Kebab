using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the short animation a spawned object can play before its interactions resume.</summary>
    [Serializable]
    public sealed class SpawnAnimationSettings
    {
        #region Fields

        [Header("Spawn Animation")]
        [Tooltip("Move the spawned prefab into place before restoring its collisions and interactions.")]
        public bool Enabled;
        [Tooltip("How many game seconds the arrival takes.")]
        [Range(0.01f, 10f)]
        public float Duration = 0.5f;
        [Tooltip("Start offset in metres along the object's final axes.")]
        public Vector3 Offset = new Vector3(0f, -0.3f, 0f);
        [Tooltip("Start angles in degrees relative to the final rotation.")]
        public Vector3 Rotation;
        [Tooltip("Starting scale on each axis relative to the prefab's final size.")]
        public Vector3 Scale = new Vector3(0.05f, 0.05f, 0.05f);
        [Tooltip("Movement over the length of the animation. Start at (0, 0) and end at (1, 1).")]
        public AnimationCurve Progress = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the animation duration, starting pose and progress curve when enabled.</summary>
        /// <param name="warning">First timing, pose or curve issue.</param>
        /// <returns>True if animation is off or its settings can be used.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            if (!InteractionValues.Positive(Duration) || !InteractionValues.Finite(Offset) || !InteractionValues.Finite(Rotation)
                || !InteractionValues.Finite(Scale) || Scale.x <= 0f || Scale.y <= 0f || Scale.z <= 0f)
                warning = "Use a positive finite duration and scale multipliers, with finite starting offsets and angles.";
            // Use exact start and end poses so restoring physics does not cause a visible jump.
            else if (Progress == null || Progress.length < 2 || !Mathf.Approximately(Progress[0].time, 0f)
                || !Mathf.Approximately(Progress[0].value, 0f) || !Mathf.Approximately(Progress[Progress.length - 1].time, 1f)
                || !Mathf.Approximately(Progress[Progress.length - 1].value, 1f))
                warning = "Spawn animation progress must begin at (0, 0) and end at (1, 1).";
            else
                foreach (Keyframe key in Progress.keys)
                    if (!InteractionValues.Finite(key.time) || !InteractionValues.Finite(key.value)
                        || float.IsNaN(key.inTangent) || float.IsNaN(key.outTangent))
                    {
                        warning = "Spawn animation keys must contain finite times and values, without invalid tangents.";
                        break;
                    }
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}
