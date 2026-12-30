using CatOnASkateboard.AudioStudio;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Edits the radio source and displays the result of scanning the local radio folder.</summary>
    [DisallowMultipleComponent]
    public sealed class MenuRadioSettings : MonoBehaviour
    {
        #region Fields

        [Header("Radio Settings")]
        [Tooltip("Settings controller that updates navigation when the Scan button becomes visible.")]
        public MenuSettingsController Settings;
        [Tooltip("Selects Default channels, Your channels or Both.")]
        public Dropdown Mode;
        [Tooltip("Panel that shows the stations for the selected mode.")]
        public GameObject LocalControls;
        [Tooltip("Button shown for modes that can scan the local radio folder.")]
        public Selectable ScanButton;
        [Tooltip("Scrollable text showing channel names, local tracks and scan details.")]
        public Text Summary;
        [Tooltip("Scroll view showing the local folder and its station results.")]
        public ScrollRect Results;

        #endregion

        #region Methods

        /// <summary>Shows the saved mode whenever the settings page opens.</summary>
        public void BeginEdit()
        {
            int value = (int)RadioLibrary.Mode;
            Mode.SetValueWithoutNotify(value);
            Refresh(value);
        }

        /// <summary>Persists the selected mode when the player confirms the settings.</summary>
        public void Apply()
        {
            RadioLibrary.Apply((RadioChannelMode)Mode.value);
        }

        /// <summary>Updates the visible controls when the draft mode changes.</summary>
        /// <param name="value">Selected mode index. Apply commits the selection later.</param>
        public void ChangeMode(int value)
        {
            Refresh(value);
            Settings.RefreshNavigation();
        }

        /// <summary>Scans the designated folder and displays the available tracks in playback order.</summary>
        public void Scan()
        {
            RadioLibrary.Scan();
            Refresh(Mode.value);
        }

        /// <summary>Shows the station list in playback order and file details when the selected mode uses them.</summary>
        /// <param name="value">Selected mode in the current draft.</param>
        private void Refresh(int value)
        {
            RadioChannelMode mode = (RadioChannelMode)value;
            bool local = mode != RadioChannelMode.DefaultChannels;
            LocalControls.SetActive(true);
            if (ScanButton != null)
                ScanButton.gameObject.SetActive(local);
            IRadioChannelSource source = Settings.Host.Preset.Settings.DefaultRadioSource as IRadioChannelSource;
            int defaultCount = source?.DefaultChannelCount ?? 0;
            StringBuilder text = new StringBuilder();
            if (mode == RadioChannelMode.YourChannels)
                text.AppendLine("Channel 1 : OFF");
            else if (defaultCount == 0)
                text.AppendLine("No default channels configured.");
            else
                for (int index = 0; index < defaultCount; index++)
                    text.Append("Channel ").Append(index + 1).Append(" : ").AppendLine(source.GetDefaultChannelName(index));
            if (local)
            {
                int first = RadioLibrary.LocalChannelStart(mode, defaultCount) + 1;
                for (int index = 0; index < RadioLibrary.Channels.Count; index++)
                    foreach (string track in RadioLibrary.Channels[index].Tracks)
                        text.Append("Channel ").Append(first + index).Append(" : ").AppendLine(Path.GetFileName(track));
                string result = RadioLibrary.ScanResult;
                int detailsStart = result.IndexOf('\n');
                text.AppendLine(result.Length == 0 ? "Select Scan to find local tracks." : detailsStart >= 0 ? result[..detailsStart] : result);
                int skipped = result.LastIndexOf("\nSkipped ", System.StringComparison.Ordinal);
                if (skipped >= 0)
                    text.AppendLine(result[(skipped + 1)..]);
                text.AppendLine(RadioLibrary.Folder).Append("Formats: ").Append(RadioLibrary.SupportedFormats);
            }
            Summary.text = text.ToString().TrimEnd();
            Summary.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(Results.viewport.rect.height, Summary.preferredHeight + 4f));
            Results.verticalNormalizedPosition = 1f;
        }

        #endregion
    }
}
