using System.Collections;
using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.MenuStudio;
using UnityEngine;

namespace RoadsideSpaceKebab.UI
{
    /// <summary>Connects menu music, UI feedback and volume preferences to the Audio Studio catalog.</summary>
    [RequireComponent(typeof(MenuHost))]
    public sealed class MenuAudioRouting : MonoBehaviour
    {
        #region Fields

        [Header("Audio Configuration")]
        [Tooltip("Audio Studio preset supplying menu music, UI feedback and FMOD bus routing.")]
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
            // Runtime callbacks avoid serialized links to transient FMOD handles.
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
            // Startup resolves buses before any recurring music maintenance begins.
            if (ready)
                Visibility(host.Visible);
        }

        /// <summary>Waits for the project's bank loading before resolving each configured bus once.</summary>
        /// <returns>A startup routine that ends after bank readiness or a reported timeout.</returns>
        private IEnumerator Start()
        {
            // Startup polling ends permanently; volume changes subsequently update cached handles only.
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

        /// <summary>Ends only the music owned by this menu when its hierarchy closes.</summary>
        private void OnDisable()
        {
            // UI one-shots belong to the scene backend and can finish after a page closes.
            StopTitle();
        }

        /// <summary>Removes callbacks before the menu hierarchy is released.</summary>
        private void OnDestroy()
        {
            // FMOD owns the buses; menu teardown never releases or stops shared audio resources.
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

        /// <summary>Resolves a configured bus and reports missing bank routing.</summary>
        /// <param name="path">FMOD bus path from Audio Studio.</param>
        /// <returns>A valid bus handle or an empty handle after a warning.</returns>
        private FMOD.Studio.Bus Resolve(string path)
        {
            // Incorrect Music/SFX paths remain visible instead of changing Master as an implicit fallback.
            FMOD.RESULT result = FMODUnity.RuntimeManager.StudioSystem.getBus(path, out FMOD.Studio.Bus bus);
            if (result != FMOD.RESULT.OK)
                Debug.LogWarning("Menu audio bus is unavailable: " + path + " (" + result + ").", this);
            return bus;
        }

        /// <summary>Applies the confirmed master preference over the project's baseline mix.</summary>
        /// <param name="value">Normalized user volume.</param>
        private void Master(float value)
        {
            // Retain early settings events until asynchronous bank loading finishes.
            masterVolume = value;
            if (ready && master.isValid())
                master.setVolume(value * preset.Playback.MasterVolume);
        }

        /// <summary>Applies the confirmed music preference to its dedicated bus.</summary>
        /// <param name="value">Normalized user volume.</param>
        private void Music(float value)
        {
            // Music settings never affect effects routed to another bus.
            musicVolume = value;
            if (ready && music.isValid())
                music.setVolume(value * preset.Routing.MusicVolume);
        }

        /// <summary>Applies the confirmed effects preference to its dedicated bus.</summary>
        /// <param name="value">Normalized user volume.</param>
        private void Sfx(float value)
        {
            // Retain the baseline gain set in Audio Studio.
            sfxVolume = value;
            if (ready && sfx.isValid())
                sfx.setVolume(value * preset.Routing.SfxVolume);
        }

        /// <summary>Plays a configured menu cue using the Audio Studio event catalog.</summary>
        /// <param name="key">Catalog key requested by a UI control.</param>
        private void Cue(string key)
        {
            // Empty or unassigned cues intentionally remain silent.
            if (!isActiveAndEnabled || preset == null || string.IsNullOrEmpty(key) || !preset.Playback.Enabled)
                return;
            StudioAudio.Play(key, null);
        }

        /// <summary>Resolves the default selection or confirmation trigger from Audio Studio.</summary>
        /// <param name="cue">UI interaction that just occurred.</param>
        private void Feedback(MenuAudioCue cue)
        {
            // Explicit style keys continue through AudioCue; empty keys use these shared settings.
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
            // Pause hosts retain gameplay music policy and only provide UI feedback.
            if (!ready || !visible || !isActiveAndEnabled || host.Kind != MenuKind.Main
                || preset.Menu == null || !preset.Menu.Music || string.IsNullOrEmpty(preset.Menu.MusicEvent))
                StopTitle();
            else if (titleRoutine == null)
                titleRoutine = StartCoroutine(MaintainTitle());
        }

        /// <summary>Repeats finite menu tracks at their playback boundary while the menu is visible.</summary>
        /// <returns>A routine scoped to active main-menu music.</returns>
        private IEnumerator MaintainTitle()
        {
            // Sustained FMOD events keep their instance; finite tracks can repeat naturally.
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

        /// <summary>Releases the main-menu track independently of shared bus resources.</summary>
        private void StopTitle()
        {
            // Stop both the recurring request and any queued or playing instance.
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
