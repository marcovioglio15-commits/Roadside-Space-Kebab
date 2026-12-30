using UnityEngine;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Animates the button or its content while a transition or hover pulse runs.</summary>
    public sealed class MenuMotion : MonoBehaviour
    {
        #region Fields
        private RectTransform target;
        private MenuButtonStyle style;
        private MenuVisualState state;
        private MenuVisualPhase phase;
        private Vector3 baselinePosition;
        private Vector3 baselineScale;
        private Quaternion baselineRotation;
        private Vector3 fromPosition;
        private Vector3 fromScale;
        private Quaternion fromRotation;
        private float elapsed;
        private readonly MenuTweenRun tween = new MenuTweenRun();
        #endregion

        #region Methods
        #region Configuration
        /// <summary>Saves the resting pose from the scene before the button starts animating.</summary>
        /// <param name="motionTarget">Existing button or content transform.</param>
        public void Initialize(RectTransform motionTarget)
        {
            target = motionTarget;
            if (target == null)
                return;
            baselinePosition = target.localPosition;
            baselineScale = target.localScale;
            baselineRotation = target.localRotation;
            enabled = false;
        }

        /// <summary>Starts a new transition from the current pose, even if an earlier transition was interrupted.</summary>
        /// <param name="profile">Button style that controls the motion and timing.</param>
        /// <param name="visual">Target pose and clip.</param>
        /// <param name="requested">State that the button is entering.</param>
        /// <param name="instant">Apply the end pose without animation.</param>
        public void Play(MenuButtonStyle profile, MenuVisualState visual, MenuVisualPhase requested, bool instant)
        {
            if (target == null)
                return;
            style = profile;
            state = visual;
            phase = requested;
            elapsed = 0f;
            fromPosition = target.localPosition;
            fromScale = target.localScale;
            fromRotation = target.localRotation;
            tween.Begin(target, style.Motion is MenuMotionMode.Transform or MenuMotionMode.TransformAndClips ? state.Tween : null,
                baselinePosition, baselineRotation, baselineScale);
            if (instant || style.Motion == MenuMotionMode.None)
            {
                Apply(1f, 0f);
                enabled = false;
                return;
            }
            enabled = true;
        }
        #endregion

        #region Animation
        /// <summary>Advances the pulse or transition and disables updates when it finishes.</summary>
        private void Update()
        {
            elapsed += style.UnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            bool pulse = phase == MenuVisualPhase.Hover && style.HoverPulse && style.PulseSeconds > 0f;
            if (pulse)
            {
                float cycles = elapsed / style.PulseSeconds;
                float weight = 0.5f - 0.5f * Mathf.Cos(cycles * Mathf.PI * 2f);
                Apply(weight, elapsed);
                if (!style.LoopPulse && cycles >= style.PulseCycles)
                {
                    Apply(0f, elapsed);
                    enabled = false;
                }
                return;
            }
            float duration = tween.Active ? tween.Duration : style.TransitionSeconds;
            float progress = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            Apply(tween.Active ? progress : progress * progress * (3f - 2f * progress), elapsed);
            if (progress >= 1f && (state.Clip == null || elapsed >= state.Clip.length))
                enabled = false;
        }

        /// <summary>Samples the current clip and applies the button pose for this frame.</summary>
        /// <param name="weight">Blend weight within the current transition.</param>
        /// <param name="seconds">Elapsed clip time.</param>
        private void Apply(float weight, float seconds)
        {
            tween.RemoveOffset();
            // In combined mode, apply the explicit pose last so it wins on the motion target.
            if ((style.Motion == MenuMotionMode.Clips || style.Motion == MenuMotionMode.TransformAndClips) && state.Clip != null)
                state.Clip.SampleAnimation(target.gameObject, Mathf.Min(seconds, state.Clip.length));
            if (style.Motion != MenuMotionMode.Transform && style.Motion != MenuMotionMode.TransformAndClips)
                return;
            bool pulse = phase == MenuVisualPhase.Hover && style.HoverPulse;
            if (tween.Active)
            {
                tween.Sample(weight, pulse);
                return;
            }
            target.localPosition = Vector3.LerpUnclamped(pulse ? baselinePosition : fromPosition, baselinePosition + state.Offset, weight);
            target.localScale = Vector3.LerpUnclamped(pulse ? baselineScale : fromScale, Vector3.Scale(baselineScale, state.Scale), weight);
            target.localRotation = Quaternion.SlerpUnclamped(pulse ? baselineRotation : fromRotation, baselineRotation * Quaternion.Euler(state.Rotation), weight);
        }
        #endregion
        #endregion
    }
}
