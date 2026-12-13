using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Sets the content, look and controls for main and pause menus built in the editor.</summary>
    [CreateAssetMenu(menuName = "Studio/Menu Preset", fileName = "MenuPreset")]
    public sealed class MenuPreset : ScriptableObject
    {
        #region Fields
        [Header("Content")]
        [Tooltip("Heading on the main menu screen.")]
        public string Title = "GAME TITLE";
        [Tooltip("Heading on the pause menu screen.")]
        public string PauseTitle = "PAUSED";
        [Tooltip("Scene opened by Play. It must be enabled in Build Settings.")]
        public string GameplayScene = "";
        [Tooltip("Fade used by Play. Choose the Day Flow Plan to share its timing with day changes.")]
        public MenuTransitionProfile PlayFade;
        [Tooltip("Scene opened by the Main Menu button.")]
        public string MainMenuScene = "";
        [Tooltip("Pause scene to load alongside gameplay. Leave empty to skip the overlay.")]
        public string PauseScene = "";
        [Tooltip("Include the Settings panel when generating a menu.")]
        public bool IncludeSettings = true;
        [Tooltip("Add a Credits button and panel to the generated main menu.")]
        public bool IncludeCredits = true;
        [Tooltip("Add the Restart button to the generated pause menu.")]
        public bool IncludeRestart = true;
        [Tooltip("Ask the player to confirm Quit before closing the game.")]
        public bool ConfirmQuit = true;
        [Tooltip("Text shown when the player opens Credits.")]
        public string Credits = "Credits\n\nYour team here";
        [Tooltip("Text shown on the Controls tab. Update it when bindings change.")]
        public string ControlsText = "Move: WASD / Left stick\nLook: Mouse / Right stick\nPause: Esc / Start";
        [Header("Layout")]
        [Tooltip("Reference canvas size used to lay out the generated menu.")]
        public Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
        [Tooltip("Button width and height in reference pixels.")]
        public Vector2 ButtonSize = new Vector2(360f, 58f);
        [Tooltip("Vertical gap between buttons in reference pixels.")]
        [Range(0f, 100f)]
        public float ButtonSpacing = 12f;
        [Tooltip("Canvas order used to place the menu above the game HUD.")]
        [Range(-100, 100)]
        public int SortingOrder = 100;
        [Tooltip("Tint behind the menu buttons and title.")]
        public Color Background = new Color(0.025f, 0.045f, 0.07f, 0.96f);
        [Tooltip("Optional image behind the menu.")]
        public Sprite BackgroundSprite = null;
        [Tooltip("Font used by the generated menu. Leave empty to use Unity's default.")]
        public Font Font = null;
        [Header("Interaction Profiles")]
        [Tooltip("Appearance, motion, and sounds for the main menu and Credits buttons.")]
        public MenuButtonStyle MainButtons = new MenuButtonStyle();
        [Tooltip("Appearance, motion, and sounds for the pause menu buttons.")]
        public MenuButtonStyle PauseButtons = new MenuButtonStyle();
        [Tooltip("Appearance, motion, and sounds for Settings controls and tabs.")]
        public MenuButtonStyle SettingsButtons = new MenuButtonStyle();
        [Header("Navigation")]
        [Tooltip("Input actions and focus style for moving through menu controls.")]
        public MenuNavigation Navigation = new MenuNavigation();
        [Header("Settings")]
        [Tooltip("Which settings pages are available and where the player's choices are saved.")]
        public MenuSettingsOptions Settings = new MenuSettingsOptions();
        #endregion
    }
}
