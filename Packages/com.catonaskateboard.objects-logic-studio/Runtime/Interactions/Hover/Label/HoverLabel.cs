using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Reuses one scene HUD label for the selected Hover card and animates it in and out.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1100)]
    [AddComponentMenu("Objects Logic Studio/Hover Label")]
    public sealed class HoverLabel : ObserverHudPanel
    {
        #region Serialized Fields

        [Header("Hover Graphics")]
        [Tooltip("Font to use when the selected Hover card has no font override.")]
        [SerializeField]
        private Font defaultFont;

        [Tooltip("Text component in the HUD panel that shows the selected card's label.")]
        [SerializeField]
        private Text text;

        [Tooltip("Optional background image in the HUD panel. The selected Hover card controls its style.")]
        [SerializeField]
        private Image background;

        #endregion

        #region State

        private bool shown;
        private float appearedAt;
        private float previousTime;
        private bool requested;
        private Vector3 trackedAnchor;
        private float amount;
        private float scale;
        private float fromAmount;
        private float fromScale;
        private ObjectHover source;

        #endregion

        #region Properties

        /// <summary>HUD font used when the card has no override.</summary>
        internal Font DefaultFont => defaultFont;
        /// <summary>Text component styled for the selected card.</summary>
        public Text Text => text;
        /// <summary>Background image, if the HUD supplies one.</summary>
        public Image Background => background;

        #endregion

        #region Methods

        #region Label and Motion

        /// <summary>Updates the shared label for the winner or lets the previous label finish closing.</summary>
        /// <param name="observer">Observer supplying the camera and HUD Canvas.</param>
        /// <param name="selected">Current Hover winner, or null when none qualifies.</param>
        /// <param name="time">Current time in unscaled seconds.</param>
        internal void Present(HoverObserver observer, ObjectHover selected, float time)
        {
            // A Hover callback can disable or remove HUD references before this draw.
            if (!Ready || text == null || observer.View == null)
            {
                Hide();
                return;
            }
            if (selected != null && !selected.IsHovered)
                selected = null;
            if (selected != null && source != selected)
            {
                Hide();
                source = selected;
                source.Configuration.Style.Apply(this);
            }
            if (source == null || !source.isActiveAndEnabled)
            {
                Hide();
                return;
            }
            // Avoid rebuilding text layout if the same card still shows the same text.
            if (source == selected)
            {
                string content = source.ResolveText();
                if (text.text != content)
                    text.text = content;
            }
            Animate(observer.View, source.WorldAnchor, source.Settings, time, source == selected);
        }

        /// <summary>Clears the label when its current Hover card goes away.</summary>
        /// <param name="interaction">Hover card asking to release the label.</param>
        internal void Release(ObjectHover interaction)
        {
            if (source == interaction)
                Hide();
        }

        /// <summary>Hides the label and clears its current target and animation.</summary>
        public override void Hide()
        {
            shown = false;
            requested = false;
            source = null;
            base.Hide();
        }

        /// <summary>Moves and scales the label, reversing from its current pose if aim returns during exit.</summary>
        /// <param name="view">Camera that projects the world anchor to the screen.</param>
        /// <param name="anchor">Aim point in world space.</param>
        /// <param name="settings">Label placement and animation settings.</param>
        /// <param name="time">Current time in unscaled seconds.</param>
        /// <param name="visible">True when this frame's winner still owns the label.</param>
        private void Animate(Camera view, Vector3 anchor, HoverSettings settings, float time, bool visible)
        {
            // Skip projection if the label is already hidden or can hide immediately.
            if (!shown && !visible)
                return;
            if (!visible && !settings.PopIn)
            {
                Hide();
                return;
            }
            if (!shown)
            {
                amount = 0f;
                scale = settings.Appearance == HoverAppearance.PopUp ? settings.StartScale : 1f;
                trackedAnchor = anchor;
                previousTime = time;
                shown = true;
                requested = false;
                ShowPanel();
            }
            // Save the current scale and position blend to start a new direction smoothly.
            if (requested != visible)
            {
                requested = visible;
                appearedAt = time;
                fromAmount = amount;
                fromScale = scale;
            }
            float duration = visible ? settings.Appearance == HoverAppearance.Instant ? 0f : settings.Duration : settings.ExitDuration;
            float progress = duration > 0f ? Mathf.Clamp01((time - appearedAt) / duration) : 1f;
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            amount = Mathf.Lerp(fromAmount, visible ? 1f : 0f, eased);
            scale = Mathf.Lerp(fromScale, visible ? 1f : 0f, eased);
            if (!visible && progress >= 1f)
            {
                Hide();
                return;
            }

            float pixelScale = view.pixelHeight / 1080f;
            if (settings.FixedHud)
            {
                Position(view.pixelRect.center + settings.ScreenOffset * pixelScale, pixelScale);
                previousTime = time;
                return;
            }
            // Smooth the moving anchor in world space, then project it with the current camera.
            trackedAnchor = Vector3.Lerp(trackedAnchor, anchor, settings.FollowSmoothing > 0f
                ? 1f - Mathf.Exp(-(time - previousTime) / settings.FollowSmoothing) : 1f);
            previousTime = time;
            // Hide the label if either end of its path is behind the near plane.
            Vector3 origin = view.WorldToScreenPoint(trackedAnchor);
            Vector3 destination = view.WorldToScreenPoint(trackedAnchor + settings.WorldOffset);
            if (origin.z < view.nearClipPlane || destination.z < view.nearClipPlane)
            {
                Hide();
                return;
            }

            Vector2 screenPoint = Vector2.Lerp(origin, (Vector2)destination + settings.ScreenOffset * pixelScale, amount);
            Position(screenPoint, pixelScale);
        }

        /// <summary>Positions and scales the panel in the shared Canvas.</summary>
        /// <param name="screenPoint">Screen pixel position, including the viewport offset.</param>
        /// <param name="pixelScale">Scale relative to a 1080-pixel viewport height.</param>
        private void Position(Vector2 screenPoint, float pixelScale)
        {
            // Use screen pixels so placement also works in a part of the screen.
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)Canvas.transform, screenPoint, null, out Vector3 position))
                Panel.position = position;
            Panel.localScale = Vector3.one * (scale * pixelScale / Canvas.scaleFactor);
        }

        #endregion

        #region Validation

        /// <summary>Checks that the panel can display Hover styles without intercepting pointer input.</summary>
        /// <returns>True if the Canvas, panel, text and optional background are usable.</returns>
        public override bool IsValid()
        {
            return base.IsValid() && text != null && defaultFont != null && text.canvasRenderer != null
                && text.transform.IsChildOf(Panel) && !text.raycastTarget
                && (background == null || background.transform.IsChildOf(Panel) && !background.raycastTarget);
        }

        #endregion

        #endregion
    }
}
