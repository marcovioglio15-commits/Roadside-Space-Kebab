using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace RoadsideSpaceKebab.Audio
{
    /// <summary>Starts one FMOD event when its banks are ready, follows the emitter and releases the instance at the end.</summary>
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

        /// <summary>Sound key checked by the single-instance rule.</summary>
        internal string Key => binding.Key;
        /// <summary>Emitter compared when a second request uses the same key.</summary>
        internal Transform Source => source;
        /// <summary>True while queued, paused or playing.</summary>
        public bool IsPlaying => !stopped;

        #endregion

        #region Methods
        #region Playback

        /// <summary>Captures an event request without requiring banks to have finished loading.</summary>
        /// <param name="binding">Configured event and mix options.</param>
        /// <param name="playback">Default attenuation settings.</param>
        /// <param name="source">Optional moving transform.</param>
        /// <param name="position">Initial world position.</param>
        /// <param name="parameter">Optional local parameter name.</param>
        /// <param name="label">Parameter label.</param>
        /// <param name="radius">Optional radius override.</param>
        /// <param name="value">Optional initial numeric parameter value.</param>
        internal GameplayVoice(AudioBinding binding, AudioPlayback playback, Transform source, Vector3 position, string parameter, string label, float radius, float? value)
        {
            this.binding = binding;
            this.playback = playback;
            this.source = source;
            this.position = position;
            this.parameter = parameter;
            this.label = label;
            this.radius = radius;
            this.value = value;
        }

        /// <summary>Starts the sound when ready, follows the emitter and releases finished playback.</summary>
        /// <param name="ready">Whether FMOD finished loading the configured banks.</param>
        /// <param name="pause">Whether gameplay is paused.</param>
        /// <param name="owner">Scene backend that reports playback warnings.</param>
        internal void Tick(bool ready, bool pause, GameplayAudio owner)
        {
            // Wait for the banks before creating or updating the FMOD event.
            if (stopped || !ready)
                return;
            // Menu feedback can play through pause if the binding allows it.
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

        /// <summary>Creates the FMOD event and sets its parameters, mix and position before playback.</summary>
        /// <param name="owner">Scene backend that reports missing events or parameters.</param>
        private void Start(GameplayAudio owner)
        {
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
            // Set the preset parameters first so the caller can override one for this voice.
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
            // A request with a radius gets its starting volume from UpdatePlacement.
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

        /// <summary>Moves the FMOD event and fades the whole voice with distance when a radius is set.</summary>
        private void UpdatePlacement()
        {
            // Center a 3D event at the listener if the binding disables spatial sound.
            if (spatial)
            {
                if (!binding.Spatialize && radius <= 0f
                    && FMODUnity.RuntimeManager.StudioSystem.getListenerAttributes(0, out FMOD.ATTRIBUTES_3D anchor) == FMOD.RESULT.OK)
                    instance.set3DAttributes(anchor);
                else
                    instance.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(position));
            }
            // Fade the centered sound too. Outside the radius the timeline keeps running silently.
            if (radius <= 0f)
                return;
            float gain = binding.Volume * Mathf.Clamp01(1f - FMODUnity.StudioListener.DistanceToNearestListener(position) / radius);
            if (gain != radiusVolume && instance.setVolume(gain) == FMOD.RESULT.OK)
                radiusVolume = gain;
        }

        /// <summary>Sets the panning strength or queues it until the event's panner is ready.</summary>
        /// <param name="blend">Finite panning strength from zero to one.</param>
        /// <returns>True when the active or queued voice accepts the override.</returns>
        public bool SetSpatialBlend(float blend)
        {
            if (stopped || !float.IsFinite(blend) || blend < 0f || blend > 1f)
                return false;
            spatialBlend = blend;
            spatialDeadline = Time.unscaledTime + 1f;
            // Apply immediately if the voice is already running and its panner is available.
            if (started && spatial && GameplaySpatialization.TryApply(instance, blend))
                spatialBlend = null;
            return true;
        }

        /// <summary>Tries the pending panning change until it works or the one-second window closes.</summary>
        /// <param name="owner">Scene backend that reports a missing panner.</param>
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

        /// <summary>Sets the local parameter on this voice while keeping its current playback time.</summary>
        /// <param name="value">Finite parameter value to apply now or at queued startup.</param>
        /// <returns>True when the pending or live event accepts the value.</returns>
        public bool SetParameter(float value)
        {
            if (stopped || string.IsNullOrEmpty(parameter) || !float.IsFinite(value))
                return false;
            this.value = value;
            return !started || instance.isValid() && instance.setParameterByName(parameter, value) == FMOD.RESULT.OK;
        }

        /// <summary>Releases the voice when the scene closes and lets eligible one-shots finish.</summary>
        /// <param name="owner">Scene backend that reports errors if a queued one-shot needs to start.</param>
        internal void EndScene(GameplayAudio owner)
        {
            // A menu confirmation may still be queued when its button changes scenes.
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

        /// <summary>Gives the event handle back to FMOD and marks the voice as stopped.</summary>
        /// <param name="stop">Whether playback must end immediately.</param>
        private void Release(bool stop)
        {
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
