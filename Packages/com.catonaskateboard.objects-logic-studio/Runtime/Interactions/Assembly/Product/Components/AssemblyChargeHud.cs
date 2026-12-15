using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shows assembly progress on the scene HUD.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Assembly Charge HUD")]
    public sealed class AssemblyChargeHud : ObserverHudPanel
    {
        #region Serialized Fields

        [Header("Assembly Graphics")]
        [Tooltip("HUD graphic that draws the charge ring and the default check mark.")]
        [SerializeField]
        private AssemblyChargeRing ring;
        [Tooltip("HUD image used when the recipe supplies a custom icon.")]
        [SerializeField]
        private Image icon;

        #endregion

        #region Methods

        #region HUD

        /// <summary>Checks that the ring and icon have renderers and sit inside the HUD panel.</summary>
        /// <returns>True if both graphics can be used by the panel.</returns>
        public override bool IsValid()
        {
            return base.IsValid() && ring != null && ring.canvasRenderer != null && ring.transform.IsChildOf(Panel)
                && icon != null && icon.canvasRenderer != null && icon.transform.IsChildOf(Panel);
        }

        /// <summary>Sets the ring style and opens the HUD at the hold's starting progress.</summary>
        /// <param name="settings">Progress ring and icon settings from the recipe.</param>
        /// <param name="view">Camera whose viewport sets the ring's center.</param>
        internal void Show(AssemblyChargeSettings settings, Camera view)
        {
            // Enable the image only for a custom icon. The ring draws a check mark otherwise.
            Panel.anchorMin = Panel.anchorMax = view.rect.center;
            Panel.anchoredPosition = new Vector2(settings.OffsetX, settings.OffsetY);
            Panel.sizeDelta = Vector2.one * settings.Size;
            icon.sprite = settings.Icon;
            icon.color = settings.IconColor;
            icon.enabled = settings.Icon != null;
            ring.Configure(settings);
            ShowPanel();
        }

        /// <summary>Passes the current hold progress to the ring.</summary>
        /// <param name="amount">Normalized elapsed charging time.</param>
        internal void SetProgress(float amount)
        {
            ring.SetProgress(amount);
        }

        #endregion

        #endregion
    }
}
