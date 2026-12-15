using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Gives the Hover Observer control of a panel on the scene Canvas.</summary>
    public abstract class ObserverHudPanel : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Shared Scene UI")]
        [Tooltip("Screen-space overlay Canvas used by the gameplay HUD.")]
        [SerializeField]
        private Canvas canvas;
        [Tooltip("Child to show and hide. Its parent and the other panels stay active.")]
        [SerializeField]
        private RectTransform panel;

        #endregion

        #region State

        private HoverObserver owner;

        #endregion

        #region Properties

        /// <summary>Canvas used to convert screen positions to panel positions.</summary>
        public Canvas Canvas => canvas;
        /// <summary>Child that contains the panel graphics.</summary>
        public RectTransform Panel => panel;
        /// <summary>Whether the panel is assigned to an observer and ready to show.</summary>
        internal bool Ready => owner != null && PresentationReady;
        /// <summary>Whether the panel and its Canvas are ready to use.</summary>
        protected bool PresentationReady => isActiveAndEnabled && canvas != null && canvas.isActiveAndEnabled && panel != null;

        #endregion

        #region Methods

        #region Ownership

        /// <summary>Keeps the panel hidden until an interaction needs it.</summary>
        protected virtual void OnEnable()
        {
            Hide();
        }

        /// <summary>Hides the panel and clears its observer when it is disabled.</summary>
        protected virtual void OnDisable()
        {
            Hide();
            owner = null;
        }

        /// <summary>Hands the panel to the current observer and clears any old display.</summary>
        /// <param name="observer">Observer taking over the panel.</param>
        internal void Bind(HoverObserver observer)
        {
            if (owner == observer)
                return;
            // Hide content left over from the previous observer.
            Hide();
            owner = observer;
        }

        /// <summary>Hides and releases the panel if the departing observer owns it.</summary>
        /// <param name="observer">Observer leaving gameplay.</param>
        internal void Unbind(HoverObserver observer)
        {
            if (owner != observer)
                return;
            Hide();
            owner = null;
        }

        /// <summary>Checks that an observer can use the panel for an interaction.</summary>
        /// <param name="observer">Observer requesting the panel.</param>
        /// <returns>True when the panel belongs to this observer and is ready.</returns>
        internal bool IsOwnedBy(HoverObserver observer) => Ready && owner == observer;

        #endregion

        #region Visibility and Setup

        /// <summary>Hides this panel while leaving the rest of the HUD available.</summary>
        public virtual void Hide()
        {
            if (panel != null && panel.gameObject.activeSelf)
                panel.gameObject.SetActive(false);
        }

        /// <summary>Shows the panel after the caller sets its content and position.</summary>
        protected void ShowPanel()
        {
            if (!panel.gameObject.activeSelf)
                panel.gameObject.SetActive(true);
        }

        /// <summary>Checks the panel hierarchy before the scene HUD takes control.</summary>
        /// <returns>True when the panel uses the shared overlay Canvas and has no separate Canvas or physics body.</returns>
        public virtual bool IsValid()
        {
            // Keep the controller outside the child that Hide turns off.
            return canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay && transform.IsChildOf(canvas.transform)
                && panel != null && panel != transform && panel.IsChildOf(transform)
                && GetComponentsInChildren<Canvas>(true).Length == 0
                && GetComponentsInChildren<Rigidbody>(true).Length == 0 && GetComponentsInChildren<Rigidbody2D>(true).Length == 0;
        }

        #endregion

        #endregion
    }
}
