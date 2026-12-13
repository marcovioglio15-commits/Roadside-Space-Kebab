using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lets the observer show this object's style and text on the shared Hover label.</summary>
    [AddComponentMenu("Objects Logic Studio/Object Hover")]
    public sealed class ObjectHover : ObjectInteraction
    {
        #region Serialized Fields

        [Header("Binding")]
        [Tooltip("Child transform to use as the anchor. Leave empty to use this object's transform.")]
        [SerializeField]
        private Transform anchor;

        [Tooltip("Saved aim and visual settings. Import copies the preset to this object.")]
        [SerializeField]
        private HoverConfiguration configuration = new HoverConfiguration();

        [Tooltip("Text rules based on other cards on this object. If none match, use Hover Text.")]
        [SerializeField]
        private HoverInteractionText[] interactionText = System.Array.Empty<HoverInteractionText>();

        [Header("Debug")]
        [Tooltip("Show the aim point, reach and world label offset in the Scene view when selected.")]
        [SerializeField]
        private bool drawGizmos = true;

        #endregion

        #region State

        private Collider[] colliders;
        private ObjectInteraction[] textSources = System.Array.Empty<ObjectInteraction>();
        private bool ready;
        private float nextQuery;
        private bool hovered;
        private bool detected;
        private float hitDistance;
        private bool eligible;
        private bool carrySuppressed;
        private HoverSettings settings;
        private Rigidbody body;
        private ObjectGrab grab;
        private Vector3 previousPosition;
        private float previousTime;
        private float lastDetected;
        private float speed;
        private bool moving;

        #endregion

        #region Properties

        /// <summary>Current runtime copy or the saved settings in Edit Mode.</summary>
        public HoverSettings Settings => Application.isPlaying && settings != null ? settings
            : configuration != null ? configuration.Settings : null;
        /// <summary>Settings saved on the object, including values copied from a preset.</summary>
        public HoverConfiguration Configuration => configuration;
        /// <summary>Optional transform on this item used as the label anchor.</summary>
        public Transform Anchor => anchor;
        /// <summary>Rules that choose text from the state of other cards.</summary>
        public HoverInteractionText[] InteractionText => interactionText;
        /// <summary>Current world point used for range and view-center tests.</summary>
        public Vector3 WorldAnchor => (anchor != null ? anchor : transform).TransformPoint(Settings.AnchorOffset);
        /// <summary>True when the registry selected this object for Hover.</summary>
        public bool IsHovered => hovered;
        /// <summary>Result of the latest aim test, before the release delay is applied.</summary>
        internal bool Detected => detected;
        /// <summary>Squared distance of the last hit, used to pick the nearest collider target.</summary>
        internal float HitDistance => hitDistance;
        /// <summary>True to draw the Scene view guide when selected.</summary>
        public bool DrawGizmos => drawGizmos;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Reads settings and colliders before adding this Hover card to the registry.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Refresh();
            HoverRegistry.Register(this);
        }

        /// <summary>Clears the label and unregisters the card when disabled.</summary>
        private void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Hide();
            HoverRegistry.Unregister(this);
        }

        #endregion

        #region Configuration

        /// <summary>Rebuilds the aim and text state after enable or an edit in Play Mode.</summary>
        public void Refresh()
        {
            // Drop old aim results before taking a new copy of the settings and references.
            Hide();
            colliders = GetComponentsInChildren<Collider>(true);
            body = GetComponentInParent<Rigidbody>();
            grab = GetComponentInParent<ObjectGrab>();
            previousPosition = transform.position;
            previousTime = Time.time;
            speed = 0f;
            moving = false;
            carrySuppressed = grab != null && grab.IsHeld && !grab.Settings.ShowHover;
            ready = TryValidate(out string warning);
            if (ready)
            {
                settings = new HoverSettings(configuration.Settings);
                textSources = interactionText.Length > 0 ? new ObjectInteraction[interactionText.Length] : System.Array.Empty<ObjectInteraction>();
                for (int index = 0; index < textSources.Length; index++)
                    textSources[index] = interactionText[index].Source.Resolve(gameObject);
            }
            nextQuery = 0f;
            if (!ready)
                Debug.LogWarning(warning, this);
        }

        /// <summary>Checks that the item has usable aim settings, style and references.</summary>
        /// <param name="warning">First missing reference or invalid setting.</param>
        /// <returns>True if the item is ready to use the scene's Hover label.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (configuration == null)
                warning = "Configure Hover settings using Objects Logic Studio.";
            else if (anchor != null && !anchor.IsChildOf(transform))
                warning = "Choose a Hover anchor inside this object.";
            else if (!configuration.TryValidate(out warning))
                return false;
            else if (!HoverInteractionText.TryValidate(interactionText, gameObject, out warning))
                return false;
            else if (configuration.Settings.TargetMode != HoverTargetMode.ViewCenter && GetComponentInChildren<Collider>(true) == null
                && GetComponent<ObjectAssemblyProduct>() == null)
                warning = "Collider hover requires a 3D collider on this object or one of its children.";

            return warning.Length == 0;
        }

        /// <summary>Checks the cached text rules for the displayed item.</summary>
        /// <returns>First text that matches, or the default text.</returns>
        internal string ResolveText()
        {
            for (int index = 0; index < textSources.Length; index++)
                if (interactionText[index].Matches(textSources[index]))
                    return interactionText[index].Text;
            return configuration.Style.Content;
        }

        #endregion

        #region Evaluation

        /// <summary>Checks whether the card can enter or keep the current Hover selection.</summary>
        /// <param name="observer">Observer with the player, camera and aim checks.</param>
        /// <param name="time">Current time in unscaled seconds.</param>
        /// <returns>True for an aim match or a previous winner still within its release delay.</returns>
        internal bool Evaluate(HoverObserver observer, float time)
        {
            if (!ready)
            {
                Hide();
                return false;
            }
            UpdateMotion();
            bool suspended = carrySuppressed || settings.SuspendCarried && grab != null && grab.IsHeld
                || moving || !Available(InteractionChannels.Hover);
            // Locks and suspension clear aim immediately. Release delay applies only to aim misses.
            if (suspended)
            {
                detected = false;
                nextQuery = 0f;
            }
            else if (time >= nextQuery)
            {
                nextQuery = time + settings.QueryInterval;
                detected = observer.Evaluate(this, colliders, out hitDistance);
                if (detected)
                    lastDetected = time;
            }
            eligible = !suspended && (detected || hovered && time - lastDetected < settings.ReleaseDelay);
            return eligible;
        }

        /// <summary>Updates the selection and sends the Hover signals when this card wins.</summary>
        /// <param name="selected">True if the registry picked this card.</param>
        internal void Present(bool selected)
        {
            // A callback can disable this card after the registry collected its candidates.
            if (!isActiveAndEnabled || !ready)
            {
                Hide();
                return;
            }
            bool previous = hovered;
            hovered = selected && eligible && Available(InteractionChannels.Hover);
            if (hovered && !previous)
            {
                Signal(InteractionMoment.Started);
                Signal(InteractionMoment.Completed);
            }
            // The start signal can lock or replace this card before the label is drawn.
            if (this == null || !isActiveAndEnabled)
                return;
            if (!Available(InteractionChannels.Hover))
                hovered = false;
        }

        /// <summary>Measures speed and waits for it to drop below the lower limit before showing Hover again.</summary>
        private void UpdateMotion()
        {
            // Use Rigidbody velocity for dynamic motion and position over time for scripted motion.
            if (!settings.SuspendMoving)
                return;
            float elapsed = Time.time - previousTime;
            if (elapsed <= 0f)
                return;
            float measured = body != null && !body.isKinematic ? body.linearVelocity.magnitude
                : Vector3.Distance(transform.position, previousPosition) / elapsed;
            previousPosition = transform.position;
            previousTime = Time.time;
            speed = Mathf.Lerp(speed, measured, 1f - Mathf.Exp(-elapsed / 0.04f));
            moving = speed > settings.SpeedThreshold * (moving ? 0.85f : 1f);
        }

        /// <summary>Clears aim and drops the label when the object or observer can no longer show it.</summary>
        internal void Hide()
        {
            // A new aim check can run as soon as the card is available again.
            hovered = false;
            detected = false;
            eligible = false;
            nextQuery = 0f;
            HoverRegistry.Release(this);
        }

        /// <summary>Applies Grab's label setting and marks the aim for a new check.</summary>
        /// <param name="suppressed">True if Grab should hide this label.</param>
        internal void SetCarrySuppressed(bool suppressed)
        {
            if (carrySuppressed == suppressed)
                return;
            carrySuppressed = suppressed;
            nextQuery = 0f;
        }

        #endregion

        #endregion
    }
}
