using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace RoadsideSpaceKebab.Audio
{
    /// <summary>Owns one native event instance, including bank startup, emitter tracking and cleanup.</summary>
    internal sealed class GameplayVoice : IAudioVoice, ISpatialAudioVoice
    {
        #region State

        private readonly AudioBinding binding;
        private readonly AudioPlayback playback;
        private readonly Transform source;
        private readonly string parameter;
        private readonly string label;
        private readonly float radius;
        private Vector3 position;
        private FMOD.Studio.EventInstance instance;
        private bool started;
        private bool stopped;
        private bool spatial;
        private bool paused;
        private float radiusVolume = -1f;
        private float? value;
        private float? spatialBlend;
        private float spatialDeadline;

        /// <summary>Key used for optional single-instance arbitration.</summary>
        internal string Key => binding.Key;
        /// <summary>Emitter used to keep local single-instance events independent from scene-wide playback.</summary>
        internal Transform Source => source;
        /// <summary>Queued and paused voices remain owned until stopped or naturally completed.</summary>
        public bool IsPlaying => !stopped;

        #endregion

        #region Methods
        #region Playback

        /// <summary>Captures an event request without requiring banks to have finished loading.</summary>
        /// <param name="binding">Authored event and mix options.</param>
        /// <param name="playback">Default attenuation settings.</param>
        /// <param name="source">Optional moving transform.</param>
        /// <param name="position">Initial world position.</param>
        /// <param name="parameter">Optional local parameter name.</param>
        /// <param name="label">Parameter label.</param>
        /// <param name="radius">Optional radius override.</param>
        /// <param name="value">Optional initial numeric parameter value.</param>
        internal GameplayVoice(AudioBinding binding, AudioPlayback playback, Transform source, Vector3 position, string parameter, string label, float radius, float? value)
        {
            // Retain source position independently from the source object's lifetime.
            this.binding = binding;
            this.playback = playback;
            this.source = source;
            this.position = position;
            this.parameter = parameter;
            this.label = label;
            this.radius = radius;
            this.value = value;
        }

        /// <summary>Starts a ready request and tracks its lifetime and moving emitter.</summary>
        /// <param name="ready">Whether FMOD finished loading the configured banks.</param>
        /// <param name="pause">Whether gameplay is paused.</param>
        /// <param name="owner">Diagnostic owner.</param>
        internal void Tick(bool ready, bool pause, GameplayAudio owner)
        {
            // Bank loading and gameplay pause retain queued requests without native allocations.
            if (stopped || !ready)
                return;
            // Menu feedback uses real-time playback while gameplay voices retain their pause policy.
            pause &= binding.PauseWithGameplay;
            if (source != null)
                position = source.position;
            if (!started)
            {
                if (pause)
                    return;
                Start(owner);
                return;
            }
            if (!instance.isValid() || instance.getPlaybackState(out FMOD.Studio.PLAYBACK_STATE state) != FMOD.RESULT.OK
                || state == FMOD.Studio.PLAYBACK_STATE.STOPPED)
            {
                Stop();
                return;
            }
            if (paused != pause)
            {
                paused = pause;
                instance.setPaused(pause);
            }
            ApplySpatialBlend(owner);
            UpdatePlacement();
        }

        /// <summary>Resolves the authored event and sets all parameters before its first sample.</summary>
        /// <param name="owner">Warning sink for missing banks or parameter labels.</param>
        private void Start(GameplayAudio owner)
        {
            // A missing event or label is reported rather than substituted with unrelated audio.
            FMOD.RESULT result = FMODUnity.RuntimeManager.StudioSystem.getEvent(binding.EventPath, out FMOD.Studio.EventDescription description);
            if (result == FMOD.RESULT.OK)
                result = description.createInstance(out instance);
            if (result != FMOD.RESULT.OK)
            {
                owner.Warn(Key, "FMOD event unavailable: " + binding.EventPath + " (" + result + ").");
                Stop();
                return;
            }
            description.is3D(out spatial);
            foreach (AudioParameter value in binding.Parameters)
                if (value.Global)
                    FMODUnity.RuntimeManager.StudioSystem.setParameterByName(value.Name, value.Value);
                else
                    instance.setParameterByName(value.Name, value.Value);
            if (!string.IsNullOrEmpty(parameter) && (value.HasValue ? instance.setParameterByName(parameter, value.Value)
                : instance.setParameterByNameWithLabel(parameter, label)) != FMOD.RESULT.OK)
            {
                owner.Warn(Key + parameter + label, "FMOD parameter unavailable: " + Key + " / " + parameter + " / " + (value.HasValue ? value.Value.ToString() : label));
                Stop();
                return;
            }
            // A local voice sets its initial gain from the listener distance before playback starts.
            if (radius <= 0f)
                instance.setVolume(binding.Volume);
            instance.setPitch(binding.Pitch);
            if (spatial && (binding.Spatialize || radius > 0f))
            {
                float maximum = radius > 0f ? radius : binding.OverrideDistances ? binding.MaximumDistance : playback.MaximumDistance;
                float minimum = radius > 0f ? Mathf.Min(1f, radius * 0.1f) : binding.OverrideDistances ? binding.MinimumDistance : playback.MinimumDistance;
                instance.setProperty(FMOD.Studio.EVENT_PROPERTY.MINIMUM_DISTANCE, minimum);
                instance.setProperty(FMOD.Studio.EVENT_PROPERTY.MAXIMUM_DISTANCE, maximum);
            }
            UpdatePlacement();
            result = instance.start();
            started = result == FMOD.RESULT.OK;
            if (started && spatialBlend.HasValue)
                spatialDeadline = Time.unscaledTime + 1f;
            if (!started)
            {
                owner.Warn(Key + "start", "FMOD could not start " + Key + " (" + result + ").");
                Stop();
            }
        }

        /// <summary>Updates native placement and applies the listening radius to the entire event mix.</summary>
        private void UpdatePlacement()
        {
            // Keep the native spatializer for directional placement and its configured rolloff.
            if (spatial)
            {
                if (!binding.Spatialize && radius <= 0f
                    && FMODUnity.RuntimeManager.StudioSystem.getListenerAttributes(0, out FMOD.ATTRIBUTES_3D anchor) == FMOD.RESULT.OK)
                    instance.set3DAttributes(anchor);
                else
                    instance.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(position));
            }
            // Event gain also fades the centered part of Spatial Blend. Keep the timeline alive out of range.
            if (radius <= 0f)
                return;
            float gain = binding.Volume * Mathf.Clamp01(1f - FMODUnity.StudioListener.DistanceToNearestListener(position) / radius);
            if (gain != radiusVolume && instance.setVolume(gain) == FMOD.RESULT.OK)
                radiusVolume = gain;
        }

        /// <summary>Retains a panning override until the native event exposes its spatializer.</summary>
        /// <param name="blend">Finite panning strength from zero to one.</param>
        /// <returns>True when the active or queued voice accepts the override.</returns>
        public bool SetSpatialBlend(float blend)
        {
            if (stopped || !float.IsFinite(blend) || blend < 0f || blend > 1f)
                return false;
            spatialBlend = blend;
            spatialDeadline = Time.unscaledTime + 1f;
            // Ready events can apply before the next audio update; queued starts retry after bank loading.
            if (started && spatial && GameplaySpatialization.TryApply(instance, blend))
                spatialBlend = null;
            return true;
        }

        /// <summary>Retries only during native startup and reports an unavailable panner once.</summary>
        /// <param name="owner">Audio adapter receiving a failed override warning.</param>
        private void ApplySpatialBlend(GameplayAudio owner)
        {
            if (!spatialBlend.HasValue)
                return;
            if (!spatial || GameplaySpatialization.TryApply(instance, spatialBlend.Value))
                spatialBlend = null;
            else if (Time.unscaledTime >= spatialDeadline)
            {
                owner.Warn(Key + "panning", "Spatial panning is unavailable for " + Key + ".");
                spatialBlend = null;
            }
        }

        /// <summary>Changes this voice's configured local parameter without restarting its timeline.</summary>
        /// <param name="value">Finite parameter value to apply now or at queued startup.</param>
        /// <returns>True when the pending or live event accepts the value.</returns>
        public bool SetParameter(float value)
        {
            if (stopped || string.IsNullOrEmpty(parameter) || !float.IsFinite(value))
                return false;
            // Queued requests retain this value; live events update their existing timeline.
            this.value = value;
            return !started || instance.isValid() && instance.setParameterByName(parameter, value) == FMOD.RESULT.OK;
        }

        /// <summary>Allows configured one-shots to finish when their scene adapter leaves.</summary>
        /// <param name="owner">Adapter reporting unavailable native events.</param>
        internal void EndScene(GameplayAudio owner)
        {
            // A confirmation may be queued in the same frame that its button changes scenes.
            if (!stopped && binding.FinishOnSceneExit && FMODUnity.RuntimeManager.HaveAllBanksLoaded)
            {
                if (!started)
                    Start(owner);
                if (instance.isValid() && instance.getDescription(out FMOD.Studio.EventDescription description) == FMOD.RESULT.OK
                    && description.isOneshot(out bool oneShot) == FMOD.RESULT.OK && oneShot)
                {
                    instance.setPaused(false);
                    Release(false);
                    return;
                }
            }
            Stop();
        }

        /// <summary>Stops playback explicitly, including queued requests and menu music.</summary>
        public void Stop() => Release(true);

        /// <summary>Releases the managed handle while optionally allowing a finite native event to finish.</summary>
        /// <param name="stop">Whether playback must end immediately.</param>
        private void Release(bool stop)
        {
            // Native ownership ends here; no attached emitter component is needed.
            if (instance.isValid())
            {
                if (stop)
                    instance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                instance.release();
                instance.clearHandle();
            }
            stopped = true;
        }

        #endregion
        #endregion
    }
}
