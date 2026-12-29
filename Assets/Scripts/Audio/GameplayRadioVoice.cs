using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace RoadsideSpaceKebab.Audio
{
    /// <summary>Streams one local song into the existing FMOD Music bus and follows its radio emitter.</summary>
    internal sealed class GameplayRadioVoice : IAudioVoice
    {
        #region State

        private readonly string path;
        private readonly Transform source;
        private readonly float radius;
        private readonly float spatialBlend;
        private readonly float volume;
        private FMOD.Sound sound;
        private FMOD.Channel channel;
        private bool stopped;
        private bool paused = true;
        private readonly float deadline = Time.unscaledTime + 15f;

        #endregion

        #region Properties

        /// <summary>True while the file is opening, playing or paused.</summary>
        public bool IsPlaying => !stopped;

        #endregion

        #region Methods

        /// <summary>Starts opening the selected file on FMOD's streaming thread.</summary>
        /// <param name="path">Absolute path to the track.</param>
        /// <param name="source">Radio transform followed during playback.</param>
        /// <param name="radius">Listening distance in metres.</param>
        /// <param name="spatialBlend">Panning strength from zero to one.</param>
        /// <param name="volume">Volume of the project's radio binding.</param>
        internal GameplayRadioVoice(string path, Transform source, float radius, float spatialBlend, float volume)
        {
            this.path = path;
            this.source = source;
            this.radius = radius;
            this.spatialBlend = spatialBlend;
            this.volume = volume;
        }

        /// <summary>Starts the asynchronous read or reports that FMOD could not open it.</summary>
        /// <param name="owner">Backend used to report the file error once.</param>
        /// <returns>True when FMOD accepted the stream request.</returns>
        internal bool Open(GameplayAudio owner)
        {
            FMOD.RESULT result = FMODUnity.RuntimeManager.CoreSystem.createStream(path,
                FMOD.MODE._3D | FMOD.MODE._3D_LINEARROLLOFF | FMOD.MODE.NONBLOCKING, out sound);
            if (result == FMOD.RESULT.OK)
                return true;
            Fail(owner, result);
            return false;
        }

        /// <summary>Starts the ready stream, follows its source and releases it after playback.</summary>
        /// <param name="owner">Backend owning the stream.</param>
        /// <param name="group">Channel group of the configured Music bus.</param>
        /// <param name="pause">Whether gameplay time is paused.</param>
        internal void Tick(GameplayAudio owner, FMOD.ChannelGroup group, bool pause)
        {
            if (stopped)
                return;
            if (source == null)
            {
                Stop();
                return;
            }
            if (!channel.hasHandle())
            {
                FMOD.RESULT result = sound.getOpenState(out FMOD.OPENSTATE state, out _, out _, out _);
                if (result != FMOD.RESULT.OK || state == FMOD.OPENSTATE.ERROR
                    || state != FMOD.OPENSTATE.READY && Time.unscaledTime >= deadline)
                {
                    Fail(owner, result == FMOD.RESULT.OK ? FMOD.RESULT.ERR_FILE_BAD : result);
                    return;
                }
                if (state != FMOD.OPENSTATE.READY || pause)
                    return;
                result = FMODUnity.RuntimeManager.CoreSystem.playSound(sound, group, true, out channel);
                if (result != FMOD.RESULT.OK)
                {
                    Fail(owner, result);
                    return;
                }
                // Distance gain is shared by the centered and panned signal.
                channel.set3DMinMaxDistance(Mathf.Max(1f, radius), Mathf.Max(2f, radius + 1f));
                channel.set3DLevel(spatialBlend);
            }
            else if (channel.isPlaying(out bool playing) != FMOD.RESULT.OK || !playing)
            {
                Stop();
                return;
            }
            Vector3 position = source.position;
            FMOD.VECTOR world = FMODUnity.RuntimeUtils.ToFMODVector(position);
            FMOD.VECTOR velocity = default;
            channel.set3DAttributes(ref world, ref velocity);
            float distance = FMODUnity.StudioListener.DistanceToNearestListener(position);
            channel.setVolume(volume * (radius > 0f ? Mathf.Clamp01(1f - distance / radius) : 1f));
            if (pause != paused)
            {
                channel.setPaused(pause);
                paused = pause;
            }
        }

        /// <summary>Report an unreadable track and let the radio advance to the next file.</summary>
        /// <param name="owner">Backend that tracks reported audio errors.</param>
        /// <param name="result">FMOD error from opening or starting the stream.</param>
        private void Fail(GameplayAudio owner, FMOD.RESULT result)
        {
            owner.Warn(path, $"Radio could not play '{path}' ({result}).");
            Stop();
        }

        /// <summary>Reports that local radio streams have no FMOD Studio event parameters.</summary>
        /// <param name="value">Requested event parameter value.</param>
        /// <returns>False for file playback.</returns>
        public bool SetParameter(float value) => false;

        /// <summary>Stops the channel and releases the file stream.</summary>
        public void Stop()
        {
            if (stopped)
                return;
            stopped = true;
            if (channel.hasHandle())
                channel.stop();
            if (sound.hasHandle())
                sound.release();
        }

        #endregion
    }
}
