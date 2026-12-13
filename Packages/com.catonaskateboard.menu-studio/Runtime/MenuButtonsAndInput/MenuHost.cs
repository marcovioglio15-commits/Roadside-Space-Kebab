using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Opens menu pages, handles button commands and manages focus and pause.</summary>
    public sealed class MenuHost : MonoBehaviour
    {
        #region Fields
        [Header("Configuration")]
        [Tooltip("Preset that supplies the menu's styles, options and scene paths.")]
        public MenuPreset Preset;
        [Tooltip("Main menu or gameplay pause menu.")]
        public MenuKind Kind;
        [Tooltip("Panels the host can open and the control each page focuses first.")]
        public MenuPage[] Pages = Array.Empty<MenuPage>();
        [Tooltip("Controller for editing and applying values on the Settings page.")]
        public MenuSettingsController Settings;
        [Tooltip("Controller used when Play fades to gameplay. Each scene keeps its own fade panel.")]
        public MenuSceneTransition PlayTransition;
        [Header("Project Callbacks")]
        [Tooltip("Runs before the host handles a confirmed menu command.")]
        public UnityEvent<MenuCommand> CommandRequested = new UnityEvent<MenuCommand>();
        [Tooltip("Reports when the menu opens or closes. Can also drive project input gates.")]
        public UnityEvent<bool> VisibilityChanged = new UnityEvent<bool>();
        [Tooltip("Sends a control's explicit sound key to the scene audio component.")]
        public UnityEvent<string> AudioCue = new UnityEvent<string>();
        [field: Tooltip("Requests the default focus or confirmation sound from the scene audio component.")]
        public event Action<MenuAudioCue> FeedbackRequested;
        private MenuPageKind current;
        private GameObject previousSelection;
        private GameObject homeSelection;
        private bool visible;
        private bool transitioning;
        private int lastNavigationFrame = -1;
        private int lastConfirmationFrame = -1;
        #endregion

        #region Properties
        /// <summary>Whether the menu is open.</summary>
        public bool Visible => visible;
        /// <summary>Page last opened by the host. Use Visible to check whether it is on screen.</summary>
        public MenuPageKind CurrentPage => current;
        #endregion

        #region Methods
        #region Lifecycle
        /// <summary>Applies saved Settings, then shows the main menu or keeps the pause pages closed.</summary>
        private void Start()
        {
            // A closed pause host still listens for the Pause action.
            if (Preset == null)
            {
                Debug.LogWarning("Menu Host needs a preset.", this);
                enabled = false;
                return;
            }
            Settings?.Initialize();
            SetVisible(Kind == MenuKind.Main);
        }

        /// <summary>Releases time and cursor ownership when the host leaves the scene.</summary>
        private void OnDisable()
        {
            if (visible)
                SetVisible(false);
            MenuSession.Release(this);
        }
        #endregion

        #region Commands
        /// <summary>Sends the control's sound key or asks for the default sound for this action.</summary>
        /// <param name="cue">Selection or confirmed-action trigger.</param>
        /// <param name="overrideKey">Optional style-specific event key.</param>
        public void RequestAudioCue(MenuAudioCue cue, string overrideKey = null)
        {
            // A confirmed action may change focus when it opens a page. Skip that extra sound.
            if (cue == MenuAudioCue.Focus && lastConfirmationFrame == Time.frameCount)
                return;
            if (cue == MenuAudioCue.Confirm)
                lastConfirmationFrame = Time.frameCount;
            if (string.IsNullOrEmpty(overrideKey))
                FeedbackRequested?.Invoke(cue);
            else
                AudioCue.Invoke(overrideKey);
        }

        /// <summary>Runs a menu command, such as opening a page, loading a scene or quitting.</summary>
        /// <param name="command">Action selected by a generated button or project code.</param>
        public void Execute(MenuCommand command)
        {
            // Wait for the current scene transition before accepting another command.
            if (transitioning || MenuSceneTransition.IsBusy || Preset == null)
                return;
            CommandRequested.Invoke(command);
            switch (command)
            {
                case MenuCommand.Play:
                    LoadScene(Preset.GameplayScene, true);
                    break;
                case MenuCommand.Resume: SetVisible(false); break;
                case MenuCommand.Restart: LoadScene(SceneManager.GetActiveScene().path); break;
                case MenuCommand.MainMenu: LoadScene(Preset.MainMenuScene); break;
                case MenuCommand.Settings:
                    if (Settings != null)
                    {
                        ShowPage(MenuPageKind.Settings);
                        Settings.BeginEdit();
                    }
                    break;
                case MenuCommand.Credits: ShowPage(MenuPageKind.Credits); break;
                case MenuCommand.Back: Back(); break;
                case MenuCommand.Quit:
                    if (Preset.ConfirmQuit)
                        ShowPage(MenuPageKind.Confirmation);
                    else
                        Application.Quit();
                    break;
                case MenuCommand.ConfirmQuit: Application.Quit(); break;
            }
        }

        /// <summary>Toggles the pause menu or returns from its current page to Home.</summary>
        public void TogglePause()
        {
            // A shared Pause and Cancel binding can only change the page once per frame.
            if (Kind != MenuKind.Pause || MenuSceneTransition.IsBusy || lastNavigationFrame == Time.frameCount)
                return;
            lastNavigationFrame = Time.frameCount;
            if (visible && current != MenuPageKind.Home)
                ReturnHome();
            else
                SetVisible(!visible);
        }

        /// <summary>Returns to Home from a secondary page or resumes gameplay from pause Home.</summary>
        public void Back()
        {
            if (!visible || MenuSceneTransition.IsBusy || lastNavigationFrame == Time.frameCount)
                return;
            lastNavigationFrame = Time.frameCount;
            if (current != MenuPageKind.Home)
                ReturnHome();
            else if (Kind == MenuKind.Pause)
                SetVisible(false);
        }

        /// <summary>Discards unapplied Settings and returns focus to the button that opened the page.</summary>
        public void ReturnHome()
        {
            // After Apply, the edit session is already closed and the new values stay saved.
            if (current == MenuPageKind.Settings)
                Settings?.Discard();
            ShowPage(MenuPageKind.Home);
            if (homeSelection != null && homeSelection.activeInHierarchy && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(homeSelection);
        }
        #endregion

        #region Pages
        /// <summary>Opens or closes the host and coordinates focus, cursor and pause state.</summary>
        /// <param name="requested">Desired visibility.</param>
        public void SetVisible(bool requested)
        {
            // Save the previous selection before the menu takes focus.
            if (requested && !visible)
            {
                previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                MenuSession.Acquire(this);
            }
            visible = requested;
            if (requested)
                ShowPage(MenuPageKind.Home);
            else
            {
                Settings?.Discard();
                foreach (MenuPage page in Pages)
                    if (page.Root != null)
                        page.Root.SetActive(false);
                MenuSession.Release(this);
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
            }
            VisibilityChanged.Invoke(requested);
        }

        /// <summary>Opens a configured page, closes the others and sets its initial focus.</summary>
        /// <param name="pageKind">Target page kind.</param>
        private void ShowPage(MenuPageKind pageKind)
        {
            MenuPage target = Array.Find(Pages, page => page.Kind == pageKind && page.Root != null);
            if (target == null)
                return;
            if (current == MenuPageKind.Home && pageKind != MenuPageKind.Home && EventSystem.current != null)
                homeSelection = EventSystem.current.currentSelectedGameObject;
            current = pageKind;
            foreach (MenuPage page in Pages)
                if (page.Root != null)
                    page.Root.SetActive(page == target);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(target.FirstSelection != null ? target.FirstSelection.gameObject : null);
        }

        /// <summary>Checks the scene path and loads it with the Play fade when configured.</summary>
        /// <param name="path">Full scene asset path set by the project.</param>
        /// <param name="play">Whether to use the optional Play fade profile.</param>
        private void LoadScene(string path, bool play = false)
        {
            if (string.IsNullOrWhiteSpace(path) || !Application.CanStreamedLevelBeLoaded(path))
            {
                Debug.LogWarning("Menu scene is missing from Build Settings: " + path, this);
                return;
            }
            // During a Play fade, keep the menu under the overlay until the scene unloads.
            if (play && Preset.PlayFade != null)
            {
                if (PlayTransition == null || !PlayTransition.BeginPlay(path, Preset.PlayFade))
                {
                    Debug.LogWarning("Connect Play Fade in Menu Studio and check the flow timing and configured overlay.", this);
                    return;
                }
                transitioning = true;
                return;
            }
            transitioning = true;
            SetVisible(false);
            SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
        }
        #endregion
        #endregion
    }

    /// <summary>Pairs a page with the panel to show and its first focus target.</summary>
    [Serializable]
    public sealed class MenuPage
    {
        #region Fields
        [Tooltip("Purpose of this panel.")]
        public MenuPageKind Kind;
        [Tooltip("Existing panel root toggled by the host.")]
        public GameObject Root;
        [Tooltip("Control receiving focus when this page opens.")]
        public Selectable FirstSelection;
        #endregion
    }
}
