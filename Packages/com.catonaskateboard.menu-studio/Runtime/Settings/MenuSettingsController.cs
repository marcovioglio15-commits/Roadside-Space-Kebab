using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Loads saved Settings and holds edits until the player presses Apply.</summary>
    public sealed class MenuSettingsController : MonoBehaviour
    {
        #region Fields
        [Header("Configuration")]
        [Tooltip("Owning menu and settings configuration.")]
        public MenuHost Host;
        [Tooltip("Generated settings tab panels in display order.")]
        public GameObject[] Tabs = Array.Empty<GameObject>();
        [Tooltip("Initial focus for each generated tab.")]
        public Selectable[] FirstSelections = Array.Empty<Selectable>();
        [Tooltip("Control order for each tab, including the shared Apply and Back buttons.")]
        public MenuTabNavigation[] Navigation = Array.Empty<MenuTabNavigation>();
        [Header("Audio Controls")]
        [Tooltip("Existing Master volume slider.")]
        public Slider Master;
        [Tooltip("Existing Music volume slider.")]
        public Slider Music;
        [Tooltip("Existing SFX volume slider.")]
        public Slider Sfx;
        [Tooltip("Radio source selector and local file scan for the Audio tab.")]
        public MenuRadioSettings Radio;
        [Header("Video Controls")]
        [Tooltip("Existing fullscreen button label.")]
        public Text FullscreenLabel;
        [Tooltip("Existing resolution button label.")]
        public Text ResolutionLabel;
        [Tooltip("Existing VSync button label.")]
        public Text VSyncLabel;
        [Tooltip("Existing target frame-rate button label.")]
        public Text FrameRateLabel;
        [Tooltip("Frame-rate row to hide while VSync is on.")]
        public GameObject FrameRateRow;
        [Header("Project Audio Adapters")]
        [Tooltip("Sends the saved Master volume to the project audio backend.")]
        public UnityEvent<float> MasterApplied = new UnityEvent<float>();
        [Tooltip("Sends the saved Music volume to the project audio backend.")]
        public UnityEvent<float> MusicApplied = new UnityEvent<float>();
        [Tooltip("Sends the saved SFX volume to the project audio backend.")]
        public UnityEvent<float> SfxApplied = new UnityEvent<float>();
        private SettingsValues saved;
        private SettingsValues draft;
        private Resolution[] resolutions = Array.Empty<Resolution>();
        private int tab;
        private bool editing;
        private bool initialized;
        #endregion

        #region Methods
        #region Lifecycle
        /// <summary>Loads persisted settings once, even when the settings page starts hidden.</summary>
        public void Initialize()
        {
            // The host calls this at startup, before the player opens Settings.
            if (initialized || Host == null || Host.Preset == null)
                return;
            initialized = true;
            resolutions = Screen.resolutions;
            string key = Host.Preset.Settings.PreferenceKey;
            saved = new SettingsValues
            {
                Master = PlayerPrefs.GetFloat(key + ".Master", 1f),
                Music = PlayerPrefs.GetFloat(key + ".Music", 1f),
                Sfx = PlayerPrefs.GetFloat(key + ".Sfx", 1f),
                Fullscreen = PlayerPrefs.GetInt(key + ".Fullscreen", Screen.fullScreen ? 1 : 0) != 0,
                VSync = PlayerPrefs.GetInt(key + ".VSync", QualitySettings.vSyncCount > 0 ? 1 : 0) != 0,
                FrameRate = PlayerPrefs.GetInt(key + ".FrameRate", Application.targetFrameRate),
                Width = PlayerPrefs.GetInt(key + ".Width", Screen.width),
                Height = PlayerPrefs.GetInt(key + ".Height", Screen.height)
            };
            ApplyValues(saved);
        }

        /// <summary>Starts a draft from the saved values and opens the first tab.</summary>
        public void BeginEdit()
        {
            Initialize();
            draft = saved;
            editing = true;
            Master?.SetValueWithoutNotify(draft.Master);
            Music?.SetValueWithoutNotify(draft.Music);
            Sfx?.SetValueWithoutNotify(draft.Sfx);
            Radio?.BeginEdit();
            SelectTab(0);
            RefreshLabels();
        }

        /// <summary>Clears the open draft when the player goes back or closes the menu.</summary>
        public void Discard()
        {
            editing = false;
            draft = saved;
        }
        #endregion

        #region Editing
        /// <summary>Applies the edits, saves them in PlayerPrefs and returns to Home.</summary>
        public void Apply()
        {
            if (!editing)
                return;
            // Keep the saved volume for any slider the preset did not generate.
            draft.Master = Master != null ? Master.value : saved.Master;
            draft.Music = Music != null ? Music.value : saved.Music;
            draft.Sfx = Sfx != null ? Sfx.value : saved.Sfx;
            saved = draft;
            editing = false;
            ApplyValues(saved);
            Radio?.Apply();
            string key = Host.Preset.Settings.PreferenceKey;
            PlayerPrefs.SetFloat(key + ".Master", saved.Master);
            PlayerPrefs.SetFloat(key + ".Music", saved.Music);
            PlayerPrefs.SetFloat(key + ".Sfx", saved.Sfx);
            PlayerPrefs.SetInt(key + ".Fullscreen", saved.Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(key + ".VSync", saved.VSync ? 1 : 0);
            PlayerPrefs.SetInt(key + ".FrameRate", saved.FrameRate);
            PlayerPrefs.SetInt(key + ".Width", saved.Width);
            PlayerPrefs.SetInt(key + ".Height", saved.Height);
            PlayerPrefs.Save();
            Host.ReturnHome();
        }

        /// <summary>Switches the draft between fullscreen and windowed mode.</summary>
        public void ToggleFullscreen()
        {
            draft.Fullscreen = !draft.Fullscreen;
            RefreshLabels();
        }

        /// <summary>Switches VSync in the draft and refreshes the frame-rate row.</summary>
        public void ToggleVSync()
        {
            draft.VSync = !draft.VSync;
            RefreshLabels();
        }

        /// <summary>Changes the draft to the next resolution reported by the display.</summary>
        public void CycleResolution()
        {
            // Keep the current resolution on platforms that report no choices.
            if (resolutions.Length == 0)
                return;
            int index = Array.FindIndex(resolutions, resolution => resolution.width == draft.Width && resolution.height == draft.Height);
            Resolution next = resolutions[(index + 1) % resolutions.Length];
            draft.Width = next.width;
            draft.Height = next.height;
            RefreshLabels();
        }

        /// <summary>Moves the draft to the next frame rate listed in the preset.</summary>
        public void CycleFrameRate()
        {
            if (Host.Preset.Settings.FrameRates.Count == 0)
                return;
            int index = Host.Preset.Settings.FrameRates.IndexOf(draft.FrameRate);
            draft.FrameRate = Host.Preset.Settings.FrameRates[(index + 1) % Host.Preset.Settings.FrameRates.Count];
            RefreshLabels();
        }
        #endregion

        #region Presentation
        /// <summary>Shows one Settings tab and moves focus to its first control.</summary>
        /// <param name="index">Generated tab index.</param>
        public void SelectTab(int index)
        {
            if (index < 0 || index >= Tabs.Length)
                return;
            tab = index;
            for (int current = 0; current < Tabs.Length; current++)
                Tabs[current].SetActive(current == index);
            RefreshNavigation();
            if (index < FirstSelections.Length && FirstSelections[index] != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(FirstSelections[index].gameObject);
        }

        /// <summary>Moves between generated tabs using the preset's wrapping behavior.</summary>
        /// <param name="direction">Negative for previous, positive for next.</param>
        public void ChangeTab(int direction)
        {
            if (Tabs.Length == 0)
                return;
            int next = tab + direction;
            if (Host.Preset.Navigation.WrapTabs)
                next = (next + Tabs.Length) % Tabs.Length;
            SelectTab(next);
        }

        /// <summary>Shows the draft video values and hides the frame-rate row when VSync is on.</summary>
        private void RefreshLabels()
        {
            if (FullscreenLabel != null)
                FullscreenLabel.text = "Display: " + (draft.Fullscreen ? "Fullscreen" : "Windowed");
            if (ResolutionLabel != null)
                ResolutionLabel.text = "Resolution: " + draft.Width + " x " + draft.Height;
            if (VSyncLabel != null)
                VSyncLabel.text = "VSync: " + (draft.VSync ? "On" : "Off");
            if (FrameRateLabel != null)
                FrameRateLabel.text = "Frame rate: " + (draft.FrameRate < 0 ? "Platform default" : draft.FrameRate.ToString());
            if (FrameRateRow != null)
                FrameRateRow.SetActive(!(Host.Preset.Settings.VSync ? draft.VSync : QualitySettings.vSyncCount > 0));
            RefreshNavigation();
        }

        /// <summary>Skips inactive options and reconnects shared footer buttons to the current tab.</summary>
        internal void RefreshNavigation()
        {
            // Relink after VSync hides the frame-rate row or a different tab becomes active.
            if (tab >= 0 && tab < Navigation.Length)
                MenuNavigationUtility.Link(Navigation[tab].Controls, Host.Preset.Navigation.WrapButtons, true);
        }

        /// <summary>Applies enabled audio and video settings from the saved values.</summary>
        /// <param name="values">Confirmed settings values.</param>
        private void ApplyValues(SettingsValues values)
        {
            MenuSettingsOptions options = Host.Preset.Settings;
            if (options.Audio)
            {
                if (options.UseUnityAudioListener)
                    AudioListener.volume = values.Master;
                // Audio backends can handle these events on their own buses.
                MasterApplied.Invoke(values.Master);
                MusicApplied.Invoke(values.Music);
                SfxApplied.Invoke(values.Sfx);
            }
            if (!options.Video)
                return;
            if (options.VSync)
                QualitySettings.vSyncCount = values.VSync ? 1 : 0;
            if (options.FrameRate && QualitySettings.vSyncCount == 0)
                Application.targetFrameRate = values.FrameRate;
            if (options.Resolution || options.Fullscreen)
                Screen.SetResolution(options.Resolution ? values.Width : Screen.width, options.Resolution ? values.Height : Screen.height,
                    options.Fullscreen ? values.Fullscreen : Screen.fullScreen);
        }
        #endregion
        #endregion

        /// <summary>Stores one set of Settings values, used for both the draft and the saved values.</summary>
        private struct SettingsValues
        {
            #region Fields
            internal float Master;
            internal float Music;
            internal float Sfx;
            internal bool Fullscreen;
            internal bool VSync;
            internal int FrameRate;
            internal int Width;
            internal int Height;
            #endregion
        }
    }
}
