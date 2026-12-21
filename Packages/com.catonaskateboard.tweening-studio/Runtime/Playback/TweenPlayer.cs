using System;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>Plays a tween on a root and optional assigned scene targets.</summary>
    [AddComponentMenu("Tweening Studio/Tween Player")]
    public sealed class TweenPlayer : MonoBehaviour
    {
        #region Types

        /// <summary>Resolves an additional slot to a transform owned by this usage.</summary>
        [Serializable]
        private struct Target
        {
            [Tooltip("Slot name from the Tween Preset.")]
            public string Slot;
            [Tooltip("Transform driven by the slot.")]
            public Transform Transform;
        }

        #endregion

        #region Fields

        [Header("Tween")]
        [Tooltip("Preset played by this component.")]
        [SerializeField]
        private TweenPreset preset;
        [Tooltip("Targets in addition to this object's Root.")]
        [SerializeField]
        private Target[] targets = Array.Empty<Target>();
        [Tooltip("Start playback every time this component is enabled.")]
        [SerializeField]
        private bool playOnEnable = true;
        [Tooltip("Pose to keep when the component is disabled or a run is cancelled.")]
        [SerializeField]
        private TweenStop onStop = TweenStop.Restore;

        private TweenPlayback playback;
        private bool playing;

        #endregion

        #region Methods

        /// <summary>Begins playback if enabled in the inspector.</summary>
        private void OnEnable()
        {
            if (playOnEnable)
                Play();
        }

        /// <summary>Releases the driven pose when the component is disabled.</summary>
        private void OnDisable() => Stop();

        /// <summary>Advances a running animation on its configured clock.</summary>
        private void Update()
        {
            if (playing && playback.Tick(Time.deltaTime, Time.unscaledDeltaTime))
                playing = false;
        }

        /// <summary>Starts a fresh run while leaving the current pose as its starting point.</summary>
        public void Play()
        {
            if (!TweenPlayback.TryBind(preset, Resolve, out TweenPlayback next, out string warning))
            {
                Debug.LogWarning(warning, this);
                return;
            }
            playback?.Stop(TweenStop.KeepPose);
            playback = next;
            playback.Capture();
            playback.Sample(0f);
            playing = preset.Clock != TweenClock.Manual && playback.Duration > 0f;
        }

        /// <summary>Scrubs the currently bound run in seconds.</summary>
        /// <param name="time">Sample time inside the preset.</param>
        public void Sample(float time) => playback?.Sample(time);

        /// <summary>Stops the current run and applies its configured stop behaviour.</summary>
        public void Stop()
        {
            playback?.Stop(onStop);
            playback = null;
            playing = false;
        }

        /// <summary>Finds the component root or the transform assigned to a named slot.</summary>
        /// <param name="slot">Binding name declared by a track.</param>
        /// <returns>Assigned target, or null when the slot is unbound or ambiguous.</returns>
        private Transform Resolve(string slot)
        {
            if (slot == TweenPreset.Root)
                return transform;
            Transform target = null;
            bool found = false;
            foreach (Target entry in targets)
                if (entry.Slot == slot)
                {
                    if (found)
                        return null;
                    target = entry.Transform;
                    found = true;
                }
            return found ? target : TweenPreset.ResolveHierarchy(transform, TweenPreset.HierarchyPath(slot));
        }

        #endregion
    }
}
