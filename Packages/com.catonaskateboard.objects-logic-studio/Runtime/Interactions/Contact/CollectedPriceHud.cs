using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shows paid session earnings on the assigned HUD or world text.</summary>
    [DisallowMultipleComponent]
    public sealed class CollectedPriceHud : MonoBehaviour
    {
        #region Fields

        [Header("Counter")]
        [Tooltip("UI Text that shows the paid total with a dollar sign.")]
        [SerializeField]
        private Text text;

        [Tooltip("Optional TextMesh Pro label for the same total.")]
        [SerializeField]
        private TMP_Text spatialText;

        [Tooltip("Text color for the paid total.")]
        [SerializeField]
        private Color color = Color.green;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Connects the text to price updates and shows the current paid total.</summary>
        private void OnEnable()
        {
            Initialize();
        }

        /// <summary>Unhooks price updates when the counter is hidden or disabled.</summary>
        private void OnDisable()
        {
            CollectedPrice.Changed -= Refresh;
        }

        /// <summary>Reconnects active counters at Play Mode entry, including when scene reload is off.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            // Find existing counters once. Price events drive later updates.
            foreach (CollectedPriceHud hud in FindObjectsByType<CollectedPriceHud>())
                if (hud.isActiveAndEnabled)
                    hud.Initialize();
        }

        /// <summary>Finds the local text fallback and connects the counter to price updates.</summary>
        private void Initialize()
        {
            // Use local UI Text if both references are empty.
            if (text == null && spatialText == null)
                text = GetComponent<Text>();
            CollectedPrice.Changed -= Refresh;
            CollectedPrice.Changed += Refresh;
            Refresh();
        }

        #endregion

        #region Display

        /// <summary>Writes the paid total to the assigned labels.</summary>
        private void Refresh()
        {
            CounterText.Write(text, spatialText, CollectedPrice.DisplayedTotal.ToString("0.##", CultureInfo.InvariantCulture) + "$", color);
        }

        #endregion

        #endregion
    }
}
