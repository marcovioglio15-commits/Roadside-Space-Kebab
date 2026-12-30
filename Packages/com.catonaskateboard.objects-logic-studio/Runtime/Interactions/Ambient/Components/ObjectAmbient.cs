using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Plays ambience or runs an input-driven radio on this object.</summary>
    [AddComponentMenu("Objects Logic Studio/Play Ambient")]
    public sealed class ObjectAmbient : ObjectRequestedInteraction, IRadioChannelSource
    {
        #region Fields

        [Header("Ambient")]
        [Tooltip("Choose the sound, listening distance and radio settings.")]
        [SerializeField]
        private AmbientSettings settings = new AmbientSettings();
        private IAudioVoice voice;
        private bool ready;
        private AmbientMode mode;
        private string ambientEvent;
        private float retry;
        private readonly RadioAudioRun radio = new RadioAudioRun();

        #endregion
        #region Properties

        /// <summary>Saved settings used by playback, the editor and presets.</summary>
        public AmbientSettings Settings => settings;
        /// <summary>Identifies the Play Ambient card in the interaction stack.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.PlayAmbient;
        /// <summary>Registers for player input in Radio mode.</summary>
        public override bool UsesInput => settings.Mode == AmbientMode.Radio;
        /// <summary>Sets how the player can target the radio to change station.</summary>
        public override TransferTargetSettings Target => settings.Radio.Target;
        /// <summary>Number of configured stations in the radio's default rotation.</summary>
        public int DefaultChannelCount => settings?.Mode == AmbientMode.Radio ? settings.Radio?.Channels?.Length ?? 0 : 0;

        #endregion
        #region Methods

        /// <summary>Returns the station label used by Audio settings.</summary>
        /// <param name="index">Zero-based index in playback order.</param>
        /// <returns>The configured name, or an empty string for a missing entry.</returns>
        public string GetDefaultChannelName(int index) =>
            (uint)index < DefaultChannelCount ? settings.Radio.Channels[index]?.Name ?? string.Empty : string.Empty;

        #region Lifecycle

        /// <summary>Checks the settings and prepares the emitter when enabled.</summary>
        protected override void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Configure();
        }

        /// <summary>Resets active emitters at Play Mode entry, including the selected station.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            foreach (ObjectAmbient ambient in FindObjectsByType<ObjectAmbient>())
                if (ambient.isActiveAndEnabled)
                    ambient.Configure(true);
        }

        /// <summary>Starts, retries or stops playback as the object becomes available.</summary>
        private void Update()
        {
            // A new mode or ambient event needs fresh playback and input registration.
            if (settings != null && (settings.Mode != mode || mode == AmbientMode.Ambient && settings.Event != ambientEvent))
                Configure();
            // Stop the sound when the object is locked, consumed or stored in inventory.
            if (!ready || !Available(InteractionChannels.Passive))
            {
                Stop();
                return;
            }
            if (settings.Mode == AmbientMode.Radio)
            {
                radio.Tick(this, settings.Radio, settings.Radius);
                return;
            }
            // Leave playing voices alone. Wait a second between ambient start attempts.
            if (Time.timeScale <= 0f || voice != null && voice.IsPlaying || Time.unscaledTime < retry)
                return;
            voice = StudioAudio.Play(settings.Event, transform, radius: settings.Radius);
            retry = Time.unscaledTime + 1f;
        }

        /// <summary>Stops playback and unregisters input when the object is disabled.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Stop();
            base.OnDisable();
        }

        /// <summary>Stops this emitter and releases any request to mute background music.</summary>
        /// <param name="reset">True to restore the start station for the next Play session.</param>
        private void Stop(bool reset = false)
        {
            voice?.Stop();
            voice = null;
            radio.Stop(this, reset);
        }

        /// <summary>Sets up playback and input for the current mode and event.</summary>
        /// <param name="reset">True to use the configured start station next time the radio plays.</param>
        private void Configure(bool reset = false)
        {
            // Remove the old binding before checking whether the new mode needs input.
            Stop(reset);
            base.OnDisable();
            mode = settings != null ? settings.Mode : AmbientMode.Ambient;
            ambientEvent = settings?.Event;
            retry = 0f;
            ready = TryValidate(out string warning);
            if (ready)
                base.OnEnable();
            else
                Debug.LogWarning(warning, this);
        }

        #endregion
        #region Validation

        /// <summary>Checks the selected mode and any required input before playback or Apply.</summary>
        /// <param name="warning">First missing or invalid setting.</param>
        /// <returns>True if the settings and input are ready.</returns>
        public override bool TryValidate(out string warning)
        {
            warning = "Ambient settings are missing.";
            return settings != null && settings.TryValidate(out warning) && ValidateInput(UsesInput, Action, out warning);
        }

        #endregion
        #region Radio Requests

        /// <summary>Checks whether the observer can consider this radio for the button press.</summary>
        /// <returns>True if this object is an available radio with valid settings.</returns>
        internal override bool CanRequest()
        {
            return ready && UsesInput && Available(InteractionChannels.Passive);
        }

        /// <summary>Handles the station button once the observer picks this radio.</summary>
        /// <returns>True if the radio handled the button press.</returns>
        internal override bool Request()
        {
            if (!CanRequest())
                return false;
            // Publish the same start and end signals used by other input interactions.
            Signal(InteractionMoment.Started);
            radio.Cycle(this, settings.Radio, settings.Radius);
            Signal(InteractionMoment.Completed);
            return true;
        }

        #endregion
        #endregion
    }
}
