using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Changes existing settings graphics on focus events without polling selection.</summary>
    public sealed class MenuSettingsFocus : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler, IPointerUpHandler, ISubmitHandler
    {
        #region Fields
        [Header("Focus Presentation")]
        [Tooltip("Preset supplying the settings selection appearance.")]
        public MenuPreset Preset;
        [Tooltip("Existing option background.")]
        public Graphic Background;
        [Tooltip("Existing option label.")]
        public Text Label;
        [Tooltip("Preauthored outline effect, toggled on focus.")]
        public Outline Outline;
        private readonly MenuAudioFeedback feedback = new MenuAudioFeedback();
        private MenuHost host;
        private Selectable control;
        #endregion

        #region Methods
        #region Focus
        /// <summary>Caches existing controls before receiving pointer or navigation events.</summary>
        private void Awake()
        {
            // Menu generation supplies both the host and selectable in advance.
            host = GetComponentInParent<MenuHost>();
            control = GetComponent<Selectable>();
        }

        /// <summary>Applies selected colors and the preauthored outline.</summary>
        /// <param name="eventData">Focus event from the active EventSystem.</param>
        public void OnSelect(BaseEventData eventData)
        {
            // Focus effects are independent of pointer press animation.
            Apply(true);
            if (control != null && control.IsInteractable())
                feedback.Select(host);
        }

        /// <summary>Restores the configured unfocused presentation.</summary>
        /// <param name="eventData">Focus event from the active EventSystem.</param>
        public void OnDeselect(BaseEventData eventData)
        {
            // No runtime graphics or materials are allocated for deselection.
            Apply(false);
        }

        /// <summary>Provides focus feedback when the mouse enters a settings control.</summary>
        /// <param name="eventData">Pointer enter event.</param>
        public void OnPointerEnter(PointerEventData eventData)
        {
            // Disabled settings controls do not produce interactive feedback.
            if (control != null && control.IsInteractable())
                feedback.Enter(host);
        }

        /// <summary>Allows controller focus after the pointer leaves.</summary>
        /// <param name="eventData">Pointer exit event.</param>
        public void OnPointerExit(PointerEventData eventData)
        {
            // Pointer exit has no audio of its own.
            feedback.Exit();
        }

        /// <summary>Confirms one completed slider gesture instead of each value change.</summary>
        /// <param name="eventData">Pointer release event.</param>
        public void OnPointerUp(PointerEventData eventData)
        {
            // uGUI sends release to the pressed control even when the pointer moved away.
            if (eventData.button == PointerEventData.InputButton.Left && control != null && control.IsInteractable())
                feedback.Confirm(host);
        }

        /// <summary>Confirms the current settings control through controller or keyboard input.</summary>
        /// <param name="eventData">Submit event.</param>
        public void OnSubmit(BaseEventData eventData)
        {
            // Navigation changes remain focus events until Submit is requested.
            if (control != null && control.IsInteractable())
                feedback.Confirm(host);
        }

        /// <summary>Resets focus presentation when a settings tab closes.</summary>
        private void OnDisable()
        {
            // Inactive controls cannot retain their focused outline on the next opening.
            Apply(false);
            feedback.Reset();
        }

        /// <summary>Applies only enabled selection overrides to existing objects.</summary>
        /// <param name="selected">Whether this control owns selection.</param>
        private void Apply(bool selected)
        {
            // Each optional presentation group remains independently configurable.
            if (Preset == null || !Preset.Navigation.CustomizeFocus)
                return;
            MenuNavigation navigation = Preset.Navigation;
            if (navigation.FocusGraphic && Background != null)
                Background.color = selected ? navigation.SelectedGraphic : navigation.UnselectedGraphic;
            if (navigation.FocusText && Label != null)
            {
                Label.color = selected ? navigation.SelectedText : navigation.UnselectedText;
                Label.fontStyle = selected ? navigation.SelectedStyle : navigation.UnselectedStyle;
            }
            if (navigation.FocusScale)
                transform.localScale = selected ? navigation.SelectedScale : navigation.UnselectedScale;
            if (Outline != null)
            {
                Outline.enabled = selected && navigation.FocusOutline;
                Outline.effectColor = navigation.OutlineColor;
                Outline.effectDistance = navigation.OutlineDistance;
            }
        }
        #endregion
        #endregion
    }
}
