using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Updates the look and sound of a Settings row when focus or confirmation changes.</summary>
    public sealed class MenuSettingsFocus : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler, IPointerUpHandler, ISubmitHandler
    {
        #region Fields
        [Header("Focus Presentation")]
        [Tooltip("Preset that supplies the focused and unfocused Settings styles.")]
        public MenuPreset Preset;
        [Tooltip("Existing option background.")]
        public Graphic Background;
        [Tooltip("Existing option label.")]
        public Text Label;
        [Tooltip("Existing outline effect, toggled on focus.")]
        public Outline Outline;
        private readonly MenuAudioFeedback feedback = new MenuAudioFeedback();
        private MenuHost host;
        private Selectable control;
        #endregion

        #region Methods
        #region Focus
        /// <summary>Finds the menu and the selectable that owns this row.</summary>
        private void Awake()
        {
            host = GetComponentInParent<MenuHost>();
            control = GetComponent<Selectable>();
        }

        /// <summary>Shows the focused style and requests its sound when the row can be used.</summary>
        /// <param name="eventData">Focus event from the active EventSystem.</param>
        public void OnSelect(BaseEventData eventData)
        {
            Apply(true);
            if (control != null && control.IsInteractable())
                feedback.Select(host);
        }

        /// <summary>Restores the unfocused style after selection moves away.</summary>
        /// <param name="eventData">Focus event from the active EventSystem.</param>
        public void OnDeselect(BaseEventData eventData)
        {
            Apply(false);
        }

        /// <summary>Provides focus feedback when the mouse enters a settings control.</summary>
        /// <param name="eventData">Pointer enter event.</param>
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (control != null && control.IsInteractable())
                feedback.Enter(host);
        }

        /// <summary>Allows controller focus after the pointer leaves.</summary>
        /// <param name="eventData">Pointer exit event.</param>
        public void OnPointerExit(PointerEventData eventData)
        {
            feedback.Exit();
        }

        /// <summary>Plays confirmation on release so moving a slider does not play a sound at every step.</summary>
        /// <param name="eventData">Pointer release event.</param>
        public void OnPointerUp(PointerEventData eventData)
        {
            // Unity can send release to this control after the pointer has moved away.
            if (eventData.button == PointerEventData.InputButton.Left && control != null && control.IsInteractable())
                feedback.Confirm(host);
        }

        /// <summary>Confirms the current settings control through controller or keyboard input.</summary>
        /// <param name="eventData">Submit event.</param>
        public void OnSubmit(BaseEventData eventData)
        {
            if (control != null && control.IsInteractable())
                feedback.Confirm(host);
        }

        /// <summary>Clears the focus style and hover sound state when the row is hidden.</summary>
        private void OnDisable()
        {
            Apply(false);
            feedback.Reset();
        }

        /// <summary>Switches the row's enabled colors, text, scale and outline settings.</summary>
        /// <param name="selected">Whether this row has focus.</param>
        private void Apply(bool selected)
        {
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
