using CatOnASkateboard.AudioStudio;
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
        [Tooltip("Panel that shows the local folder, Scan button and scan results.")]
        public GameObject LocalControls;
        [Tooltip("Scrollable text showing the folder, accepted file extensions and the most recent scan.")]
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

        /// <summary>Scans the designated folder and displays the available stations and track counts.</summary>
        public void Scan()
        {
            RadioLibrary.Scan();
            Refresh(Mode.value);
        }

        /// <summary>Shows the local folder only for the modes that use it.</summary>
        /// <param name="value">Selected mode in the current draft.</param>
        private void Refresh(int value)
        {
            bool local = value != (int)RadioChannelMode.DefaultChannels;
            LocalControls.SetActive(local);
            if (!local)
                return;
            string result = RadioLibrary.ScanResult;
            int detailsStart = result.IndexOf('\n');
            string status = result.Length == 0 ? "Select Scan to find local tracks." : detailsStart >= 0 ? result[..detailsStart] : result;
            string details = detailsStart >= 0 ? result[detailsStart..] : string.Empty;
            Summary.text = $"{status}\n{RadioLibrary.Folder}\nFormats: {RadioLibrary.SupportedFormats}{details}";
            Summary.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(Results.viewport.rect.height, Summary.preferredHeight + 4f));
            Results.verticalNormalizedPosition = 1f;
        }

        #endregion
    }
}
