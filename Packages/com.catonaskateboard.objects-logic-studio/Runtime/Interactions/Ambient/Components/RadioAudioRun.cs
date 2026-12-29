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
        private int defaultChannel = -1;
        private int defaultCount = -1;
        private RadioFileChannel fileChannel;
        private uint libraryRevision;
        private int nextTrack;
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
            RefreshChannels(settings);
            RefreshMusicOwner(owner, settings.SeparateBackgroundMusic);
            // Leave playing voices alone and wait between failed starts.
            if (Time.timeScale <= 0f || voice != null && voice.IsPlaying || Time.unscaledTime < retry)
                return;
            if (fileChannel != null)
            {
                if (backend is IRadioFileBackend { RadioFilesReady: true } files)
                {
                    voice = files.PlayRadioFile(fileChannel.Tracks[nextTrack], owner.transform, radius, settings.SpatialBlend);
                    nextTrack = (nextTrack + 1) % fileChannel.Tracks.Count;
                    retry = Time.unscaledTime + 0.25f;
                }
                return;
            }
            float value = DefaultValue(settings);
            if (value <= 0f)
                return;
            voice = StudioAudio.Play("mus_radio", owner.transform, settings.Parameter, value, radius);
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
            RefreshChannels(settings);
            int previous = channel;
            float previousValue = DefaultValue(settings);
            RadioFileChannel previousFile = fileChannel;
            Select(settings, (channel + 1) % ChannelCount(settings));
            Tick(owner, settings, radius);
            if (settings.ChannelSound && channel != previous
                && (previousFile != fileChannel || previousValue != DefaultValue(settings)))
                StudioAudio.Play("sfx_radiobutton", owner.transform);
        }

        /// <summary>Keeps the selected station when an applied setting or rescan changes the station list.</summary>
        /// <param name="settings">Configured FMOD station entries.</param>
        private void RefreshChannels(RadioSettings settings)
        {
            RadioChannelMode mode = RadioLibrary.Mode;
            if (channel >= 0 && libraryRevision == RadioLibrary.Revision && defaultCount == settings.Channels.Length)
                return;
            libraryRevision = RadioLibrary.Revision;
            defaultCount = settings.Channels.Length;
            int requested;
            if (mode == RadioChannelMode.YourChannels)
                requested = channel >= 0 && fileChannel == null && DefaultValue(settings) <= 0f
                    ? 0 : Mathf.Min(1, ChannelCount(settings) - 1);
            else
                requested = (uint)defaultChannel < defaultCount ? defaultChannel : settings.InitialChannel;
            if (mode != RadioChannelMode.DefaultChannels && fileChannel != null)
                for (int index = 0; index < RadioLibrary.Channels.Count; index++)
                    if (RadioLibrary.Channels[index].Id == fileChannel.Id)
                    {
                        requested = index + (mode == RadioChannelMode.Both ? defaultCount : 1);
                        break;
                    }
            Select(settings, requested);
        }

        /// <summary>Counts the configured, local and Off entries available in the active mode.</summary>
        /// <param name="settings">Configured FMOD station entries.</param>
        /// <returns>Number of stations in the radio's cycle.</returns>
        private static int ChannelCount(RadioSettings settings) => RadioLibrary.Mode switch
        {
            RadioChannelMode.YourChannels => 1 + RadioLibrary.Channels.Count,
            RadioChannelMode.Both => settings.Channels.Length + RadioLibrary.Channels.Count,
            _ => settings.Channels.Length
        };

        /// <summary>Switches between the FMOD event, a file playlist and Off.</summary>
        /// <param name="settings">Configured FMOD station entries.</param>
        /// <param name="index">Index in the active station cycle.</param>
        private void Select(RadioSettings settings, int index)
        {
            int previousDefault = defaultChannel;
            RadioFileChannel previousFile = fileChannel;
            int startOfFiles = RadioLibrary.Mode == RadioChannelMode.YourChannels ? 1 : settings.Channels.Length;
            channel = index;
            defaultChannel = index < startOfFiles && RadioLibrary.Mode != RadioChannelMode.YourChannels ? index : -1;
            fileChannel = index >= startOfFiles ? RadioLibrary.Channels[index - startOfFiles] : null;
            if (previousDefault == defaultChannel && ReferenceEquals(previousFile, fileChannel))
                return;
            float value = DefaultValue(settings);
            if (voice != null && (previousFile != null || value <= 0f || !voice.SetParameter(value)))
            {
                voice.Stop();
                voice = null;
            }
            nextTrack = 0;
            retry = 0f;
        }

        /// <summary>Gets the numeric parameter for a configured FMOD station.</summary>
        /// <param name="settings">Configured FMOD station entries.</param>
        /// <returns>Parameter value, or zero when no FMOD station is selected.</returns>
        private float DefaultValue(RadioSettings settings) => (uint)defaultChannel < settings.Channels.Length
            ? settings.Channels[defaultChannel].Value : 0f;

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
            {
                channel = -1;
                defaultChannel = -1;
                fileChannel = null;
                nextTrack = 0;
            }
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
