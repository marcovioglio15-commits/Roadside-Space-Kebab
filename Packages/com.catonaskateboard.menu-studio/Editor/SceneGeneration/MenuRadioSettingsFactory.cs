using System.Collections.Generic;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.MenuStudio.Editor
{
    /// <summary>Builds the saved Radio Channels controls for the Audio settings tab.</summary>
    internal static class MenuRadioSettingsFactory
    {
        #region Methods

        /// <summary>Creates the mode dropdown and local library results below the volume sliders.</summary>
        /// <param name="host">Menu supplying the settings style.</param>
        /// <param name="settings">Controller receiving the radio settings.</param>
        /// <param name="tab">Audio tab in the main menu or pause menu.</param>
        /// <param name="controls">Ordered selectables to extend with the radio controls.</param>
        internal static void Create(MenuHost host, MenuSettingsController settings, RectTransform tab, List<Selectable> controls)
        {
            MenuRadioSettings radio = host.gameObject.AddComponent<MenuRadioSettings>();
            settings.Radio = radio;
            radio.Settings = settings;

            radio.Mode = CreateModeField(host, tab);
            UnityEventTools.AddPersistentListener(radio.Mode.onValueChanged, radio.ChangeMode);
            controls.Add(radio.Mode);
            CreateLocalControls(host, tab, radio, controls);
        }

        /// <summary>Builds a dropdown aligned with the rest of the Audio settings rows.</summary>
        /// <param name="host">Menu that supplies the text and focus styles.</param>
        /// <param name="tab">Audio tab receiving the field.</param>
        /// <returns>Mode dropdown linked to a themed option template.</returns>
        private static Dropdown CreateModeField(MenuHost host, RectTransform tab)
        {
            MenuNavigation style = host.Preset.Navigation;
            RectTransform row = MenuElements.Rect("Radio Channels", tab, new Vector2(660f, 64f), new Vector2(0f, -60f));
            Image background = row.gameObject.AddComponent<Image>();
            background.color = style.UnselectedGraphic;
            Text label = MenuElements.Label(host, row, "Label", "Radio Channels", new Vector2(-215f, 0f), new Vector2(200f, 56f));
            label.color = style.UnselectedText;

            RectTransform field = MenuElements.Rect("Current Mode", row, new Vector2(360f, 46f), new Vector2(105f, 0f));
            Image fieldBackground = field.gameObject.AddComponent<Image>();
            fieldBackground.color = new Color(0.04f, 0.07f, 0.1f);
            fieldBackground.raycastTarget = false;
            Text caption = MenuElements.Label(host, field, "Caption", string.Empty, new Vector2(-12f, 0f), new Vector2(310f, 44f));
            caption.alignment = TextAnchor.MiddleLeft;
            Text arrow = MenuElements.Label(host, field, "Arrow", "▾", new Vector2(155f, 0f), new Vector2(30f, 44f));
            arrow.color = style.SelectedText;

            Dropdown dropdown = row.gameObject.AddComponent<Dropdown>();
            dropdown.targetGraphic = background;
            dropdown.transition = Selectable.Transition.None;
            dropdown.captionText = caption;
            dropdown.template = CreateModeTemplate(host, field, out Text option);
            dropdown.itemText = option;
            dropdown.AddOptions(new List<string> { "Default channels", "Your channels", "Both" });
            MenuElements.AddFocus(host, dropdown, background, label);
            return dropdown;
        }

        /// <summary>Creates a three-row popup with legible labels, focus colors and a selected marker.</summary>
        /// <param name="host">Menu that supplies the popup colors and font.</param>
        /// <param name="field">Collapsed caption the popup aligns with.</param>
        /// <param name="option">Text used by each option in the popup.</param>
        /// <returns>Inactive template ready for Unity's dropdown.</returns>
        private static RectTransform CreateModeTemplate(MenuHost host, RectTransform field, out Text option)
        {
            const float optionHeight = 46f;
            MenuNavigation style = host.Preset.Navigation;
            RectTransform template = MenuElements.Rect("Options", field, new Vector2(360f, optionHeight * 3f), Vector2.zero);
            template.anchorMin = new Vector2(0f, 0f);
            template.anchorMax = new Vector2(1f, 0f);
            template.pivot = new Vector2(0.5f, 1f);
            template.anchoredPosition = new Vector2(0f, -4f);
            template.sizeDelta = new Vector2(0f, optionHeight * 3f);

            RectTransform content = MenuElements.Rect("Content", template, new Vector2(360f, optionHeight), Vector2.zero);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, optionHeight);
            RectTransform item = MenuElements.Rect("Option", content, new Vector2(360f, optionHeight), Vector2.zero);
            item.anchorMin = new Vector2(0f, 0.5f);
            item.anchorMax = new Vector2(1f, 0.5f);
            item.sizeDelta = new Vector2(0f, optionHeight);
            Image itemBackground = item.gameObject.AddComponent<Image>();
            Image selected = MenuElements.Rect("Selected", item, new Vector2(4f, 30f), new Vector2(-166f, 0f))
                .gameObject.AddComponent<Image>();
            selected.color = new Color(0.2f, 0.7f, 0.8f);
            selected.raycastTarget = false;
            option = MenuElements.Label(host, item, "Caption", string.Empty, new Vector2(9f, 0f), new Vector2(318f, 44f));
            option.alignment = TextAnchor.MiddleLeft;
            option.color = style.SelectedText;

            Toggle toggle = item.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = itemBackground;
            toggle.graphic = selected;
            ColorBlock colors = toggle.colors;
            colors.normalColor = style.UnselectedGraphic;
            colors.selectedColor = colors.highlightedColor = style.SelectedGraphic;
            colors.pressedColor = style.SelectedGraphic;
            colors.fadeDuration = 0f;
            toggle.colors = colors;
            template.gameObject.SetActive(false);
            return template;
        }

        /// <summary>Builds the local folder, format and scan results next to the Scan button.</summary>
        /// <param name="host">Menu supplying the settings style.</param>
        /// <param name="tab">Audio tab receiving the panel.</param>
        /// <param name="radio">Controller that updates the file information.</param>
        /// <param name="controls">Ordered selectables to extend with the Scan button.</param>
        private static void CreateLocalControls(MenuHost host, RectTransform tab, MenuRadioSettings radio, List<Selectable> controls)
        {
            RectTransform local = MenuElements.Rect("Local Radio", tab, new Vector2(660f, 108f), new Vector2(0f, -153f));
            local.gameObject.AddComponent<Image>().color = host.Preset.Navigation.UnselectedGraphic;
            MenuButton scan = MenuElements.Button(host, local, "ScanRadio", "Scan", MenuCommand.Settings, new Vector2(255f, 25f), true);
            ((RectTransform)scan.transform).sizeDelta = new Vector2(110f, 44f);
            scan.ContentRoot.sizeDelta = scan.Label.rectTransform.sizeDelta = new Vector2(98f, 38f);
            scan.InvokeCommand = false;
            UnityEventTools.AddPersistentListener(scan.onClick, radio.Scan);
            MenuElements.AddFocus(host, scan, scan.image, scan.Label);
            controls.Add(scan);
            radio.ScanButton = scan;

            RectTransform viewport = MenuElements.Rect("Scan Results", local, new Vector2(510f, 96f), new Vector2(-66f, 0f));
            Image area = viewport.gameObject.AddComponent<Image>();
            area.color = new Color(0.04f, 0.07f, 0.1f);
            viewport.gameObject.AddComponent<RectMask2D>();
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;
            Text summary = MenuElements.Label(host, viewport, "Folder, Formats and Stations", string.Empty, Vector2.zero, new Vector2(490f, 96f), 19);
            summary.alignment = TextAnchor.UpperLeft;
            summary.supportRichText = false;
            summary.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            summary.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            summary.rectTransform.pivot = new Vector2(0.5f, 1f);
            summary.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            scroll.content = summary.rectTransform;
            radio.LocalControls = local.gameObject;
            radio.Summary = summary;
            radio.Results = scroll;
            AddScrollbar(host, radio);
            local.gameObject.SetActive(false);
        }

        /// <summary>Adds a vertical track and draggable handle beside the clipped channel list.</summary>
        /// <param name="host">Menu supplying the handle color.</param>
        /// <param name="radio">Already linked radio settings controls.</param>
        internal static void AddScrollbar(MenuHost host, MenuRadioSettings radio)
        {
            RectTransform panel = (RectTransform)radio.LocalControls.transform;
            RectTransform track = MenuElements.Rect("Channel Scrollbar", panel, new Vector2(14f, 96f), new Vector2(199f, 0f));
            track.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.07f, 0.1f);
            RectTransform handle = MenuElements.Rect("Handle", track, Vector2.zero, Vector2.zero);
            handle.anchorMax = Vector2.one;
            handle.offsetMin = new Vector2(2f, 2f);
            handle.offsetMax = new Vector2(-2f, -2f);
            Image graphic = handle.gameObject.AddComponent<Image>();
            graphic.color = host.Preset.Navigation.SelectedText;
            Scrollbar scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = graphic;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            radio.Results.verticalScrollbar = scrollbar;
        }

        #endregion
    }
}
