using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Displays a customer's order time on the HUD or on world-space text.</summary>
    [DisallowMultipleComponent]
    public sealed class OrderTimerHud : ObserverHudPanel
    {
        #region Fields

        [Header("Stopwatch")]
        [Tooltip("HUD text component that displays the timer.")]
        [SerializeField]
        private Text text;
        [Tooltip("Optional TextMesh Pro timer in world space.")]
        [SerializeField]
        private TMP_Text spatialText;
        [Tooltip("Customer to time. Leave empty to show the latest customer in this scene.")]
        [SerializeField]
        private ObjectAvailableOrders customer;
        [Tooltip("Text colour while the clock is running.")]
        [SerializeField]
        private Color runningColor = Color.white;
        [Tooltip("Text colour for the final time after the clock stops.")]
        [SerializeField]
        private Color completedColor = new Color(0.5f, 1f, 0.65f);
        private OrderTimerSession current;
        private long displayed = -1;
        private bool finished;

        #endregion
        #region Methods
        #region Timer Display

        /// <summary>Shows the current timer and rewrites text when its digits or result change.</summary>
        private void Update()
        {
            OrderTimerSession next = OrderTimerSession.Current(gameObject.scene, customer);
            // Keep the result visible only when the customer's settings request it.
            if (!(spatialText != null ? isActiveAndEnabled : PresentationReady) || next == null || next.Completed && !next.Settings.KeepTimerResult)
            {
                Hide();
                return;
            }
            long ticks = (long)(next.Elapsed * (next.Settings.TimerTenths ? 10d : 1d));
            if (!ReferenceEquals(current, next) || displayed != ticks || finished != next.Completed)
            {
                current = next;
                displayed = ticks;
                finished = next.Completed;
                long seconds = next.Settings.TimerTenths ? ticks / 10 : ticks;
                CounterText.Write(text, spatialText, next.Settings.TimerLabel + " " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00")
                    + (next.Settings.TimerTenths ? "." + (ticks % 10) : string.Empty), finished ? completedColor : runningColor);
            }
            if (Panel != null)
                ShowPanel();
            if (spatialText != null)
                spatialText.enabled = true;
        }

        /// <summary>Hides the label while the customer's clock keeps its state.</summary>
        public override void Hide()
        {
            current = null;
            displayed = -1;
            if (spatialText != null)
                spatialText.enabled = false;
            base.Hide();
        }

        /// <summary>Checks the saved world text or HUD text before showing the timer.</summary>
        /// <returns>True if it has valid world text or a linked HUD panel.</returns>
        public override bool IsValid()
        {
            return spatialText != null ? CounterText.IsSpatial(spatialText)
                : base.IsValid() && text != null && text.transform.IsChildOf(Panel) && !text.raycastTarget;
        }

        #endregion
        #endregion
    }
}
