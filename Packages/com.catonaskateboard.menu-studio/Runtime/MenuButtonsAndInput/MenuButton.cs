using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Applies the menu style and sends commands and sounds from a Unity UI button.</summary>
    public sealed class MenuButton : Button
    {
        #region Fields
        [Header("Menu Binding")]
        [Tooltip("Menu that receives this button's command and sound requests.")]
        public MenuHost Host;
        [Tooltip("Preset that supplies the button styles.")]
        public MenuPreset Preset;
        [Tooltip("Use the Settings style for this button when enabled.")]
        public bool SettingsStyle;
        [Tooltip("Action sent to the menu when this button is confirmed.")]
        public MenuCommand Command;
        [Tooltip("Send the menu command. Clear this for a button with its own Settings callback.")]
        public bool InvokeCommand = true;
        [Header("Existing Graphics")]
        [Tooltip("Existing label used in text mode.")]
        public Text Label;
        [Tooltip("Existing image used in image-content mode.")]
        public Image ContentImage;
        [Tooltip("Existing content root used for content-only motion.")]
        public RectTransform ContentRoot;
        [Tooltip("Component that animates this button or its content root.")]
        public MenuMotion MotionPlayer;
        private MenuButtonStyle style;
        private MenuImageContent content;
        private Sprite originalSprite;
        private Font originalFont;
        private readonly MenuAudioFeedback feedback = new MenuAudioFeedback();
        #endregion

        #region Methods
        #region Lifecycle
        /// <summary>Chooses the button style, saves its original look and connects the click handler.</summary>
        protected override void Awake()
        {
            base.Awake();
            if (Preset == null || Host == null)
                return;
            style = SettingsStyle ? Preset.SettingsButtons : Host.Kind == MenuKind.Main ? Preset.MainButtons : Preset.PauseButtons;
            content = style.Images.Find(entry => entry.ButtonId == gameObject.name);
            originalSprite = image != null ? image.sprite : null;
            originalFont = Label != null ? Label.font : null;
            MotionPlayer?.Initialize(style.MotionTarget == MenuMotionTarget.Content ? ContentRoot : (RectTransform)transform);
            onClick.AddListener(Execute);
        }

        /// <summary>Plays confirmation feedback and sends the menu command if enabled.</summary>
        private void Execute()
        {
            // Some Settings buttons use a saved onClick callback in place of a host command.
            feedback.Confirm(Host, style?.PressCue);
            if (InvokeCommand && Host != null)
                Host.Execute(Command);
        }

        /// <summary>Clears the button's audio hover state when the page is hidden.</summary>
        protected override void OnDisable()
        {
            feedback.Reset();
            base.OnDisable();
        }
        #endregion

        #region Interaction
        /// <summary>Applies the configured graphics and motion when Unity changes the button state.</summary>
        /// <param name="selection">State sent by Unity UI.</param>
        /// <param name="instant">True when the button should snap to the new pose.</param>
        protected override void DoStateTransition(SelectionState selection, bool instant)
        {
            base.DoStateTransition(selection, instant);
            if (style == null || !style.Enabled)
                return;
            MenuVisualPhase phase = selection switch
            {
                SelectionState.Highlighted => MenuVisualPhase.Hover,
                SelectionState.Selected => MenuVisualPhase.Hover,
                SelectionState.Pressed => MenuVisualPhase.Pressed,
                SelectionState.Disabled => MenuVisualPhase.Disabled,
                _ => MenuVisualPhase.Normal
            };
            MenuVisualState state = phase switch
            {
                MenuVisualPhase.Hover => style.Hover,
                MenuVisualPhase.Pressed => style.Pressed,
                MenuVisualPhase.Disabled => style.Disabled,
                _ => style.Normal
            };
            ApplyGraphics(state, phase);
            MotionPlayer?.Play(style, state, phase, instant);
        }

        /// <summary>Optionally transfers navigation focus to the hovered button.</summary>
        /// <param name="eventData">Pointer event supplied by the EventSystem.</param>
        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            if (IsActive() && IsInteractable())
                feedback.Enter(Host, style?.HoverCue);
            if (Preset != null && Preset.Navigation.FollowPointer && IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        /// <summary>Ends pointer hover so a later keyboard or controller selection can play feedback.</summary>
        /// <param name="eventData">Pointer exit event.</param>
        public override void OnPointerExit(PointerEventData eventData)
        {
            // Selection can remain on this button after the pointer leaves.
            feedback.Exit();
            base.OnPointerExit(eventData);
        }

        /// <summary>Requests a focus sound when navigation selects this button.</summary>
        /// <param name="eventData">Navigation selection event.</param>
        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            if (IsActive() && IsInteractable())
                feedback.Select(Host, style?.HoverCue);
        }

        /// <summary>Confirms only a valid left click, before persistent callbacks execute.</summary>
        /// <param name="eventData">Pointer click event.</param>
        public override void OnPointerClick(PointerEventData eventData)
        {
            // Play confirmation on a left click. Mouse-down uses the pressed appearance.
            if (eventData.button == PointerEventData.InputButton.Left && IsActive() && IsInteractable())
                feedback.Confirm(Host, style?.PressCue);
            base.OnPointerClick(eventData);
        }

        /// <summary>Confirms a selected controller or keyboard action.</summary>
        /// <param name="eventData">Submit event from the active input module.</param>
        public override void OnSubmit(BaseEventData eventData)
        {
            // Play the sound first because the click callback can close the page.
            if (IsActive() && IsInteractable())
                feedback.Confirm(Host, style?.PressCue);
            base.OnSubmit(eventData);
        }
        #endregion

        #region Graphics
        /// <summary>Updates the button background and shows either its label or its matching content image.</summary>
        /// <param name="state">Requested appearance.</param>
        /// <param name="phase">Requested interaction phase.</param>
        private void ApplyGraphics(MenuVisualState state, MenuVisualPhase phase)
        {
            // A hidden background can keep its clickable area.
            if (image != null)
            {
                if (style.OverrideSprites)
                    image.sprite = state.Sprite != null || style.AllowEmptySprites ? state.Sprite : originalSprite;
                if (style.OverrideGraphicColors)
                    image.color = state.GraphicColor;
                if (style.OverrideSprites && style.AllowEmptySprites && state.Sprite == null)
                    image.color = new Color(image.color.r, image.color.g, image.color.b, 0f);
            }
            bool useImage = style.ContentMode == MenuContentMode.Image && content != null;
            if (Label != null)
            {
                Label.gameObject.SetActive(!useImage);
                if (style.OverrideText)
                {
                    Label.font = state.Font != null ? state.Font : originalFont;
                    Label.fontSize = state.FontSize;
                    Label.fontStyle = state.FontStyle;
                    Label.color = state.TextColor;
                }
            }
            if (ContentImage == null)
                return;
            ContentImage.gameObject.SetActive(useImage);
            if (!useImage)
                return;
            Sprite sprite = phase switch
            {
                MenuVisualPhase.Hover => content.Hover,
                MenuVisualPhase.Pressed => content.Pressed,
                MenuVisualPhase.Disabled => content.Disabled,
                _ => content.Normal
            };
            ContentImage.sprite = sprite != null ? sprite : content.Normal;
            ContentImage.preserveAspect = content.PreserveAspect;
            ContentImage.color = phase switch
            {
                MenuVisualPhase.Hover => content.HoverColor,
                MenuVisualPhase.Pressed => content.PressedColor,
                MenuVisualPhase.Disabled => content.DisabledColor,
                _ => content.NormalColor
            };
        }
        #endregion
        #endregion
    }
}
