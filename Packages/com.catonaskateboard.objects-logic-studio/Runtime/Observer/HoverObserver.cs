using CatOnASkateboard.StudioIdentity;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs hover, dialogue, and object interactions for the player and camera.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    [AddComponentMenu("Objects Logic Studio/Hover Observer")]
    public sealed class HoverObserver : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Observation")]
        [Tooltip("Gameplay camera. Leave empty to use a Camera on this object.")]
        [SerializeField]
        private Camera view;

        [Tooltip("Flag on the player root. A match above the camera comes first. Otherwise, only one active object may have this flag.")]
        [SerializeField]
        private ObjectFlag playerFlag;

        [Tooltip("HUD to use. Leave empty to find the single active Scene HUD in this scene.")]
        [SerializeField]
        private ObjectSceneHud sceneHud;

        #endregion

        #region State

        private static HoverObserver active;
        private ObjectSceneHud resolvedHud;
        private readonly HoverPhysics physics = new HoverPhysics();
        private readonly SingleInteractionDriver singles = new SingleInteractionDriver();
        private readonly DialogueDriver dialogues = new DialogueDriver();
        private Camera resolvedView;
        private Transform player;
        private Transform toolsOwner;
        private CatOnASkateboard.PlayerStudio.PlayerTools tools;
        private float nextResolve;
        private bool hadContext;
        private string lastWarning = string.Empty;

        #endregion

        #region Properties

        /// <summary>Camera used for aim, range on screen, and line of sight.</summary>
        public Camera View => resolvedView;
        /// <summary>Camera assigned in the editor, before the runtime lookup.</summary>
        public Camera ConfiguredView => view;
        /// <summary>Dialogue panel from the scene HUD.</summary>
        public DialogueHud DialogueHud => resolvedHud != null ? resolvedHud.Dialogue : null;
        /// <summary>Progress panel used while the player charges assembly.</summary>
        public AssemblyChargeHud AssemblyHud => resolvedHud != null ? resolvedHud.Assembly : null;
        /// <summary>Label reused by hover targets in this scene.</summary>
        internal HoverLabel HoverHud => resolvedHud != null ? resolvedHud.Hover : null;
        /// <summary>Scene HUD assigned in the editor, if any.</summary>
        public ObjectSceneHud SceneHud => sceneHud;
        /// <summary>Player root used for reach checks and to skip the player's colliders.</summary>
        public Transform Player => player;
        /// <summary>Player available to respawn in the current scene.</summary>
        internal static Transform ActivePlayer => HasPlayer ? active.player : null;
        /// <summary>Current camera used for offscreen limits and world counters.</summary>
        internal static Camera ActiveView => active != null ? active.resolvedView : null;
        /// <summary>Tools on the current player, if available.</summary>
        internal static CatOnASkateboard.PlayerStudio.PlayerTools ActiveTools => HasPlayer ? active.tools : null;
        /// <summary>Item in the current player's carry slot, if any.</summary>
        internal static ObjectGrab ActiveHeld => HasPlayer ? active.HeldObject : null;
        /// <summary>Whether the observer has a player active in the scene.</summary>
        internal static bool HasPlayer => active != null && active.player != null && active.player.gameObject.activeInHierarchy;
        /// <summary>Flag used by the observer's player lookup.</summary>
        public ObjectFlag PlayerFlag => playerFlag;
        /// <summary>Most recent camera, player, or HUD warning.</summary>
        public string Warning => lastWarning;
        /// <summary>Item in the carry slot, if any.</summary>
        public ObjectGrab HeldObject => singles.Held;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Supplies held colliders when the item is excluded from normal physics queries.</summary>
        /// <param name="root">Player making the cursor query.</param>
        /// <returns>Cached colliders for that player's held item, or null when no extra shapes are needed.</returns>
        internal static Collider[] CarriedTargetShapes(Transform root)
        {
            ObjectGrab held = active != null && active.player == root ? active.HeldObject : null;
            return held != null && held.IsHeld && held.Body != null && !held.Body.detectCollisions ? held.Colliders : null;
        }

        /// <summary>Clears the previous observer and restores ignored collisions at Play entry.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOwnership()
        {
            ShotBurstCollisions.Restore(true);
            active = null;
        }

        /// <summary>Schedules a new camera, player, and HUD lookup when enabled.</summary>
        private void OnEnable()
        {
            RefreshContext();
        }

        /// <summary>Stops input and dialogue and releases the active view when disabled.</summary>
        private void OnDisable()
        {
            // Release this observer's input and HUD even if it never claimed the active view.
            singles.Reset();
            dialogues.Reset();
            if (resolvedHud != null)
                resolvedHud.Unbind(this);
            resolvedHud = null;
            // Only the active observer may reset the shared registries and labels.
            if (active != this)
                return;
            active = null;
            ShotBurstCollisions.Restore(true);
            InteractionUnlockRegistry.Reset();
            AssemblyInteractionRegistry.Reset();
            HoverRegistry.HideAll();
        }

        /// <summary>Processes tool impacts and normal input after Player Studio moves the camera.</summary>
        private void LateUpdate()
        {
            // Keep one observer in charge of the shared hover and input pass.
            if (active != null && active != this)
            {
                Report("Only one Hover Observer can be active. Disable the previous observer before switching views.");
                return;
            }
            active = this;
            ShotBurstCollisions.Restore();
            // Retry camera, player, and HUD lookup once a second in unscaled time.
            if (Time.unscaledTime >= nextResolve)
            {
                nextResolve = Time.unscaledTime + 1f;
                ResolveContext();
                ResolveHud();
            }
            bool available = resolvedView != null && resolvedView.isActiveAndEnabled && player != null
                && player.gameObject.activeInHierarchy;
            // Look up tools again only when the player root changes.
            if (toolsOwner != player)
            {
                toolsOwner = player;
                tools = player != null ? player.GetComponentInChildren<CatOnASkateboard.PlayerStudio.PlayerTools>(true) : null;
            }
            if (available)
            {
                // Feed impact commands to the usual drivers before reading normal player input.
                while (InteractionProjectileInput.TryTake(this, out InteractionProjectileInput.Pulse hit))
                {
                    using InteractionProjectileInput.Scope scope = new InteractionProjectileInput.Scope(hit);
                    InteractionUnlockRegistry.Tick(this);
                    AssemblyInteractionRegistry.Tick(this);
                    singles.Prepare(this, false);
                    singles.Tick(this, dialogues.Tick(this, singles));
                }
                ShotBurstCollisions.EndImpacts();
                // Update hover before choosing actions for the player's normal input.
                InteractionUnlockRegistry.Tick(this);
                AssemblyInteractionRegistry.Tick(this);
                HoverRegistry.Tick(this);
                singles.Prepare(this);
                singles.Tick(this, dialogues.Tick(this, singles));
            }
            else if (hadContext)
            {
                // Stop interactions once when the camera or player becomes unavailable.
                singles.Reset();
                dialogues.Reset();
                InteractionUnlockRegistry.Reset();
                AssemblyInteractionRegistry.Reset();
                HoverRegistry.HideAll();
            }
            hadContext = available;
        }

        #endregion

        #region Context

        /// <summary>Hands Slice outputs to the player when Slice consumes the held item.</summary>
        /// <param name="source">Held item whose outputs replace it.</param>
        /// <param name="replacement">Carry group for the new pieces.</param>
        /// <returns>True when the carry slot accepted the group.</returns>
        internal static bool ReplaceHeld(ObjectGrab source, ObjectGrab replacement)
        {
            return active != null && active.singles.ReplaceHeld(active, source, replacement);
        }

        /// <summary>Stops the observed player's interactions before respawn.</summary>
        /// <param name="root">Player whose carry and dialogue state must stop.</param>
        internal static void ReleasePlayer(Transform root)
        {
            if (active == null || active.player != root)
                return;
            active.singles.Reset();
            active.dialogues.Reset();
            HoverRegistry.HideAll();
        }

        /// <summary>Clears the current setup so the next update can pick up a camera or player change.</summary>
        public void RefreshContext()
        {
            // End interactions and release the old UI before looking up replacements.
            if (resolvedHud != null)
                resolvedHud.Unbind(this);
            resolvedHud = null;
            singles.Reset();
            dialogues.Reset();
            InteractionUnlockRegistry.Reset();
            AssemblyInteractionRegistry.Reset();
            // Let the next update run the lookup immediately.
            resolvedView = null;
            player = null;
            nextResolve = 0f;
            lastWarning = string.Empty;
            if (active == this)
                HoverRegistry.HideAll();
        }

        /// <summary>Uses the assigned HUD or connects to the scene's single active HUD.</summary>
        private void ResolveHud()
        {
            ObjectSceneHud next = sceneHud != null ? sceneHud : ObjectSceneHud.Find(gameObject.scene);
            // Release the old HUD before offering control to the new one.
            if (next != resolvedHud && resolvedHud != null)
                resolvedHud.Unbind(this);
            resolvedHud = next;
            if (resolvedHud == null || !resolvedHud.Bind(this))
                Report("Add one valid Scene HUD to the gameplay scene before Play. UI is never created at runtime.");
        }

        /// <summary>Finds the gameplay camera and the player it should observe.</summary>
        internal void ResolveContext()
        {
            // Keep the assigned camera ahead of the Camera beside this component.
            Camera nextView = view != null ? view : GetComponent<Camera>();
            if (nextView != resolvedView)
            {
                resolvedView = nextView;
                player = null;
            }
            if (resolvedView == null || playerFlag == null)
            {
                player = null;
                Report("Assign the gameplay camera and an Object Flag for the player.");
                return;
            }
            // Try the camera's parents first. Use the registry only when they have no match.
            ObjectIdentity identity = ObjectIdentity.FindInParents(resolvedView.transform, playerFlag);
            if (identity == null)
                identity = ObjectIdentityRegistry.FindUnique(playerFlag);
            player = identity != null ? identity.transform : null;
            PlayerSceneReturn.Capture(player);
            if (player == null)
                Report("Hover Observer needs one active player with the selected flag, or a matching camera ancestor.");
            else
                lastWarning = string.Empty;
        }

        /// <summary>Reports a setup warning when it differs from the last recorded warning.</summary>
        /// <param name="warning">Message explaining the setup problem.</param>
        private void Report(string warning)
        {
            if (lastWarning == warning)
                return;
            lastWarning = warning;
            Debug.LogWarning(warning, this);
        }

        #endregion

        #region Detection

        /// <summary>Tests whether the player can see and reach a hover target in its aim mode.</summary>
        /// <param name="target">Object offering a hover label.</param>
        /// <param name="colliders">Target colliders already collected for the check.</param>
        /// <param name="hitDistance">Squared distance from the camera, used to choose between hits.</param>
        /// <returns>True when the target can show its label.</returns>
        internal bool Evaluate(ObjectHover target, Collider[] colliders, out float hitDistance)
        {
            Vector3 anchor = target.WorldAnchor;
            HoverSettings settings = target.Settings;
            Rect viewport = resolvedView.pixelRect;
            hitDistance = float.PositiveInfinity;
            // Project the anchor in View Center. For collider modes, measure from the surface hit.
            switch (settings.TargetMode)
            {
                case HoverTargetMode.ViewCenter:
                    Vector3 projected = resolvedView.WorldToScreenPoint(anchor);
                    float radius = viewport.height * settings.CenterRadius;
                    if (projected.z < resolvedView.nearClipPlane || projected.z > resolvedView.farClipPlane
                        || !viewport.Contains(projected) || (resolvedView.cullingMask & (1 << target.gameObject.layer)) == 0
                        || ((Vector2)projected - viewport.center).sqrMagnitude > radius * radius)
                        return false;
                    break;
                case HoverTargetMode.Cursor:
                case HoverTargetMode.CenterCollider:
                    Vector2 cursor = viewport.center;
                    if (settings.TargetMode == HoverTargetMode.Cursor)
                    {
                        // Mouse coordinates are available only on the main display with an unlocked cursor.
                        if (Mouse.current == null || Cursor.lockState == CursorLockMode.Locked || resolvedView.targetDisplay != 0)
                            return false;
                        cursor = Mouse.current.position.ReadValue();
                    }
                    if (!viewport.Contains(cursor) || !HoverPhysics.TryCursorHit(resolvedView.ScreenPointToRay(cursor), colliders,
                        resolvedView.cullingMask, Vector3.Distance(resolvedView.transform.position, player.position) + settings.PlayerDistance, out anchor))
                        return false;
                    float depth = resolvedView.WorldToViewportPoint(anchor).z;
                    if (depth < resolvedView.nearClipPlane || depth > resolvedView.farClipPlane)
                        return false;
                    break;
                default:
                    return false;
            }
            // Compare reach from the player and sight from the view after choosing the point.
            hitDistance = (anchor - resolvedView.transform.position).sqrMagnitude;
            return (anchor - player.position).sqrMagnitude <= settings.PlayerDistance * settings.PlayerDistance
                && physics.HasSight(this, target, anchor);
        }

        #endregion

        #endregion
    }
}
