using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shows the active dialogue page on the scene's shared panel.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Dialogue HUD")]
    public sealed class DialogueHud : ObserverHudPanel
    {
        #region Serialized Fields

        [Header("Dialogue Graphics")]
        [Tooltip("TextMeshPro object that displays the current page.")]
        [SerializeField]
        private TMP_Text body;
        [Tooltip("Optional text label for the speaker name.")]
        [SerializeField]
        private Text speaker;
        [Tooltip("Canvas Group on the dialogue box, used for fading the whole panel.")]
        [SerializeField]
        private CanvasGroup box;

        #endregion

        #region State

        private readonly DialogueTextRun textRun = new DialogueTextRun();
        private float fadeOut;
        private float fadeFrom;
        private float fadeTo;
        private float fadeStarted;
        private float fadeDuration;
        private bool fading;
        private bool visible;
        private float speakerPosition = 0.5f;
        private ObjectDialogue source;
        private bool talking;

        /// <summary>Signals when the current character starts or stops its Talk animation.</summary>
        internal static event Action<ObjectDialogue, bool> TalkingChanged;

        #endregion

        #region Properties

        /// <summary>Time already spent revealing this page, saved when it is interrupted.</summary>
        internal float PageTime => textRun.Elapsed;
        /// <summary>Text style used by this HUD and by the entry preview.</summary>
        internal TMP_Text Body => body;

        #endregion

        #region Methods

        #region Page Display

        /// <summary>Clears the Talk listeners for a new Play session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTalking()
        {
            // Day Flow subscribes again when it sets up the visitor.
            TalkingChanged = null;
        }

        /// <summary>Checks the dialogue text, font and fade group before the observer uses the panel.</summary>
        /// <returns>True when the page and optional speaker belong to this panel.</returns>
        public override bool IsValid()
        {
            return base.IsValid() && body != null && body.font != null && body.transform.IsChildOf(Panel)
                && box != null && box.transform == Panel && (speaker == null || speaker.transform.IsChildOf(Panel));
        }

        /// <summary>Opens the box and starts or resumes the page and its text effects.</summary>
        /// <param name="dialogue">Dialogue that owns the box.</param>
        /// <param name="line">Current dialogue page and speaker.</param>
        /// <param name="effects">Typing and word effects from the entry.</param>
        /// <param name="transition">Fade times and speaker position.</param>
        /// <param name="elapsed">Time already spent revealing the page if it is resumed.</param>
        internal void Show(ObjectDialogue dialogue, DialogueLine line, DialogueTextSettings effects, DialogueBoxSettings transition, float elapsed)
        {
            // Stop the previous speaker's Talk animation before changing owners.
            if (source != dialogue)
            {
                SetTalking(false);
                source = dialogue;
            }
            // Enable the panel before TextMeshPro lays out the page.
            bool opening = !Panel.gameObject.activeSelf;
            ShowPanel();
            if (opening)
                box.alpha = 0f;
            visible = true;
            fadeOut = transition.FadeOut;
            Fade(1f, transition.FadeIn);
            if (!textRun.TryBegin(body, line, effects, elapsed, out string warning))
                Debug.LogWarning(warning, body);
            // Count already visible letters without requesting their voices again.
            dialogue.ResetCharacterVoice(elapsed > 0f || !textRun.HasTimedReveal ? textRun.PrintedCharacters : 0);
            if (speaker != null)
            {
                speaker.text = line.Speaker;
                speaker.enabled = !string.IsNullOrEmpty(line.Speaker);
                speakerPosition = transition.SpeakerPosition;
                if (speaker.enabled)
                    DialogueSpeakerLayout.Apply(speaker, Panel, speakerPosition);
            }
            RefreshTalking();
        }

        /// <summary>Moves the speaker label when the panel changes size.</summary>
        private void OnRectTransformDimensionsChange()
        {
            if (visible && speaker != null && speaker.enabled && Panel != null)
                DialogueSpeakerLayout.Apply(speaker, Panel, speakerPosition);
        }

        /// <summary>Finishes typing the current page when the player presses advance early.</summary>
        /// <returns>True if there were still letters to show.</returns>
        internal bool RevealPage()
        {
            // Skip voice requests for the letters revealed by the press.
            if (!textRun.RevealAll())
                return false;
            source.ResetCharacterVoice(textRun.PrintedCharacters);
            RefreshTalking();
            return true;
        }

        /// <summary>Pauses typing and closes the dialogue box using its fade-out time.</summary>
        public override void Hide()
        {
            textRun.Pause();
            if (visible && isActiveAndEnabled && Application.isPlaying && box != null)
            {
                visible = false;
                Fade(0f, fadeOut);
                RefreshTalking();
                return;
            }
            if (isActiveAndEnabled && fading && fadeTo <= 0f)
                return;
            visible = fading = false;
            if (box != null)
                box.alpha = 0f;
            textRun.Stop();
            SetTalking(false);
            source = null;
            base.Hide();
        }

        /// <summary>Updates the visible text, box fade and speaker animation.</summary>
        private void Update()
        {
            // Reveal letters before updating the voice and Talk animation.
            if (visible)
                textRun.Tick(Time.deltaTime);
            if (fading && Time.deltaTime > 0f)
            {
                float progress = Mathf.Clamp01((Time.time - fadeStarted) / fadeDuration);
                box.alpha = Mathf.Lerp(fadeFrom, fadeTo, Mathf.SmoothStep(0f, 1f, progress));
                if (progress >= 1f)
                    EndFade();
            }
            RefreshTalking();
        }

        /// <summary>Lets the current dialogue update its voice and Talk state.</summary>
        private void RefreshTalking()
        {
            // Timed voice follows the visible box. Character voice also follows typing and playback.
            if (source != null)
                SetTalking(source.UpdateTalking(PresentationReady && Panel.gameObject.activeInHierarchy && body != null
                    && body.isActiveAndEnabled && box != null && box.alpha > 0f, textRun.PrintedCharacters, textRun.IsRevealing));
        }

        /// <summary>Signals a Talk change only when the speaker starts or stops.</summary>
        /// <param name="active">True while the speaker needs the Talk animation.</param>
        private void SetTalking(bool active)
        {
            if (talking == active)
                return;
            talking = active;
            if (source != null)
                TalkingChanged?.Invoke(source, active);
        }

        /// <summary>Starts a box fade from its current opacity.</summary>
        /// <param name="alpha">Final opacity.</param>
        /// <param name="duration">Game seconds for the fade. Zero applies the opacity at once.</param>
        private void Fade(float alpha, float duration)
        {
            fadeFrom = box.alpha;
            fadeTo = alpha;
            fadeDuration = duration;
            fadeStarted = Time.time;
            fading = duration > 0f && !Mathf.Approximately(fadeFrom, alpha);
            if (!fading)
                EndFade();
        }

        /// <summary>Finishes the fade and releases the page if the box is hidden.</summary>
        private void EndFade()
        {
            fading = false;
            box.alpha = fadeTo;
            if (fadeTo > 0f)
                return;
            textRun.Stop();
            SetTalking(false);
            source = null;
            base.Hide();
        }

        #endregion

        #endregion
    }
}
