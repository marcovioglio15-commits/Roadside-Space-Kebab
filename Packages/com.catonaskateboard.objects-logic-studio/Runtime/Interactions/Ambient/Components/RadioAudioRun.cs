using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Plays the selected station and tracks whether this radio mutes background music.</summary>
    internal sealed class RadioAudioRun
    {
        #region State

        private IAudioVoice voice;
        private IStudioAudioBackend backend;
        private bool separateMusic;
        private int channel = -1;
        private float retry;

        #endregion

        #region Methods
        #region Playback

        /// <summary>Starts the current station when it needs a voice and playback is allowed.</summary>
        /// <param name="owner">Radio that owns the voice and any mute request.</param>
        /// <param name="settings">Station and playback settings.</param>
        /// <param name="radius">Distance in metres where playback fades out.</param>
        internal void Tick(ObjectAmbient owner, RadioSettings settings, float radius)
        {
            // A shorter station list can make a saved channel index invalid.
            if (channel < 0 || channel >= settings.Channels.Length)
                channel = settings.InitialChannel;
            RefreshMusicOwner(owner, settings.SeparateBackgroundMusic);
            // Leave playing voices alone and wait between failed starts.
            if (settings.Channels[channel].Value <= 0f || Time.timeScale <= 0f
                || voice != null && voice.IsPlaying || Time.unscaledTime < retry)
                return;
            voice = StudioAudio.Play("mus_radio", owner.transform, settings.Parameter, settings.Channels[channel].Value, radius);
            if (voice is ISpatialAudioVoice spatial)
                spatial.SetSpatialBlend(settings.SpatialBlend);
            retry = Time.unscaledTime + (voice == null ? 1f : 0f);
        }

        /// <summary>Moves to the next station and changes the existing voice when it can.</summary>
        /// <param name="owner">Radio whose station changes.</param>
        /// <param name="settings">Station list and button sound setting.</param>
        /// <param name="radius">Distance in metres where playback fades out.</param>
        internal void Cycle(ObjectAmbient owner, RadioSettings settings, float radius)
        {
            int previous = channel < 0 || channel >= settings.Channels.Length ? settings.InitialChannel : channel;
            channel = (previous + 1) % settings.Channels.Length;
            // Stop the voice for OFF. If the parameter change fails, Tick starts a new voice.
            if (voice != null && (settings.Channels[channel].Value <= 0f
                || voice.IsPlaying && !voice.SetParameter(settings.Channels[channel].Value)))
            {
                voice.Stop();
                voice = null;
            }
            retry = 0f;
            Tick(owner, settings, radius);
            if (settings.ChannelSound && channel != previous && settings.Channels[channel].Value != settings.Channels[previous].Value)
                StudioAudio.Play("sfx_radiobutton", owner.transform);
        }

        /// <summary>Stops the voice and releases the radio's request to mute background music.</summary>
        /// <param name="owner">Radio that holds the mute request.</param>
        /// <param name="reset">True when a new Play session should use the configured start station.</param>
        internal void Stop(ObjectAmbient owner, bool reset = false)
        {
            voice?.Stop();
            voice = null;
            retry = 0f;
            if (backend is IStudioMusicBackend music)
                music.SetLocalMusicOwner(owner, false);
            backend = null;
            if (reset)
                channel = -1;
        }

        /// <summary>Updates the mute request when the audio backend or music setting changes.</summary>
        /// <param name="owner">Radio making the mute request.</param>
        /// <param name="separate">True if background music can keep playing.</param>
        private void RefreshMusicOwner(ObjectAmbient owner, bool separate)
        {
            // Stop the old voice and clear its mute request before using a new backend.
            bool changed = !ReferenceEquals(backend, StudioAudio.Backend);
            if (!changed && separateMusic == separate)
                return;
            if (changed)
            {
                voice?.Stop();
                voice = null;
                retry = 0f;
            }
            if (backend is IStudioMusicBackend previous)
                previous.SetLocalMusicOwner(owner, false);
            backend = StudioAudio.Backend;
            separateMusic = separate;
            if (!separateMusic)
                StudioAudio.SetLocalMusicOwner(owner, true);
        }

        #endregion
        #endregion
    }
}
