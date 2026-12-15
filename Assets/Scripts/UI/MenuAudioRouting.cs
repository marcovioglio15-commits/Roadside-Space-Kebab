using System.Collections;
using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.MenuStudio;
using UnityEngine;

namespace RoadsideSpaceKebab.UI
{
    /// <summary>Connects the menu controls and music to the project's FMOD setup.</summary>
    [RequireComponent(typeof(MenuHost))]
    public sealed class MenuAudioRouting : MonoBehaviour
    {
        #region Fields

        [Header("Audio Configuration")]
        [Tooltip("Audio preset that selects menu music, button sounds and the Master, Music and SFX buses.")]
        [SerializeField]
        private AudioPreset preset;
        private MenuHost host;
        private FMOD.Studio.Bus master;
        private FMOD.Studio.Bus music;
        private FMOD.Studio.Bus sfx;
        private float masterVolume = 1f;
        private float musicVolume = 1f;
        private float sfxVolume = 1f;
        private bool ready;
        private IAudioVoice title;
        private Coroutine titleRoutine;

        #endregion

        #region Methods
        #region Lifecycle

        /// <summary>Subscribes before the menu host publishes its saved settings.</summary>
        private void Awake()
        {
            host = GetComponent<MenuHost>();
            if (host.Settings != null)
            {
                host.Settings.MasterApplied.AddListener(Master);
                host.Settings.MusicApplied.AddListener(Music);
                host.Settings.SfxApplied.AddListener(Sfx);
            }
            host.AudioCue.AddListener(Cue);
            host.FeedbackRequested += Feedback;
            host.VisibilityChanged.AddListener(Visibility);
        }

        /// <summary>Restores music when the existing main-menu host is enabled again.</summary>
        private void OnEnable()
        {
            if (ready)
                Visibility(host.Visible);
        }

        /// <summary>Waits up to 15 seconds for FMOD banks, then connects the buses and applies saved volume.</summary>
        /// <returns>Startup routine that waits for the banks or logs a warning if setup fails.</returns>
        private IEnumerator Start()
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!FMODUnity.RuntimeManager.HaveAllBanksLoaded && Time.realtimeSinceStartup < deadline)
                yield return null;
            if (preset == null || !FMODUnity.RuntimeManager.HaveAllBanksLoaded)
            {
                Debug.LogWarning("Menu audio needs an Audio Preset and loaded FMOD banks.", this);
                yield break;
            }
            master = Resolve(preset.Routing.MasterBus);
            music = Resolve(preset.Routing.MusicBus);
            sfx = Resolve(preset.Routing.SfxBus);
            ready = true;
            Master(masterVolume);
            Music(musicVolume);
            Sfx(sfxVolume);
            if (isActiveAndEnabled)
                Visibility(host.Visible);
        }

        /// <summary>Stops the title track when this component is disabled.</summary>
        private void OnDisable()
        {
            // Button sounds can finish through the scene audio backend.
            StopTitle();
        }

        /// <summary>Unhooks settings, sound and visibility callbacks when this component is destroyed.</summary>
        private void OnDestroy()
        {
            if (host == null)
                return;
            if (host.Settings != null)
            {
                host.Settings.MasterApplied.RemoveListener(Master);
                host.Settings.MusicApplied.RemoveListener(Music);
                host.Settings.SfxApplied.RemoveListener(Sfx);
            }
            host.AudioCue.RemoveListener(Cue);
            host.FeedbackRequested -= Feedback;
            host.VisibilityChanged.RemoveListener(Visibility);
        }

        #endregion
        #region Routing

        /// <summary>Finds the FMOD bus selected in the audio preset.</summary>
        /// <param name="path">FMOD bus path from Audio Studio.</param>
        /// <returns>A valid bus handle or an empty handle after a warning.</returns>
        private FMOD.Studio.Bus Resolve(string path)
        {
            FMOD.RESULT result = FMODUnity.RuntimeManager.StudioSystem.getBus(path, out FMOD.Studio.Bus bus);
            if (result != FMOD.RESULT.OK)
                Debug.LogWarning("Menu audio bus is unavailable: " + path + " (" + result + ").", this);
            return bus;
        }

        /// <summary>Multiplies the preset's master volume by the value saved in the menu.</summary>
        /// <param name="value">Normalized user volume.</param>
        private void Master(float value)
        {
            // Keep the value if FMOD is still loading. Start applies it once the bus is ready.
            masterVolume = value;
            if (ready && master.isValid())
                master.setVolume(value * preset.Playback.MasterVolume);
        }

        /// <summary>Multiplies the preset's music volume by the value saved in the menu.</summary>
        /// <param name="value">Normalized user volume.</param>
        private void Music(float value)
        {
            musicVolume = value;
            if (ready && music.isValid())
                music.setVolume(value * preset.Routing.MusicVolume);
        }

        /// <summary>Multiplies the preset's effects volume by the value saved in the menu.</summary>
        /// <param name="value">Normalized user volume.</param>
        private void Sfx(float value)
        {
            sfxVolume = value;
            if (ready && sfx.isValid())
                sfx.setVolume(value * preset.Routing.SfxVolume);
        }

        /// <summary>Plays the event key requested by the menu if audio is enabled.</summary>
        /// <param name="key">Catalog key requested by a UI control.</param>
        private void Cue(string key)
        {
            if (!isActiveAndEnabled || preset == null || string.IsNullOrEmpty(key) || !preset.Playback.Enabled)
                return;
            StudioAudio.Play(key, null);
        }

        /// <summary>Plays the preset's default focus or confirm sound if it is enabled.</summary>
        /// <param name="cue">UI interaction that just occurred.</param>
        private void Feedback(MenuAudioCue cue)
        {
            // Controls with their own sound key call Cue directly.
            if (preset == null || preset.Menu == null)
                return;
            switch (cue)
            {
                case MenuAudioCue.Focus when preset.Menu.Hover: Cue(preset.Menu.HoverEvent); break;
                case MenuAudioCue.Confirm when preset.Menu.Confirm: Cue(preset.Menu.ConfirmEvent); break;
            }
        }

        #endregion
        #region Main Menu Music

        /// <summary>Starts music only while the main-menu host remains visible.</summary>
        /// <param name="visible">Current host visibility.</param>
        private void Visibility(bool visible)
        {
            // Pause menus play button sounds but leave gameplay music alone.
            if (!ready || !visible || !isActiveAndEnabled || host.Kind != MenuKind.Main
                || preset.Menu == null || !preset.Menu.Music || string.IsNullOrEmpty(preset.Menu.MusicEvent))
                StopTitle();
            else if (titleRoutine == null)
                titleRoutine = StartCoroutine(MaintainTitle());
        }

        /// <summary>Starts the title track again when its current instance ends.</summary>
        /// <returns>Loop that runs while menu music is enabled.</returns>
        private IEnumerator MaintainTitle()
        {
            while (preset.Playback.Enabled && preset.Menu.Music)
            {
                if (title == null || !title.IsPlaying)
                    title = StudioAudio.Play(preset.Menu.MusicEvent, null);
                yield return null;
            }
            title?.Stop();
            title = null;
            titleRoutine = null;
        }

        /// <summary>Stops the title track and the loop that can restart it.</summary>
        private void StopTitle()
        {
            if (titleRoutine != null)
                StopCoroutine(titleRoutine);
            titleRoutine = null;
            title?.Stop();
            title = null;
        }

        #endregion
        #endregion
    }
}
