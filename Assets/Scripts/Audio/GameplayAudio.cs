using System.Collections.Generic;
using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace RoadsideSpaceKebab.Audio
{
    /// <summary>Plays the scene's Audio Preset events through FMOD and manages its voices and background music.</summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class GameplayAudio : MonoBehaviour, IStudioAudioBackend, IStudioMusicBackend, IRadioFileBackend
    {
        #region Fields

        [Header("Scene Audio")]
        [Tooltip("Catalog the scene uses to look up sound keys and playback settings.")]
        [SerializeField]
        private AudioPreset preset;
        [Tooltip("Optional background music key for this scene. Radio stations play from their own emitters.")]
        [SerializeField]
        private string music = string.Empty;
        private readonly Dictionary<string, AudioBinding> bindings = new Dictionary<string, AudioBinding>();
        private readonly Dictionary<string, Queue<float>> history = new Dictionary<string, Queue<float>>();
        private readonly HashSet<string> warnings = new HashSet<string>();
        private readonly List<GameplayVoice> voices = new List<GameplayVoice>();
        private readonly List<GameplayRadioVoice> radioVoices = new List<GameplayRadioVoice>();
        private FMOD.Studio.Bus radioBus;
        private FMOD.ChannelGroup radioGroup;
        private bool radioBusLocked;
        private bool initialized;
        private float deadline;
        private IAudioVoice musicVoice;
        private float nextMusic;
        private readonly HashSet<Object> localMusicOwners = new HashSet<Object>();

        #endregion

        #region Properties

        /// <summary>Whether local radio files can be routed into the loaded Music bus.</summary>
        public bool RadioFilesReady => initialized && preset.Playback.Enabled && FMODUnity.RuntimeManager.HaveAllBanksLoaded;

        #endregion

        #region Methods
        #region Lifecycle

        /// <summary>Registers the scene catalog before player and interaction initialization.</summary>
        private void OnEnable()
        {
            Initialize();
        }

        /// <summary>Rebinds loaded components when Unity enters Play without reloading the scene.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Restore()
        {
            foreach (GameplayAudio audio in FindObjectsByType<GameplayAudio>())
                if (audio.isActiveAndEnabled)
                    audio.Initialize();
        }

        /// <summary>Indexes keys once and queues music until bank loading completes.</summary>
        private void Initialize()
        {
            // Keep this catalog if the same component is already registered.
            if (initialized && ReferenceEquals(StudioAudio.Backend, this))
                return;
            Shutdown();
            if (StudioAudio.Backend != null || preset == null)
            {
                Debug.LogWarning("Gameplay audio needs one active adapter and an Audio Preset.", this);
                return;
            }
            foreach (AudioBinding binding in preset.Events)
                if (binding != null && !string.IsNullOrWhiteSpace(binding.Key) && !bindings.TryAdd(binding.Key, binding))
                    Warn(binding.Key, "Duplicate audio key: " + binding.Key);
            StudioAudio.Backend = this;
            initialized = true;
            deadline = Time.realtimeSinceStartup + 15f;
            if (!string.IsNullOrEmpty(music))
                musicVoice = Play(music, null, Vector3.zero, null, null, 0f);
        }

        /// <summary>Updates active voices, drops expired requests and restarts the scene track when needed.</summary>
        private void Update()
        {
            if (!initialized)
                return;
            if (preset.Playback.Enabled && localMusicOwners.Count == 0 && !string.IsNullOrEmpty(music) && Time.unscaledTime >= nextMusic
                && (musicVoice == null || !musicVoice.IsPlaying))
            {
                musicVoice = Play(music, null, Vector3.zero, null, null, 0f);
                nextMusic = Time.unscaledTime + 1f;
            }
            // Skip the bank check when there is no voice to update.
            if (voices.Count == 0 && radioVoices.Count == 0)
                return;
            bool ready = FMODUnity.RuntimeManager.HaveAllBanksLoaded;
            bool paused = Time.timeScale <= 0f;
            for (int index = radioVoices.Count - 1; index >= 0; index--)
            {
                GameplayRadioVoice voice = radioVoices[index];
                if (ready && preset.Playback.Enabled)
                    voice.Tick(this, radioGroup, paused);
                else
                    voice.Stop();
                if (!voice.IsPlaying)
                    radioVoices.RemoveAt(index);
            }
            for (int index = voices.Count - 1; index >= 0; index--)
            {
                GameplayVoice voice = voices[index];
                if (!preset.Playback.Enabled || !ready && Time.realtimeSinceStartup > deadline)
                    voice.Stop();
                else
                    voice.Tick(ready, paused, this);
                if (!voice.IsPlaying)
                    voices.RemoveAt(index);
            }
            if (!ready && Time.realtimeSinceStartup > deadline)
                Warn("banks", "Gameplay audio timed out waiting for FMOD banks.");
        }

        /// <summary>Releases scene audio when this component is disabled or unloaded.</summary>
        private void OnDisable()
        {
            Shutdown();
        }

        /// <summary>Releases voices, clears the catalog and unregisters this backend.</summary>
        private void Shutdown()
        {
            // A one-shot marked to finish on exit can keep playing after its handle is released.
            foreach (GameplayVoice voice in voices)
                voice.EndScene(this);
            voices.Clear();
            foreach (GameplayRadioVoice voice in radioVoices)
                voice.Stop();
            radioVoices.Clear();
            if (radioBusLocked && radioBus.isValid())
                radioBus.unlockChannelGroup();
            radioBus = default;
            radioGroup = default;
            radioBusLocked = false;
            musicVoice = null;
            nextMusic = 0f;
            bindings.Clear();
            history.Clear();
            warnings.Clear();
            localMusicOwners.Clear();
            initialized = false;
            if (ReferenceEquals(StudioAudio.Backend, this))
                StudioAudio.Backend = null;
        }

        #endregion
        #region Playback

        /// <summary>Creates a file stream on the same Music bus controlled by the menus.</summary>
        /// <param name="path">Absolute path to the local station's track.</param>
        /// <param name="source">Radio playing the track.</param>
        /// <param name="radius">Listening distance in metres.</param>
        /// <param name="spatialBlend">Panning strength from zero to one.</param>
        /// <returns>Voice tracking the stream, or null when the route or file is unavailable.</returns>
        public IAudioVoice PlayRadioFile(string path, Transform source, float radius, float spatialBlend)
        {
            if (!RadioFilesReady || source == null || !BindRadioBus())
                return null;
            float volume = bindings.TryGetValue("mus_radio", out AudioBinding binding) ? binding.Volume : 1f;
            GameplayRadioVoice voice = new GameplayRadioVoice(path, source, radius, spatialBlend, volume);
            if (!voice.Open(this))
                return null;
            radioVoices.Add(voice);
            return voice;
        }

        /// <summary>Pins the existing Music bus channel group while local streams can use it.</summary>
        /// <returns>True when FMOD can route local radio audio through this group.</returns>
        private bool BindRadioBus()
        {
            if (radioGroup.hasHandle())
                return true;
            FMOD.RESULT result;
            if (!radioBusLocked)
            {
                result = FMODUnity.RuntimeManager.StudioSystem.getBus(preset.Routing.MusicBus, out radioBus);
                if (result == FMOD.RESULT.OK)
                    result = radioBus.lockChannelGroup();
                if (result != FMOD.RESULT.OK)
                {
                    Warn("radio-file-bus", $"Radio Music bus is unavailable ({result}).");
                    return false;
                }
                radioBusLocked = true;
                FMODUnity.RuntimeManager.StudioSystem.flushCommands();
            }
            result = radioBus.getChannelGroup(out radioGroup);
            if (result != FMOD.RESULT.OK)
                Warn("radio-file-group", $"Radio Music channel group is unavailable ({result}).");
            return result == FMOD.RESULT.OK;
        }

        /// <summary>Restarts the scene track when the day flow starts a new day.</summary>
        public void RestartMusic()
        {
            musicVoice?.Stop();
            musicVoice = null;
            nextMusic = 0f;
            if (!initialized || localMusicOwners.Count > 0 || string.IsNullOrEmpty(music))
                return;
            // The old music request must not count against this day's rate limit.
            history.Remove(music);
            musicVoice = Play(music, null, Vector3.zero, null, null, 0f);
            nextMusic = Time.unscaledTime + 1f;
        }

        /// <summary>Stops the scene track while any local radio controls music.</summary>
        /// <param name="owner">Radio claiming or releasing music.</param>
        /// <param name="active">True while this radio controls music, including on Off.</param>
        public void SetLocalMusicOwner(Object owner, bool active)
        {
            if (active)
            {
                if (owner != null && localMusicOwners.Add(owner))
                {
                    musicVoice?.Stop();
                    musicVoice = null;
                }
            }
            else if (localMusicOwners.Remove(owner))
                nextMusic = 0f;
        }

        /// <summary>Checks the sound key and limits, then starts the voice or queues it until the banks load.</summary>
        /// <param name="key">Unique Audio Studio binding key.</param>
        /// <param name="source">Optional moving emitter.</param>
        /// <param name="position">Initial world position.</param>
        /// <param name="parameter">Optional local event parameter to set before playback.</param>
        /// <param name="label">FMOD parameter label.</param>
        /// <param name="radius">Optional positive attenuation override.</param>
        /// <param name="value">Optional numeric value supplied before event startup.</param>
        /// <returns>New voice to control, or null if the request was skipped.</returns>
        public IAudioVoice Play(string key, Transform source, Vector3 position, string parameter, string label, float radius, float? value = null)
        {
            if (!initialized || !preset.Playback.Enabled || string.IsNullOrEmpty(key))
                return null;
            if (!bindings.TryGetValue(key, out AudioBinding binding) || string.IsNullOrEmpty(binding.EventPath))
            {
                if (preset.Playback.LogMissingEvents)
                    Warn(key, "Assign an Audio Studio event for key: " + key);
                return null;
            }
            // A queued or paused voice also counts as the emitter's one instance.
            if (binding.SingleInstance)
                foreach (GameplayVoice voice in voices)
                    if (voice.Key == key && voice.Source == source && voice.IsPlaying)
                        return null;
            if (!AcceptRate(binding))
                return null;
            GameplayVoice created = new GameplayVoice(binding, preset.Playback, source, position, parameter, label, radius, value);
            voices.Add(created);
            created.Tick(FMODUnity.RuntimeManager.HaveAllBanksLoaded, Time.timeScale <= 0f, this);
            return created;
        }

        /// <summary>Limits requests for one key across all emitters.</summary>
        /// <param name="binding">Event options.</param>
        /// <returns>True if the request fits in the current time window.</returns>
        private bool AcceptRate(AudioBinding binding)
        {
            if (!binding.LimitRate)
                return true;
            if (!history.TryGetValue(binding.Key, out Queue<float> times))
            {
                times = new Queue<float>();
                history.Add(binding.Key, times);
            }
            // Freeze the rate window for sounds that pause with gameplay.
            float time = binding.PauseWithGameplay ? Time.time : Time.unscaledTime;
            while (times.Count > 0 && time - times.Peek() >= binding.WindowSeconds)
                times.Dequeue();
            if (times.Count >= binding.MaxPlays)
                return false;
            times.Enqueue(time);
            return true;
        }

        /// <summary>Reports each missing binding or parameter once per scene lifetime.</summary>
        /// <param name="key">Key used to suppress repeated warnings.</param>
        /// <param name="message">Warning shown in the Console.</param>
        internal void Warn(string key, string message)
        {
            if (warnings.Add(key))
                Debug.LogWarning(message, this);
        }

        #endregion
        #endregion
    }
}
