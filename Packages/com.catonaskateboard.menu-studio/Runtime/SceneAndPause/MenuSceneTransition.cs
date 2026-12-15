using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Fades through the black panel already set up in each scene.</summary>
    public sealed class MenuSceneTransition : MonoBehaviour
    {
        #region Fields

        private static MenuSceneTransition current;
        private AsyncOperation loading;
        private Action completed;
        private Action atBlack;
        private string destination;
        private float fadeOut;
        private float fadeIn;
        private float hold;
        private float elapsed;
        private float previousScale;
        private int phase;
        private bool disposeAfterFade;

        #endregion

        #region Properties

        /// <summary>Whether a fade is blocking gameplay and menu navigation.</summary>
        public static bool IsBusy => current != null;
        /// <summary>Fade panel registered by the active scene.</summary>
        public CanvasGroup Overlay => MenuTransitionOverlay.Current;

        #endregion

        #region Methods
        #region Lifecycle

        /// <summary>Forgets the old fade controller when a new Play session starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            current = null;
        }

        /// <summary>Hides the panel and keeps this controller idle until it starts a fade.</summary>
        private void Awake()
        {
            if (current == this)
                return;
            enabled = false;
            if (!IsBusy && Overlay != null)
            {
                Overlay.alpha = 0f;
                Overlay.blocksRaycasts = false;
            }
        }

        /// <summary>Releases the fade, restores input and time and destroys the temporary Play controller.</summary>
        private void OnDisable()
        {
            if (current != this)
                return;
            current = null;
            Time.timeScale = previousScale;
            MenuGameplayGate.Release(this);
            if (Overlay != null)
            {
                Overlay.alpha = 0f;
                Overlay.blocksRaycasts = false;
            }
            completed = null;
            atBlack = null;
            if (disposeAfterFade)
                Destroy(gameObject);
        }

        #endregion
        #region Loading

        /// <summary>Keeps the Play fade controller alive across the scene load until the reveal ends.</summary>
        /// <param name="scene">Build-registered gameplay scene.</param>
        /// <param name="profile">Flow asset supplying the same timing used between days.</param>
        /// <returns>True if the controller accepted the Play fade.</returns>
        public bool BeginPlay(string scene, MenuTransitionProfile profile)
        {
            // Only move the standalone controller to the next scene. Each scene supplies its own panel.
            if (profile == null || transform.parent != null || transform.childCount != 0 || GetComponent<Canvas>() != null
                || !Begin(scene, profile.FadeOutSeconds, profile.BlackSeconds, profile.FadeInSeconds, null))
                return false;
            disposeAfterFade = true;
            DontDestroyOnLoad(gameObject);
            return true;
        }

        /// <summary>Starts a fade to a scene listed in the build.</summary>
        /// <param name="scene">Build-registered destination scene path.</param>
        /// <param name="outSeconds">Time to reach full black.</param>
        /// <param name="blackSeconds">Minimum hold after scene activation.</param>
        /// <param name="inSeconds">Time to reveal the new scene.</param>
        /// <param name="onCompleted">Invoked after time and input ownership are released.</param>
        /// <returns>True when this overlay accepted the transition.</returns>
        public bool Begin(string scene, float outSeconds, float blackSeconds, float inSeconds, Action onCompleted)
        {
            return Application.CanStreamedLevelBeLoaded(scene) && StartFade(scene, outSeconds, blackSeconds, inSeconds, null, onCompleted);
        }

        /// <summary>Fades to black, runs the day reset and reveals the same scene.</summary>
        /// <param name="outSeconds">Time to full black.</param>
        /// <param name="blackSeconds">Hold after the blackout action.</param>
        /// <param name="inSeconds">Reveal duration.</param>
        /// <param name="onBlack">Scene-local operation performed while hidden.</param>
        /// <param name="onCompleted">Continuation after input and time are restored.</param>
        /// <returns>True when the existing overlay accepts this transition.</returns>
        public bool BeginLocal(float outSeconds, float blackSeconds, float inSeconds, Action onBlack, Action onCompleted)
        {
            return onBlack != null && StartFade(null, outSeconds, blackSeconds, inSeconds, onBlack, onCompleted);
        }

        /// <summary>Checks and starts either kind of fade, then pauses time and player input.</summary>
        /// <param name="scene">Destination path, or null for a local operation.</param>
        /// <param name="outSeconds">Fade-out duration.</param>
        /// <param name="blackSeconds">Black hold duration.</param>
        /// <param name="inSeconds">Fade-in duration.</param>
        /// <param name="onBlack">Optional local operation.</param>
        /// <param name="onCompleted">Completion callback.</param>
        /// <returns>True if the fade started.</returns>
        private bool StartFade(string scene, float outSeconds, float blackSeconds, float inSeconds, Action onBlack, Action onCompleted)
        {
            // Require a registered panel before changing time or input.
            if (IsBusy || !gameObject.activeInHierarchy || Overlay == null
                || !Valid(outSeconds) || !Valid(blackSeconds) || !Valid(inSeconds))
                return false;
            current = this;
            destination = scene;
            fadeOut = outSeconds;
            fadeIn = inSeconds;
            hold = blackSeconds;
            completed = onCompleted;
            atBlack = onBlack;
            loading = null;
            elapsed = 0f;
            phase = 0;
            previousScale = Time.timeScale;
            Time.timeScale = 0f;
            MenuGameplayGate.Acquire(this);
            Overlay.alpha = 0f;
            Overlay.blocksRaycasts = true;
            enabled = true;
            return true;
        }

        /// <summary>Covers the scene, loads or resets it, waits at black and reveals it in real time.</summary>
        private void Update()
        {
            // The destination scene must register its own panel before the fade can continue.
            CanvasGroup overlay = Overlay;
            if (overlay == null)
            {
                Debug.LogWarning("Add a configured Menu Transition Overlay to the destination scene Canvas.", this);
                enabled = false;
                return;
            }
            elapsed += Time.unscaledDeltaTime;
            switch (phase)
            {
                case 0:
                    overlay.alpha = fadeOut > 0f ? Mathf.Clamp01(elapsed / fadeOut) : 1f;
                    if (overlay.alpha < 1f)
                        return;
                    if (atBlack != null)
                    {
                        Action operation = atBlack;
                        atBlack = null;
                        phase = 2;
                        try
                        {
                            operation();
                        }
                        catch
                        {
                            // Disabling releases time and input before reporting a failed reset.
                            enabled = false;
                            throw;
                        }
                    }
                    else
                    {
                        try
                        {
                            loading = SceneManager.LoadSceneAsync(destination, LoadSceneMode.Single);
                        }
                        catch
                        {
                            enabled = false;
                            throw;
                        }
                        if (loading == null)
                        {
                            Debug.LogWarning("Menu transition could not load " + destination, this);
                            enabled = false;
                            return;
                        }
                        phase = 1;
                    }
                    elapsed = 0f;
                    break;
                case 1:
                    if (!loading.isDone)
                        return;
                    phase = 2;
                    elapsed = 0f;
                    break;
                case 2:
                    if (elapsed < hold)
                        return;
                    phase = 3;
                    elapsed = 0f;
                    break;
                case 3:
                    overlay.alpha = fadeIn > 0f ? 1f - Mathf.Clamp01(elapsed / fadeIn) : 0f;
                    if (overlay.alpha > 0f)
                        return;
                    // Copy the callback before OnDisable clears it and releases gameplay.
                    Action callback = completed;
                    enabled = false;
                    callback?.Invoke();
                    break;
            }
        }

        /// <summary>Checks whether a fade duration can be used. Zero skips the step.</summary>
        /// <param name="value">Requested duration.</param>
        /// <returns>True for finite nonnegative seconds.</returns>
        private static bool Valid(float value)
        {
            return float.IsFinite(value) && value >= 0f;
        }

        #endregion
        #endregion
    }
}
